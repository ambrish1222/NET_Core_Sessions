namespace TaskMaster.Api.Models;

/// <summary>Exercise 1 (exercise sheet): one Category contains many tasks.</summary>
public class Category
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }

    public ICollection<TaskItem> Tasks { get; set; } = new List<TaskItem>();
}
