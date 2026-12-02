namespace TaskMaster.Api.Models;

/// <summary>Slide 4. The "one" side: User.Id is the principal key, TaskItem.UserId points at it.</summary>
public class User
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;

    // Collection navigation property: one user has many tasks.
    public ICollection<TaskItem> Tasks { get; set; } = new List<TaskItem>();
}
