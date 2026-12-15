using System.ComponentModel.DataAnnotations;

namespace TaskMaster.Api.Application.DTOs;

/// <summary>Credentials for <c>POST /api/auth/login</c>.</summary>
public class LoginRequest
{
    /// <summary>The login name.</summary>
    /// <example>meera</example>
    [Required]
    [MaxLength(50)]
    public string Username { get; set; } = string.Empty;

    /// <summary>The password. Sent only over HTTPS in real life, and never logged by the API.</summary>
    /// <example>User@1234</example>
    [Required]
    [MaxLength(100)]
    public string Password { get; set; } = string.Empty;
}

/// <summary>The user a token was issued for.</summary>
/// <param name="Id">User id (the <c>sub</c> claim of the token).</param>
/// <param name="Name">Display name.</param>
/// <param name="Role">User, Manager or Admin.</param>
public record LoginUserInfo(int Id, string Name, string Role);

/// <summary>What the client gets after a successful login. The token goes in "Authorization: Bearer ..." (Session 13).</summary>
/// <param name="AccessToken">The JWT. Treat it like a password: do not log it, screenshot it or commit it.</param>
/// <param name="TokenType">Always <c>Bearer</c>.</param>
/// <param name="ExpiresAtUtc">When the token stops working (UTC).</param>
/// <param name="ExpiresInSeconds">Seconds until then.</param>
/// <param name="User">Who the token is for.</param>
public record LoginResponse(
    string AccessToken,
    string TokenType,
    DateTime ExpiresAtUtc,
    int ExpiresInSeconds,
    LoginUserInfo User);

/// <summary>One claim of the token.</summary>
/// <param name="Type">Claim name, for example <c>role</c>.</param>
/// <param name="Value">Claim value.</param>
public record ClaimInfo(string Type, string Value);

/// <summary>Answer of <c>GET /api/auth/me</c>: what the API read from your token (Session 13, slide 9).</summary>
/// <param name="UserId">The <c>sub</c> claim.</param>
/// <param name="Name">The name claim.</param>
/// <param name="Role">The <c>role</c> claim.</param>
/// <param name="Permissions">The <c>permission</c> claims: what policies such as CanDeleteTask check (Session 14).</param>
/// <param name="ExpiresAtUtc">The <c>exp</c> claim as a UTC time.</param>
/// <param name="Claims">Every claim in the token.</param>
public record CurrentUserResponse(
    string? UserId,
    string? Name,
    string? Role,
    IReadOnlyList<string> Permissions,
    DateTime? ExpiresAtUtc,
    IReadOnlyList<ClaimInfo> Claims);
