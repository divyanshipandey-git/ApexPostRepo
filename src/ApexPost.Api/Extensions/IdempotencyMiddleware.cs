using System.Security.Claims;
using ApexPost.Infrastructure.Persistence;
using ApexPost.Infrastructure.Persistence.SqlEntities;
using Microsoft.EntityFrameworkCore;

namespace ApexPost.Api.Extensions;

/// <summary>
/// Makes POST and PATCH requests that carry an <c>Idempotency-Key</c> header safe to repeat. The first response is stored in
/// the IdempotencyKeys table; a repeat from the same caller with the same key gets that response again and the
/// request does not run a second time. Responses of 500 and above are not stored, so a failed attempt can be retried.
/// Requests with the same key are handled one after the other inside this process.
/// </summary>
public sealed class IdempotencyMiddleware(RequestDelegate next, ILogger<IdempotencyMiddleware> logger)
{
    public const string HeaderName = "Idempotency-Key";
    public const string ReplayHeaderName = "Idempotent-Replay";
    private const int MaxKeyLength = 64;
    private const int MaxStoredBodyChars = 200_000;

    // A fixed set of locks picked by the hash of subject and key: requests with the same key always share one lock,
    // unrelated keys that land on the same lock only wait for each other briefly, and nothing has to be cleaned up.
    private static readonly SemaphoreSlim[] Locks = Enumerable.Range(0, 64).Select(_ => new SemaphoreSlim(1, 1)).ToArray();

    public async Task InvokeAsync(HttpContext context, ApexPostDbContext db, TimeProvider clock)
    {
        var request = context.Request;
        var isWrite = HttpMethods.IsPost(request.Method) || HttpMethods.IsPatch(request.Method);
        if (!isWrite || !request.Headers.TryGetValue(HeaderName, out var values) || context.User.Identity?.IsAuthenticated != true)
        {
            await next(context);
            return;
        }

        var key = values.ToString().Trim();
        if (key.Length is 0 or > MaxKeyLength || !key.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_'))
        {
            await WriteProblemAsync(context, StatusCodes.Status400BadRequest, "Invalid Idempotency-Key",
                "The Idempotency-Key header must be 1 to 64 letters, digits, '-' or '_'.");
            return;
        }

        var subject = context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "unknown";
        var gate = Locks[(uint)(subject + "|" + key).GetHashCode() % (uint)Locks.Length];
        await gate.WaitAsync(context.RequestAborted);
        try
        {
            var stored = await db.IdempotencyKeys.AsNoTracking()
                .SingleOrDefaultAsync(r => r.Key == key && r.Subject == subject, context.RequestAborted);
            if (stored is not null)
            {
                logger.LogInformation("Repeated request with a known idempotency key, returning the first response ({Status})", stored.StatusCode);
                context.Response.StatusCode = stored.StatusCode;
                context.Response.Headers[ReplayHeaderName] = "true";
                if (stored.ContentType is not null)
                {
                    context.Response.ContentType = stored.ContentType;
                }

                if (!string.IsNullOrEmpty(stored.ResponseBody))
                {
                    await context.Response.WriteAsync(stored.ResponseBody, context.RequestAborted);
                }

                return;
            }

            var original = context.Response.Body;
            await using var buffer = new MemoryStream();
            context.Response.Body = buffer;
            try
            {
                await next(context);
            }
            finally
            {
                context.Response.Body = original;
            }

            buffer.Position = 0;
            var body = await new StreamReader(buffer).ReadToEndAsync(context.RequestAborted);
            if (context.Response.StatusCode < 500 && body.Length <= MaxStoredBodyChars)
            {
                db.IdempotencyKeys.Add(new IdempotencyKeyRecord
                {
                    Key = key,
                    Subject = subject,
                    Method = request.Method,
                    Path = request.Path.Value ?? string.Empty,
                    StatusCode = context.Response.StatusCode,
                    ContentType = context.Response.ContentType,
                    ResponseBody = body,
                    CreatedAtUtc = clock.GetUtcNow()
                });
                await db.SaveChangesAsync(context.RequestAborted);
            }

            buffer.Position = 0;
            await buffer.CopyToAsync(original, context.RequestAborted);
        }
        finally
        {
            gate.Release();
        }
    }

    private static Task WriteProblemAsync(HttpContext context, int status, string title, string detail)
    {
        context.Response.StatusCode = status;
        context.Response.ContentType = "application/problem+json";
        return context.Response.WriteAsJsonAsync(new { type = "about:blank", title, status, detail });
    }
}
