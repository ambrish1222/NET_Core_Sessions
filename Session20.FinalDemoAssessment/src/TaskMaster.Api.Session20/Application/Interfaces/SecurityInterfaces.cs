using TaskMaster.Api.Application.DTOs;
using TaskMaster.Api.Domain.Entities;
using TaskMaster.Api.Domain.Enums;

namespace TaskMaster.Api.Application.Interfaces;

public record AccessToken(string Value, DateTime ExpiresAtUtc);

public interface ITokenService
{
    AccessToken CreateAccessToken(User user);
}

public interface IPasswordHasher
{
    string Hash(string password);
    bool Verify(string password, string passwordHash);

    /// <summary>A valid hash of a throw-away password, so a login for an unknown user costs the same time.</summary>
    string DummyHash { get; }
}

public interface IAuthService
{
    /// <returns>null when the username or password is wrong (the caller must not learn which).</returns>
    Task<LoginResponse?> LoginAsync(LoginRequest request, CancellationToken cancellationToken);
}

/// <summary>Which permissions does a role grant? (slide 9: "claims can represent permissions"). Read from configuration.</summary>
public interface IPermissionCatalog
{
    IReadOnlyList<string> GetPermissions(UserRole role);
}

/// <summary>Who is calling, and what may they do? Implemented in the Api layer from HttpContext.User.</summary>
public interface ICurrentUser
{
    /// <summary>The "sub" claim of the validated token, or null when nobody is authenticated.</summary>
    int? UserId { get; }

    bool IsInRole(string role);

    /// <summary>True when the token carries this "permission" claim.</summary>
    bool HasPermission(string permission);
}
