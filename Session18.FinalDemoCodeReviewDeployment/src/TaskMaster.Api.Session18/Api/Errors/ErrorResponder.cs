using Microsoft.Extensions.Options;

namespace TaskMaster.Api.Errors;

/// <summary>
/// Slides 6, 10, 11 and Exercise 1: the single place that LOGS an exception and WRITES the error response.
/// ExceptionHandlingMiddleware (slides 10-11) and GlobalExceptionHandler (slide 7, UseExceptionHandler) both call it,
/// so changing the error contract means changing this class only.
/// </summary>
public sealed class ErrorResponder
{
    private const int ClientClosedRequest = 499;      // not an official status code; widely used for "the client hung up"

    private readonly ILogger<ErrorResponder> _logger;
    private readonly ErrorHandlingOptions _options;
    private readonly IHostEnvironment _environment;

    public ErrorResponder(ILogger<ErrorResponder> logger, IOptions<ErrorHandlingOptions> options, IHostEnvironment environment)
    {
        _logger = logger;
        _options = options.Value;
        _environment = environment;
    }

    /// <summary>Call only while the response has NOT started (once headers are sent, a status code cannot be changed).</summary>
    public async Task HandleAsync(HttpContext context, Exception exception)
    {
        var traceId = TraceIds.Get(context);
        var method = context.Request.Method;
        var path = context.Request.Path.Value;          // never the query string

        // The browser tab was closed or the client timed out: not an error of ours.
        if (exception is OperationCanceledException && context.RequestAborted.IsCancellationRequested)
        {
            _logger.LogInformation("Request was cancelled by the client. TraceId: {TraceId} {Method} {Path}", traceId, method, path);
            context.Response.StatusCode = ClientClosedRequest;
            return;
        }

        var error = ApiErrorMapper.Map(exception);

        // Slides 14 and 18. Named placeholders ({StatusCode}, {TraceId}) become searchable fields, not just text.
        // Expected outcomes: Warning, no stack trace. Unexpected failures: Error WITH the exception object, so the
        // stack trace and inner exceptions are in the (protected) log and nowhere else.
        _logger.Log(
            error.LogLevel,
            error.LogLevel >= LogLevel.Error ? exception : null,
            "Request failed with status {StatusCode} ({ExceptionType}): {Reason}. TraceId: {TraceId} {Method} {Path}",
            error.Status, exception.GetType().Name, exception.Message, traceId, method, path);

        var problem = ProblemResponse.Create(context, error.Status, error.Title, error.Detail, error.TypeSuffix);

        // A developer convenience that can never reach production: both the setting AND the environment must agree.
        if (_options.IncludeExceptionDetails && _environment.IsDevelopment() && error.Status >= StatusCodes.Status500InternalServerError)
        {
            problem.Extensions["exceptionType"] = exception.GetType().FullName;
            problem.Extensions["exceptionMessage"] = exception.Message;     // still NO stack trace
        }

        await ProblemResponse.WriteAsync(context, problem, CancellationToken.None);
    }
}
