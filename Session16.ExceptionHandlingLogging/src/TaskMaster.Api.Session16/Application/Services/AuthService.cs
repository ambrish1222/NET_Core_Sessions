using TaskMaster.Api.Application.DTOs;
using TaskMaster.Api.Application.Interfaces;

namespace TaskMaster.Api.Application.Services;

/// <summary>Slide 7, steps 1-3: receive credentials, verify them, issue a token.</summary>
public class AuthService : IAuthService
{
    private readonly IUserRepository _users;
    private readonly IPasswordHasher _hasher;
    private readonly ITokenService _tokens;
    private readonly ILogger<AuthService> _logger;

    public AuthService(IUserRepository users, IPasswordHasher hasher, ITokenService tokens, ILogger<AuthService> logger)
    {
        _users = users;
        _hasher = hasher;
        _tokens = tokens;
        _logger = logger;
    }

    public async Task<LoginResponse?> LoginAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        var user = await _users.GetByUsernameAsync(request.Username.Trim(), cancellationToken);

        if (user is null)
        {
            // Spend the same time as a real check, so response time does not reveal which usernames exist.
            _hasher.Verify(request.Password, _hasher.DummyHash);

            // Sensitive information (slide 16, Exercise 2): NOT the typed username (people sometimes type their password
            // into the username box) and never the password. The response to the client is identical to a wrong password.
            _logger.LogWarning("Login failed: unknown username");
            return null;
        }

        if (!_hasher.Verify(request.Password, user.PasswordHash))
        {
            _logger.LogWarning("Login failed: wrong password for user {UserId}", user.Id);
            return null;
        }

        var token = _tokens.CreateAccessToken(user);
        var expiresIn = (int)Math.Max(0, (token.ExpiresAtUtc - DateTime.UtcNow).TotalSeconds);

        // The token itself is never logged: anyone who can read the log could use it until it expires.
        _logger.LogInformation("User {UserId} logged in with role {Role}", user.Id, user.Role);

        return new LoginResponse(
            token.Value,
            "Bearer",
            token.ExpiresAtUtc,
            expiresIn,
            new LoginUserInfo(user.Id, user.Name, user.Role.ToString()));
    }
}
