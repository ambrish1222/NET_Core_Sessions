using System.ComponentModel.DataAnnotations;
using TaskMaster.Api.Domain.Enums;

namespace TaskMaster.Api.Application.DTOs;

/// <summary>Slide 17. POST /api/tasks. DTOs define the API contract; the entity is never exposed.</summary>
public class CreateTaskRequest
{
    [Required]
    [MaxLength(200)]
    public string Title { get; set; } = string.Empty;

    [EnumDataType(typeof(TaskPriority))]
    public TaskPriority Priority { get; set; } = TaskPriority.Medium;

    public DateTime? DueDate { get; set; }

    /// <summary>Optional owner. An unknown id is a 400: the request body points at something that does not exist.</summary>
    [Range(1, int.MaxValue)]
    public int? UserId { get; set; }
}

/// <summary>PUT /api/tasks/{id}. Send back the rowVersion you received from GET to turn on the concurrency check.</summary>
public class UpdateTaskRequest
{
    [Required]
    [MaxLength(200)]
    public string Title { get; set; } = string.Empty;

    [EnumDataType(typeof(TaskPriority))]
    public TaskPriority Priority { get; set; } = TaskPriority.Medium;

    [EnumDataType(typeof(TaskItemStatus))]
    public TaskItemStatus Status { get; set; } = TaskItemStatus.Pending;

    public DateTime? DueDate { get; set; }

    [Range(1, int.MaxValue)]
    public int? UserId { get; set; }

    /// <summary>
    /// Optional. JSON shows it as a base64 string. If you send the value from your last GET and the row has changed
    /// since, the update is refused with 409 instead of silently overwriting someone else's work.
    /// If you omit it, the last write wins (the check only covers the few milliseconds inside this request).
    /// </summary>
    public byte[]? RowVersion { get; set; }
}

public class TaskResponse
{
    public int Id { get; init; }
    public string Title { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public string Priority { get; init; } = string.Empty;
    public DateTime? DueDate { get; init; }
    public DateTime CreatedAt { get; init; }
    public int? UserId { get; init; }
    public byte[] RowVersion { get; init; } = [];
}

public enum TaskSortBy
{
    Id,
    DueDate
}

/// <summary>Session 11 Exercise 3: GET /api/tasks?status=Pending&amp;sortBy=DueDate&amp;pageNumber=1&amp;pageSize=10</summary>
public class TaskListQuery
{
    public TaskItemStatus? Status { get; set; }
    public TaskSortBy SortBy { get; set; } = TaskSortBy.Id;
    public bool Descending { get; set; }

    // [Range] (slide 18): out-of-range input is rejected with 400 before our code runs.
    [Range(1, int.MaxValue)]
    public int PageNumber { get; set; } = 1;

    [Range(1, 50)]
    public int PageSize { get; set; } = 10;
}

public record PagedResult<T>(
    IReadOnlyList<T> Items,
    int PageNumber,
    int PageSize,
    int TotalCount,
    int TotalPages);
