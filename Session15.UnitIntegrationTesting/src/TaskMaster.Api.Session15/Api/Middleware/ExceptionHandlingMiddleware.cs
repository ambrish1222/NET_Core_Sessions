using Microsoft.EntityFrameworkCore;
using TaskMaster.Api.Domain.Exceptions;

namespace TaskMaster.Api.Middleware;

/// <summary>
/// Central place that turns exceptions into HTTP responses, so controllers need no try/catch (Session 12, slide 13:
/// "Do not return 500 for normal business outcomes").
///   ArgumentException              -> 400  a business rule or reference in the request is wrong
///   ForbiddenException             -> 403  authenticated, but not allowed to do this to this resource (Session 13: 403 Forbidden; slide 3 here)
///   ConcurrencyConflictException   -> 409  someone else changed the row first (Session 12, slide 20)
///   DbUpdateException              -> 409  the database refused the change (safety net, e.g. a foreign key)
///   BadHttpRequestException        -> 413 / 400  body too large or malformed (Kestrel)
///   OperationCanceledException     -> 499  the client went away
///   anything else                  -> 500  logged, details NOT sent to the client
/// </summary>
public class ExceptionHandlingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionHandlingMiddleware> _logger;

    public ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (ArgumentException ex)
        {
            await WriteAsync(context, StatusCodes.Status400BadRequest, ex.Message);
        }
        catch (ForbiddenException ex)
        {
            await WriteAsync(context, StatusCodes.Status403Forbidden, ex.Message);
        }
        catch (ConcurrencyConflictException ex)
        {
            await WriteAsync(context, StatusCodes.Status409Conflict, ex.Message);
        }
        catch (DbUpdateException ex)
        {
            _logger.LogWarning(ex, "Database update rejected");
            await WriteAsync(context, StatusCodes.Status409Conflict, "The change conflicts with existing data.");
        }
        catch (BadHttpRequestException ex) when (!context.Response.HasStarted)
        {
            // e.g. a body larger than Kestrel's MaxRequestBodySize (100 KB, slide 18) -> 413, not 500.
            await WriteAsync(context, ex.StatusCode, ex.StatusCode == StatusCodes.Status413PayloadTooLarge
                ? "The request body is too large."
                : "The request is malformed.");
        }
        catch (OperationCanceledException)
        {
            context.Response.StatusCode = 499;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unhandled exception");
            // Slide 20: never return exception details. Return only an id that support can find in the log.
            context.Response.StatusCode = StatusCodes.Status500InternalServerError;
            await context.Response.WriteAsJsonAsync(new
            {
                message = "An unexpected error occurred.",
                traceId = context.TraceIdentifier
            });
        }
    }

    private static Task WriteAsync(HttpContext context, int statusCode, string message)
    {
        context.Response.StatusCode = statusCode;
        return context.Response.WriteAsJsonAsync(new { message });
    }
}
