using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.Extensions.Logging;
using TaskMaster.Api.Application.DTOs;
using TaskMaster.Api.Domain.Enums;
using TaskMaster.Api.Tests.Support;

namespace TaskMaster.Api.Tests.Integration;

/// <summary>
/// Exercise 2, last bullet (slide 24): "search for passwords and tokens being logged". A script can search the SOURCE
/// (scripts/production-readiness-check.py); these tests search what the running application REALLY wrote.
/// Each test sends its own unmistakable probe string, so other tests running at the same time cannot confuse the result.
/// Uses the real database (shared application), so it is skipped when SQL Server is not available.
/// </summary>
[Collection(ApiCollection.Name)]
[Trait("Category", "Integration")]
public class LoggingBehaviourTests
{
    private readonly ApiFixture _api;

    public LoggingBehaviourTests(ApiFixture api) => _api = api;

    private static Task<HttpResponseMessage> LoginAsync(HttpClient client, string username, string password) =>
        client.PostAsJsonAsync("/api/auth/login", new LoginRequest { Username = username, Password = password });

    [SqlServerFact]
    public async Task Login_NeverWritesAPasswordOrAToken_ToTheLog()
    {
        const string wrongPassword = "Wr0ng-PASSWORD-PROBE-9d41!";
        _api.Logs.Clear();                                       // tests of this collection run one after another, so this is safe
        using var client = _api.CreateClient();

        var failed = await LoginAsync(client, "meera", wrongPassword);
        var success = await LoginAsync(client, "meera", ApiFixture.UserPassword);
        var token = (await success.Content.ReadFromJsonAsync<LoginResponse>(ApiFixture.Json))!.AccessToken;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        await client.GetAsync("/api/tasks");                    // a request that CARRIES the token

        Assert.Equal(HttpStatusCode.Unauthorized, failed.StatusCode);
        foreach (var entry in _api.Logs.Entries)
        {
            var text = entry.EverythingAsText;
            Assert.DoesNotContain(wrongPassword, text);
            Assert.DoesNotContain(ApiFixture.UserPassword, text);
            Assert.DoesNotContain(token, text);
            Assert.DoesNotContain("Bearer ", text);
        }
    }

    [SqlServerFact]
    public async Task SuccessfulLogin_IsLoggedAtInformation_WithTheUserIdAsAField()
    {
        using var client = _api.CreateClient();

        await LoginAsync(client, "meera", ApiFixture.UserPassword);

        Assert.Contains(_api.Logs.Entries, e =>
            e.Level == LogLevel.Information && Equals(e.Fields.GetValueOrDefault("UserId"), _api.Seed.UserId)
            && e.Message.Contains("logged in"));
    }

    [SqlServerFact]
    public async Task FailedLogin_IsLoggedAsAWarning_WithoutTheTypedUsername()
    {
        const string typedName = "typed-USERNAME-PROBE-77c2";        // people sometimes type a password into the username box
        _api.Logs.Clear();
        using var client = _api.CreateClient();

        var response = await LoginAsync(client, typedName, "whatever-123");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Contains(_api.Logs.Entries, e => e.Level == LogLevel.Warning && e.Message.Contains("Login failed"));
        Assert.All(_api.Logs.Entries, e => Assert.DoesNotContain(typedName, e.EverythingAsText));
    }

    [SqlServerFact]
    public async Task CreatingATask_IsLoggedAtInformation_WithTheNewTaskIdAsAField()
    {
        var task = await _api.CreateTaskAsync(UserRole.User, "TITLE-PROBE-5e19-should-not-be-logged");

        Assert.Contains(_api.Logs.Entries, e =>
            e.Level == LogLevel.Information && e.Category.EndsWith("TaskService") && Equals(e.Fields.GetValueOrDefault("TaskId"), task.Id));
        Assert.All(_api.Logs.Entries, e => Assert.DoesNotContain("TITLE-PROBE-5e19", e.EverythingAsText));
    }

    [SqlServerFact]
    public async Task HealthReady_ReportsHealthy_WhenTheDatabaseIsUp()
    {
        using var client = _api.CreateClient();

        var response = await client.GetAsync("/health/ready");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
    }
}
