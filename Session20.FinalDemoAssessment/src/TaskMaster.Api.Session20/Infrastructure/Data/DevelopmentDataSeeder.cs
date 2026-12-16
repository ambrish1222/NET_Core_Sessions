using Microsoft.EntityFrameworkCore;
using TaskMaster.Api.Application.Interfaces;
using TaskMaster.Api.Domain.Entities;
using TaskMaster.Api.Domain.Enums;

namespace TaskMaster.Api.Infrastructure.Data;

/// <summary>
/// DEVELOPMENT ONLY. Inserts three demo users (one per role) and a few tasks when the Users table is empty.
/// It runs in C# because the passwords have to be hashed by the same code that checks them at login.
///
/// The passwords below are published in this README and in the course material, so they are NOT secrets.
/// It only runs when ASPNETCORE_ENVIRONMENT=Development and Seed:Enabled is true. Never seed known passwords in production.
/// </summary>
public static class DevelopmentDataSeeder
{
    public static async Task SeedAsync(IServiceProvider services, CancellationToken cancellationToken = default)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TaskDbContext>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("DevelopmentDataSeeder");

        try
        {
            if (await db.Users.AnyAsync(cancellationToken))
                return;

            var asha = new User { Name = "Asha Verma", Username = "asha", PasswordHash = hasher.Hash("Admin@123"), Role = UserRole.Admin };
            var rohan = new User { Name = "Rohan Mehta", Username = "rohan", PasswordHash = hasher.Hash("Manager@123"), Role = UserRole.Manager };
            var meera = new User { Name = "Meera Nair", Username = "meera", PasswordHash = hasher.Hash("User@1234"), Role = UserRole.User };
            db.Users.AddRange(asha, rohan, meera);
            await db.SaveChangesAsync(cancellationToken);

            var now = DateTime.UtcNow;
            db.Tasks.AddRange(
                NewTask("Secure the Task API", TaskItemStatus.InProgress, TaskPriority.High, now.AddDays(2), asha),
                NewTask("Review the JWT settings", TaskItemStatus.Pending, TaskPriority.High, now.AddDays(3), asha),
                NewTask("Write the login endpoint", TaskItemStatus.Completed, TaskPriority.Medium, now.AddDays(-1), asha),
                NewTask("Test 401 and 403", TaskItemStatus.Pending, TaskPriority.High, now.AddDays(1), rohan),
                NewTask("Plan the Week 4 demo", TaskItemStatus.Pending, TaskPriority.Medium, null, rohan),
                NewTask("Add the role claim", TaskItemStatus.InProgress, TaskPriority.Medium, now.AddDays(4), rohan),
                NewTask("Read about Base64Url", TaskItemStatus.Pending, TaskPriority.Low, null, meera),
                NewTask("Try an expired token", TaskItemStatus.Pending, TaskPriority.Medium, now.AddDays(5), meera),
                NewTask("Call the API without a token", TaskItemStatus.Completed, TaskPriority.Low, now.AddDays(-2), meera));
            await db.SaveChangesAsync(cancellationToken);

            logger.LogInformation("Seeded 3 demo users (asha / rohan / meera) and 9 tasks.");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Most likely the tables do not exist yet: the migration has not been applied.
            logger.LogWarning(ex, "Seeding skipped. Did you run 'dotnet ef database update'?");
        }
    }

    private static TaskItem NewTask(string title, TaskItemStatus status, TaskPriority priority, DateTime? due, User owner) => new()
    {
        Title = title,
        Status = status,
        Priority = priority,
        DueDate = due,
        CreatedAt = DateTime.UtcNow,
        User = owner
    };
}
