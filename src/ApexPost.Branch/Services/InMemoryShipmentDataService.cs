using System.Text.RegularExpressions;
using ApexPost.Branch.Models;

namespace ApexPost.Branch.Services;

/// <summary>
/// Week 7: sample shipments and scans in memory, in the same shapes the API returns. It also copies the API's rules
/// closely enough (400 with field errors, 409 duplicate, 403 on the courier-only status call) that every error path of
/// the screens can be seen without a server. All names, numbers and addresses are fictional.
/// Switching to <see cref="ApiShipmentDataService"/> is one line in App.xaml.cs.
/// </summary>
public sealed partial class InMemoryShipmentDataService : IShipmentDataService
{
    private static readonly TimeSpan Latency = TimeSpan.FromMilliseconds(250);

    private readonly SessionState _session;
    private readonly List<Shipment> _shipments;
    private readonly Dictionary<string, List<ScanEvent>> _scans = [];

    public InMemoryShipmentDataService(SessionState session)
    {
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _shipments = SampleData.CreateShipments(_scans);
    }

    public async Task<SessionInfo> SignInAsync(string email, string password, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);

        // Demo only: the sample service accepts any non-empty credentials, the live API checks the staff table.
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrEmpty(password))
        {
            throw new ApiProblemException(ApiErrorKind.Unauthorized, 401, userMessage: "Wrong e-mail or password.");
        }

        var info = new SessionInfo { UserName = email.Trim(), Role = "Admin", ExpiresAtUtc = DateTimeOffset.UtcNow.AddHours(8) };
        _session.Start("in-memory-demo-token", info);
        return info;
    }

    public void SignOut() => _session.Clear();

    public async Task<DashboardSummary> GetDashboardAsync(CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);
        var startOfToday = new DateTimeOffset(DateTime.Today).ToUniversalTime();
        return new DashboardSummary
        {
            CreatedToday = _shipments.Count(s => s.CreatedAtUtc >= startOfToday),
            InTransit = _shipments.Count(s => s.Status == ShipmentStatus.InTransit),
            Delivered = _shipments.Count(s => s.Status == ShipmentStatus.Delivered),
            Failed = _shipments.Count(s => s.Status == ShipmentStatus.Failed),
        };
    }

    public async Task<ShipmentPage> GetShipmentsAsync(ShipmentQuery query, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);

        var filtered = _shipments
            .Where(s => query.Status is null || s.Status == query.Status)
            .Where(s => string.IsNullOrWhiteSpace(query.City) || s.RecipientCity.Contains(query.City.Trim(), StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(s => s.CreatedAtUtc)
            .ToList();

        var pageSize = Math.Clamp(query.PageSize, 1, 50);
        var page = Math.Max(1, query.Page);
        return new ShipmentPage
        {
            Items = filtered.Skip((page - 1) * pageSize).Take(pageSize).ToList(),
            Page = page,
            PageSize = pageSize,
            TotalCount = filtered.Count,
            TotalPages = (int)Math.Ceiling(filtered.Count / (double)pageSize),
        };
    }

    public async Task<Shipment> GetShipmentAsync(string trackingNumber, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);
        return Find(trackingNumber);
    }

    public async Task<IReadOnlyList<ScanEvent>> GetScansAsync(string trackingNumber, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);
        Find(trackingNumber);
        return _scans.TryGetValue(trackingNumber, out var list)
            ? list.OrderByDescending(scan => scan.ScannedAtUtc).ToList()
            : [];
    }

    public async Task<Shipment> CreateShipmentAsync(ShipmentDraft draft, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);
        Validate(draft, checkTracking: true);

        if (_shipments.Any(s => s.TrackingNumber == draft.TrackingNumber))
        {
            throw new ApiProblemException(
                ApiErrorKind.Conflict,
                409,
                "Conflict",
                $"A shipment with tracking number {draft.TrackingNumber} already exists.");
        }

        var created = ToShipment(draft, ShipmentStatus.Created, DateTimeOffset.UtcNow);
        _shipments.Add(created);
        return created;
    }

    public async Task<Shipment> UpdateShipmentAsync(string trackingNumber, ShipmentDraft draft, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);
        var existing = Find(trackingNumber);
        Validate(draft, checkTracking: false);

        var updated = ToShipment(draft, existing.Status, existing.CreatedAtUtc, trackingNumber, DateTimeOffset.UtcNow, existing.ScanCount);
        _shipments[_shipments.IndexOf(existing)] = updated;
        return updated;
    }

    public async Task UpdateStatusAsync(string trackingNumber, ShipmentStatus status, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);
        Find(trackingNumber);

        // Like the real API: only the Courier role may change a status, an administrator gets 403.
        throw new ApiProblemException(ApiErrorKind.Forbidden, 403, "Forbidden", "Your token does not allow this operation.");
    }

    public async Task DeleteShipmentAsync(string trackingNumber, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);
        var existing = Find(trackingNumber);

        if (existing.Status == ShipmentStatus.Delivered)
        {
            throw new ApiProblemException(ApiErrorKind.Conflict, 409, "Conflict", "A delivered shipment cannot be deleted.");
        }

        _shipments.Remove(existing);
        _scans.Remove(trackingNumber);
    }

    private Shipment Find(string trackingNumber) =>
        _shipments.FirstOrDefault(s => s.TrackingNumber == trackingNumber)
        ?? throw new ApiProblemException(ApiErrorKind.NotFound, 404, "Not Found");

    private static Shipment ToShipment(
        ShipmentDraft draft,
        ShipmentStatus status,
        DateTimeOffset createdAt,
        string? trackingNumber = null,
        DateTimeOffset? updatedAt = null,
        int scanCount = 0) => new()
    {
        TrackingNumber = trackingNumber ?? draft.TrackingNumber,
        Status = status,
        WeightKg = draft.WeightKg,
        RecipientName = draft.RecipientName.Trim(),
        RecipientPhone = draft.RecipientPhone.Trim(),
        RecipientAddress = draft.RecipientAddress.Trim(),
        RecipientCity = draft.RecipientCity.Trim(),
        RecipientPostalCode = draft.RecipientPostalCode,
        RecipientCountry = string.IsNullOrWhiteSpace(draft.RecipientCountry) ? "US" : draft.RecipientCountry,
        SpecialInstructions = draft.SpecialInstructions,
        DeclaredValue = draft.DeclaredValue,
        SurchargeAmount = draft.DeclaredValue is > 1000 ? 5 : 0,
        CreatedAtUtc = createdAt,
        UpdatedAtUtc = updatedAt,
        ScanCount = scanCount,
    };

    /// <summary>The API's field rules (see the generated client): the same keys and similar messages.</summary>
    private static void Validate(ShipmentDraft draft, bool checkTracking)
    {
        var errors = new Dictionary<string, string[]>();

        if (checkTracking && !TrackingPattern().IsMatch(draft.TrackingNumber ?? string.Empty))
        {
            errors["TrackingNumber"] = ["The field TrackingNumber must match the regular expression '^APX-\\d{8}$'."];
        }

        if (draft.WeightKg is < 0.1 or > 70)
        {
            errors["WeightKg"] = ["The field WeightKg must be between 0.1 and 70."];
        }

        if (string.IsNullOrWhiteSpace(draft.RecipientName))
        {
            errors["RecipientName"] = ["The RecipientName field is required."];
        }

        if (!PhonePattern().IsMatch(draft.RecipientPhone ?? string.Empty))
        {
            errors["RecipientPhone"] = ["Phone number must be in E.164 format (for example +15551234567)."];
        }

        if (string.IsNullOrWhiteSpace(draft.RecipientAddress))
        {
            errors["RecipientAddress"] = ["The RecipientAddress field is required."];
        }

        if (string.IsNullOrWhiteSpace(draft.RecipientCity))
        {
            errors["RecipientCity"] = ["The RecipientCity field is required."];
        }

        if (errors.Count > 0)
        {
            throw new ApiProblemException(ApiErrorKind.Validation, 400, "One or more validation errors occurred.", fieldErrors: errors);
        }
    }

    [GeneratedRegex(@"^APX-\d{8}$")]
    private static partial Regex TrackingPattern();

    [GeneratedRegex(@"^\+?[1-9]\d{1,14}$")]
    private static partial Regex PhonePattern();
}
