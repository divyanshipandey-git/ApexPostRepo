using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using ApexPost.Branch.Models;
using Api = ApexPost.Client;

namespace ApexPost.Branch.Services;

/// <summary>
/// Week 8: the live ApexPost API (v2). Every shipment and scan call goes through the Week 4 typed client
/// (<see cref="Api.IApexPostClient"/>), with the session's JWT attached by <see cref="AuthTokenHandler"/>.
/// The only call that is not in the typed client is sign-in: the generated contract (contracts/v2.json) describes
/// /api/v2/... only, so <c>POST /auth/login</c> is sent here in the service layer (see MAUI-DESIGN.md).
/// The client types never leave this class: it maps them to the app's own models.
/// </summary>
public sealed class ApiShipmentDataService : IShipmentDataService, IDisposable
{
    private readonly SessionState _session;
    private readonly HttpClient _http;
    private readonly Api.IApexPostClient _client;

    public ApiShipmentDataService(Uri baseAddress, SessionState session)
    {
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _http = new HttpClient(new AuthTokenHandler(session, new HttpClientHandler()))
        {
            BaseAddress = baseAddress,
            Timeout = TimeSpan.FromSeconds(15),
        };
        _http.DefaultRequestHeaders.Accept.Add(new System.Net.Http.Headers.MediaTypeWithQualityHeaderValue("application/json"));
        _client = new Api.ApexPostClient(_http);
    }

    public void Dispose() => _http.Dispose();

    // ----------------------------------------------------------------------------------------------- sign-in

    public async Task<SessionInfo> SignInAsync(string email, string password, CancellationToken cancellationToken = default)
    {
        try
        {
            using var response = await _http.PostAsJsonAsync("auth/login", new { email = email.Trim(), password }, cancellationToken);

            if (response.StatusCode == HttpStatusCode.Unauthorized)
            {
                throw new ApiProblemException(ApiErrorKind.Unauthorized, 401, userMessage: "Wrong e-mail or password.");
            }

            if (!response.IsSuccessStatusCode)
            {
                var body = await response.Content.ReadAsStringAsync(cancellationToken);
                throw ApiErrorMapper.From(new Api.ApiException("Sign-in failed", (int)response.StatusCode, body, new Dictionary<string, IEnumerable<string>>(), null));
            }

            var token = (await response.Content.ReadFromJsonAsync<TokenBody>(cancellationToken))?.AccessToken;
            var info = JwtReader.TryRead(token);
            if (token is null || info is null)
            {
                throw new ApiProblemException(ApiErrorKind.Unknown, 200, userMessage: "The server sent a sign-in answer the app does not understand.");
            }

            _session.Start(token, info);
            return info;
        }
        catch (Exception ex) when (ex is not ApiProblemException)
        {
            throw ApiErrorMapper.From(ex);
        }
    }

    public void SignOut() => _session.Clear();

    // ------------------------------------------------------------------------------------------------ reads

    public Task<DashboardSummary> GetDashboardAsync(CancellationToken cancellationToken = default) =>
        CallAsync(async ct =>
        {
            var startOfToday = new DateTimeOffset(DateTime.Today).ToUniversalTime();

            // pageSize 1: only the totals matter, not the rows.
            var today = _client.GetShipmentsAsync(1, 1, null, null, null, startOfToday, null, ct);
            var inTransit = _client.GetShipmentsAsync(1, 1, Api.ShipmentStatus.InTransit, null, null, null, null, ct);
            var delivered = _client.GetShipmentsAsync(1, 1, Api.ShipmentStatus.Delivered, null, null, null, null, ct);
            var failed = _client.GetShipmentsAsync(1, 1, Api.ShipmentStatus.Failed, null, null, null, null, ct);
            await Task.WhenAll(today, inTransit, delivered, failed);

            return new DashboardSummary
            {
                CreatedToday = today.Result.TotalCount,
                InTransit = inTransit.Result.TotalCount,
                Delivered = delivered.Result.TotalCount,
                Failed = failed.Result.TotalCount,
            };
        }, cancellationToken);

    public Task<ShipmentPage> GetShipmentsAsync(ShipmentQuery query, CancellationToken cancellationToken = default) =>
        CallAsync(async ct =>
        {
            var status = query.Status is { } s ? (Api.ShipmentStatus?)(int)s : null;
            var city = string.IsNullOrWhiteSpace(query.City) ? null : query.City.Trim();
            var page = await _client.GetShipmentsAsync(query.Page, query.PageSize, status, city, null, null, null, ct);

            return new ShipmentPage
            {
                Items = page.Items.Select(Map).ToList(),
                Page = page.Page,
                PageSize = page.PageSize,
                TotalCount = page.TotalCount,
                TotalPages = page.TotalPages,
            };
        }, cancellationToken);

    public Task<Shipment> GetShipmentAsync(string trackingNumber, CancellationToken cancellationToken = default) =>
        CallAsync(async ct => Map(await _client.GetShipmentAsync(trackingNumber, ct)), cancellationToken);

    public Task<IReadOnlyList<ScanEvent>> GetScansAsync(string trackingNumber, CancellationToken cancellationToken = default) =>
        CallAsync<IReadOnlyList<ScanEvent>>(async ct =>
        {
            var scans = await _client.GetScanHistoryAsync(trackingNumber, ct);
            return scans.OrderByDescending(scan => scan.ScannedAtUtc).Select(Map).ToList();
        }, cancellationToken);

    // ----------------------------------------------------------------------------------------------- writes

    public Task<Shipment> CreateShipmentAsync(ShipmentDraft draft, CancellationToken cancellationToken = default) =>
        CallAsync(async ct =>
        {
            var created = await _client.CreateShipmentAsync(
                new Api.CreateShipmentRequest
                {
                    TrackingNumber = draft.TrackingNumber,
                    WeightKg = draft.WeightKg,
                    RecipientName = draft.RecipientName,
                    RecipientPhone = draft.RecipientPhone,
                    RecipientAddress = draft.RecipientAddress,
                    RecipientCity = draft.RecipientCity,
                    RecipientPostalCode = Blank(draft.RecipientPostalCode),
                    RecipientCountry = Blank(draft.RecipientCountry),
                    SpecialInstructions = Blank(draft.SpecialInstructions),
                    DeclaredValue = draft.DeclaredValue,
                },
                ct);
            return Map(created);
        }, cancellationToken);

    public Task<Shipment> UpdateShipmentAsync(string trackingNumber, ShipmentDraft draft, CancellationToken cancellationToken = default) =>
        CallAsync(async ct =>
        {
            var updated = await _client.UpdateShipmentAsync(
                trackingNumber,
                new Api.UpdateShipmentRequest
                {
                    WeightKg = draft.WeightKg,
                    RecipientName = draft.RecipientName,
                    RecipientPhone = draft.RecipientPhone,
                    RecipientAddress = draft.RecipientAddress,
                    RecipientCity = draft.RecipientCity,
                    RecipientPostalCode = Blank(draft.RecipientPostalCode),
                    RecipientCountry = Blank(draft.RecipientCountry),
                    SpecialInstructions = Blank(draft.SpecialInstructions),
                    DeclaredValue = draft.DeclaredValue,
                },
                ct);
            return Map(updated);
        }, cancellationToken);

    public Task UpdateStatusAsync(string trackingNumber, ShipmentStatus status, CancellationToken cancellationToken = default) =>
        CallAsync(async ct =>
        {
            await _client.UpdateShipmentStatusAsync(trackingNumber, new Api.UpdateStatusRequest { Status = (Api.ShipmentStatus)(int)status }, ct);
            return true;
        }, cancellationToken);

    public Task DeleteShipmentAsync(string trackingNumber, CancellationToken cancellationToken = default) =>
        CallAsync(async ct =>
        {
            await _client.DeleteShipmentAsync(trackingNumber, ct);
            return true;
        }, cancellationToken);

    // ---------------------------------------------------------------------------------------------- helpers

    /// <summary>Runs one typed-client call and turns every failure into an <see cref="ApiProblemException"/>; a 401 ends the session.</summary>
    private async Task<T> CallAsync<T>(Func<CancellationToken, Task<T>> call, CancellationToken cancellationToken)
    {
        try
        {
            return await call(cancellationToken);
        }
        catch (Exception ex) when (ex is not ApiProblemException)
        {
            var problem = ApiErrorMapper.From(ex);
            if (problem.Kind == ApiErrorKind.Unauthorized)
            {
                _session.Expire();
            }

            throw problem;
        }
    }

    private static string? Blank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static Shipment Map(Api.V2ShipmentSummary s) => new()
    {
        TrackingNumber = s.TrackingNumber,
        Status = (ShipmentStatus)(int)s.Status,
        WeightKg = s.WeightKg,
        RecipientName = s.Recipient.Name,
        RecipientPhone = s.Recipient.Phone,
        RecipientAddress = s.Recipient.Address,
        RecipientCity = s.Recipient.City,
        RecipientPostalCode = s.Recipient.PostalCode,
        RecipientCountry = s.Recipient.Country,
        CreatedAtUtc = s.CreatedAtUtc,
        LastScanAtUtc = s.LastScanAtUtc,
        ScanCount = s.ScanCount,
        LatestScanLocation = s.LatestScan?.Location,
    };

    private static Shipment Map(Api.V2ShipmentDetail d) => new()
    {
        TrackingNumber = d.TrackingNumber,
        Status = (ShipmentStatus)(int)d.Status,
        WeightKg = d.WeightKg,
        RecipientName = d.Recipient.Name,
        RecipientPhone = d.Recipient.Phone,
        RecipientAddress = d.Recipient.Address,
        RecipientCity = d.Recipient.City,
        RecipientPostalCode = d.Recipient.PostalCode,
        RecipientCountry = d.Recipient.Country,
        SpecialInstructions = d.SpecialInstructions,
        DeclaredValue = d.DeclaredValue,
        SurchargeAmount = d.SurchargeAmount,
        CreatedAtUtc = d.CreatedAtUtc,
        UpdatedAtUtc = d.UpdatedAtUtc,
        LastScanAtUtc = d.LatestScan?.ScannedAtUtc,
        ScanCount = d.Scans?.Count ?? 0,
        LatestScanLocation = d.LatestScan?.Location,
    };

    private static ScanEvent Map(Api.V2ScanSummary s) => new()
    {
        ScanId = s.ScanId,
        ScanType = s.ScanType.ToString(),
        CourierId = s.CourierId,
        Location = s.Location,
        ScannedAtUtc = s.ScannedAtUtc,
        Notes = s.Notes,
        RecipientSignature = s.RecipientSignature,
    };

    private sealed record TokenBody([property: JsonPropertyName("access_token")] string AccessToken);
}
