using TaskMaster.Api.Domain.Exceptions;

namespace TaskMaster.Api.Diagnostics;

/// <summary>
/// Exercise 3 (slide 25): "force a failure in a test environment". These endpoints throw ON PURPOSE so you can watch
/// the error contract and the logs. They exist only when BOTH are true: the environment is Development AND
/// Diagnostics:EnableFailureEndpoints is true. They are never mapped in any other environment.
///
///   GET /debug/fail                  -> 500, the exception message contains a fake secret that must NOT reach the client
///   GET /debug/fail?kind=business    -> 400    GET /debug/fail?kind=forbidden -> 403    GET /debug/fail?kind=conflict -> 409
/// </summary>
public static class FailureEndpoints
{
    public static void Map(WebApplication app)
    {
        if (!app.Environment.IsDevelopment() || !app.Configuration.GetValue<bool>("Diagnostics:EnableFailureEndpoints"))
            return;

        app.MapGet("/debug/fail", (string? kind) => Fail(kind))
           .ExcludeFromDescription();      // Session 17: a teaching hook, not part of the documented API
    }

    private static IResult Fail(string? kind)
    {
        switch (kind?.ToLowerInvariant())
        {
            case "business":
                throw new ArgumentException("Simulated business rule: the due date is in the past.");
            case "forbidden":
                throw new ForbiddenException("Simulated: you may not do this.");
            case "conflict":
                throw new ConcurrencyConflictException("Simulated: the task was changed by someone else.");
            default:
                // The message below imitates what a real database exception can contain. If any of it shows up in a
                // response, the error handling is broken. It must appear in the server log only.
                throw new InvalidOperationException(
                    "Simulated failure. Cannot open Server=prod-sql.internal;Database=TaskDb;User Id=sa;Password=hunter2;");
        }
    }
}
