using System.ComponentModel.DataAnnotations;

namespace TaskMaster.Api.Application.DTOs;

/// <summary>POST /api/auth/login</summary>
public class LoginRequest
{
    [Required]
    [MaxLength(50)]
    public string Username { get; set; } = string.Empty;

    [Required]
    [MaxLength(100)]
    public string Password { get; set; } = string.Empty;
}

public record LoginUserInfo(int Id, string Name, string Role);

/// <summary>What the client gets after a successful login. The token goes in "Authorization: Bearer ..." (Session 13).</summary>
public record LoginResponse(
    string AccessToken,
    string TokenType,
    DateTime ExpiresAtUtc,
    int ExpiresInSeconds,
    LoginUserInfo User);
