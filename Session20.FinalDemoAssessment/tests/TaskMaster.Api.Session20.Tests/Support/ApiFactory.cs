using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace TaskMaster.Api.Tests.Support;

/// <summary>
/// Slide 16: starts the real application in memory (no network port). Differences from the slide's default factory:
///  * environment "Testing": loads appsettings.Testing.json (test signing key, seeding off, generous rate limits),
///    NOT the Development file, so a developer's user secrets and database are never involved.
///  * the connection string points at the dedicated test database.
/// Program.cs reads some settings BEFORE the host is built, and test overrides do not always arrive in time.
/// Environment variables are read at the very start of WebApplication.CreateBuilder, so we set both
/// UseSetting and an environment variable, and restore the variable on Dispose.
/// </summary>
public class ApiFactory : WebApplicationFactory<Program>
{
    private readonly Dictionary<string, string?> _previous = new();

    /// <summary>Every log entry the application writes during the tests (Session 16, slides 13-18).</summary>
    public CapturingLoggerProvider Logs { get; } = new();

    /// <summary>Extra configuration for a particular factory, for example a tiny rate limit. Keys use ':'.</summary>
    protected virtual IDictionary<string, string> ExtraSettings => new Dictionary<string, string>();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureServices(services => services.AddSingleton<ILoggerProvider>(Logs));

        var settings = new Dictionary<string, string>
        {
            ["ConnectionStrings:Default"] = TestDatabase.ConnectionString
        };
        foreach (var (key, value) in ExtraSettings)
            settings[key] = value;

        foreach (var (key, value) in settings)
        {
            builder.UseSetting(key, value);

            var variable = key.Replace(":", "__");
            _previous.TryAdd(variable, Environment.GetEnvironmentVariable(variable));
            Environment.SetEnvironmentVariable(variable, value);
        }
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (!disposing) return;

        foreach (var (variable, value) in _previous)
            Environment.SetEnvironmentVariable(variable, value);
        _previous.Clear();
    }
}

/// <summary>Slide 17-style test for 429: a login limit of 3 per minute instead of 1000.</summary>
public sealed class RateLimitedApiFactory : ApiFactory
{
    public const int LoginLimit = 3;

    protected override IDictionary<string, string> ExtraSettings => new Dictionary<string, string>
    {
        ["RateLimiting:LoginPermitLimit"] = LoginLimit.ToString(),
        ["RateLimiting:LoginWindowSeconds"] = "60"
    };
}
