using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using TaskMaster.Api.Application.Interfaces;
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
    private readonly SigningCredentials _credentials;
    private readonly JsonWebTokenHandler _handler = new();

    public JwtTokenService(JwtSettings settings)
    {
        _settings = settings;
        _credentials = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(settings.Key)),
            SecurityAlgorithms.HmacSha256);
    }

    public AccessToken CreateAccessToken(User user)
    {
        var now = DateTime.UtcNow;
        var expires = now.AddMinutes(_settings.ExpiresMinutes);

        var descriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(new[]
            {
                new Claim("sub", user.Id.ToString()),                  // who: the user id (Exercise 2)
                new Claim("name", user.Name),                          // display name
                new Claim("role", user.Role.ToString()),               // what they may do (Exercise 2)
                new Claim("jti", Guid.NewGuid().ToString())            // unique id of this token
            }),
            Issuer = _settings.Issuer,
            Audience = _settings.Audience,
            IssuedAt = now,
            NotBefore = now,
            Expires = expires,                                         // slide 19: access tokens are short-lived
            SigningCredentials = _credentials
        };

        return new AccessToken(_handler.CreateToken(descriptor), expires);
    }
}
