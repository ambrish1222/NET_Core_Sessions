using System.Text;

namespace TaskMaster.Api.Configuration;

/// <summary>
/// Session 18 (slides 13-14 and 18): "Missing environment variable" and "Environment-specific values should not
/// require source-code changes" are the two most common reasons a deployed API fails. This class turns a bad
/// configuration into ONE clear message at startup instead of a confusing failure on the first request.
///
/// It is a pure function (configuration in, findings out) so a unit test can try every environment without starting
/// the application. Program.cs throws when <see cref="ValidationResult.Errors"/> is not empty and logs the warnings.
///
/// Rules, by environment:
///   Development, Testing   no extra rules (throw-away keys and demo users are fine there)
///   Staging (Test/UAT)     secrets must be supplied from outside the repository
///   Production             the same, plus: HTTPS origins only, no seeding, no failure endpoints, no migrate-on-startup
/// </summary>
public static class StartupConfigurationValidator
{
    public const int MinimumSigningKeyBytes = 32;

    /// <summary>Markers that appear in the keys and passwords committed to the repository for Development, Testing and the course.</summary>
    private static readonly string[] PlaceholderMarkers =
    {
        "DEV-ONLY", "TEST-ONLY", "CHANGE-ME", "CHANGEME", "REPLACE-ME", "TaskMaster#2026"
    };

    public sealed record ValidationResult(IReadOnlyList<string> Errors, IReadOnlyList<string> Warnings)
    {
        public bool IsValid => Errors.Count == 0;

        /// <summary>One message listing every error (so the person fixing it sees all of them at once).</summary>
        public string ToErrorMessage(string environmentName)
        {
            var text = new StringBuilder();
            text.AppendLine($"The {environmentName} configuration is not valid:");
            foreach (var error in Errors)
                text.AppendLine($" - {error}");
            return text.ToString().TrimEnd();
        }
    }

    public static ValidationResult Validate(IConfiguration configuration, string environmentName)
    {
        var errors = new List<string>();
        var warnings = new List<string>();

        var isProduction = string.Equals(environmentName, "Production", StringComparison.OrdinalIgnoreCase);
        var isStaging = string.Equals(environmentName, "Staging", StringComparison.OrdinalIgnoreCase);

        if (!isProduction && !isStaging)
            return new ValidationResult(errors, warnings);         // Development and Testing: nothing extra to enforce

        // ---- Secrets must come from OUTSIDE the repository (slide 13) ----
        var signingKey = configuration["Jwt:SigningKey"];
        if (string.IsNullOrWhiteSpace(signingKey))
            errors.Add("Jwt:SigningKey is not set. Provide it as the environment variable Jwt__SigningKey (or from your secret store).");
        else
        {
            if (Encoding.UTF8.GetByteCount(signingKey) < MinimumSigningKeyBytes)
                errors.Add($"Jwt:SigningKey is shorter than {MinimumSigningKeyBytes} bytes.");
            if (ContainsPlaceholder(signingKey))
                errors.Add("Jwt:SigningKey is one of the throw-away keys from the repository. Generate a new one (openssl rand -base64 48).");
        }

        var connectionString = configuration["ConnectionStrings:Default"];
        if (string.IsNullOrWhiteSpace(connectionString))
            errors.Add("ConnectionStrings:Default is not set. Provide it as the environment variable ConnectionStrings__Default.");
        else if (ContainsPlaceholder(connectionString))
            errors.Add("ConnectionStrings:Default contains the course password. Use real credentials from your secret store.");
        else if (connectionString.Contains("Trusted_Connection=True", StringComparison.OrdinalIgnoreCase) && isProduction)
            warnings.Add("ConnectionStrings:Default uses Windows authentication (Trusted_Connection). That is fine on a domain-joined host, but not in a Linux container.");

        // ---- CORS: only the intended origins (slide 10) ----
        var origins = (configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? Array.Empty<string>())
            .Where(o => !string.IsNullOrWhiteSpace(o))
            .ToArray();
        if (origins.Length == 0)
            errors.Add("Cors:AllowedOrigins is empty. Set the frontend origin, for example Cors__AllowedOrigins__0=https://tasks.example.com.");
        else if (isProduction && origins.Any(o => !o.StartsWith("https://", StringComparison.OrdinalIgnoreCase)))
            errors.Add("Cors:AllowedOrigins contains a non-HTTPS origin. Production serves the frontend over HTTPS.");

        if (!isProduction)
            return new ValidationResult(errors, warnings);

        // ---- Production only ----
        if (configuration.GetValue<bool>("Seed:Enabled"))
            errors.Add("Seed:Enabled is true. Never seed known demo passwords in production.");

        if (configuration.GetValue<bool>("Diagnostics:EnableFailureEndpoints"))
            errors.Add("Diagnostics:EnableFailureEndpoints is true. The deliberate-failure endpoints are for practice only.");

        if (configuration.GetValue<bool>("Database:MigrateOnStartup"))
            errors.Add("Database:MigrateOnStartup is true. In production apply migrations with a controlled step (scripts/apply-migrations.sh), not whenever an instance starts.");

        if (configuration.GetValue<bool>("OpenApi:Enabled"))
            warnings.Add("OpenApi:Enabled is true. Swagger publishes the list of every endpoint; keep it off unless that is intended.");

        // Host filtering: "*" accepts any Host header. Behind a proxy that already filters, that is acceptable; say it out loud.
        if (string.Equals(configuration["AllowedHosts"], "*", StringComparison.Ordinal))
            warnings.Add("AllowedHosts is '*' (any Host header is accepted). Set the real host name, for example AllowedHosts=tasks-api.example.com.");

        if (configuration.GetValue("Jwt:ExpiresMinutes", 15d) > 60)
            warnings.Add("Jwt:ExpiresMinutes is longer than 60. Short-lived access tokens limit the damage of a stolen token.");

        return new ValidationResult(errors, warnings);
    }

    private static bool ContainsPlaceholder(string value) =>
        PlaceholderMarkers.Any(marker => value.Contains(marker, StringComparison.OrdinalIgnoreCase));
}
