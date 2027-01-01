using ApexPost.Branch.Models;

namespace ApexPost.Branch.Services;

/// <summary>What a screen can read from the copy on the device before (or instead of) asking the server.</summary>
public interface IShipmentCache
{
    /// <summary>The cached page for the query, or null when nothing is cached yet.</summary>
    ShipmentPage? GetCachedPage(ShipmentQuery query);

    /// <summary>A cached shipment (masked, see ShipmentCacheRules), or null.</summary>
    Shipment? GetCachedShipment(string trackingNumber);

    DateTimeOffset? LastUpdatedUtc { get; }
}
