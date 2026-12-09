using TaskMaster.Api.Application.DTOs;
using TaskMaster.Api.Application.Interfaces;

namespace TaskMaster.Api.Application.Services;

/// <summary>Slide 7, steps 1-3: receive credentials, verify them, issue a token.</summary>
public class AuthService : IAuthService
{
    private readonly IUserRepository _users;
    private readonly IPasswordHasher _hasher;
    private readonly ITokenService _tokens;

    public AuthService(IUserRepository users, IPasswordHasher hasher, ITokenService tokens)
    {
        _users = users;
        _hasher = hasher;
        _tokens = tokens;
    }

    public async Task<LoginResponse?> LoginAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        var user = await _users.GetByUsernameAsync(request.Username.Trim(), cancellationToken);

        if (user is null)
        {
            // Spend the same time as a real check, so response time does not reveal which usernames exist.
            _hasher.Verify(request.Password, _hasher.DummyHash);
            return null;
        }

        if (!_hasher.Verify(request.Password, user.PasswordHash))
            return null;

        var token = _tokens.CreateAccessToken(user);
        var expiresIn = (int)Math.Max(0, (token.ExpiresAtUtc - DateTime.UtcNow).TotalSeconds);

        return new LoginResponse(
            token.Value,
            "Bearer",
            token.ExpiresAtUtc,
            expiresIn,
            new LoginUserInfo(user.Id, user.Name, user.Role.ToString()));
    }
}
