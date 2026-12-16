namespace TaskMaster.Api.Middleware;

/// <summary>
/// Slide 16: response headers that make browsers behave more safely. For a JSON API the set is small:
///   X-Content-Type-Options: nosniff        the browser must trust Content-Type and not guess
///   X-Frame-Options: DENY                  nobody may put our responses in a frame
///   Referrer-Policy: no-referrer           do not leak URLs to other sites
///   Content-Security-Policy                an API serves no scripts or images, so allow nothing
///   Cache-Control: no-store                responses (tokens, user data) must not sit in shared caches
/// They complement authentication and authorization; they do not replace them.
/// The Swagger UI page needs scripts and styles, so it is excluded from the strict Content-Security-Policy.
/// </summary>
public class SecurityHeadersMiddleware
{
    private readonly RequestDelegate _next;

    public SecurityHeadersMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public Task InvokeAsync(HttpContext context)
    {
        // OnStarting runs just before the response headers are sent, so every response gets them,
        // including 401/403/429 produced by other middleware.
        context.Response.OnStarting(() =>
        {
            var headers = context.Response.Headers;
            headers["X-Content-Type-Options"] = "nosniff";
            headers["X-Frame-Options"] = "DENY";
            headers["Referrer-Policy"] = "no-referrer";

            if (!context.Request.Path.StartsWithSegments("/swagger"))
            {
                headers["Content-Security-Policy"] = "default-src 'none'; frame-ancestors 'none'";
                headers["Cache-Control"] = "no-store";
            }

            return Task.CompletedTask;
        });

        return _next(context);
    }
}
