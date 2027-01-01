using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using ApexPost.Api.Exceptions;

namespace ApexPost.Api.Extensions;

/// <summary>
/// Global exception handler that returns ProblemDetails for all errors.
/// </summary>
public sealed class GlobalExceptionHandler : IExceptionHandler
{
    private readonly ILogger<GlobalExceptionHandler> _logger;

    public GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        // The client went away: nothing to write and nothing to log as an error.
        if (exception is OperationCanceledException && httpContext.RequestAborted.IsCancellationRequested)
        {
            return true;
        }

        var (statusCode, title, detail, type) = MapException(exception);

        var problemDetails = new ProblemDetails
        {
            Type = type,
            Title = title,
            Detail = detail,
            Status = statusCode,
            Instance = httpContext.Request.Path
        };

        if (exception is VersionConflictException versionConflict)
        {
            problemDetails.Extensions["currentVersion"] = versionConflict.CurrentVersion;
            problemDetails.Extensions["currentStatus"] = versionConflict.CurrentStatus;
        }

        // Add trace ID for debugging
        problemDetails.Extensions["traceId"] = httpContext.TraceIdentifier;

        // Log the exception
        var logLevel = statusCode >= 500 ? LogLevel.Error : LogLevel.Warning;
        _logger.Log(logLevel, exception, "Exception handled: {ExceptionType} - {Message}", exception.GetType().Name, exception.Message);

        httpContext.Response.StatusCode = statusCode;
        httpContext.Response.ContentType = "application/problem+json";

        await httpContext.Response.WriteAsJsonAsync(problemDetails, cancellationToken);

        return true;
    }

    private static (int StatusCode, string Title, string Detail, string Type) MapException(Exception exception)
    {
        return exception switch
        {
            NotFoundException => (StatusCodes.Status404NotFound, "Resource Not Found", exception.Message, "https://tools.ietf.org/html/rfc7231#section-6.5.4"),
            VersionConflictException => (StatusCodes.Status409Conflict, "Conflict", exception.Message, "https://tools.ietf.org/html/rfc7231#section-6.5.8"),
            ConflictException => (StatusCodes.Status409Conflict, "Conflict", exception.Message, "https://tools.ietf.org/html/rfc7231#section-6.5.8"),
            ForbiddenException => (StatusCodes.Status403Forbidden, "Forbidden", exception.Message, "https://tools.ietf.org/html/rfc7231#section-6.5.3"),
            // A missing or malformed request body: a client error, not a server fault. The exception text is not echoed back.
            BadHttpRequestException bad => (bad.StatusCode, "Bad Request", "The request body is missing or is not valid.", "https://tools.ietf.org/html/rfc7231#section-6.5.1"),
            ValidationException => (StatusCodes.Status400BadRequest, "Validation Error", exception.Message, "https://tools.ietf.org/html/rfc7231#section-6.5.1"),
            ArgumentException => (StatusCodes.Status400BadRequest, "Invalid Argument", exception.Message, "https://tools.ietf.org/html/rfc7231#section-6.5.1"),
            UnauthorizedAccessException => (StatusCodes.Status401Unauthorized, "Unauthorized", exception.Message, "https://tools.ietf.org/html/rfc7235#section-3.1"),
            _ => (StatusCodes.Status500InternalServerError, "Internal Server Error", "An unexpected error occurred", "https://tools.ietf.org/html/rfc7231#section-6.6.1")
        };
    }
}