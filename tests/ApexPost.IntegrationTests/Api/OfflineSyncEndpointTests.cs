using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using ApexPost.Infrastructure.Persistence;
using ApexPost.IntegrationTests.TestSupport;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace ApexPost.IntegrationTests.Api;

/// <summary>
/// The server side of the offline outbox: POST /api/intakes, the Idempotency-Key middleware and the If-Match check on status
/// changes. Runs through the real API pipeline with in-memory SQLite. SQLite has no rowversion, so a real version change
/// (two devices) is checked against SQL Server by hand (see WEEK10-DESIGN.md); here a wrong version stands for it.
/// </summary>
public sealed class OfflineSyncEndpointTests : IDisposable
{
    private const string Tracking = "APX-20250101";
    private readonly ApexApiFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    private HttpClient ClientFor(string? token)
    {
        var client = _factory.CreateClient();
        if (token is not null)
        {
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        return client;
    }

    private async Task CreateShipmentAsync()
    {
        var response = await ClientFor(TestJwt.Admin()).PostAsJsonAsync("/api/v2/shipments", new
        {
            trackingNumber = Tracking,
            weightKg = 2.5,
            recipientName = "Jane Example",
            recipientPhone = "+15550100",
            recipientAddress = "1 Example Street",
            recipientCity = "Springfield"
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    private static HttpRequestMessage IntakeRequest(string key, string tracking = Tracking, string condition = "Good")
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/intakes")
        {
            Content = JsonContent.Create(new
            {
                trackingNumber = tracking,
                condition,
                notes = "left at the counter",
                latitude = 51.5,
                longitude = -0.12,
                accuracyMeters = 12.5,
                capturedAtUtc = DateTimeOffset.UtcNow
            })
        };
        request.Headers.Add("Idempotency-Key", key);
        request.Headers.Add("X-Device-Id", "device-123456");
        return request;
    }

    private int CountIntakes()
    {
        using var scope = _factory.Services.CreateScope();
        return scope.ServiceProvider.GetRequiredService<ApexPostDbContext>().Intakes.Count();
    }

    [Fact]
    public async Task PostIntake_WithoutToken_Returns401()
    {
        var response = await ClientFor(null).SendAsync(IntakeRequest(Guid.NewGuid().ToString()));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task PostIntake_StoresOneRowWithKeyAndDeviceId()
    {
        await CreateShipmentAsync();
        var key = Guid.NewGuid().ToString();

        var response = await ClientFor(TestJwt.Courier()).SendAsync(IntakeRequest(key));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using var scope = _factory.Services.CreateScope();
        var row = Assert.Single(scope.ServiceProvider.GetRequiredService<ApexPostDbContext>().Intakes);
        Assert.Equal(key, row.IdempotencyKey);
        Assert.Equal("device-123456", row.DeviceId);
        Assert.Equal(Tracking, row.TrackingNumber);
    }

    [Fact]
    public async Task PostIntake_SameKeyTwice_ReturnsTheFirstResponseAndKeepsOneRow()
    {
        await CreateShipmentAsync();
        var courier = ClientFor(TestJwt.Courier());
        var key = Guid.NewGuid().ToString();

        var first = await courier.SendAsync(IntakeRequest(key));
        var second = await courier.SendAsync(IntakeRequest(key));

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Created, second.StatusCode);
        Assert.Equal(await first.Content.ReadAsStringAsync(), await second.Content.ReadAsStringAsync());
        Assert.True(second.Headers.Contains("Idempotent-Replay"));
        Assert.Equal(1, CountIntakes());
    }

    [Fact]
    public async Task PostIntake_DifferentKeys_StoreTwoRows()
    {
        await CreateShipmentAsync();
        var courier = ClientFor(TestJwt.Courier());

        await courier.SendAsync(IntakeRequest(Guid.NewGuid().ToString()));
        await courier.SendAsync(IntakeRequest(Guid.NewGuid().ToString()));

        Assert.Equal(2, CountIntakes());
    }

    [Fact]
    public async Task PostIntake_SameKeyFromAnotherCourier_IsNotAReplay()
    {
        await CreateShipmentAsync();
        var key = Guid.NewGuid().ToString();

        // The same key under another user is another entry; the unique key on Intakes then refuses the second insert.
        var first = await ClientFor(TestJwt.Courier("COURIER-001")).SendAsync(IntakeRequest(key));
        var second = await ClientFor(TestJwt.Courier("COURIER-002")).SendAsync(IntakeRequest(key));

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.False(second.Headers.Contains("Idempotent-Replay"));
        Assert.Equal(1, CountIntakes());
    }

    [Fact]
    public async Task PostIntake_InvalidBody_Returns400AndIsRepeatedAs400()
    {
        await CreateShipmentAsync();
        var courier = ClientFor(TestJwt.Courier());
        var key = Guid.NewGuid().ToString();

        var first = await courier.SendAsync(IntakeRequest(key, condition: "Broken"));
        var second = await courier.SendAsync(IntakeRequest(key, condition: "Broken"));

        Assert.Equal(HttpStatusCode.BadRequest, first.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, second.StatusCode);
        Assert.Equal(0, CountIntakes());
    }

    [Fact]
    public async Task PostIntake_UnknownShipment_Returns404()
    {
        var response = await ClientFor(TestJwt.Courier()).SendAsync(IntakeRequest(Guid.NewGuid().ToString(), "APX-99999999"));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task PostIntake_WithoutIdempotencyKey_Returns400()
    {
        await CreateShipmentAsync();
        var request = IntakeRequest("x");
        request.Headers.Remove("Idempotency-Key");

        var response = await ClientFor(TestJwt.Courier()).SendAsync(request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task PostIntake_KeyWithBadCharacters_Returns400()
    {
        await CreateShipmentAsync();

        var response = await ClientFor(TestJwt.Courier()).SendAsync(IntakeRequest("bad key;drop"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task PatchStatus_SameKeyTwice_ChangesTheStatusOnce()
    {
        await CreateShipmentAsync();
        var courier = ClientFor(TestJwt.Courier());
        var key = Guid.NewGuid().ToString();

        HttpRequestMessage Patch() => new(HttpMethod.Patch, $"/api/v2/shipments/{Tracking}/status")
        {
            Content = JsonContent.Create(new { status = "PickedUp" }),
            Headers = { { "Idempotency-Key", key } }
        };

        var first = await courier.SendAsync(Patch());
        // Without the stored answer the second PickedUp would be an illegal PickedUp -> PickedUp change (409).
        var second = await courier.SendAsync(Patch());

        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, second.StatusCode);
    }

    [Fact]
    public async Task GetShipment_ReturnsEtag_AndPatchWithThatEtagSucceeds()
    {
        await CreateShipmentAsync();
        var courier = ClientFor(TestJwt.Courier());

        var get = await courier.GetAsync($"/api/v2/shipments/{Tracking}");
        var etag = get.Headers.ETag?.Tag;
        var patch = new HttpRequestMessage(HttpMethod.Patch, $"/api/v2/shipments/{Tracking}/status")
        {
            Content = JsonContent.Create(new { status = "PickedUp" })
        };
        patch.Headers.TryAddWithoutValidation("If-Match", etag);
        var response = await courier.SendAsync(patch);

        Assert.False(string.IsNullOrEmpty(etag));
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.NotNull(response.Headers.ETag);
    }

    [Fact]
    public async Task PatchStatus_WithAnOldVersion_Returns409WithTheCurrentVersionAndStatus()
    {
        await CreateShipmentAsync();
        var courier = ClientFor(TestJwt.Courier());
        var patch = new HttpRequestMessage(HttpMethod.Patch, $"/api/v2/shipments/{Tracking}/status")
        {
            Content = JsonContent.Create(new { status = "PickedUp" })
        };
        patch.Headers.TryAddWithoutValidation("If-Match", "\"AAAAAAAAB9E=\"");

        var response = await courier.SendAsync(patch);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal("Created", body.GetProperty("currentStatus").GetString());
        Assert.True(body.TryGetProperty("currentVersion", out _));
    }
}
