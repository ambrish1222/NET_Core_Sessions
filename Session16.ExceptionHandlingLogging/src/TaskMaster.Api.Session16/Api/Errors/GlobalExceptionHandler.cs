using Microsoft.AspNetCore.Diagnostics;

namespace TaskMaster.Api.Errors;

/// <summary>
/// Slide 7: the built-in way. app.UseExceptionHandler() catches the exception and asks every registered IExceptionHandler
/// whether it wants to deal with it. Returning true means "handled, stop here".
/// Used when ErrorHandling:Mode is "BuiltIn". The response body comes from the same ErrorResponder as the middleware.
/// </summary>
public sealed class GlobalExceptionHandler : IExceptionHandler
{
    private readonly ErrorResponder _responder;

    public GlobalExceptionHandler(ErrorResponder responder)
    {
        _responder = responder;
    }

    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        await _responder.HandleAsync(httpContext, exception);
        return true;
    }
}
