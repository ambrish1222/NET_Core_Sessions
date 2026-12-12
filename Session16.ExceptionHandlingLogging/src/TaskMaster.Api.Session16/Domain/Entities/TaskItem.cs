using TaskMaster.Api.Domain.Enums;

namespace TaskMaster.Api.Domain.Entities;

/// <summary>Session 12 entity (+ RowVersion). Maps to dbo.Tasks.</summary>
public class TaskItem
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public TaskItemStatus Status { get; set; } = TaskItemStatus.Pending;
    public TaskPriority Priority { get; set; } = TaskPriority.Medium;
    public DateTime? DueDate { get; set; }
    public DateTime CreatedAt { get; set; }

    public int? UserId { get; set; }
    public User? User { get; set; }

    /// <summary>
    /// Concurrency token (Session 12, slide 21). SQL Server changes this value automatically on every UPDATE of the row.
    /// EF Core adds "WHERE Id = @id AND RowVersion = @original" to updates; if 0 rows match, someone else
    /// changed the row first and EF Core throws DbUpdateConcurrencyException.
    /// </summary>
    public byte[] RowVersion { get; set; } = [];
}
