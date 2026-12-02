using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TaskMaster.Api.Models;

namespace TaskMaster.Api.Configurations;

/// <summary>
/// Slides 5-6: Fluent API, centralised. One configuration class per entity instead of a huge OnModelCreating.
/// TaskDbContext finds this class with ApplyConfigurationsFromAssembly.
/// </summary>
public class TaskItemConfiguration : IEntityTypeConfiguration<TaskItem>
{
    public void Configure(EntityTypeBuilder<TaskItem> builder)
    {
        builder.ToTable("Tasks");
        builder.HasKey(t => t.Id);

        builder.Property(t => t.Title)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(t => t.Description)
            .HasMaxLength(500);

        builder.Property(t => t.CreatedAt)
            .HasDefaultValueSql("SYSUTCDATETIME()");

        // Slide 5: User (1) -> Tasks (many). Deleting a user keeps their tasks and sets UserId = NULL.
        builder.HasOne(t => t.User)
            .WithMany(u => u.Tasks)
            .HasForeignKey(t => t.UserId)
            .OnDelete(DeleteBehavior.SetNull);

        // Exercise sheet: Category (1) -> Tasks (many). Deleting a category that still has tasks is BLOCKED
        // by SQL Server (foreign key violation), which protects against accidental data loss.
        builder.HasOne(t => t.Category)
            .WithMany(c => c.Tasks)
            .HasForeignKey(t => t.CategoryId)
            .OnDelete(DeleteBehavior.Restrict);

        // Slide 20 + homework: our list endpoint filters by Status and sorts by DueDate, so ONE composite index
        // (Status, DueDate) supports both. Indexes cost storage and slow writes, so we add only this one.
        builder.HasIndex(t => new { t.Status, t.DueDate });
    }
}
