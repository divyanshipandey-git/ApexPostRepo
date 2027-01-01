using ApexPost.Branch.Models;

namespace ApexPost.Branch.Services.Sync;

/// <summary>A shipment as kept on the device, with the server version it was read at.</summary>
public sealed record CachedShipment(Shipment Shipment, string? Version, DateTimeOffset CachedAtUtc);

/// <summary>
/// What the device keeps of a shipment, and how the cached list is filtered. The Couchbase file is not encrypted, so the recipient's
/// address, postal code, declared value and the free-text instructions are never stored; the name and the phone are stored masked
/// ("Jane E.", "••••0100"). Only the branch tag of the instructions is kept because the branch filter needs it.
/// </summary>
public static class ShipmentCacheRules
{
    public const string AddressNotKept = "Address is not kept offline";

    public static Shipment ForStorage(Shipment shipment) => new()
    {
        TrackingNumber = shipment.TrackingNumber,
        Status = shipment.Status,
        WeightKg = shipment.WeightKg,
        RecipientName = MaskName(shipment.RecipientName),
        RecipientPhone = MaskPhone(shipment.RecipientPhone),
        RecipientAddress = AddressNotKept,
        RecipientCity = shipment.RecipientCity,
        RecipientPostalCode = null,
        RecipientCountry = shipment.RecipientCountry,
        SpecialInstructions = BranchTag.Compose(shipment.Branch, null),
        DeclaredValue = null,
        SurchargeAmount = shipment.SurchargeAmount,
        CreatedAtUtc = shipment.CreatedAtUtc,
        UpdatedAtUtc = shipment.UpdatedAtUtc,
        LastScanAtUtc = shipment.LastScanAtUtc,
        ScanCount = shipment.ScanCount,
        LatestScanLocation = shipment.LatestScanLocation,
    };

    /// <summary>"Jane Example" becomes "Jane E."; a single name is kept as it is.</summary>
    public static string MaskName(string name)
    {
        var parts = name.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return parts.Length < 2 ? name.Trim() : $"{parts[0]} {parts[^1][0]}.";
    }

    /// <summary>Only the last four digits stay: "+15550100" becomes "••••0100".</summary>
    public static string MaskPhone(string phone)
    {
        var digits = new string(phone.Where(char.IsDigit).ToArray());
        return digits.Length <= 4 ? "••••" : "••••" + digits[^4..];
    }

    /// <summary>The same filters and paging the API applies, run on the cached shipments (newest first).</summary>
    public static ShipmentPage Page(IEnumerable<CachedShipment> cached, ShipmentQuery query)
    {
        var rows = cached.Select(c => c.Shipment);
        if (query.Status is { } status)
        {
            rows = rows.Where(s => s.Status == status);
        }

        if (!string.IsNullOrWhiteSpace(query.City))
        {
            var city = query.City.Trim();
            rows = rows.Where(s => s.RecipientCity.Contains(city, StringComparison.OrdinalIgnoreCase));
        }

        var all = rows.OrderByDescending(s => s.CreatedAtUtc).ThenBy(s => s.TrackingNumber, StringComparer.Ordinal).ToList();
        var pageSize = Math.Max(1, query.PageSize);
        var totalPages = Math.Max(1, (int)Math.Ceiling(all.Count / (double)pageSize));
        var page = Math.Clamp(query.Page, 1, totalPages);
        return new ShipmentPage
        {
            Items = all.Skip((page - 1) * pageSize).Take(pageSize).ToList(),
            Page = page,
            PageSize = pageSize,
            TotalCount = all.Count,
            TotalPages = totalPages,
        };
    }

    public static DashboardSummary Dashboard(IEnumerable<CachedShipment> cached, DateTimeOffset startOfTodayUtc)
    {
        var rows = cached.Select(c => c.Shipment).ToList();
        return new DashboardSummary
        {
            CreatedToday = rows.Count(s => s.CreatedAtUtc >= startOfTodayUtc),
            InTransit = rows.Count(s => s.Status == ShipmentStatus.InTransit),
            Delivered = rows.Count(s => s.Status == ShipmentStatus.Delivered),
            Failed = rows.Count(s => s.Status == ShipmentStatus.Failed),
        };
    }
}
