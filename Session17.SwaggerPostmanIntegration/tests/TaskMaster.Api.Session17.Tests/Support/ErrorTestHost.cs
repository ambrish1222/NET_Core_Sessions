using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Moq;
using TaskMaster.Api.Application.Interfaces;
using TaskMaster.Api.Domain.Entities;
using TaskMaster.Api.Domain.Enums;

namespace TaskMaster.Api.Tests.Support;

/// <summary>
/// Exercise 3 (slide 25): "force a repository/database failure in a test environment". The real application runs in memory,
/// but the repositories are Moq doubles, so a test decides exactly what the "database" does, including failing.
/// NO SQL Server is needed, so these tests run everywhere, including a build server without a database.
/// Every test builds its own host, so the setups of one test can never leak into another.
/// </summary>
public sealed class ErrorTestHost : IDisposable
{
    public const string FakeSecret = "Server=prod-sql.internal;Database=TaskDb;User Id=sa;Password=hunter2;";

    public Mock<ITaskRepository> Tasks { get; } = new();
    public Mock<IUserRepository> Users { get; } = new();
    public CapturingLoggerProvider Logs { get; } = new();

    private sealed class Factory : WebApplicationFactory<Program>
    {
        private readonly Action<IWebHostBuilder> _configure;
        public Factory(Action<IWebHostBuilder> configure) => _configure = configure;
        protected override void ConfigureWebHost(IWebHostBuilder builder) => _configure(builder);
    }

    private readonly Factory _factory;

    /// <param name="errorMode">"Middleware" (slides 10-11) or "BuiltIn" (slide 7).</param>
    public ErrorTestHost(string errorMode = "Middleware")
    {
        // Program.cs reads ErrorHandling:Mode while it builds the pipeline, so the value must exist BEFORE the host is built.
        // An environment variable is read first of all; it is set only for the moment of building, then restored.
        var previous = Environment.GetEnvironmentVariable("ErrorHandling__Mode");
        Environment.SetEnvironmentVariable("ErrorHandling__Mode", errorMode);
        try
        {
            _factory = new Factory(builder =>
            {
                builder.UseEnvironment("Testing");
                builder.ConfigureTestServices(services =>
                {
                    services.RemoveAll<ITaskRepository>();
                    services.AddScoped(_ => Tasks.Object);
                    services.RemoveAll<IUserRepository>();
                    services.AddScoped(_ => Users.Object);
                    services.AddSingleton<ILoggerProvider>(Logs);
                });
            });
            _ = _factory.Services;                      // build now, while the variable is set
        }
        finally
        {
            Environment.SetEnvironmentVariable("ErrorHandling__Mode", previous);
        }
    }

    /// <summary>Every call to the task repository throws an exception whose message contains a fake secret.</summary>
    public ErrorTestHost WhereTheTaskRepositoryFails()
    {
        var failure = new InvalidOperationException("Cannot open the database. " + FakeSecret);
        Tasks.Setup(r => r.GetByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>())).ThrowsAsync(failure);
        Tasks.Setup(r => r.GetPagedAsync(It.IsAny<TaskMaster.Api.Application.DTOs.TaskListQuery>(), It.IsAny<CancellationToken>())).ThrowsAsync(failure);
        Tasks.Setup(r => r.AddAsync(It.IsAny<TaskItem>(), It.IsAny<CancellationToken>())).ThrowsAsync(failure);
        Tasks.Setup(r => r.DeleteAsync(It.IsAny<int>(), It.IsAny<CancellationToken>())).ThrowsAsync(failure);
        return this;
    }

    public HttpClient CreateClient(UserRole? role = UserRole.User)
    {
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        if (role is not null)
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", TokenFor(role.Value));
        return client;
    }

    public const int CallerId = 7;

    public string TokenFor(UserRole role) =>
        _factory.Services.GetRequiredService<ITokenService>()
            .CreateAccessToken(new User { Id = CallerId, Name = "Test Caller", Role = role }).Value;

    public static async Task<(string Text, JsonElement Json)> ReadProblemAsync(HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync();
        return (text, JsonDocument.Parse(text).RootElement);
    }

    public void Dispose() => _factory.Dispose();
}
