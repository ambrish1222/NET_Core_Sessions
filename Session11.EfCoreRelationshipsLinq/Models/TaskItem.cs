namespace TaskMaster.Api.Models;

/// <summary>
/// Slides 4-5. The "many" side of two one-to-many relationships:
///   User (1) -> Tasks (many)      via UserId     (slides 3-5, nullable: a task may be unassigned)
///   Category (1) -> Tasks (many)  via CategoryId (exercise sheet, Exercise 1)
/// A foreign key property (UserId) + a navigation property (User) together describe one relationship.
/// </summary>
public class TaskItem
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public TaskItemStatus Status { get; set; } = TaskItemStatus.Pending;
    public TaskPriority Priority { get; set; } = TaskPriority.Medium;
    public DateTime? DueDate { get; set; }
    public DateTime CreatedAt { get; set; }

    // Relationship 1: owner
    public int? UserId { get; set; }          // foreign key
    public User? User { get; set; }           // navigation property (null unless loaded with Include/Select)

    // Relationship 2: category
    public int? CategoryId { get; set; }
    public Category? Category { get; set; }
}
