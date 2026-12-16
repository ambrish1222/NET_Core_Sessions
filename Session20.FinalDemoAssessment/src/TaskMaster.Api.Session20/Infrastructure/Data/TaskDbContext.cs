using Microsoft.EntityFrameworkCore;
using TaskMaster.Api.Domain.Entities;

namespace TaskMaster.Api.Infrastructure.Data;

/// <summary>Slide 6. The gateway to SQL Server. Scoped: one instance per HTTP request.</summary>
public class TaskDbContext : DbContext
{
    public TaskDbContext(DbContextOptions<TaskDbContext> options)
        : base(options)
    {
    }

    public DbSet<TaskItem> Tasks => Set<TaskItem>();
    public DbSet<User> Users => Set<User>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(TaskDbContext).Assembly);
    }
}
