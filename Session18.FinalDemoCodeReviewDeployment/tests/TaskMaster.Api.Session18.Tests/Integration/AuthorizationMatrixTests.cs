using System.Net;
using System.Net.Http.Json;
using TaskMaster.Api.Application.DTOs;
using TaskMaster.Api.Domain.Enums;
using TaskMaster.Api.Tests.Support;

namespace TaskMaster.Api.Tests.Integration;

/// <summary>
/// Slide 20 + Exercise 3 (slide 26): the endpoint x caller matrix as ONE data-driven test.
/// Only requests that do not change data are used (missing ids, or requests refused before any work is done),
/// so the rows can run in any order. Add a row and you have added a test.
/// Role == null means "no token".
/// </summary>
[Collection(ApiCollection.Name)]
[Trait("Category", "Integration")]
public class AuthorizationMatrixTests
{
    private readonly ApiFixture _api;

    public AuthorizationMatrixTests(ApiFixture api) => _api = api;

    public static IEnumerable<object?[]> Matrix() => new[]
    {
        //            method   path                              role               expected status
        new object?[] { "GET",    "/api/tasks",                      null,              HttpStatusCode.Unauthorized },
        new object?[] { "GET",    "/api/tasks",                      UserRole.User,     HttpStatusCode.OK },
        new object?[] { "GET",    "/api/tasks/999999",               null,              HttpStatusCode.Unauthorized },
        new object?[] { "GET",    "/api/tasks/999999",               UserRole.User,     HttpStatusCode.NotFound },
        new object?[] { "GET",    "/api/users/999999",               null,              HttpStatusCode.Unauthorized },
        new object?[] { "GET",    "/api/users/999999",               UserRole.User,     HttpStatusCode.NotFound },
        new object?[] { "GET",    "/api/users/999999/tasks",         UserRole.User,     HttpStatusCode.NotFound },
        new object?[] { "PUT",    "/api/tasks/999999",               null,              HttpStatusCode.Unauthorized },
        new object?[] { "PUT",    "/api/tasks/999999",               UserRole.User,     HttpStatusCode.NotFound },
        new object?[] { "DELETE", "/api/tasks/999999",               null,              HttpStatusCode.Unauthorized },
        new object?[] { "DELETE", "/api/tasks/999999",               UserRole.User,     HttpStatusCode.Forbidden },
        new object?[] { "DELETE", "/api/tasks/999999",               UserRole.Manager,  HttpStatusCode.Forbidden },
        new object?[] { "DELETE", "/api/tasks/999999",               UserRole.Admin,    HttpStatusCode.NotFound },
        new object?[] { "POST",   "/api/users",                      null,              HttpStatusCode.Unauthorized },
        new object?[] { "POST",   "/api/users",                      UserRole.User,     HttpStatusCode.Forbidden },
        new object?[] { "POST",   "/api/users",                      UserRole.Manager,  HttpStatusCode.Forbidden },
        new object?[] { "POST",   "/api/users/999998/transfer-tasks/999999", null,      HttpStatusCode.Unauthorized },
        new object?[] { "POST",   "/api/users/999998/transfer-tasks/999999", UserRole.Manager, HttpStatusCode.Forbidden },
        new object?[] { "POST",   "/api/users/999998/transfer-tasks/999999", UserRole.Admin,   HttpStatusCode.NotFound },
        new object?[] { "GET",    "/api/auth/me",                    null,              HttpStatusCode.Unauthorized },
        new object?[] { "GET",    "/api/auth/me",                    UserRole.User,     HttpStatusCode.OK },
        new object?[] { "GET",    "/health/db",                      null,              HttpStatusCode.OK },
    };

    [SqlServerTheory]
    [MemberData(nameof(Matrix))]
    public async Task Endpoint_ReturnsTheExpectedStatus_ForTheCaller(string method, string path, UserRole? role, HttpStatusCode expected)
    {
        using var client = role is null ? _api.CreateClient() : _api.ClientFor(role.Value);
        using var request = new HttpRequestMessage(new HttpMethod(method), path);

        // A body for the verbs that read one. A VALID body, so that a 401/403 is caused by the caller, not by the payload.
        if (method == "PUT")
            request.Content = JsonContent.Create(new UpdateTaskRequest { Title = "matrix" }, options: ApiFixture.Json);
        if (method == "POST" && path == "/api/users")
            request.Content = JsonContent.Create(new CreateUserRequest { Name = "Matrix", Username = "matrix.user", Password = "Password1!" }, options: ApiFixture.Json);

        var response = await client.SendAsync(request);

        Assert.Equal(expected, response.StatusCode);
    }
}
