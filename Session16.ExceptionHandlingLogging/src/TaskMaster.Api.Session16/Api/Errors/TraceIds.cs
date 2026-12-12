using System.Diagnostics;

namespace TaskMaster.Api.Errors;

/// <summary>
/// Slides 17-18: ONE identifier per request, used everywhere:
///  * in the "traceId" field of every error response,
///  * in the X-Trace-Id response header,
///  * in the log entries written while the request runs.
/// Support receives the id from the client and searches the logs for it.
/// It is the W3C trace id of the request (a client may send a "traceparent" header and the id continues from it);
/// without tracing it falls back to ASP.NET Core's own HttpContext.TraceIdentifier. It is safe to show to clients.
/// ASP.NET Core's built-in 400/404 ProblemDetails use the same expression, so all errors carry the same kind of id.
/// </summary>
public static class TraceIds
{
    public static string Get(HttpContext context) => Activity.Current?.Id ?? context.TraceIdentifier;
}
