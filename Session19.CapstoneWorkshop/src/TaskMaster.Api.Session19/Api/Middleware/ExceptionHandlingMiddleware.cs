using TaskMaster.Api.Errors;

namespace TaskMaster.Api.Middleware;

/// <summary>
/// Slides 5, 10, 11 and Exercise 1: the whole pipeline after this middleware is wrapped in ONE try/catch.
/// Controllers and services contain no try/catch; they throw, and this class turns the exception into
///   1. a log entry (Error level with the exception for unexpected failures)   -> ErrorResponder
///   2. a safe ProblemDetails response with a trace id                          -> ErrorResponder
///
///   ForbiddenException -> 403   ArgumentException -> 400   ConcurrencyConflictException -> 409
///   body too large -> 413       anything else -> 500 (generic message)         (see ApiErrorMapper)
/// </summary>
public class ExceptionHandlingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ErrorResponder _responder;
    private readonly ILogger<ExceptionHandlingMiddleware> _logger;

    public ExceptionHandlingMiddleware(RequestDelegate next, ErrorResponder responder, ILogger<ExceptionHandlingMiddleware> logger)
    {
        _next = next;
        _responder = responder;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception ex)
        {
            if (context.Response.HasStarted)
            {
                // Part of the response is already on the wire: we cannot change the status or write an error body.
                // Log it, then let the server abort the connection so the client does not mistake it for a complete answer.
                _logger.LogError(ex, "Unhandled exception after the response had started. TraceId: {TraceId}", TraceIds.Get(context));
                throw;
            }

            await _responder.HandleAsync(context, ex);
        }
    }
}
