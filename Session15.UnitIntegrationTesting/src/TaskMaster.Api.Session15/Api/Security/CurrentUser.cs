using System.Security.Claims;
using TaskMaster.Api.Application.Interfaces;
using TaskMaster.Api.Domain.Constants;

namespace TaskMaster.Api.Security;

/// <summary>
/// Reads the caller from HttpContext.User, the ClaimsPrincipal that the JWT middleware built from the validated token
/// (slides 9 and 10). It lives in the Api layer because only this layer knows about HTTP.
/// </summary>
public class CurrentUser : ICurrentUser
{
    private readonly IHttpContextAccessor _accessor;

    public CurrentUser(IHttpContextAccessor accessor)
    {
        _accessor = accessor;
    }

    private ClaimsPrincipal? Principal => _accessor.HttpContext?.User;

    public int? UserId
    {
        get
        {
            // "sub" is what we put in the token (inbound claim mapping is switched off in Program.cs).
            var value = Principal?.FindFirst("sub")?.Value
                        ?? Principal?.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            return int.TryParse(value, out var id) ? id : null;
        }
    }

    public bool IsInRole(string role) => Principal?.IsInRole(role) ?? false;

    public bool HasPermission(string permission)
        => Principal?.HasClaim(Permissions.ClaimType, permission) ?? false;
}
