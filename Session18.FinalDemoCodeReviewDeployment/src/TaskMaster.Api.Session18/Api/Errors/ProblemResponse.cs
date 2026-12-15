using Microsoft.AspNetCore.Mvc;

namespace TaskMaster.Api.Errors;

/// <summary>
/// Slides 8-9: ProblemDetails (RFC 9457) is the ONE error format of this API, for 400, 401, 403, 404, 409, 429 and 500.
/// Fields: type, title, status, detail, instance, plus our extension "traceId".
/// </summary>
public static class ProblemResponse
{
    public const string TypeBase = "https://taskmaster.example/errors/";
    public const string ContentType = "application/problem+json";

    public static ProblemDetails Create(HttpContext context, int status, string title, string? detail, string typeSuffix)
    {
        var problem = new ProblemDetails
        {
            Type = TypeBase + typeSuffix,
            Title = title,
            Status = status,
            Detail = detail,
            Instance = context.Request.Path.Value            // the PATH only: a query string may contain secrets
        };
        problem.Extensions["traceId"] = TraceIds.Get(context);
        return problem;
    }

    public static Task WriteAsync(HttpContext context, ProblemDetails problem, CancellationToken cancellationToken = default)
    {
        context.Response.StatusCode = problem.Status ?? StatusCodes.Status500InternalServerError;
        return context.Response.WriteAsJsonAsync(problem, options: null, contentType: ContentType, cancellationToken: cancellationToken);
    }
}
