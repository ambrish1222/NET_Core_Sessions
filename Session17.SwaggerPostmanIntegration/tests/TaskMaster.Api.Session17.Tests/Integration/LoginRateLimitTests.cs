using System.Net;
using System.Net.Http.Json;
using TaskMaster.Api.Application.DTOs;
using TaskMaster.Api.Tests.Support;

namespace TaskMaster.Api.Tests.Integration;

/// <summary>
/// Rate limiting (Session 14, slide 17). It needs its OWN application, started with a tiny login limit, because the
/// shared application allows 1000 logins a minute so that no other test ever trips the limiter.
/// The database already exists (the shared fixture created it); this class only reads from it.
/// </summary>
[Collection(ApiCollection.Name)]
[Trait("Category", "Integration")]
public class LoginRateLimitTests : IClassFixture<RateLimitedApiFactory>
{
    private readonly RateLimitedApiFactory _factory;

    public LoginRateLimitTests(RateLimitedApiFactory factory) => _factory = factory;

    [SqlServerFact]
    public async Task Login_ReturnsTooManyRequests_WithRetryAfter_WhenTheLimitIsExceeded()
    {
        using var client = _factory.CreateClient();
        var attempt = new LoginRequest { Username = "meera", Password = "wrong-password" };

        // The first LoginLimit attempts are processed (and rejected as 401: wrong password) ...
        for (var i = 0; i < RateLimitedApiFactory.LoginLimit; i++)
        {
            var allowed = await client.PostAsJsonAsync("/api/auth/login", attempt);
            Assert.Equal(HttpStatusCode.Unauthorized, allowed.StatusCode);
        }

        // ... the next one is stopped by the rate limiter before the password is even checked.
        var limited = await client.PostAsJsonAsync("/api/auth/login", attempt);

        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
        Assert.True(limited.Headers.Contains("Retry-After"));
        Assert.Equal("application/problem+json", limited.Content.Headers.ContentType?.MediaType);     // same error format as everything else
    }
}
