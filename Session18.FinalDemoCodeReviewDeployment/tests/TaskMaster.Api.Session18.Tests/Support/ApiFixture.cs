using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using TaskMaster.Api.Application.DTOs;
using TaskMaster.Api.Application.Interfaces;
using TaskMaster.Api.Domain.Entities;
using TaskMaster.Api.Domain.Enums;
using TaskMaster.Api.Infrastructure.Data;
using TaskMaster.Api.Infrastructure.Security;

namespace TaskMaster.Api.Tests.Support;

public sealed record SeedData(
    int AdminId, int ManagerId, int UserId,
    int UserTaskId, int AdminTaskId, int CompletedTaskId);

/// <summary>
/// ONE application + ONE test database shared by every integration test class (xUnit "collection fixture").
/// Why not IClassFixture&lt;WebApplicationFactory&lt;Program&gt;&gt; as on slide 16? Each class would build its own app and all
/// of them would share one database at the same time. A single shared fixture, plus tests that create their own data,
/// keeps the tests independent of each other and of execution order (slide 22).
/// </summary>
public sealed class ApiFixture : IAsyncLifetime
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }      // the API sends and accepts "Pending", not 1
    };

    public const string AdminPassword = "Admin@123";
    public const string ManagerPassword = "Manager@123";
    public const string UserPassword = "User@1234";

    private ApiFactory? _factory;

    public ApiFactory Factory => _factory ?? throw new InvalidOperationException("SQL Server is not available; the test should have been skipped.");
    public CapturingLoggerProvider Logs => Factory.Logs;
    public SeedData Seed { get; private set; } = new(0, 0, 0, 0, 0, 0);

    public async Task InitializeAsync()
    {
        if (TestDatabase.SkipReason is not null)
            return;                                         // tests are marked Skip; do not fail the whole run

        _factory = new ApiFactory();
        _ = _factory.Services;                              // builds the host with the test settings
        await TestDatabase.RecreateAsync(_factory.Services);
        Seed = await SeedAsync(_factory.Services);
    }

    public Task DisposeAsync()
    {
        _factory?.Dispose();
        return Task.CompletedTask;
    }

    // ---------------------------------------------------------------- data

    private static async Task<SeedData> SeedAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TaskDbContext>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();

        var admin = new User { Name = "Asha Verma", Username = "asha", PasswordHash = hasher.Hash(AdminPassword), Role = UserRole.Admin };
        var manager = new User { Name = "Rohan Mehta", Username = "rohan", PasswordHash = hasher.Hash(ManagerPassword), Role = UserRole.Manager };
        var user = new User { Name = "Meera Nair", Username = "meera", PasswordHash = hasher.Hash(UserPassword), Role = UserRole.User };
        db.Users.AddRange(admin, manager, user);
        await db.SaveChangesAsync();

        var now = DateTime.UtcNow;
        var userTask = NewTask("Meera's pending task", TaskItemStatus.Pending, user.Id, now);
        var adminTask = NewTask("Asha's in-progress task", TaskItemStatus.InProgress, admin.Id, now);
        var completed = NewTask("Meera's completed task", TaskItemStatus.Completed, user.Id, now);
        db.Tasks.AddRange(userTask, adminTask, completed);
        await db.SaveChangesAsync();

        return new SeedData(admin.Id, manager.Id, user.Id, userTask.Id, adminTask.Id, completed.Id);
    }

    private static TaskItem NewTask(string title, TaskItemStatus status, int userId, DateTime now) => new()
    {
        Title = title, Status = status, Priority = TaskPriority.Medium, CreatedAt = now, DueDate = now.AddDays(5), UserId = userId
    };

    // ---------------------------------------------------------------- tokens (slide 20)

    /// <summary>A valid token for a seeded user, produced by the application's own ITokenService.</summary>
    public string TokenFor(UserRole role)
    {
        var (id, name) = role switch
        {
            UserRole.Admin => (Seed.AdminId, "Asha Verma"),
            UserRole.Manager => (Seed.ManagerId, "Rohan Mehta"),
            _ => (Seed.UserId, "Meera Nair")
        };

        var tokens = Factory.Services.GetRequiredService<ITokenService>();
        return tokens.CreateAccessToken(new User { Id = id, Name = name, Role = role }).Value;
    }

    /// <summary>
    /// Builds a token by hand so a test can break exactly one thing: the lifetime, the key or the audience.
    /// Everything not overridden is valid, so a rejection can only be caused by the one thing you changed.
    /// </summary>
    public string CustomToken(
        DateTime? notBefore = null, DateTime? expires = null, string? signingKey = null, string? audience = null)
    {
        var settings = Factory.Services.GetRequiredService<JwtSettings>();
        var now = DateTime.UtcNow;
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey ?? settings.SigningKey));

        var descriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(new[]
            {
                new Claim("sub", Seed.UserId.ToString()),
                new Claim("name", "Meera Nair"),
                new Claim("role", "User")
            }),
            Issuer = settings.Issuer,
            Audience = audience ?? settings.Audience,
            IssuedAt = notBefore ?? now,
            NotBefore = notBefore ?? now,
            Expires = expires ?? now.AddMinutes(10),
            SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256)
        };
        return new JsonWebTokenHandler().CreateToken(descriptor);
    }

    // ---------------------------------------------------------------- HTTP helpers

    public HttpClient CreateClient(string? token = null)
    {
        var client = Factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        if (token is not null)
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    public HttpClient ClientFor(UserRole role) => CreateClient(TokenFor(role));

    /// <summary>Creates a task owned by the caller so a test never depends on (or damages) another test's data.</summary>
    public async Task<TaskResponse> CreateTaskAsync(UserRole role, string title)
    {
        using var client = ClientFor(role);
        var response = await client.PostAsJsonAsync("/api/tasks", new CreateTaskRequest { Title = title }, Json);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<TaskResponse>(Json))!;
    }
}

[CollectionDefinition(Name)]
public sealed class ApiCollection : ICollectionFixture<ApiFixture>
{
    public const string Name = "Api";
}
