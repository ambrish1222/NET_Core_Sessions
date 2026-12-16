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

    /// <summary>
    /// Session 19 (capstone, slide 6): optional longer text. At most 2000 characters (configured in TaskItemConfiguration).
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// Session 19: when the task was last changed (UTC); null until the first update. Set by the SERVER in TaskService.UpdateAsync.
    /// </summary>
    public DateTime? UpdatedAt { get; set; }

    /// <summary>
    /// Session 19 (slide 14: "never trust a user id supplied by the client"): who created the task. It is copied from the
    /// authenticated identity (the token) in TaskService.CreateAsync and is NOT part of any request DTO.
    /// Deliberately a plain column without a foreign key: a second foreign key from Tasks to Users would give SQL Server two
    /// cascade paths, and an audit field should not block deleting a user.
    /// </summary>
    public int? CreatedByUserId { get; set; }

    public int? UserId { get; set; }
    public User? User { get; set; }

    /// <summary>
    /// Concurrency token (Session 12, slide 21). SQL Server changes this value automatically on every UPDATE of the row.
    /// EF Core adds "WHERE Id = @id AND RowVersion = @original" to updates; if 0 rows match, someone else
    /// changed the row first and EF Core throws DbUpdateConcurrencyException.
    /// </summary>
    public byte[] RowVersion { get; set; } = [];
}
