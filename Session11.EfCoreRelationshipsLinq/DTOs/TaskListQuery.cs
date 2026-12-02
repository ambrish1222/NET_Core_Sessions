using TaskMaster.Api.Models;

namespace TaskMaster.Api.DTOs;

public enum TaskSortBy
{
    Id,
    DueDate
}

/// <summary>
/// Query-string options for GET /api/tasks (homework, slide 27).
/// Example: /api/tasks?status=Pending&amp;sortBy=DueDate&amp;pageNumber=2&amp;pageSize=10
/// </summary>
public class TaskListQuery
{
    public TaskItemStatus? Status { get; set; }
    public TaskPriority? Priority { get; set; }
    public TaskSortBy SortBy { get; set; } = TaskSortBy.Id;
    public bool Descending { get; set; }
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}
