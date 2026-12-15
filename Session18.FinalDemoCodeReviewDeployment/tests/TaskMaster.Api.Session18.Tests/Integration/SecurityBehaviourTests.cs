using System.Net;
using TaskMaster.Api.Domain.Enums;
using TaskMaster.Api.Tests.Support;

namespace TaskMaster.Api.Tests.Integration;

/// <summary>
/// Session 14 behaviour, now protected by tests: CORS (slides 11-13), security headers (slide 16), generic errors (slide 20).
/// Slide 29: "Security behavior deserves automated tests."
/// </summary>
[Collection(ApiCollection.Name)]
[Trait("Category", "Integration")]
public class SecurityBehaviourTests
{
    private const string AllowedOrigin = "http://localhost:4200";     // from appsettings.Testing.json
    private const string BlockedOrigin = "http://evil.example";

    private readonly ApiFixture _api;

    public SecurityBehaviourTests(ApiFixture api) => _api = api;

    private static HttpRequestMessage Preflight(string origin)
    {
        var request = new HttpRequestMessage(HttpMethod.Options, "/api/tasks");
        request.Headers.Add("Origin", origin);
        request.Headers.Add("Access-Control-Request-Method", "POST");
        request.Headers.Add("Access-Control-Request-Headers", "authorization,content-type");
        return request;
    }

    // ------------------------------------------------------------------ CORS

    [SqlServerFact]
    public async Task Preflight_AllowsTheConfiguredOrigin_WithoutAToken()
    {
        using var client = _api.CreateClient();          // NO token: a browser never sends one on a preflight request

        var response = await client.SendAsync(Preflight(AllowedOrigin));

        Assert.True(response.IsSuccessStatusCode, $"preflight returned {(int)response.StatusCode}");
        Assert.Equal(AllowedOrigin, response.Headers.GetValues("Access-Control-Allow-Origin").Single());
        Assert.Contains("Authorization", string.Join(",", response.Headers.GetValues("Access-Control-Allow-Headers")), StringComparison.OrdinalIgnoreCase);
    }

    [SqlServerFact]
    public async Task Preflight_DoesNotAllowAnUnapprovedOrigin()
    {
        using var client = _api.CreateClient();

        var response = await client.SendAsync(Preflight(BlockedOrigin));

        Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
    }

    [SqlServerFact]
    public async Task Cors_DoesNotAllowCredentials()
    {
        using var client = _api.CreateClient();

        var response = await client.SendAsync(Preflight(AllowedOrigin));

        Assert.False(response.Headers.Contains("Access-Control-Allow-Credentials"));
    }

    [SqlServerFact]
    public async Task Preflight_DoesNotAllowAMethodTheApiDoesNotUse()
    {
        using var client = _api.CreateClient();
        var request = Preflight(AllowedOrigin);
        request.Headers.Remove("Access-Control-Request-Method");
        request.Headers.Add("Access-Control-Request-Method", "PATCH");

        var response = await client.SendAsync(request);

        Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
    }

    // ------------------------------------------------------------------ headers

    [SqlServerFact]
    public async Task Responses_CarryTheSecurityHeaders_EvenWhenTheRequestIsRejected()
    {
        using var client = _api.CreateClient();          // 401: the headers must be there anyway

        var response = await client.GetAsync("/api/tasks");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("DENY", response.Headers.GetValues("X-Frame-Options").Single());
        Assert.Equal("no-referrer", response.Headers.GetValues("Referrer-Policy").Single());
    }

    [SqlServerFact]
    public async Task ApiResponses_AreNotCached()
    {
        using var client = _api.ClientFor(UserRole.User);

        var response = await client.GetAsync("/api/tasks");

        Assert.Contains("no-store", response.Headers.CacheControl?.ToString() ?? string.Empty);
    }

    // ------------------------------------------------------------------ errors and validation

    [SqlServerFact]
    public async Task MalformedJson_ReturnsBadRequest_NotAServerError()
    {
        using var client = _api.ClientFor(UserRole.User);
        var body = new StringContent("{ this is not json", System.Text.Encoding.UTF8, "application/json");

        var response = await client.PostAsync("/api/tasks", body);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [SqlServerFact]
    public async Task CreateUser_RejectsAUsernameWithSpacesAndSymbols()
    {
        using var client = _api.ClientFor(UserRole.Admin);
        var body = new StringContent("""{"name":"X","username":"bad name!","password":"Password1!"}""", System.Text.Encoding.UTF8, "application/json");

        var response = await client.PostAsync("/api/users", body);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [SqlServerFact]
    public async Task HealthCheck_IsPublic_AndReportsTheDatabase()
    {
        using var client = _api.CreateClient();

        var response = await client.GetAsync("/health/db");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("reachable", await response.Content.ReadAsStringAsync());
    }

    // NOT tested here on purpose: the 100 KB request-body limit. That limit belongs to Kestrel, and the in-memory
    // test server has no Kestrel, so a test would pass or fail for the wrong reason. Check it with scripts in Session 14.
}
