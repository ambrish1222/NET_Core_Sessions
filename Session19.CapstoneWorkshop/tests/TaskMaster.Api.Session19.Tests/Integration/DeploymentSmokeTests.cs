using System.Net;
using TaskMaster.Api.Tests.Support;

namespace TaskMaster.Api.Tests.Integration;

/// <summary>
/// Session 18 (slides 15 and 17): the post-deployment smoke test, in miniature and as code. The same questions
/// scripts/smoke-test.sh asks a deployed API: is it reachable, is it protected, does CORS answer only the frontend?
/// These need NO SQL Server: none of these requests reaches the database.
/// (They sit in the "Api" collection only because OpenApiTestHost briefly sets an environment variable.)
/// </summary>
[Collection(ApiCollection.Name)]
[Trait("Category", "Integration")]
public class DeploymentSmokeTests
{
    private const string FrontendOrigin = "http://localhost:4200";      // Cors:AllowedOrigins in appsettings.Testing.json

    [Fact]
    public async Task Live_ReturnsOk_WithoutTouchingTheDatabase()
    {
        using var host = new OpenApiTestHost(openApiEnabled: false);
        using var client = host.CreateClient();

        var response = await client.GetAsync("/health/live");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task AProtectedEndpoint_WithoutAToken_Returns401_AsProblemJson()
    {
        using var host = new OpenApiTestHost(openApiEnabled: false);
        using var client = host.CreateClient();

        var response = await client.GetAsync("/api/tasks");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task EveryResponse_CarriesATraceId_AndTheSecurityHeaders()
    {
        using var host = new OpenApiTestHost(openApiEnabled: false);
        using var client = host.CreateClient();

        var response = await client.GetAsync("/health/live");

        Assert.True(response.Headers.Contains("X-Trace-Id"), "The trace id is how a failure seen in the smoke test is found in the log.");
        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.False(response.Headers.Contains("Server"), "Kestrel must not announce itself.");
    }

    [Fact]
    public async Task ThePreflight_AllowsTheConfiguredFrontend()
    {
        using var host = new OpenApiTestHost(openApiEnabled: false);
        using var client = host.CreateClient();

        var response = await Preflight(client, FrontendOrigin);

        Assert.True(response.Headers.TryGetValues("Access-Control-Allow-Origin", out var allowed));
        Assert.Equal(FrontendOrigin, allowed!.Single());
    }

    [Fact]
    public async Task ThePreflight_RefusesAnyOtherOrigin()
    {
        // "CORS configuration mismatch" (slide 18) in reverse: an origin that is not on the list gets no permission.
        using var host = new OpenApiTestHost(openApiEnabled: false);
        using var client = host.CreateClient();

        var response = await Preflight(client, "https://evil.example.com");

        Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
    }

    private static Task<HttpResponseMessage> Preflight(HttpClient client, string origin)
    {
        var request = new HttpRequestMessage(HttpMethod.Options, "/api/tasks");
        request.Headers.Add("Origin", origin);
        request.Headers.Add("Access-Control-Request-Method", "GET");
        request.Headers.Add("Access-Control-Request-Headers", "authorization");
        return client.SendAsync(request);
    }
}
