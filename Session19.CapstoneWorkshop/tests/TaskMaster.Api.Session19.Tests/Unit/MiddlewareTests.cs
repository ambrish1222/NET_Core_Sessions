using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using TaskMaster.Api.Errors;
using TaskMaster.Api.Middleware;
using TaskMaster.Api.Tests.Support;

namespace TaskMaster.Api.Tests.Unit;

/// <summary>Slides 10-11 and 17-18: the two middleware classes, with a hand-made "next" step in place of the rest of the app.</summary>
[Trait("Category", "Unit")]
public class MiddlewareTests
{
    private static DefaultHttpContext CreateContext(string path = "/api/tasks", string query = "")
    {
        var context = new DefaultHttpContext { RequestServices = new ServiceCollection().BuildServiceProvider() };
        context.Request.Method = "GET";
        context.Request.Path = path;
        context.Request.QueryString = new QueryString(query);
        context.Response.Body = new MemoryStream();
        return context;
    }

    private static ErrorResponder CreateResponder(TestLogger<ErrorResponder> log)
    {
        var host = new Mock<IHostEnvironment>();
        host.SetupGet(h => h.EnvironmentName).Returns("Production");
        return new ErrorResponder(log, Options.Create(new ErrorHandlingOptions()), host.Object);
    }

    /// <summary>A response that claims the headers were already sent.</summary>
    private sealed class StartedResponseFeature : HttpResponseFeature
    {
        public override bool HasStarted => true;
    }

    // ------------------------------------------------------------------ ExceptionHandlingMiddleware (slides 10-11)

    [Fact]
    public async Task ExceptionHandling_ConvertsAnUnhandledException_Into500()
    {
        var log = new TestLogger<ErrorResponder>();
        var middleware = new ExceptionHandlingMiddleware(
            _ => throw new InvalidOperationException("boom"), CreateResponder(log), new TestLogger<ExceptionHandlingMiddleware>());
        var context = CreateContext();

        await middleware.InvokeAsync(context);          // does NOT throw: the exception was handled

        Assert.Equal(500, context.Response.StatusCode);
        context.Response.Body.Position = 0;
        using var json = JsonDocument.Parse(context.Response.Body);
        Assert.Equal(500, json.RootElement.GetProperty("status").GetInt32());
        Assert.Equal(LogLevel.Error, Assert.Single(log.Entries).Level);
    }

    [Fact]
    public async Task ExceptionHandling_LeavesASuccessfulResponseAlone()
    {
        var log = new TestLogger<ErrorResponder>();
        var middleware = new ExceptionHandlingMiddleware(
            ctx => { ctx.Response.StatusCode = 201; return Task.CompletedTask; },
            CreateResponder(log), new TestLogger<ExceptionHandlingMiddleware>());
        var context = CreateContext();

        await middleware.InvokeAsync(context);

        Assert.Equal(201, context.Response.StatusCode);
        Assert.Empty(log.Entries);
        Assert.Equal(0, context.Response.Body.Length);
    }

    [Fact]
    public async Task ExceptionHandling_RethrowsAndLogs_WhenTheResponseHasAlreadyStarted()
    {
        var log = new TestLogger<ErrorResponder>();
        var ownLog = new TestLogger<ExceptionHandlingMiddleware>();
        var middleware = new ExceptionHandlingMiddleware(
            _ => throw new InvalidOperationException("failed halfway"), CreateResponder(log), ownLog);
        var context = CreateContext();
        context.Features.Set<IHttpResponseFeature>(new StartedResponseFeature());

        await Assert.ThrowsAsync<InvalidOperationException>(() => middleware.InvokeAsync(context));

        Assert.Equal(LogLevel.Error, Assert.Single(ownLog.Entries).Level);
        Assert.Empty(log.Entries);                       // no error body was attempted
    }

    // ------------------------------------------------------------------ RequestContextMiddleware (slides 16-18)

    [Fact]
    public async Task RequestContext_PutsTheTraceIdIntoTheLogScope_ForEverythingLoggedDuringTheRequest()
    {
        var log = new TestLogger<RequestContextMiddleware>();
        var context = CreateContext();
        // "next" stands for the rest of the application, for example TaskService, which knows nothing about HTTP.
        var middleware = new RequestContextMiddleware(
            _ => { log.LogInformation("something happened deep inside the app"); return Task.CompletedTask; }, log);

        await middleware.InvokeAsync(context);

        var inner = log.Entries.First(e => e.Message == "something happened deep inside the app");
        Assert.Equal(TraceIds.Get(context), inner.ScopeFields["TraceId"]);
    }

    [Fact]
    public async Task RequestContext_WritesOneStructuredLine_WithoutTheQueryString()
    {
        var log = new TestLogger<RequestContextMiddleware>();
        var context = CreateContext(path: "/api/tasks", query: "?status=Pending&access_token=SECRET-PROBE");
        var middleware = new RequestContextMiddleware(ctx => { ctx.Response.StatusCode = 200; return Task.CompletedTask; }, log);

        await middleware.InvokeAsync(context);

        var entry = Assert.Single(log.Entries);
        Assert.Equal(LogLevel.Information, entry.Level);
        Assert.Equal("GET", entry.Fields["Method"]);
        Assert.Equal("/api/tasks", entry.Fields["Path"]);
        Assert.Equal(200, entry.Fields["StatusCode"]);
        Assert.DoesNotContain("SECRET-PROBE", entry.EverythingAsText);
        Assert.DoesNotContain("access_token", entry.EverythingAsText);
    }

    [Fact]
    public async Task RequestContext_StillWritesTheLine_WhenTheRestOfThePipelineThrows()
    {
        var log = new TestLogger<RequestContextMiddleware>();
        var middleware = new RequestContextMiddleware(_ => throw new InvalidOperationException("boom"), log);

        await Assert.ThrowsAsync<InvalidOperationException>(() => middleware.InvokeAsync(CreateContext()));

        Assert.Single(log.Entries);                      // the finally block ran
    }
}
