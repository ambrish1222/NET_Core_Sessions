namespace TaskMaster.Api.Domain.Exceptions;

/// <summary>
/// The row was changed by someone else after this client read it (optimistic concurrency, Session 12, slide 20).
/// The middleware turns it into HTTP 409 Conflict. Defined here so services and repositories can share it
/// without the service knowing anything about EF Core.
/// </summary>
public class ConcurrencyConflictException : Exception
{
    public ConcurrencyConflictException(string message, Exception? inner = null) : base(message, inner)
    {
    }
}
