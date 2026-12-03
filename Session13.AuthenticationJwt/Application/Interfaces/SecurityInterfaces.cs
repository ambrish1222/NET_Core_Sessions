using TaskMaster.Api.Application.DTOs;
using TaskMaster.Api.Domain.Entities;

namespace TaskMaster.Api.Application.Interfaces;

public record AccessToken(string Value, DateTime ExpiresAtUtc);

/// <summary>Slide 7, step 3: "Server creates a signed access token."</summary>
public interface ITokenService
{
    AccessToken CreateAccessToken(User user);
}

/// <summary>Slide 7, step 2: "Server verifies credentials." Passwords are hashed, never compared as text.</summary>
public interface IPasswordHasher
{
    string Hash(string password);
    bool Verify(string password, string passwordHash);

    /// <summary>A valid hash of a throw-away password, used so a login for an unknown user costs the same time.</summary>
    string DummyHash { get; }
}

public interface IAuthService
{
    /// <returns>null when the username or password is wrong (the caller must not learn which).</returns>
    Task<LoginResponse?> LoginAsync(LoginRequest request, CancellationToken cancellationToken);
}

/// <summary>
/// Who is calling? Implemented in the Api layer from HttpContext.User, so services can ask the question
/// without knowing anything about HTTP.
/// </summary>
public interface ICurrentUser
{
    /// <summary>The "sub" claim of the validated token, or null when nobody is authenticated.</summary>
    int? UserId { get; }

    bool IsInRole(string role);
}
