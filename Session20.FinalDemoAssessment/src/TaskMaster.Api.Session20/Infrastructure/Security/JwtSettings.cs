namespace TaskMaster.Api.Infrastructure.Security;

/// <summary>
/// The "Jwt" section of appsettings.json (Session 13, slide 9). Issuer, Audience and ExpiresMinutes are not secret.
/// The Key IS secret: it comes from User Secrets or an environment variable (Jwt__SigningKey), never from Git.
/// </summary>
public class JwtSettings
{
    public string Issuer { get; set; } = string.Empty;
    public string Key { get; set; } = string.Empty;
    public string Audience { get; set; } = string.Empty;
    public string SigningKey { get; set; } = string.Empty;

    /// <summary>Access token lifetime (Session 13, slide 19). A fraction is allowed: 0.1 = 6 seconds, handy for testing expiry.</summary>
    public double ExpiresMinutes { get; set; } = 15;
}
