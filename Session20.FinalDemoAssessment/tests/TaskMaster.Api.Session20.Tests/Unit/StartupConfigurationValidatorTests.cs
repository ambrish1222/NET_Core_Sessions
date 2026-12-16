using Microsoft.Extensions.Configuration;
using TaskMaster.Api.Configuration;

namespace TaskMaster.Api.Tests.Unit;

/// <summary>
/// Session 18 (slides 13-14, 18). "Missing environment variable" and "CORS configuration mismatch" are the classic
/// demo-day failures. The validator turns them into one readable startup error, and these tests pin each rule
/// without starting the application or touching a database.
/// </summary>
[Trait("Category", "Unit")]
public class StartupConfigurationValidatorTests
{
    private const string GoodKey = "a-real-looking-secret-key-that-is-long-enough-1234567890";
    private const string GoodConnection = "Server=db.internal;Database=TaskMasterDb;User Id=app;Password=s3cret-from-a-vault;TrustServerCertificate=True;";

    /// <summary>A valid Production configuration; each test breaks exactly one value.</summary>
    private static Dictionary<string, string?> ValidProduction() => new()
    {
        ["Jwt:SigningKey"] = GoodKey,
        ["ConnectionStrings:Default"] = GoodConnection,
        ["Cors:AllowedOrigins:0"] = "https://tasks.example.com",
        ["Seed:Enabled"] = "false",
        ["Diagnostics:EnableFailureEndpoints"] = "false",
        ["Database:MigrateOnStartup"] = "false",
        ["OpenApi:Enabled"] = "false",
        ["AllowedHosts"] = "tasks-api.example.com",
    };

    private static StartupConfigurationValidator.ValidationResult Validate(Dictionary<string, string?> values, string environment)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(values).Build();
        return StartupConfigurationValidator.Validate(configuration, environment);
    }

    // ------------------------------------------------------------------ environments with no extra rules

    [Theory]
    [InlineData("Development")]
    [InlineData("Testing")]
    public void DevelopmentAndTesting_AreNotChecked_BecauseThrowAwayValuesAreFineThere(string environment)
    {
        var result = Validate(new Dictionary<string, string?> { ["Jwt:SigningKey"] = "DEV-ONLY-short" }, environment);

        Assert.True(result.IsValid);
        Assert.Empty(result.Warnings);
    }

    // ------------------------------------------------------------------ a correct configuration passes

    [Theory]
    [InlineData("Staging")]
    [InlineData("Production")]
    public void AValidConfiguration_Passes(string environment)
    {
        var result = Validate(ValidProduction(), environment);

        Assert.True(result.IsValid, string.Join("; ", result.Errors));
        Assert.Empty(result.Warnings);
    }

    // ------------------------------------------------------------------ secrets (slide 13)

    [Theory]
    [InlineData("Staging")]
    [InlineData("Production")]
    public void ASigningKeyThatIsMissing_IsAnError(string environment)
    {
        var values = ValidProduction();
        values.Remove("Jwt:SigningKey");

        var result = Validate(values, environment);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Contains("Jwt__SigningKey"));
    }

    [Fact]
    public void ASigningKeyThatIsTooShort_IsAnError()
    {
        var values = ValidProduction();
        values["Jwt:SigningKey"] = "too-short";

        Assert.Contains(Validate(values, "Production").Errors, e => e.Contains("shorter than"));
    }

    [Theory]
    [InlineData("DEV-ONLY-throwaway-signing-key-change-me-0123456789")]
    [InlineData("TEST-ONLY-signing-key-for-integration-tests-0123456789-abcdef")]
    [InlineData("CHANGE-ME-generate-a-long-random-value-at-least-32-chars")]
    public void ASigningKeyCommittedToTheRepository_IsAnError_EvenWhenItIsLongEnough(string key)
    {
        var values = ValidProduction();
        values["Jwt:SigningKey"] = key;

        var result = Validate(values, "Production");

        Assert.Contains(result.Errors, e => e.Contains("throw-away"));
    }

    [Fact]
    public void AMissingConnectionString_IsAnError()
    {
        var values = ValidProduction();
        values.Remove("ConnectionStrings:Default");

        Assert.Contains(Validate(values, "Staging").Errors, e => e.Contains("ConnectionStrings__Default"));
    }

    [Fact]
    public void TheCoursePasswordInAConnectionString_IsAnError()
    {
        var values = ValidProduction();
        values["ConnectionStrings:Default"] = "Server=localhost,1433;Database=TaskMasterDb;User Id=sa;Password=TaskMaster#2026;TrustServerCertificate=True;";

        Assert.Contains(Validate(values, "Production").Errors, e => e.Contains("course password"));
    }

    // ------------------------------------------------------------------ CORS (slide 10)

    [Theory]
    [InlineData("Staging")]
    [InlineData("Production")]
    public void NoAllowedOrigins_IsAnError(string environment)
    {
        var values = ValidProduction();
        values.Remove("Cors:AllowedOrigins:0");

        var result = Validate(values, environment);

        Assert.Contains(result.Errors, e => e.Contains("Cors:AllowedOrigins is empty"));
    }

    [Fact]
    public void AnHttpOrigin_IsAnError_InProduction_ButAllowedInStaging()
    {
        var values = ValidProduction();
        values["Cors:AllowedOrigins:0"] = "http://tasks-uat.example.com";

        Assert.Contains(Validate(values, "Production").Errors, e => e.Contains("non-HTTPS"));
        Assert.True(Validate(values, "Staging").IsValid);
    }

    // ------------------------------------------------------------------ Production only

    [Fact]
    public void SeedingDemoUsers_IsAnError_InProduction_ButAllowedInStaging()
    {
        var values = ValidProduction();
        values["Seed:Enabled"] = "true";

        Assert.Contains(Validate(values, "Production").Errors, e => e.Contains("Seed:Enabled"));
        Assert.True(Validate(values, "Staging").IsValid);
    }

    [Fact]
    public void TheFailureEndpoints_AreAnError_InProduction()
    {
        var values = ValidProduction();
        values["Diagnostics:EnableFailureEndpoints"] = "true";

        Assert.Contains(Validate(values, "Production").Errors, e => e.Contains("EnableFailureEndpoints"));
    }

    [Fact]
    public void MigratingOnStartup_IsAnError_InProduction_ButAllowedInStaging()
    {
        var values = ValidProduction();
        values["Database:MigrateOnStartup"] = "true";

        Assert.Contains(Validate(values, "Production").Errors, e => e.Contains("apply-migrations"));
        Assert.True(Validate(values, "Staging").IsValid);
    }

    [Fact]
    public void SwaggerInProduction_IsAWarning_NotAnError()
    {
        var values = ValidProduction();
        values["OpenApi:Enabled"] = "true";

        var result = Validate(values, "Production");

        Assert.True(result.IsValid);                       // a deliberate decision is allowed...
        Assert.Contains(result.Warnings, w => w.Contains("OpenApi:Enabled"));   // ...but it is said out loud
    }

    [Fact]
    public void AnyHostAllowed_IsAWarning_InProduction()
    {
        var values = ValidProduction();
        values["AllowedHosts"] = "*";

        var result = Validate(values, "Production");

        Assert.True(result.IsValid);
        Assert.Contains(result.Warnings, w => w.Contains("AllowedHosts"));
    }

    [Fact]
    public void ALongTokenLifetime_IsAWarning()
    {
        var values = ValidProduction();
        values["Jwt:ExpiresMinutes"] = "1440";

        Assert.Contains(Validate(values, "Production").Warnings, w => w.Contains("ExpiresMinutes"));
    }

    // ------------------------------------------------------------------ the message people read

    [Fact]
    public void TheErrorMessage_ListsEveryProblemAtOnce_AndNeverTheSecretValues()
    {
        var result = Validate(new Dictionary<string, string?>
        {
            ["Jwt:SigningKey"] = "TEST-ONLY-leaky-value-0123456789-abcdefghijkl",
            ["Seed:Enabled"] = "true",
        }, "Production");

        var message = result.ToErrorMessage("Production");

        Assert.Contains("Production configuration is not valid", message);
        Assert.Contains("Jwt:SigningKey", message);
        Assert.Contains("ConnectionStrings__Default", message);
        Assert.Contains("Cors:AllowedOrigins", message);
        Assert.Contains("Seed:Enabled", message);
        Assert.DoesNotContain("leaky-value", message);     // slide 10: sensitive values are not logged
    }
}
