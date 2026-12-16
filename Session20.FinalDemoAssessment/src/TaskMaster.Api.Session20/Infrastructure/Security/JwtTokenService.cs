using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using TaskMaster.Api.Application.Interfaces;
using TaskMaster.Api.Domain.Constants;
using TaskMaster.Api.Domain.Entities;

namespace TaskMaster.Api.Infrastructure.Security;

/// <summary>
/// Slides 5-6 and 16: creates the signed token  header.payload.signature.
///   header    : {"alg":"HS256","typ":"JWT"}
///   payload   : the claims below + iss, aud, iat, nbf, exp
///   signature : HMAC-SHA256 over header.payload, using the secret key
/// The payload is only Base64Url-encoded, NOT encrypted: anyone can read it. That is why it holds
/// an id, a display name and a role, and never a password.
/// </summary>
public class JwtTokenService : ITokenService
{
    private readonly JwtSettings _settings;
    private readonly IPermissionCatalog _permissions;
    private readonly SigningCredentials _credentials;
    private readonly JsonWebTokenHandler _handler = new();

    public JwtTokenService(JwtSettings settings, IPermissionCatalog permissions)
    {
        _settings = settings;
        _permissions = permissions;
        _credentials = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(settings.SigningKey)),
            SecurityAlgorithms.HmacSha256);
    }

    public AccessToken CreateAccessToken(User user)
    {
        var now = DateTime.UtcNow;
        var expires = now.AddMinutes(_settings.ExpiresMinutes);

        var claims = new List<Claim>
        {
            new("sub", user.Id.ToString()),                            // who: the user id
            new("name", user.Name),                                    // display name
            new("role", user.Role.ToString()),                         // the user's role (simple rules, slide 4)
            new("jti", Guid.NewGuid().ToString())                      // unique id of this token
        };

        // Permissions (slide 9): one "permission" claim per permission the role grants. They are written into the
        // token as a JSON array and become separate claims again when the API validates the token.
        foreach (var permission in _permissions.GetPermissions(user.Role))
            claims.Add(new Claim(Permissions.ClaimType, permission));

        var descriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(claims),
            Issuer = _settings.Issuer,
            Audience = _settings.Audience,
            IssuedAt = now,
            NotBefore = now,
            Expires = expires,                                         // Session 13: access tokens are short-lived
            SigningCredentials = _credentials
        };

        return new AccessToken(_handler.CreateToken(descriptor), expires);
    }
}
