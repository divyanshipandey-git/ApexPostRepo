using System.Diagnostics;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Http;
using Serilog.Context;

namespace ApexPost.Observability;

/// <summary>
/// Gives every request a correlation id (the caller's <c>X-Correlation-ID</c> when it is well formed, otherwise the W3C
/// trace id), returns it in the response and adds it to every log line of the request.
/// The caller-supplied value is validated so it cannot be used for log forging.
/// </summary>
public sealed partial class CorrelationMiddleware(RequestDelegate next)
{
    public const string HeaderName = "X-Correlation-ID";

    [GeneratedRegex("^[A-Za-z0-9_-]{8,64}$", RegexOptions.CultureInvariant)]
    private static partial Regex SafeId();

    public async Task InvokeAsync(HttpContext context)
    {
        var supplied = context.Request.Headers[HeaderName].FirstOrDefault();
        var id = supplied is not null && SafeId().IsMatch(supplied)
            ? supplied
            : Activity.Current?.TraceId.ToHexString() ?? context.TraceIdentifier;

        context.Items[HeaderName] = id;
        context.Response.OnStarting(() => { context.Response.Headers[HeaderName] = id; return Task.CompletedTask; });

        using (LogContext.PushProperty("CorrelationId", id))
        {
            await next(context);
        }
    }
}
