namespace ApexPost.Admin.Services;

/// <summary>A user-presentable description of a failed API call (ProblemDetails / ValidationProblemDetails / transport).</summary>
public sealed record ApiProblem(int Status, string Title, string? Detail, IReadOnlyDictionary<string, string[]> FieldErrors)
{
    public bool IsUnauthorized => Status == 401;
    public bool IsForbidden => Status == 403;
    public bool IsNotFound => Status == 404;
    public bool IsConflict => Status == 409;
    public bool IsValidation => Status == 400 && FieldErrors.Count > 0;

    /// <summary>A short, friendly heading chosen per status so the user sees what to do next.</summary>
    public string Heading => Status switch
    {
        400 => "Please correct the highlighted problems",
        401 => "Your session has expired",
        403 => "You are not allowed to do that",
        404 => "Not found",
        409 => "Conflict with the current state",
        429 => "Too many requests, please wait a moment",
        0 => "The API is not reachable",
        >= 500 => "The API reported an error",
        _ => Title
    };
}

public sealed class ApiResult<T>
{
    private ApiResult() { }
    public T? Value { get; private init; }
    public ApiProblem? Problem { get; private init; }
    public bool IsSuccess => Problem is null;

    public static ApiResult<T> Ok(T value) => new() { Value = value };
    public static ApiResult<T> Fail(ApiProblem problem) => new() { Problem = problem };
}

public readonly record struct Unit;
