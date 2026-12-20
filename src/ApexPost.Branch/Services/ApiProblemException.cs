namespace ApexPost.Branch.Services;

/// <summary>What went wrong, in the terms the screens care about (not raw HTTP codes).</summary>
public enum ApiErrorKind
{
    Validation,
    Unauthorized,
    Forbidden,
    NotFound,
    Conflict,
    TooManyRequests,
    Network,
    Server,
    Unknown,
}

/// <summary>
/// The single error type the data services throw. It carries the API's ProblemDetails text and, for a 400, the
/// field-by-field messages, plus a ready-to-show <see cref="UserMessage"/>. ViewModels never see HTTP types.
/// </summary>
public sealed class ApiProblemException : Exception
{
    public ApiProblemException(
        ApiErrorKind kind,
        int statusCode,
        string? title = null,
        string? detail = null,
        IReadOnlyDictionary<string, string[]>? fieldErrors = null,
        string? userMessage = null)
        : base(userMessage ?? detail ?? title ?? kind.ToString())
    {
        Kind = kind;
        StatusCode = statusCode;
        Title = title;
        Detail = detail;
        FieldErrors = fieldErrors ?? new Dictionary<string, string[]>();
        UserMessage = userMessage ?? MessageFor(kind, title, detail, FieldErrors.Count > 0);
    }

    public ApiErrorKind Kind { get; }

    public int StatusCode { get; }

    public string? Title { get; }

    public string? Detail { get; }

    /// <summary>For a 400: the messages per field name, as the API sent them.</summary>
    public IReadOnlyDictionary<string, string[]> FieldErrors { get; }

    /// <summary>The sentence shown to staff.</summary>
    public string UserMessage { get; }

    private static string MessageFor(ApiErrorKind kind, string? title, string? detail, bool hasFieldErrors) => kind switch
    {
        ApiErrorKind.Validation => hasFieldErrors
            ? "Some values are not valid. Please check the marked fields."
            : detail ?? title ?? "Some values are not valid.",
        ApiErrorKind.Unauthorized => "Session expired. Please sign in again.",
        ApiErrorKind.Forbidden => "You don't have permission to do that.",
        ApiErrorKind.NotFound => "Shipment not found.",
        ApiErrorKind.Conflict => detail ?? title ?? "That conflicts with the current state of the shipment.",
        ApiErrorKind.TooManyRequests => "Too many attempts. Please wait a minute and try again.",
        ApiErrorKind.Network => "Can't reach the server. Check the connection and try again.",
        ApiErrorKind.Server => "The server had a problem. Please try again.",
        _ => detail ?? title ?? "Something went wrong.",
    };

    /// <summary>Maps an HTTP status code to the kind of problem.</summary>
    public static ApiErrorKind KindFor(int statusCode) => statusCode switch
    {
        400 or 422 => ApiErrorKind.Validation,
        401 => ApiErrorKind.Unauthorized,
        403 => ApiErrorKind.Forbidden,
        404 => ApiErrorKind.NotFound,
        409 => ApiErrorKind.Conflict,
        429 => ApiErrorKind.TooManyRequests,
        >= 500 => ApiErrorKind.Server,
        _ => ApiErrorKind.Unknown,
    };
}
