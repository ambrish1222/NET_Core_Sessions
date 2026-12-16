using System.Security.Cryptography;
using TaskMaster.Api.Application.Interfaces;

namespace TaskMaster.Api.Infrastructure.Security;

/// <summary>
/// Password hashing with PBKDF2-HMAC-SHA256: a random salt per password and a deliberately slow function.
/// Stored as  PBKDF2$SHA256$iterations$salt$hash  (the iteration count is inside, so it can be raised later).
///
/// Teaching version built on the .NET base library. A real application would normally use ASP.NET Core Identity,
/// which does this (and lockout, password rules, ...) for you.
/// </summary>
public class Pbkdf2PasswordHasher : IPasswordHasher
{
    private const int SaltSize = 16;         // bytes
    private const int HashSize = 32;         // bytes
    private const int Iterations = 600_000;  // OWASP guidance for PBKDF2-HMAC-SHA256 at the time of writing

    public Pbkdf2PasswordHasher()
    {
        DummyHash = Hash(Guid.NewGuid().ToString());
    }

    public string DummyHash { get; }

    public string Hash(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        var hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, HashSize);

        return $"PBKDF2$SHA256${Iterations}${Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}";
    }

    public bool Verify(string password, string passwordHash)
    {
        var parts = passwordHash.Split('$');
        if (parts.Length != 5 || parts[0] != "PBKDF2" || parts[1] != "SHA256" || !int.TryParse(parts[2], out var iterations))
            return false;

        byte[] salt, expected;
        try
        {
            salt = Convert.FromBase64String(parts[3]);
            expected = Convert.FromBase64String(parts[4]);
        }
        catch (FormatException)
        {
            return false;
        }

        var actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, expected.Length);

        // Constant-time comparison: does not leak how many leading bytes matched.
        return CryptographicOperations.FixedTimeEquals(actual, expected);
    }
}
