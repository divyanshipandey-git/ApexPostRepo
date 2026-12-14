using System.Net;
using System.Text;
using ApexPost.Admin.Auth;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace ApexPost.Admin.Tests;

/// <summary>The login endpoint's failure paths: API down, and a token that is not an admin token.</summary>
public class LoginEndpointTests
{
    private sealed class StubHandler(Func<HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(respond());
    }

    private sealed class StubFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false) { BaseAddress = new Uri("https://localhost:1/") };
    }

    private sealed class ThrowingHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            throw new HttpRequestException("connection refused");
    }

    private sealed class RecordingHandler(Func<HttpRequestMessage, Task> record) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            await record(request);
            return new HttpResponseMessage(HttpStatusCode.Unauthorized);
        }
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private static string Jwt(string role)
    {
        static string B64(string s) => Convert.ToBase64String(Encoding.UTF8.GetBytes(s)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        return $"{B64("{\"alg\":\"none\"}")}.{B64($"{{\"sub\":\"COURIER-001\",\"role\":\"{role}\",\"exp\":4102444800}}")}.sig";
    }

    private static Task<IResult> Login(HttpMessageHandler handler, string? email = "admin@example.test", string? password = "not-a-real-password") =>
        AuthEndpoints.LoginAsync(email, password, "/shipments", new StubFactory(handler), new ConfigurationBuilder().Build(),
            new FixedClock(DateTimeOffset.FromUnixTimeSeconds(1_800_000_000)), new DefaultHttpContext(), NullLogger<Program>.Instance);

    [Fact]
    public async Task Blank_admin_id_redirects_with_missing_reason()
    {
        var result = await Login(new ThrowingHandler(), email: "  ");
        result.Should().BeOfType<RedirectHttpResult>().Which.Url.Should().StartWith("/login?reason=missing");
    }

    [Fact]
    public async Task Blank_password_redirects_with_missing_reason()
    {
        var result = await Login(new ThrowingHandler(), password: "");
        result.Should().BeOfType<RedirectHttpResult>().Which.Url.Should().StartWith("/login?reason=missing");
    }

    [Fact]
    public async Task Too_many_attempts_redirects_with_throttled_reason()
    {
        var result = await Login(new StubHandler(() => new HttpResponseMessage(HttpStatusCode.TooManyRequests)));
        result.Should().BeOfType<RedirectHttpResult>().Which.Url.Should().Be("/login?reason=throttled");
    }

    [Fact]
    public async Task Credentials_are_posted_to_the_api_login_endpoint_and_nothing_else()
    {
        string? path = null, body = null;
        var handler = new RecordingHandler(async r => { path = r.RequestUri!.AbsolutePath; body = await r.Content!.ReadAsStringAsync(); });
        await Login(handler);
        path.Should().Be("/auth/login");
        body.Should().Contain("admin@example.test").And.Contain("not-a-real-password");
    }

    [Fact]
    public async Task Unreachable_api_redirects_with_unreachable_reason()
    {
        var result = await Login(new ThrowingHandler());
        result.Should().BeOfType<RedirectHttpResult>().Which.Url.Should().Be("/login?reason=unreachable");
    }

    [Fact]
    public async Task Api_rejection_redirects_with_denied_reason()
    {
        var result = await Login(new StubHandler(() => new HttpResponseMessage(HttpStatusCode.BadRequest)));
        result.Should().BeOfType<RedirectHttpResult>().Which.Url.Should().StartWith("/login?reason=denied");
    }

    [Fact]
    public async Task A_courier_token_is_refused_by_the_admin_panel()
    {
        var body = $"{{\"access_token\":\"{Jwt("Courier")}\"}}";
        var result = await Login(new StubHandler(() => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json")
        }));
        result.Should().BeOfType<RedirectHttpResult>().Which.Url.Should().Be("/login?reason=denied");
    }
}
