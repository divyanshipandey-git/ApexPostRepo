using System.Text.Json;
using ApexPost.Client;

namespace ApexPost.Branch.Services;

/// <summary>
/// Turns what the typed client throws (NSwag <see cref="ApiException"/>, HttpRequestException, timeouts) into the one
/// <see cref="ApiProblemException"/> the ViewModels understand. Typed ProblemDetails / ValidationProblemDetails first,
/// the raw body as a fallback (for example a 429 or 403 the contract does not describe).
/// </summary>
public static class ApiErrorMapper
{
    public static ApiProblemException From(Exception exception) => exception switch
    {
        ApiProblemException already => already,
        ApiException<ValidationProblemDetails> v => Build(
            v.StatusCode,
            v.Result.Title,
            v.Result.Detail,
            (v.Result.Errors ?? new Dictionary<string, ICollection<string>>()).ToDictionary(e => e.Key, e => e.Value.ToArray())),
        ApiException<ProblemDetails> p => Build(p.StatusCode, p.Result.Title, p.Result.Detail, null),
        ApiException other => FromBody(other.StatusCode, other.Response),
        HttpRequestException or TaskCanceledException or OperationCanceledException => Network(exception),
        _ => new ApiProblemException(ApiErrorKind.Unknown, 0, detail: exception.Message, userMessage: "Something went wrong. Please try again."),
    };

    private static ApiProblemException Network(Exception inner) =>
        new(ApiErrorKind.Network, 0, detail: inner.Message);

    private static ApiProblemException Build(int status, string? title, string? detail, IReadOnlyDictionary<string, string[]>? errors) =>
        new(ApiProblemException.KindFor(status), status, title, detail, errors);

    private static ApiProblemException FromBody(int status, string? body)
    {
        string? title = null;
        string? detail = null;
        Dictionary<string, string[]>? errors = null;

        if (!string.IsNullOrWhiteSpace(body))
        {
            try
            {
                using var document = JsonDocument.Parse(body);
                if (document.RootElement.ValueKind == JsonValueKind.Object)
                {
                    var root = document.RootElement;
                    title = ReadString(root, "title");
                    detail = ReadString(root, "detail");
                    errors = ReadErrors(root);
                }
            }
            catch (JsonException)
            {
                // Not JSON (for example a proxy page): keep the generic text for the status code.
            }
        }

        return Build(status, title, detail, errors);
    }

    private static string? ReadString(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static Dictionary<string, string[]>? ReadErrors(JsonElement root)
    {
        if (!root.TryGetProperty("errors", out var errors) || errors.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var result = new Dictionary<string, string[]>();
        foreach (var property in errors.EnumerateObject())
        {
            result[property.Name] = property.Value.ValueKind == JsonValueKind.Array
                ? property.Value.EnumerateArray().Select(item => item.GetString() ?? string.Empty).ToArray()
                : [property.Value.ToString()];
        }

        return result;
    }
}
