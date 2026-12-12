namespace TaskMaster.Api.Errors;

/// <summary>The "ErrorHandling" section of appsettings.json (slides 7, 10 and 21).</summary>
public class ErrorHandlingOptions
{
    public const string SectionName = "ErrorHandling";
    public const string MiddlewareMode = "Middleware";
    public const string BuiltInMode = "BuiltIn";

    /// <summary>
    /// "Middleware": our own ExceptionHandlingMiddleware (slides 10-11).
    /// "BuiltIn": app.UseExceptionHandler() with an IExceptionHandler (slide 7).
    /// Both use the same ErrorResponder, so the client sees exactly the same response.
    /// </summary>
    public string Mode { get; set; } = MiddlewareMode;

    /// <summary>
    /// Adds the exception TYPE and MESSAGE (never the stack trace) to 5xx responses, to help a developer.
    /// It is honoured ONLY in the Development environment, whatever the value says (slide 21).
    /// </summary>
    public bool IncludeExceptionDetails { get; set; }
}
