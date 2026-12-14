using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using Serilog;

namespace ApexPost.Observability;

public static class ObservabilityExtensions
{
    /// <summary>
    /// Configures Serilog (levels, overrides and sinks come from the <c>Serilog</c> configuration section) and
    /// OpenTelemetry tracing and metrics. <c>Telemetry:Exporter</c> = <c>console</c> (default), <c>otlp</c> (traces to <c>Telemetry:OtlpEndpoint</c>, default <c>http://localhost:4317</c>, for example a local Jaeger) or <c>none</c>.
    /// </summary>
    /// <param name="builder">The web application builder.</param>
    /// <param name="serviceName">Service name; also the name of the custom ActivitySource and Meter.</param>
    /// <param name="includeSql">Add SQL client (dependency) tracing.</param>
    public static WebApplicationBuilder AddApexPostObservability(this WebApplicationBuilder builder, string serviceName, bool includeSql = false)
    {
        builder.Host.UseSerilog((context, services, logger) => logger
            .ReadFrom.Configuration(context.Configuration)
            .ReadFrom.Services(services)
            .Enrich.FromLogContext()
            .Enrich.WithMachineName()
            .Enrich.WithProperty("Application", serviceName)
            .Enrich.WithProperty("Environment", context.HostingEnvironment.EnvironmentName)
            .Enrich.With<TraceContextEnricher>()
            .Enrich.With<SensitiveDataEnricher>()); // keep last: it masks what the other enrichers and callers added

        var exporter = builder.Configuration["Telemetry:Exporter"] ?? "console";
        var useConsole = string.Equals(exporter, "console", StringComparison.OrdinalIgnoreCase);
        var useOtlp = string.Equals(exporter, "otlp", StringComparison.OrdinalIgnoreCase);
        var otlpEndpoint = new Uri(builder.Configuration["Telemetry:OtlpEndpoint"] ?? "http://localhost:4317");

        builder.Services.AddOpenTelemetry()
            .ConfigureResource(r => r.AddService(serviceName))
            .WithTracing(t =>
            {
                t.AddAspNetCoreInstrumentation(o =>
                {
                    o.RecordException = true;
                    o.Filter = ctx => !ctx.Request.Path.StartsWithSegments("/health") && !ctx.Request.Path.StartsWithSegments("/_framework");
                });
                t.AddHttpClientInstrumentation();
                if (includeSql) t.AddSqlClientInstrumentation();
                t.AddSource(serviceName);
                if (useConsole) t.AddConsoleExporter();
                if (useOtlp) t.AddOtlpExporter(o => o.Endpoint = otlpEndpoint);
            })
            .WithMetrics(m =>
            {
                m.AddAspNetCoreInstrumentation();
                m.AddHttpClientInstrumentation();
                m.AddMeter(serviceName);
                if (useConsole) m.AddConsoleExporter((_, reader) => reader.PeriodicExportingMetricReaderOptions.ExportIntervalMilliseconds = 30_000);
            });

        return builder;
    }

    /// <summary>Adds the correlation id and one structured request log line per request. Call early in the pipeline.</summary>
    /// <param name="app">The web application.</param>
    /// <param name="addCorrelationMiddleware">Set to false when the application already has its own correlation-id middleware.</param>
    public static WebApplication UseApexPostRequestLogging(this WebApplication app, bool addCorrelationMiddleware = true)
    {
        if (addCorrelationMiddleware) app.UseMiddleware<CorrelationMiddleware>();
        app.UseSerilogRequestLogging(options =>
        {
            options.MessageTemplate = "HTTP {RequestMethod} {RequestPath} responded {StatusCode} in {Elapsed:0.0000} ms";
            options.EnrichDiagnosticContext = (diagnostics, http) =>
            {
                // Identifier only: no name, e-mail or other personal data.
                var courierId = http.User.FindFirst("courierId")?.Value;
                if (courierId is not null) diagnostics.Set("CourierId", courierId);
                diagnostics.Set("RemoteIp", http.Connection.RemoteIpAddress?.ToString());
            };
        });
        return app;
    }
}
