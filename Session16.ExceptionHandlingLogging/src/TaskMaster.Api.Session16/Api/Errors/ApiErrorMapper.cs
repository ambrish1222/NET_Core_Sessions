using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using TaskMaster.Api.Domain.Exceptions;

namespace TaskMaster.Api.Errors;

/// <summary>What the client is told (Status, Title, Detail, Type) and how loudly the server logs it (LogLevel).</summary>
public sealed record ApiError(int Status, string Title, string? Detail, string TypeSuffix, LogLevel LogLevel);

/// <summary>
/// Slide 19: business errors versus system errors, in ONE place.
///
///   expected outcome (the caller can fix it)      -> 4xx, logged as Warning, the message is written for the client
///   unexpected failure (a bug, the database, ...) -> 500, logged as Error WITH the exception, the client gets
///                                                    a generic message and the trace id (slide 20)
///
/// The rule for 4xx: the Detail may only contain text that WE wrote for the client. Anything else becomes a 500.
/// </summary>
public static class ApiErrorMapper
{
    public const string InternalDetail = "Something went wrong on our side. Please quote the trace ID if you contact support.";

    public static ApiError Map(Exception exception) => exception switch
    {
        ForbiddenException e =>
            new(StatusCodes.Status403Forbidden, "Forbidden", e.Message, "forbidden", LogLevel.Warning),

        ConcurrencyConflictException e =>
            new(StatusCodes.Status409Conflict, "Conflict", e.Message, "conflict", LogLevel.Warning),

        // A constraint violation (foreign key, unique index) is something the caller can fix. A timeout, a deadlock or a
        // lost connection also surface as DbUpdateException, but those are system errors: they fall through to 500.
        DbUpdateException { InnerException: SqlException { Number: 547 or 2601 or 2627 } } =>
            new(StatusCodes.Status409Conflict, "Conflict", "The change conflicts with existing data.", "conflict", LogLevel.Warning),

        BadHttpRequestException e => FromBadHttpRequest(e),

        // EXACTLY ArgumentException: our services throw it with a message meant for the caller. Subclasses such as
        // ArgumentNullException come from framework code and their messages are not written for clients.
        ArgumentException e when e.GetType() == typeof(ArgumentException) =>
            new(StatusCodes.Status400BadRequest, "Bad request", e.Message, "bad-request", LogLevel.Warning),

        _ => new(StatusCodes.Status500InternalServerError, "An unexpected error occurred.", InternalDetail, "internal", LogLevel.Error)
    };

    private static ApiError FromBadHttpRequest(BadHttpRequestException e) =>
        e.StatusCode == StatusCodes.Status413PayloadTooLarge
            ? new(StatusCodes.Status413PayloadTooLarge, "Payload too large", "The request body is too large.", "payload-too-large", LogLevel.Warning)
            : new(StatusCodes.Status400BadRequest, "Bad request", "The request is malformed.", "bad-request", LogLevel.Warning);
}
