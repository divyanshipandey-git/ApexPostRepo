namespace ApexPost.Branch.Models;

/// <summary>Paging and filter values for the shipments list. The API supports status and city filters, not free text.</summary>
public sealed class ShipmentQuery
{
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 10;
    public ShipmentStatus? Status { get; init; }
    public string? City { get; init; }
}

/// <summary>One page of shipments plus the totals the pager needs.</summary>
public sealed class ShipmentPage
{
    public IReadOnlyList<Shipment> Items { get; init; } = [];
    public int Page { get; init; } = 1;
    public int PageSize { get; init; }
    public int TotalCount { get; init; }
    public int TotalPages { get; init; }

    /// <summary>True when the page was read from the copy on the device because the server could not be reached.</summary>
    public bool IsFromCache { get; init; }

    /// <summary>When the list was last refreshed from the server (shown as "Last updated"). Null when it never was.</summary>
    public DateTimeOffset? LastUpdatedUtc { get; init; }
}

/// <summary>The values a staff member types into the create/edit form. The API validates them.</summary>
public sealed class ShipmentDraft
{
    public string TrackingNumber { get; init; } = string.Empty;
    public double WeightKg { get; init; }
    public string RecipientName { get; init; } = string.Empty;
    public string RecipientPhone { get; init; } = string.Empty;
    public string RecipientAddress { get; init; } = string.Empty;
    public string RecipientCity { get; init; } = string.Empty;
    public string? RecipientPostalCode { get; init; }
    public string? RecipientCountry { get; init; }
    public string? SpecialInstructions { get; init; }
    public double? DeclaredValue { get; init; }
}

/// <summary>The four numbers on the dashboard.</summary>
public sealed class DashboardSummary
{
    public int CreatedToday { get; init; }
    public int InTransit { get; init; }
    public int Delivered { get; init; }
    public int Failed { get; init; }
}

/// <summary>Who is signed in. The token itself stays inside <see cref="Services.SessionState"/>.</summary>
public sealed class SessionInfo
{
    public string UserName { get; init; } = string.Empty;
    public string Role { get; init; } = string.Empty;
    public DateTimeOffset ExpiresAtUtc { get; init; }
}
