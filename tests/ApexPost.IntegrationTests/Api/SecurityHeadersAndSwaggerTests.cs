using System.Net;
using ApexPost.IntegrationTests.TestSupport;
using Microsoft.AspNetCore.Hosting;
using Xunit;

namespace ApexPost.IntegrationTests.Api;

/// <summary>
/// The response headers added by <c>UseApexPostSecurityHeaders</c> and the Development-only Swagger UI set up by
/// <c>UseApexPostSwaggerUi</c> (both moved out of Program.cs, behaviour unchanged), through the real pipeline.
/// </summary>
public sealed class SecurityHeadersAndSwaggerTests : IDisposable
{
    private readonly ApexApiFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task EveryResponse_CarriesTheStandardSecurityHeaders_AndTheStrictContentSecurityPolicy()
    {
        using var client = _factory.CreateClient();

        var response = await client.GetAsync("/health");

        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("DENY", response.Headers.GetValues("X-Frame-Options").Single());
        Assert.Equal("strict-origin-when-cross-origin", response.Headers.GetValues("Referrer-Policy").Single());
        Assert.Equal("default-src 'self'; frame-ancestors 'none'", response.Headers.GetValues("Content-Security-Policy").Single());
        Assert.False(response.Headers.Contains("Deprecation"));
    }

    [Fact]
    public async Task VersionOneRoutes_AreMarkedDeprecated_EvenWhenTheRequestIsRejected()
    {
        using var client = _factory.CreateClient();

        var response = await client.GetAsync("/api/v1/shipments");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("true", response.Headers.GetValues("Deprecation").Single());
    }

    [Fact]
    public async Task SwaggerUi_InDevelopment_ListsBothVersions_AndGetsTheRelaxedPolicyOnlyThere()
    {
        using var development = _factory.WithWebHostBuilder(builder => builder.UseEnvironment("Development"));
        using var client = development.CreateClient();

        var page = await client.GetAsync("/swagger/index.html");
        var pageText = await page.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        Assert.Contains("script-src 'self' 'unsafe-inline'", page.Headers.GetValues("Content-Security-Policy").Single());
        Assert.Contains("/openapi/v2.json", pageText);
        Assert.Contains("/openapi/v1.json", pageText);
        Assert.Contains("v1 (deprecated)", pageText);

        var api = await client.GetAsync("/health");
        Assert.DoesNotContain("unsafe-inline", api.Headers.GetValues("Content-Security-Policy").Single());
    }

    [Fact]
    public async Task SwaggerUi_OutsideDevelopment_IsNotServed()
    {
        using var client = _factory.CreateClient();

        var response = await client.GetAsync("/swagger/index.html");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
