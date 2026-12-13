using System.Diagnostics;
using ApexPost.Observability;
using FluentAssertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Serilog;
using Serilog.Core;
using Serilog.Events;
using Xunit;

namespace ApexPost.Observability.Tests;

public sealed class CollectingSink : ILogEventSink
{
    public List<LogEvent> Events { get; } = [];
    public void Emit(LogEvent logEvent) { lock (Events) Events.Add(logEvent); }
    public string Rendered(LogEvent e) => e.RenderMessage() + " " + string.Join(" ", e.Properties.Select(p => p.Key + "=" + p.Value));
    public string All() => string.Join("\n", Events.Select(Rendered));
}

public class SensitiveDataMaskingTests
{
    private const string FakeJwt = "eyJhbGciOiJIUzI1NiJ9.eyJzdWIiOiJmYWtlIn0.c2lnbmF0dXJl";

    private static (ILogger Log, CollectingSink Sink) Create()
    {
        var sink = new CollectingSink();
        var log = new LoggerConfiguration().Enrich.With<SensitiveDataEnricher>().WriteTo.Sink(sink).CreateLogger();
        return (log, sink);
    }

    public sealed record FakeScanRequest(string TrackingNumber, string RecipientName, string RecipientPhone, string? Notes, string Password);

    [Theory]
    [InlineData("Password")]
    [InlineData("ApiKey")]
    [InlineData("access_token")]
    [InlineData("Authorization")]
    [InlineData("Jwt__SigningKey")]
    [InlineData("RecipientSignature")]
    public void Properties_with_sensitive_names_are_masked(string name)
    {
        var (log, sink) = Create();
        log.ForContext(name, "super-secret-value-123").Information("Something happened");
        sink.All().Should().NotContain("super-secret-value-123").And.Contain(SensitiveDataEnricher.Mask);
    }

    [Fact]
    public void Message_template_arguments_with_sensitive_names_are_masked()
    {
        var (log, sink) = Create();
        var password = "hunter2-fake";
        log.Information("Login for {Courier} with {Password}", "COURIER-001", password);
        var text = sink.All();
        text.Should().NotContain("hunter2-fake").And.Contain("COURIER-001");
    }

    [Fact]
    public void Destructured_objects_are_masked_member_by_member()
    {
        var (log, sink) = Create();
        var request = new FakeScanRequest("APX-12345678", "Fictional Person", "+15550100", "gate code 4711", "pw-fake-999");
        log.Information("Received {@Request}", request);
        var text = sink.All();
        text.Should().Contain("APX-12345678"); // useful, non-personal data stays
        text.Should().NotContain("Fictional Person").And.NotContain("+15550100").And.NotContain("4711").And.NotContain("pw-fake-999");
    }

    [Fact]
    public void Jwt_and_bearer_text_inside_values_is_scrubbed()
    {
        var (log, sink) = Create();
        log.Information("Header was {Header}", "Bearer " + FakeJwt);
        log.Information("Raw {Value}", $"token={FakeJwt} extra");
        sink.All().Should().NotContain(FakeJwt).And.NotContain("c2lnbmF0dXJl");
    }

    [Fact]
    public void Connection_string_secrets_are_scrubbed_from_values()
    {
        var (log, sink) = Create();
        log.Information("Using {Setting}", "Server=db;Database=x;Password=TopSecret42;Encrypt=true");
        sink.All().Should().NotContain("TopSecret42");
    }

    [Fact]
    public void Listening_address_property_is_not_over_masked()
    {
        var (log, sink) = Create();
        log.Information("Now listening on: {address}", "https://localhost:54402");
        sink.All().Should().Contain("localhost:54402");
    }

    [Fact]
    public void Ordinary_values_are_left_alone()
    {
        var (log, sink) = Create();
        log.Information("Shipment {TrackingNumber} moved to {Status}", "APX-12345678", "InTransit");
        sink.All().Should().Contain("APX-12345678").And.Contain("InTransit");
    }
}

public class TraceAndCorrelationTests
{
    [Fact]
    public void Trace_enricher_adds_the_current_activity_ids()
    {
        var sink = new CollectingSink();
        var log = new LoggerConfiguration().Enrich.With<TraceContextEnricher>().WriteTo.Sink(sink).CreateLogger();
        using var listener = new ActivityListener { ShouldListenTo = _ => true, Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData };
        ActivitySource.AddActivityListener(listener);
        using var source = new ActivitySource("test");
        using var activity = source.StartActivity("work")!;

        log.Information("inside");

        var e = sink.Events.Single();
        e.Properties["TraceId"].ToString().Trim('"').Should().Be(activity.TraceId.ToHexString());
        e.Properties["SpanId"].ToString().Trim('"').Should().Be(activity.SpanId.ToHexString());
    }

    private static async Task<(HttpResponseMessage Response, CollectingSink Sink)> CallAsync(Action<HttpRequestMessage> shape)
    {
        var sink = new CollectingSink();
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Configuration["Telemetry:Exporter"] = "none";
        builder.Services.AddSingleton<ILogEventSink>(sink);
        builder.AddApexPostObservability("ApexPost.Test");
        var app = builder.Build();
        app.UseApexPostRequestLogging();
        app.MapGet("/ping", (Microsoft.Extensions.Logging.ILogger<TraceAndCorrelationTests> l) => { Microsoft.Extensions.Logging.LoggerExtensions.LogInformation(l, "handler ran"); return "pong"; });
        await app.StartAsync();

        var client = app.GetTestClient();
        var request = new HttpRequestMessage(HttpMethod.Get, "/ping");
        shape(request);
        var response = await client.SendAsync(request);
        await app.StopAsync();
        return (response, sink);
    }

    [Fact]
    public async Task Request_log_has_correlation_and_trace_ids_and_never_the_bearer_token()
    {
        const string fakeJwt = "eyJhbGciOiJIUzI1NiJ9.eyJzdWIiOiJmYWtlIn0.c2lnbmF0dXJl";
        var (response, sink) = await CallAsync(r =>
        {
            r.Headers.TryAddWithoutValidation("X-Correlation-ID", "corr-12345678");
            r.Headers.TryAddWithoutValidation("Authorization", "Bearer " + fakeJwt);
        });

        response.Headers.GetValues("X-Correlation-ID").Single().Should().Be("corr-12345678");
        var requestLog = sink.Events.Single(e => e.MessageTemplate.Text.StartsWith("HTTP "));
        requestLog.Properties["CorrelationId"].ToString().Trim('"').Should().Be("corr-12345678");
        requestLog.Properties.Should().ContainKeys("Application", "MachineName", "Environment");
        sink.All().Should().NotContain(fakeJwt);
        // the handler's own log line carries the same correlation id
        sink.Events.Single(e => e.RenderMessage() == "handler ran").Properties["CorrelationId"].ToString().Trim('"').Should().Be("corr-12345678");
    }

    [Fact]
    public async Task Malformed_correlation_ids_are_replaced_to_prevent_log_forging()
    {
        var (response, sink) = await CallAsync(r => r.Headers.TryAddWithoutValidation("X-Correlation-ID", "x y; fake log entry"));
        var returned = response.Headers.GetValues("X-Correlation-ID").Single();
        returned.Should().NotContain("fake").And.MatchRegex("^[A-Za-z0-9_-]{8,64}$");
        sink.All().Should().NotContain("fake log entry");
    }
}
