using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using TaskMaster.Api.Application.DTOs;
using TaskMaster.Api.Application.Interfaces;
using TaskMaster.Api.Domain.Constants;

namespace TaskMaster.Api.Controllers;

/// <summary>Slide 7: login (public), and "who am I?" (protected).</summary>
[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly IAuthService _auth;

    public AuthController(IAuthService auth)
    {
        _auth = auth;
    }

    // POST /api/auth/login   -> 200 + token, 400 (missing fields), 401 (wrong credentials), 429 (too many attempts)
    // Rate limiting (slide 17): without it, a script could try thousands of passwords a minute.
    [AllowAnonymous]
    [EnableRateLimiting(SecurityPolicyNames.LoginRateLimit)]
    [HttpPost("login")]
    [ProducesResponseType(typeof(LoginResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> Login(LoginRequest request, CancellationToken cancellationToken)
    {
        var result = await _auth.LoginAsync(request, cancellationToken);

        // The same answer for "no such user" and "wrong password": do not tell an attacker which one it was.
        if (result is null)
            return Unauthorized(new { message = "Invalid username or password." });

        return Ok(result);
    }

    // GET /api/auth/me   -> 200 with the claims of the token you sent, or 401 without one (slide 9: claims)
    [Authorize]
    [HttpGet("me")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public IActionResult Me()
    {
        var userId = User.FindFirst("sub")?.Value;
        var name = User.Identity?.Name;
        var role = User.FindFirst("role")?.Value;

        // exp is "seconds since 1970-01-01 UTC"
        DateTime? expiresAtUtc = long.TryParse(User.FindFirst("exp")?.Value, out var exp)
            ? DateTimeOffset.FromUnixTimeSeconds(exp).UtcDateTime
            : null;

        return Ok(new
        {
            userId,
            name,
            role,
            permissions = User.FindAll(Permissions.ClaimType).Select(c => c.Value),
            expiresAtUtc,
            claims = User.Claims.Select(c => new { c.Type, c.Value })
        });
    }
}
