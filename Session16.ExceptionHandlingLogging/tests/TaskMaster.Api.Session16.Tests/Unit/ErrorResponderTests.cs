using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using TaskMaster.Api.Domain.Exceptions;
using TaskMaster.Api.Errors;
using TaskMaster.Api.Tests.Support;

namespace TaskMaster.Api.Tests.Unit;

/// <summary>
/// Exercise 1 (slide 23) as unit tests: a safe response, the original exception logged, a trace id, no stack trace.
/// ErrorResponder gets a fake HttpContext (an in-memory response body) and a capturing logger: no web server involved.
/// </summary>
[Trait("Category", "Unit")]
public class ErrorResponderTests
{
    private const string Secret = "Server=prod-sql.internal;Database=TaskDb;User Id=sa;Password=hunter2;";

    private readonly TestLogger<ErrorResponder> _log = new();

    private ErrorResponder CreateResponder(bool includeDetails = false, string environment = "Production")
    {
        var host = new Mock<IHostEnvironment>();
        host.SetupGet(h => h.EnvironmentName).Returns(environment);
        var options = Options.Create(new ErrorHandlingOptions { IncludeExceptionDetails = includeDetails });
        return new ErrorResponder(_log, options, host.Object);
    }

    private static DefaultHttpContext CreateContext(string path = "/api/tasks/5", string query = "")
    {
        var context = new DefaultHttpContext { RequestServices = new ServiceCollection().BuildServiceProvider() };
        context.Request.Method = "GET";
        context.Request.Path = path;
        context.Request.QueryString = new QueryString(query);
        context.Response.Body = new MemoryStream();
        return context;
    }

    private static async Task<(string Text, JsonElement Json)> ReadBodyAsync(HttpContext context)
    {
        context.Response.Body.Position = 0;
        var text = await new StreamReader(context.Response.Body).ReadToEndAsync();
        return (text, JsonDocument.Parse(text).RootElement);
    }

    // ------------------------------------------------------------------ unexpected failure -> safe 500 (slides 20, 23)

    [Fact]
    public async Task HandleAsync_Returns500ProblemDetails_WithATraceId_WhenSomethingUnexpectedFails()
    {
        var context = CreateContext();

        await CreateResponder().HandleAsync(context, new InvalidOperationException(Secret));

        Assert.Equal(500, context.Response.StatusCode);
        Assert.StartsWith("application/problem+json", context.Response.ContentType);
        var (_, json) = await ReadBodyAsync(context);
        Assert.Equal(500, json.GetProperty("status").GetInt32());
        Assert.Equal("An unexpected error occurred.", json.GetProperty("title").GetString());
        Assert.Equal(TraceIds.Get(context), json.GetProperty("traceId").GetString());
        Assert.StartsWith(ProblemResponse.TypeBase, json.GetProperty("type").GetString());
    }

    [Fact]
    public async Task HandleAsync_DoesNotLeakInternalDetails_ToTheClient()
    {
        var context = CreateContext();

        await CreateResponder().HandleAsync(context, new InvalidOperationException(Secret));

        var (text, _) = await ReadBodyAsync(context);
        Assert.DoesNotContain("hunter2", text);
        Assert.DoesNotContain("Server=", text);
        Assert.DoesNotContain("prod-sql", text);
        Assert.DoesNotContain("InvalidOperationException", text);
        Assert.DoesNotContain("StackTrace", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("   at ", text);                  // the shape of a stack-trace line
        Assert.DoesNotContain(".cs:line", text);
    }

    [Fact]
    public async Task HandleAsync_LogsTheOriginalException_AtErrorLevel_WithTheSameTraceId()
    {
        var context = CreateContext();
        var exception = new InvalidOperationException(Secret);

        await CreateResponder().HandleAsync(context, exception);

        var entry = Assert.Single(_log.Entries);
        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.Same(exception, entry.Exception);                  // the exception OBJECT: stack trace and inner exceptions kept
        Assert.Equal(TraceIds.Get(context), entry.Fields["TraceId"]);
        Assert.Equal(500, entry.Fields["StatusCode"]);
        Assert.Equal("/api/tasks/5", entry.Fields["Path"]);
    }

    // ------------------------------------------------------------------ expected outcomes (slide 19)

    [Fact]
    public async Task HandleAsync_Returns400WithOurMessage_AndLogsAWarningWithoutAStackTrace_ForABusinessError()
    {
        var context = CreateContext();

        await CreateResponder().HandleAsync(context, new ArgumentException("Due date cannot be in the past."));

        Assert.Equal(400, context.Response.StatusCode);
        var (_, json) = await ReadBodyAsync(context);
        Assert.Equal("Due date cannot be in the past.", json.GetProperty("detail").GetString());

        var entry = Assert.Single(_log.Entries);
        Assert.Equal(LogLevel.Warning, entry.Level);
        Assert.Null(entry.Exception);
    }

    [Fact]
    public async Task HandleAsync_Returns403WithOurMessage_ForAForbiddenException()
    {
        var context = CreateContext();

        await CreateResponder().HandleAsync(context, new ForbiddenException("You can only change your own tasks."));

        Assert.Equal(403, context.Response.StatusCode);
        var (_, json) = await ReadBodyAsync(context);
        Assert.Equal("You can only change your own tasks.", json.GetProperty("detail").GetString());
        Assert.Equal(LogLevel.Warning, Assert.Single(_log.Entries).Level);
    }

    [Fact]
    public async Task HandleAsync_Returns409_ForAConcurrencyConflict()
    {
        var context = CreateContext();

        await CreateResponder().HandleAsync(context, new ConcurrencyConflictException("The task was changed by someone else."));

        Assert.Equal(409, context.Response.StatusCode);
    }

    // ------------------------------------------------------------------ development convenience (slide 21)

    [Fact]
    public async Task HandleAsync_AddsTheExceptionTypeAndMessage_ButNeverAStackTrace_InDevelopmentWhenEnabled()
    {
        var context = CreateContext();

        await CreateResponder(includeDetails: true, environment: "Development")
            .HandleAsync(context, new InvalidOperationException("something specific"));

        var (text, json) = await ReadBodyAsync(context);
        Assert.Equal("System.InvalidOperationException", json.GetProperty("exceptionType").GetString());
        Assert.Equal("something specific", json.GetProperty("exceptionMessage").GetString());
        Assert.DoesNotContain("   at ", text);
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Testing")]
    [InlineData("Staging")]
    public async Task HandleAsync_IgnoresIncludeExceptionDetails_OutsideDevelopment(string environment)
    {
        var context = CreateContext();

        await CreateResponder(includeDetails: true, environment: environment)
            .HandleAsync(context, new InvalidOperationException(Secret));

        var (text, json) = await ReadBodyAsync(context);
        Assert.False(json.TryGetProperty("exceptionMessage", out _));
        Assert.DoesNotContain("hunter2", text);
    }

    // ------------------------------------------------------------------ other safety rules

    [Fact]
    public async Task HandleAsync_PutsOnlyThePathInTheResponseAndTheLog_NotTheQueryString()
    {
        var context = CreateContext(path: "/api/tasks/5", query: "?access_token=SECRET-PROBE-123");

        await CreateResponder().HandleAsync(context, new InvalidOperationException("boom"));

        var (text, json) = await ReadBodyAsync(context);
        Assert.Equal("/api/tasks/5", json.GetProperty("instance").GetString());
        Assert.DoesNotContain("SECRET-PROBE-123", text);
        Assert.All(_log.Entries, e => Assert.DoesNotContain("SECRET-PROBE-123", e.EverythingAsText));
    }

    [Fact]
    public async Task HandleAsync_Answers499AndLogsInformation_WhenTheClientCancelledTheRequest()
    {
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        var context = CreateContext();
        context.RequestAborted = cancelled.Token;

        await CreateResponder().HandleAsync(context, new OperationCanceledException());

        Assert.Equal(499, context.Response.StatusCode);
        Assert.Equal(0, context.Response.Body.Length);
        Assert.Equal(LogLevel.Information, Assert.Single(_log.Entries).Level);
    }
}
