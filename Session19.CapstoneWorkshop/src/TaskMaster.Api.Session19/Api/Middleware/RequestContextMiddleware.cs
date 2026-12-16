using System.Diagnostics;
using TaskMaster.Api.Errors;

namespace TaskMaster.Api.Middleware;

/// <summary>
/// Slides 16-18: the FIRST middleware. For every request it
///  * sends the trace id back in the X-Trace-Id header (also for successful responses),
///  * opens a logging scope {TraceId}, so EVERY log entry written while the request runs carries the id,
///    including entries from TaskService or EF Core that know nothing about HTTP,
///  * writes one structured "responded" line with method, path, status and duration.
/// The query string is deliberately NOT logged: it can contain tokens or personal data.
/// </summary>
public class RequestContextMiddleware
{
    public const string TraceHeader = "X-Trace-Id";

    private readonly RequestDelegate _next;
    private readonly ILogger<RequestContextMiddleware> _logger;

    public RequestContextMiddleware(RequestDelegate next, ILogger<RequestContextMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var traceId = TraceIds.Get(context);

        context.Response.OnStarting(() =>
        {
            context.Response.Headers[TraceHeader] = traceId;
            return Task.CompletedTask;
        });

        using (_logger.BeginScope(new Dictionary<string, object> { ["TraceId"] = traceId }))
        {
            var started = Stopwatch.GetTimestamp();
            try
            {
                await _next(context);
            }
            finally
            {
                _logger.LogInformation(
                    "HTTP {Method} {Path} responded {StatusCode} in {ElapsedMs:0.0} ms",
                    context.Request.Method,
                    context.Request.Path.Value,
                    context.Response.StatusCode,
                    Stopwatch.GetElapsedTime(started).TotalMilliseconds);
            }
        }
    }
}
