using Microsoft.EntityFrameworkCore;
using TaskMaster.Api.Domain.Exceptions;

namespace TaskMaster.Api.Middleware;

/// <summary>
/// Central place that turns exceptions into HTTP responses, so controllers need no try/catch (slide 13:
/// "Do not return 500 for normal business outcomes").
///   ArgumentException              -> 400  a business rule or reference in the request is wrong
///   ForbiddenException             -> 403  authenticated, but not allowed to do this to this resource (slide 22)
///   ConcurrencyConflictException   -> 409  someone else changed the row first (slide 20)
///   DbUpdateException              -> 409  the database refused the change (safety net, e.g. a foreign key)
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
        catch (OperationCanceledException)
        {
            context.Response.StatusCode = 499;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unhandled exception");
            await WriteAsync(context, StatusCodes.Status500InternalServerError, "An unexpected error occurred.");
        }
    }

    private static Task WriteAsync(HttpContext context, int statusCode, string message)
    {
        context.Response.StatusCode = statusCode;
        return context.Response.WriteAsJsonAsync(new { message });
    }
}
