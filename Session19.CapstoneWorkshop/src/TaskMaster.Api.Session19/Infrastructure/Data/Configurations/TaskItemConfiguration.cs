using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TaskMaster.Api.Domain.Entities;

namespace TaskMaster.Api.Infrastructure.Data.Configurations;

public class TaskItemConfiguration : IEntityTypeConfiguration<TaskItem>
{
    public void Configure(EntityTypeBuilder<TaskItem> builder)
    {
        builder.ToTable("Tasks");
        builder.HasKey(t => t.Id);

        builder.Property(t => t.Title)
            .IsRequired()
            .HasMaxLength(200);               // matches [MaxLength(200)] on the DTO (slide 18: limit string lengths)

        builder.Property(t => t.Description)
            .HasMaxLength(2000);              // matches [MaxLength(2000)] on the DTOs (Session 19)

        builder.Property(t => t.CreatedAt)
            .HasDefaultValueSql("SYSUTCDATETIME()");

        // Slide 21: SQL Server "rowversion" column, changed automatically on every update of the row.
        builder.Property(t => t.RowVersion)
            .IsRowVersion();

        builder.HasOne(t => t.User)
            .WithMany(u => u.Tasks)
            .HasForeignKey(t => t.UserId)
            .OnDelete(DeleteBehavior.SetNull);

        // Supports the list endpoint: WHERE Status = ... ORDER BY DueDate (Session 11, slide 20).
        builder.HasIndex(t => new { t.Status, t.DueDate });
    }
}
