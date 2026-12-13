using System.Text.Json;
using ApexPost.Api.DTOs;
using Xunit;

namespace ApexPost.Api.Tests;

/// <summary>Sonar S6964: a request that omits "status" must be rejected, not silently bound to the first enum value.</summary>
public class UpdateStatusRequestBindingTests
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    [Fact]
    public void Missing_status_is_rejected_when_the_body_is_deserialized()
    {
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<UpdateStatusRequest>("{\"reason\":\"x\"}", Options));
    }

    [Fact]
    public void Supplied_status_is_bound()
    {
        var request = JsonSerializer.Deserialize<UpdateStatusRequest>("{\"status\":1}", Options);
        Assert.NotNull(request);
        Assert.Equal((ShipmentStatus)1, request!.Status);
    }
}
