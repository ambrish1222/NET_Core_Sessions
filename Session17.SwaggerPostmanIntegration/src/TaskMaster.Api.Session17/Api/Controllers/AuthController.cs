using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using TaskMaster.Api.Application.DTOs;
using TaskMaster.Api.Application.Interfaces;
using TaskMaster.Api.Documentation;
using TaskMaster.Api.Errors;
using TaskMaster.Api.Domain.Constants;

namespace TaskMaster.Api.Controllers;

/// <summary>Log in to get an access token, and check who the token says you are.</summary>
[ApiController]
[Route("api/auth")]
[Tags("Authentication")]
public class AuthController : ControllerBase
{
    private readonly IAuthService _auth;

    public AuthController(IAuthService auth)
    {
        _auth = auth;
    }

    /// <summary>Log in with a username and password and receive a JWT access token.</summary>
    /// <remarks>
    /// Use the <c>accessToken</c> in the header <c>Authorization: Bearer &lt;accessToken&gt;</c> (in Swagger UI: the Authorize button).
    /// The same 401 is returned for an unknown user and for a wrong password, on purpose.
    /// Limited to a few attempts per minute per client address (slide 17 of Session 14); too many returns 429 with a <c>Retry-After</c> header.
    /// </remarks>
    /// <param name="request">Username and password.</param>
    /// <param name="cancellationToken">Cancelled when the client disconnects.</param>
    /// <response code="200">Logged in. The token, its expiry and the user.</response>
    /// <response code="400">Username or password is missing.</response>
    /// <response code="401">Invalid username or password.</response>
    /// <response code="429">Too many login attempts. Wait for the number of seconds in <c>Retry-After</c>.</response>
    [AllowAnonymous]
    [EnableRateLimiting(SecurityPolicyNames.LoginRateLimit)]
    [HttpPost("login", Name = "Login")]
    [ProducesResponseType(typeof(LoginResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest, ApiContentTypes.Problem)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized, ApiContentTypes.Problem)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests, ApiContentTypes.Problem)]
    public async Task<IActionResult> Login(LoginRequest request, CancellationToken cancellationToken)
    {
        var result = await _auth.LoginAsync(request, cancellationToken);

        // The same answer for "no such user" and "wrong password": do not tell an attacker which one it was.
        // Session 17: answered as ProblemDetails like every other error. (Until Session 16 this was { "message": "..." },
        // a second error format that the documented contract did not match: exactly what API documentation is there to catch.)
        if (result is null)
            return Problem(
                title: "Invalid username or password.",
                statusCode: StatusCodes.Status401Unauthorized,
                type: ProblemResponse.TypeBase + "unauthorized");

        return Ok(result);
    }

    /// <summary>Show what the API knows about the token you sent (user, role, permissions, expiry, all claims).</summary>
    /// <remarks>Handy for debugging "why do I get 403?": look at the <c>permissions</c>.</remarks>
    /// <response code="200">The identity in the token.</response>
    [Authorize]
    [HttpGet("me", Name = "GetCurrentUser")]
    [ProducesResponseType(typeof(CurrentUserResponse), StatusCodes.Status200OK)]
    public IActionResult Me()
    {
        var userId = User.FindFirst("sub")?.Value;
        var name = User.Identity?.Name;
        var role = User.FindFirst("role")?.Value;

        // exp is "seconds since 1970-01-01 UTC"
        DateTime? expiresAtUtc = long.TryParse(User.FindFirst("exp")?.Value, out var exp)
            ? DateTimeOffset.FromUnixTimeSeconds(exp).UtcDateTime
            : null;

        return Ok(new CurrentUserResponse(
            userId,
            name,
            role,
            User.FindAll(Permissions.ClaimType).Select(c => c.Value).ToList(),
            expiresAtUtc,
            User.Claims.Select(c => new ClaimInfo(c.Type, c.Value)).ToList()));
    }
}
