using System.Text.Json;

namespace TaskMaster.Api.Tests.Unit;

/// <summary>
/// Session 18 (slides 10 and 13): "Secrets are not committed" and "Environment-specific values should not require
/// source-code changes", checked on the files that are really committed. If somebody pastes a connection string
/// or a key into appsettings.Production.json, the build goes red BEFORE it reaches a server.
/// No database, no host: it only reads the JSON files of the API project.
/// </summary>
[Trait("Category", "Unit")]
public class EnvironmentConfigurationFilesTests
{
    private static readonly Lazy<string> ProjectDirectory = new(FindApiProjectDirectory);

    private static string FindApiProjectDirectory()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !directory.GetFiles("*.slnx").Any() && !directory.GetFiles("*.sln").Any())
            directory = directory.Parent;

        Assert.True(directory is not null, "The solution file was not found above " + AppContext.BaseDirectory);
        return Path.Combine(directory!.FullName, "src", "TaskMaster.Api.Session19");
    }

    private static JsonElement Load(string environment)
    {
        var name = environment.Length == 0 ? "appsettings.json" : $"appsettings.{environment}.json";
        var path = Path.Combine(ProjectDirectory.Value, name);
        Assert.True(File.Exists(path), $"{name} does not exist in the API project.");
        return JsonDocument.Parse(File.ReadAllText(path)).RootElement;
    }

    private static bool TryGet(JsonElement root, out JsonElement value, params string[] path)
    {
        value = root;
        foreach (var part in path)
        {
            if (value.ValueKind != JsonValueKind.Object || !value.TryGetProperty(part, out value))
                return false;
        }
        return true;
    }

    // ------------------------------------------------------------------ every environment has its file

    [Theory]
    [InlineData("")]
    [InlineData("Development")]
    [InlineData("Staging")]
    [InlineData("Testing")]
    [InlineData("Production")]
    public void EveryEnvironmentHasAnAppsettingsFile_ThatIsValidJson(string environment)
    {
        Assert.Equal(JsonValueKind.Object, Load(environment).ValueKind);
    }

    // ------------------------------------------------------------------ secrets are not committed (slide 10)

    [Theory]
    [InlineData("")]
    [InlineData("Staging")]
    [InlineData("Production")]
    public void TheFilesThatShipToAServer_ContainNoSigningKey(string environment)
    {
        var committedKey = TryGet(Load(environment), out var key, "Jwt", "SigningKey") ? key.GetString() : null;

        Assert.True(string.IsNullOrEmpty(committedKey),
            $"appsettings{(environment.Length == 0 ? "" : "." + environment)}.json contains Jwt:SigningKey. Supply it as Jwt__SigningKey.");
    }

    [Theory]
    [InlineData("Staging")]
    [InlineData("Production")]
    public void TheFilesThatShipToAServer_ContainNoConnectionString(string environment)
    {
        Assert.False(TryGet(Load(environment), out _, "ConnectionStrings"),
            "Connection strings of Staging and Production come from ConnectionStrings__Default, not from the repository.");
    }

    [Theory]
    [InlineData("")]
    [InlineData("Staging")]
    [InlineData("Production")]
    public void TheFilesThatShipToAServer_ContainNoPassword(string environment)
    {
        var text = File.ReadAllText(Path.Combine(ProjectDirectory.Value,
            environment.Length == 0 ? "appsettings.json" : $"appsettings.{environment}.json"));

        Assert.DoesNotContain("Password=", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Pwd=", text, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void TheBaseFile_ConnectsOnlyToALocalDatabase()
    {
        Assert.True(TryGet(Load(""), out var connection, "ConnectionStrings", "Default"));
        var value = connection.GetString()!;

        Assert.True(value.Contains("localhost", StringComparison.OrdinalIgnoreCase) || value.Contains("(localdb)", StringComparison.OrdinalIgnoreCase),
            "appsettings.json is the default for every environment: it must never point at a shared server.");
    }

    // ------------------------------------------------------------------ safe defaults outside Development (slides 10-11)

    [Theory]
    [InlineData("")]
    [InlineData("Staging")]
    [InlineData("Production")]
    public void OutsideDevelopment_ExceptionDetailsAndFailureEndpointsAreOff(string environment)
    {
        var root = Load(environment);

        if (TryGet(root, out var details, "ErrorHandling", "IncludeExceptionDetails"))
            Assert.False(details.GetBoolean());
        if (TryGet(root, out var failures, "Diagnostics", "EnableFailureEndpoints"))
            Assert.False(failures.GetBoolean());
    }

    [Theory]
    [InlineData("")]
    [InlineData("Staging")]
    [InlineData("Production")]
    public void OutsideDevelopment_NoDemoUsersAreSeededByDefault(string environment)
    {
        if (TryGet(Load(environment), out var seed, "Seed", "Enabled"))
            Assert.False(seed.GetBoolean(), "Seeding is switched on per run (Seed__Enabled=true), not committed.");
    }

    [Fact]
    public void Production_HasSwaggerOff_AndMigrationOnStartupOff()
    {
        Assert.True(TryGet(Load("Production"), out var swagger, "OpenApi", "Enabled"));
        Assert.False(swagger.GetBoolean());

        Assert.True(TryGet(Load(""), out var migrate, "Database", "MigrateOnStartup"));
        Assert.False(migrate.GetBoolean());
    }

    [Fact]
    public void Production_LogsInJson_ForTheLogCollector()
    {
        Assert.True(TryGet(Load("Production"), out var formatter, "Logging", "Console", "FormatterName"));
        Assert.Equal("json", formatter.GetString());
    }

    // ------------------------------------------------------------------ CORS (slide 10): exact origins only

    [Theory]
    [InlineData("")]
    [InlineData("Development")]
    [InlineData("Staging")]
    [InlineData("Testing")]
    [InlineData("Production")]
    public void CorsOrigins_AreNeverAWildcard(string environment)
    {
        if (!TryGet(Load(environment), out var origins, "Cors", "AllowedOrigins"))
            return;

        foreach (var origin in origins.EnumerateArray().Select(o => o.GetString()))
            Assert.NotEqual("*", origin);
    }

    // ------------------------------------------------------------------ the repository itself

    [Fact]
    public void TheGitignore_KeepsEnvFilesAndBuildOutputOutOfSourceControl()
    {
        var root = Directory.GetParent(Directory.GetParent(ProjectDirectory.Value)!.FullName)!.FullName;
        var lines = File.ReadAllLines(Path.Combine(root, ".gitignore")).Select(l => l.Trim()).ToList();

        Assert.Contains(".env", lines);
        Assert.Contains("bin/", lines);
        Assert.Contains("obj/", lines);
    }

    [Fact]
    public void TheEnvExample_ContainsPlaceholdersOnly()
    {
        var root = Directory.GetParent(Directory.GetParent(ProjectDirectory.Value)!.FullName)!.FullName;
        var text = File.ReadAllText(Path.Combine(root, ".env.example"));

        Assert.Contains("CHANGE-ME", text, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("ChangeMe", text);
    }
}
