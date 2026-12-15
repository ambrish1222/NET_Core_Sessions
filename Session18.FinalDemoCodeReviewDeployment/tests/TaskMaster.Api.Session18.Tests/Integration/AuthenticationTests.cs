using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using TaskMaster.Api.Application.DTOs;
using TaskMaster.Api.Domain.Enums;
using TaskMaster.Api.Tests.Support;

namespace TaskMaster.Api.Tests.Integration;

/// <summary>
/// Slide 20: "Test authentication". Authentication is middleware, so a unit test of a controller cannot see it;
/// only a request through the whole pipeline can. Each test breaks exactly ONE thing about the token.
/// </summary>
[Collection(ApiCollection.Name)]
[Trait("Category", "Integration")]
public class AuthenticationTests
{
    private readonly ApiFixture _api;

    public AuthenticationTests(ApiFixture api) => _api = api;

    // ------------------------------------------------------------------ 401: "I do not know who you are"

    [SqlServerFact]
    public async Task GetTasks_ReturnsUnauthorized_WhenThereIsNoToken()          // Exercise 2
    {
        using var client = _api.CreateClient();

        var response = await client.GetAsync("/api/tasks");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [SqlServerFact]
    public async Task GetTasks_ReturnsUnauthorized_WhenTheTokenIsGarbage()
    {
        using var client = _api.CreateClient("this.is.not-a-token");

        var response = await client.GetAsync("/api/tasks");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [SqlServerFact]
    public async Task GetTasks_ReturnsUnauthorized_WhenTheTokenHasExpired()
    {
        var expired = _api.CustomToken(notBefore: DateTime.UtcNow.AddHours(-2), expires: DateTime.UtcNow.AddHours(-1));
        using var client = _api.CreateClient(expired);

        var response = await client.GetAsync("/api/tasks");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [SqlServerFact]
    public async Task GetTasks_ReturnsUnauthorized_WhenTheTokenIsSignedWithAnotherKey()
    {
        var forged = _api.CustomToken(signingKey: "a-completely-different-signing-key-0123456789-abcdef");
        using var client = _api.CreateClient(forged);

        var response = await client.GetAsync("/api/tasks");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [SqlServerFact]
    public async Task GetTasks_ReturnsUnauthorized_WhenTheTokenIsForAnotherAudience()
    {
        using var client = _api.CreateClient(_api.CustomToken(audience: "SomeOtherApi"));

        var response = await client.GetAsync("/api/tasks");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [SqlServerFact]
    public async Task GetTasks_ReturnsUnauthorized_WhenTheSignatureWasTampered()
    {
        var token = _api.TokenFor(UserRole.Admin);
        var tampered = token[..^3] + (token.EndsWith("AAA") ? "BBB" : "AAA");
        using var client = _api.CreateClient(tampered);

        var response = await client.GetAsync("/api/tasks");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [SqlServerFact]
    public async Task GetTasks_ReturnsUnauthorized_WhenTheSchemeIsNotBearer()
    {
        using var client = _api.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", _api.TokenFor(UserRole.User));

        var response = await client.GetAsync("/api/tasks");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [SqlServerFact]
    public async Task GetTasks_ReturnsOk_WhenTheTokenIsValid()
    {
        using var client = _api.ClientFor(UserRole.User);

        var response = await client.GetAsync("/api/tasks");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [SqlServerFact]
    public async Task CustomToken_IsAcceptedWhenNothingIsBroken_SoTheNegativeTestsAboveProveSomething()
    {
        // The control experiment: the hand-built token with all defaults must work, otherwise the tests above
        // could be failing for a reason that has nothing to do with the property they claim to test.
        using var client = _api.CreateClient(_api.CustomToken());

        var response = await client.GetAsync("/api/tasks");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    // ------------------------------------------------------------------ login

    private static Task<HttpResponseMessage> LoginAsync(HttpClient client, string username, string password) =>
        client.PostAsJsonAsync("/api/auth/login", new LoginRequest { Username = username, Password = password });

    [SqlServerFact]
    public async Task Login_ReturnsAToken_ThatWorksOnAProtectedEndpoint()
    {
        using var client = _api.CreateClient();

        var response = await LoginAsync(client, "meera", ApiFixture.UserPassword);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var login = await response.Content.ReadFromJsonAsync<LoginResponse>(ApiFixture.Json);
        Assert.Equal("Bearer", login!.TokenType);
        Assert.Equal("User", login.User.Role);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);
        var tasks = await client.GetAsync("/api/tasks");
        Assert.Equal(HttpStatusCode.OK, tasks.StatusCode);
    }

    [SqlServerFact]
    public async Task Login_ReturnsUnauthorized_WhenThePasswordIsWrong()
    {
        using var client = _api.CreateClient();

        var response = await LoginAsync(client, "meera", "wrong-password");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [SqlServerFact]
    public async Task Login_ReturnsTheSameStatus_WhenTheUserDoesNotExist()
    {
        // Slide 20 of Session 13: the caller must not learn whether a username exists.
        using var client = _api.CreateClient();

        var response = await LoginAsync(client, "nobody", "whatever-123");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [SqlServerFact]
    public async Task Login_ReturnsBadRequest_WhenFieldsAreMissing()
    {
        using var client = _api.CreateClient();

        var response = await client.PostAsJsonAsync("/api/auth/login", new { username = "" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [SqlServerFact]
    public async Task Login_DoesNotReturnThePasswordHash()
    {
        using var client = _api.CreateClient();

        var response = await LoginAsync(client, "meera", ApiFixture.UserPassword);
        var text = await response.Content.ReadAsStringAsync();

        Assert.DoesNotContain("passwordHash", text, StringComparison.OrdinalIgnoreCase);
    }

    // ------------------------------------------------------------------ /api/auth/me (Session 14: permissions)

    [SqlServerTheory]
    [InlineData(UserRole.Admin, 3)]
    [InlineData(UserRole.Manager, 1)]
    [InlineData(UserRole.User, 0)]
    public async Task Me_ListsThePermissionsOfTheRole(UserRole role, int expectedPermissions)
    {
        using var client = _api.ClientFor(role);

        var response = await client.GetAsync("/api/auth/me");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(expectedPermissions, document.RootElement.GetProperty("permissions").GetArrayLength());
    }

    [SqlServerFact]
    public async Task Me_ReturnsUnauthorized_WithoutAToken()
    {
        using var client = _api.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);
    }
}
