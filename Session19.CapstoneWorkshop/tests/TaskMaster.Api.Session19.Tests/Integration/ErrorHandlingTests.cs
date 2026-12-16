using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.Logging;
using Moq;
using TaskMaster.Api.Application.DTOs;
using TaskMaster.Api.Domain.Entities;
using TaskMaster.Api.Domain.Enums;
using TaskMaster.Api.Domain.Exceptions;
using TaskMaster.Api.Errors;
using TaskMaster.Api.Middleware;
using TaskMaster.Api.Tests.Support;

namespace TaskMaster.Api.Tests.Integration;

/// <summary>
/// Exercise 3 (slide 25): force a failure, call the API, confirm a safe 5xx, confirm the exception is in the log, and use the
/// trace id the client received to find that log entry. Also: every other error has the SAME shape (slides 8-9, 19).
///
/// No SQL Server is needed (see ErrorTestHost). It sits in the "Api" collection only so that it never runs in parallel
/// with the tests that build the shared application: ErrorTestHost briefly sets an environment variable.
/// </summary>
[Collection(ApiCollection.Name)]
[Trait("Category", "Integration")]
public class ErrorHandlingTests
{
    private static readonly System.Text.Json.JsonSerializerOptions Json = ApiFixture.Json;

    // ------------------------------------------------------------------ unexpected failure: safe 500 (slides 20, 23)

    [Theory]
    [InlineData("Middleware")]      // slides 10-11
    [InlineData("BuiltIn")]         // slide 7: UseExceptionHandler + IExceptionHandler. Same contract, same tests.
    public async Task RepositoryFailure_ReturnsASafeProblemDetails500_WithATraceId(string mode)
    {
        using var host = new ErrorTestHost(mode).WhereTheTaskRepositoryFails();
        using var client = host.CreateClient();

        var response = await client.GetAsync("/api/tasks/5");

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var (text, json) = await ErrorTestHost.ReadProblemAsync(response);
        Assert.Equal(500, json.GetProperty("status").GetInt32());
        Assert.Equal("An unexpected error occurred.", json.GetProperty("title").GetString());
        var traceId = json.GetProperty("traceId").GetString();
        Assert.False(string.IsNullOrWhiteSpace(traceId));
        Assert.Equal(traceId, response.Headers.GetValues(RequestContextMiddleware.TraceHeader).Single());   // body and header agree
    }

    [Theory]
    [InlineData("Middleware")]
    [InlineData("BuiltIn")]
    public async Task RepositoryFailure_DoesNotLeakTheStackTraceOrTheSecret_ToTheClient(string mode)
    {
        using var host = new ErrorTestHost(mode).WhereTheTaskRepositoryFails();
        using var client = host.CreateClient();

        var response = await client.GetAsync("/api/tasks/5");

        var (text, _) = await ErrorTestHost.ReadProblemAsync(response);
        Assert.DoesNotContain("hunter2", text);
        Assert.DoesNotContain("Server=", text);
        Assert.DoesNotContain("prod-sql", text);
        Assert.DoesNotContain("InvalidOperationException", text);
        Assert.DoesNotContain("TaskMaster.Api", text);              // no namespaces, so no file or class names either
        Assert.DoesNotContain("StackTrace", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("   at ", text);
        Assert.False(response.Headers.Contains("Server"));
    }

    [Theory]
    [InlineData("Middleware")]
    [InlineData("BuiltIn")]
    public async Task RepositoryFailure_IsLoggedOnce_AtErrorLevel_WithTheOriginalException(string mode)
    {
        using var host = new ErrorTestHost(mode).WhereTheTaskRepositoryFails();
        using var client = host.CreateClient();

        await client.GetAsync("/api/tasks/5");

        var entry = Assert.Single(host.Logs.Entries, e => e.Category == typeof(ErrorResponder).FullName);
        Assert.Equal(LogLevel.Error, entry.Level);
        var exception = Assert.IsType<InvalidOperationException>(entry.Exception);
        Assert.Contains("hunter2", exception.Message);              // the REAL details are in the (protected) log ...
        Assert.NotNull(exception.StackTrace);                       // ... together with the stack trace
    }

    [Theory]
    [InlineData("Middleware")]
    [InlineData("BuiltIn")]
    public async Task TheTraceIdFromTheResponse_FindsTheLogEntry(string mode)           // "use the trace id to locate the log entry"
    {
        using var host = new ErrorTestHost(mode).WhereTheTaskRepositoryFails();
        using var client = host.CreateClient();

        var response = await client.GetAsync("/api/tasks/5");
        var (_, json) = await ErrorTestHost.ReadProblemAsync(response);
        var traceId = json.GetProperty("traceId").GetString();

        var found = host.Logs.Entries.Where(e => Equals(e.Fields.GetValueOrDefault("TraceId"), traceId)).ToList();
        Assert.Contains(found, e => e.Level == LogLevel.Error && e.Exception is InvalidOperationException);

        // And the scope: even log lines that never mention the id carry it.
        var requestLine = Assert.Single(host.Logs.Entries, e => e.Category == typeof(RequestContextMiddleware).FullName);
        Assert.Equal(traceId, requestLine.ScopeFields["TraceId"]);
        Assert.Equal(500, requestLine.Fields["StatusCode"]);
    }

    [Fact]
    public async Task TwoFailingRequests_GetDifferentTraceIds()
    {
        using var host = new ErrorTestHost().WhereTheTaskRepositoryFails();
        using var client = host.CreateClient();

        var first = await ErrorTestHost.ReadProblemAsync(await client.GetAsync("/api/tasks/5"));
        var second = await ErrorTestHost.ReadProblemAsync(await client.GetAsync("/api/tasks/5"));

        Assert.NotEqual(first.Json.GetProperty("traceId").GetString(), second.Json.GetProperty("traceId").GetString());
    }

    [Fact]
    public async Task QueryString_IsNotWrittenToTheResponseOrToApplicationLogs()
    {
        using var host = new ErrorTestHost().WhereTheTaskRepositoryFails();
        using var client = host.CreateClient();

        var response = await client.GetAsync("/api/tasks/5?access_token=SECRET-PROBE-123");

        var (text, json) = await ErrorTestHost.ReadProblemAsync(response);
        Assert.Equal("/api/tasks/5", json.GetProperty("instance").GetString());
        Assert.DoesNotContain("SECRET-PROBE-123", text);
        var ours = host.Logs.Entries.Where(e => e.Category.StartsWith("TaskMaster"));
        Assert.All(ours, e => Assert.DoesNotContain("SECRET-PROBE-123", e.EverythingAsText));
    }

    // ------------------------------------------------------------------ expected errors: the same shape (slides 8, 19)

    [Fact]
    public async Task MissingTask_Returns404_AsProblemDetails_AndLogsAWarning()
    {
        using var host = new ErrorTestHost();
        host.Tasks.Setup(r => r.GetByIdAsync(5, It.IsAny<CancellationToken>())).ReturnsAsync((TaskItem?)null);
        using var client = host.CreateClient();

        var response = await client.GetAsync("/api/tasks/5");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var (_, json) = await ErrorTestHost.ReadProblemAsync(response);
        Assert.Equal(404, json.GetProperty("status").GetInt32());
        Assert.False(string.IsNullOrWhiteSpace(json.GetProperty("traceId").GetString()));

        var warning = Assert.Single(host.Logs.Entries, e => e.Level == LogLevel.Warning && e.Fields.ContainsKey("TaskId"));
        Assert.Equal(5, warning.Fields["TaskId"]);
    }

    [Fact]
    public async Task InvalidBody_Returns400_AsValidationProblemDetails()
    {
        using var host = new ErrorTestHost();
        using var client = host.CreateClient();

        var response = await client.PostAsJsonAsync("/api/tasks", new CreateTaskRequest { Title = "" }, Json);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var (_, json) = await ErrorTestHost.ReadProblemAsync(response);
        Assert.True(json.TryGetProperty("errors", out _));          // which field is wrong
        Assert.True(json.TryGetProperty("traceId", out _));
    }

    [Fact]
    public async Task BusinessRuleViolation_Returns400_WithOurOwnMessage()
    {
        using var host = new ErrorTestHost();
        using var client = host.CreateClient();
        var request = new CreateTaskRequest { Title = "late", DueDate = DateTime.UtcNow.AddDays(-1) };

        var response = await client.PostAsJsonAsync("/api/tasks", request, Json);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var (_, json) = await ErrorTestHost.ReadProblemAsync(response);
        Assert.Equal("Due date cannot be in the past.", json.GetProperty("detail").GetString());
        Assert.Equal("Bad request", json.GetProperty("title").GetString());
    }

    [Fact]
    public async Task ForbiddenBusinessRule_Returns403_AsProblemDetails()
    {
        using var host = new ErrorTestHost();
        using var client = host.CreateClient(UserRole.User);

        var response = await client.PostAsJsonAsync("/api/tasks", new CreateTaskRequest { Title = "x", UserId = 99 }, Json);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        var (_, json) = await ErrorTestHost.ReadProblemAsync(response);
        Assert.Equal(403, json.GetProperty("status").GetInt32());
    }

    [Fact]
    public async Task StaleRowVersion_Returns409_AsProblemDetails()
    {
        using var host = new ErrorTestHost();
        var task = new TaskItem { Id = 5, Title = "x", UserId = ErrorTestHost.CallerId };
        host.Tasks.Setup(r => r.GetByIdAsync(5, It.IsAny<CancellationToken>())).ReturnsAsync(task);
        host.Tasks.Setup(r => r.UpdateAsync(task, It.IsAny<CancellationToken>()))
                  .ThrowsAsync(new ConcurrencyConflictException("The task was changed by someone else."));
        using var client = host.CreateClient();

        var response = await client.PutAsJsonAsync("/api/tasks/5", new UpdateTaskRequest { Title = "y" }, Json);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var (_, json) = await ErrorTestHost.ReadProblemAsync(response);
        Assert.Equal("The task was changed by someone else.", json.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task MissingToken_Returns401_AsProblemDetails()
    {
        using var host = new ErrorTestHost();
        using var client = host.CreateClient(role: null);

        var response = await client.GetAsync("/api/tasks");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task MissingPermission_Returns403_AsProblemDetails()
    {
        using var host = new ErrorTestHost();
        using var client = host.CreateClient(UserRole.User);

        var response = await client.DeleteAsync("/api/tasks/5");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task UnknownRoute_Returns404_AsProblemDetails()
    {
        using var host = new ErrorTestHost();
        using var client = host.CreateClient();

        var response = await client.GetAsync("/api/does-not-exist");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    // ------------------------------------------------------------------ trace id and request log on the happy path (slides 16-17)

    [Fact]
    public async Task SuccessfulResponses_CarryATraceIdHeader_Too()
    {
        using var host = new ErrorTestHost();
        host.Tasks.Setup(r => r.GetPagedAsync(It.IsAny<TaskListQuery>(), It.IsAny<CancellationToken>()))
                  .ReturnsAsync(new PagedResult<TaskResponse>(Array.Empty<TaskResponse>(), 1, 10, 0, 0));
        using var client = host.CreateClient();

        var response = await client.GetAsync("/api/tasks");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.False(string.IsNullOrWhiteSpace(response.Headers.GetValues(RequestContextMiddleware.TraceHeader).Single()));
    }

    [Fact]
    public async Task RequestLogLine_HasMethodPathAndStatusAsFields_ButNoQueryString()
    {
        using var host = new ErrorTestHost();
        host.Tasks.Setup(r => r.GetPagedAsync(It.IsAny<TaskListQuery>(), It.IsAny<CancellationToken>()))
                  .ReturnsAsync(new PagedResult<TaskResponse>(Array.Empty<TaskResponse>(), 1, 3, 0, 0));
        using var client = host.CreateClient();

        await client.GetAsync("/api/tasks?status=Completed&pageSize=3");

        var line = Assert.Single(host.Logs.Entries, e => e.Category == typeof(RequestContextMiddleware).FullName);
        Assert.Equal("GET", line.Fields["Method"]);
        Assert.Equal("/api/tasks", line.Fields["Path"]);
        Assert.Equal(200, line.Fields["StatusCode"]);
        Assert.DoesNotContain("Completed", line.EverythingAsText);
    }

    // ------------------------------------------------------------------ the login error follows the contract too (Session 17)

    [Fact]
    public async Task Login_WithAnUnknownUser_Returns401AsProblemJson_WithATraceId()
    {
        // Until Session 16 this answer was { "message": "..." }: a second error format. The documented contract says problem+json.
        using var host = new ErrorTestHost();                    // the user repository is a double that finds nobody
        using var client = host.CreateClient(role: null);

        var response = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest { Username = "nobody", Password = "wrong-password" }, Json);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var (_, json) = await ErrorTestHost.ReadProblemAsync(response);
        Assert.Equal(401, json.GetProperty("status").GetInt32());
        Assert.Equal("Invalid username or password.", json.GetProperty("title").GetString());
        Assert.False(string.IsNullOrWhiteSpace(json.GetProperty("traceId").GetString()));
    }

    // ------------------------------------------------------------------ health (slide 21)

    [Fact]
    public async Task HealthLive_IsPublic_AndNeedsNoDatabase()
    {
        using var host = new ErrorTestHost();
        using var client = host.CreateClient(role: null);

        var response = await client.GetAsync("/health/live");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
    }
}
