namespace TaskMaster.Api.Domain.Exceptions;

/// <summary>
/// The caller IS authenticated but may not do this to THIS resource (slide 3: permission denied = 403 Forbidden).
/// [Authorize(Roles = ...)] handles role checks before the action runs; this exception covers rules that need
/// data, for example "a normal user may only change their own tasks". The middleware turns it into HTTP 403.
/// </summary>
public class ForbiddenException : Exception
{
    public ForbiddenException(string message) : base(message)
    {
    }
}
