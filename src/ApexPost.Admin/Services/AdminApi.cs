using System.Text.Json;
using ApexPost.Client;

namespace ApexPost.Admin.Services;

/// <summary>
/// Thin facade over the Week 4 <see cref="IApexPostClient"/>. It turns exceptions into <see cref="ApiResult{T}"/> so pages
/// never need try/catch and every failure (400/401/403/404/409/429/5xx/transport) is described the same way.
/// </summary>
public sealed class AdminApi(IApexPostClient client, ILogger<AdminApi> log)
{
    public const int MaxPageSize = 50;

    public Task<ApiResult<V2PagedResponseOfV2ShipmentSummary>> ListAsync(int page, int pageSize, ShipmentStatus? status, string? city, CancellationToken ct = default) =>
        Run(() => client.GetShipmentsAsync(page, pageSize, status, Blank(city), null, null, null, ct));

    public Task<ApiResult<V2ShipmentDetail>> GetAsync(string trackingNumber, CancellationToken ct = default) =>
        Run(() => client.GetShipmentAsync(trackingNumber, ct));

    public Task<ApiResult<V2ShipmentDetail>> CreateAsync(CreateShipmentRequest request, CancellationToken ct = default) =>
        Run(() => client.CreateShipmentAsync(request, ct));

    public Task<ApiResult<V2ShipmentDetail>> UpdateAsync(string trackingNumber, UpdateShipmentRequest request, CancellationToken ct = default) =>
        Run(() => client.UpdateShipmentAsync(trackingNumber, request, ct));

    public Task<ApiResult<Unit>> DeleteAsync(string trackingNumber, CancellationToken ct = default) =>
        Run(async () => { await client.DeleteShipmentAsync(trackingNumber, ct); return default(Unit); });

    public Task<ApiResult<ICollection<V2ScanSummary>>> ScansAsync(string trackingNumber, CancellationToken ct = default) =>
        Run(() => client.GetScanHistoryAsync(trackingNumber, ct));

    private static string? Blank(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    private async Task<ApiResult<T>> Run<T>(Func<Task<T>> call)
    {
        try
        {
            return ApiResult<T>.Ok(await call());
        }
        catch (ApiException ex)
        {
            var problem = FromException(ex);
            log.LogInformation("API call failed with status {StatusCode}: {Title}", problem.Status, problem.Title);
            return ApiResult<T>.Fail(problem);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            log.LogWarning(ex, "API transport failure");
            return ApiResult<T>.Fail(new ApiProblem(0, "API unreachable", "The ApexPost API did not respond. Check that it is running and try again.", new Dictionary<string, string[]>()));
        }
    }

    /// <summary>Maps the NSwag exceptions: typed ProblemDetails/ValidationProblemDetails results first, raw body as a fallback.</summary>
    public static ApiProblem FromException(ApiException ex) => ex switch
    {
        ApiException<ValidationProblemDetails> v => new ApiProblem(ex.StatusCode, v.Result.Title ?? DefaultTitle(ex.StatusCode), v.Result.Detail,
            (v.Result.Errors ?? new Dictionary<string, ICollection<string>>()).ToDictionary(e => e.Key, e => e.Value.ToArray())),
        ApiException<ProblemDetails> p => new ApiProblem(ex.StatusCode, p.Result.Title ?? DefaultTitle(ex.StatusCode), p.Result.Detail, new Dictionary<string, string[]>()),
        _ => ParseProblem(ex.StatusCode, ex.Response)
    };

    /// <summary>Reads RFC 7807 bodies without assuming the exact type; falls back to a generic message for empty bodies.</summary>
    public static ApiProblem ParseProblem(int status, string? body)
    {
        var title = DefaultTitle(status);
        string? detail = null;
        var errors = new Dictionary<string, string[]>();

        if (!string.IsNullOrWhiteSpace(body))
        {
            try
            {
                using var doc = JsonDocument.Parse(body);
                var root = doc.RootElement;
                if (root.ValueKind == JsonValueKind.Object)
                {
                    title = StringProperty(root, "title") ?? title;
                    detail = StringProperty(root, "detail");
                    errors = ReadErrors(root);
                }
            }
            catch (JsonException) { /* non-JSON body (proxy error page): keep the default title */ }
        }
        return new ApiProblem(status, title, detail, errors);
    }

    private static string? StringProperty(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static Dictionary<string, string[]> ReadErrors(JsonElement root)
    {
        var errors = new Dictionary<string, string[]>();
        if (!root.TryGetProperty("errors", out var e) || e.ValueKind != JsonValueKind.Object) return errors;

        foreach (var p in e.EnumerateObject())
        {
            errors[p.Name] = p.Value.ValueKind == JsonValueKind.Array
                ? p.Value.EnumerateArray().Select(x => x.GetString() ?? string.Empty).ToArray()
                : [p.Value.ToString()];
        }
        return errors;
    }

    private static string DefaultTitle(int status) => status switch
    {
        401 => "Unauthorized", 403 => "Forbidden", 404 => "Not Found", 409 => "Conflict", _ => $"HTTP {status}"
    };
}
