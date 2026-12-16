using System.ComponentModel.DataAnnotations;
using TaskMaster.Api.Domain.Enums;

namespace TaskMaster.Api.Application.DTOs;

// Session 17 (slides 9-10): DTOs ARE the API contract. Request DTO = what the client may send; response DTO = what the
// API returns. The entity (TaskItem) is never exposed: it has navigation properties and fields clients must not see.
// The /// comments and the validation attributes below end up in the OpenAPI document and therefore in Swagger UI:
//   [Required] -> "required",  [MaxLength(200)] -> maxLength 200,  <example> -> the example value,  enums -> their names.

/// <summary>Body of <c>POST /api/tasks</c>.</summary>
public class CreateTaskRequest
{
    /// <summary>What has to be done. Required, at most 200 characters.</summary>
    /// <example>Write the Session 17 Postman collection</example>
    [Required]
    [MaxLength(200)]
    public string Title { get; set; } = string.Empty;

    /// <summary>Optional longer text. At most 2000 characters.</summary>
    /// <example>Cover authentication, authorization and the error contract.</example>
    [MaxLength(2000)]
    public string? Description { get; set; }

    /// <summary>Low, Medium (the default) or High.</summary>
    /// <example>High</example>
    [EnumDataType(typeof(TaskPriority))]
    public TaskPriority Priority { get; set; } = TaskPriority.Medium;

    /// <summary>Optional deadline (UTC). It may not be in the past.</summary>
    /// <example>2030-01-31T17:00:00Z</example>
    public DateTime? DueDate { get; set; }

    /// <summary>Optional owner. Default: the caller. An unknown id is a 400: the request body points at something that does not exist.</summary>
    /// <example>2</example>
    [Range(1, int.MaxValue)]
    public int? UserId { get; set; }
}

/// <summary>Body of <c>PUT /api/tasks/{id}</c>. PUT replaces, so send every field you want to keep.</summary>
public class UpdateTaskRequest
{
    /// <summary>What has to be done. Required, at most 200 characters.</summary>
    /// <example>Write the Session 17 Postman collection (done)</example>
    [Required]
    [MaxLength(200)]
    public string Title { get; set; } = string.Empty;

    /// <summary>Optional longer text. At most 2000 characters.</summary>
    /// <example>Cover authentication, authorization and the error contract.</example>
    [MaxLength(2000)]
    public string? Description { get; set; }

    /// <summary>Low, Medium or High.</summary>
    /// <example>Medium</example>
    [EnumDataType(typeof(TaskPriority))]
    public TaskPriority Priority { get; set; } = TaskPriority.Medium;

    /// <summary>Pending, InProgress or Completed. A Completed task cannot go back to Pending.</summary>
    /// <example>InProgress</example>
    [EnumDataType(typeof(TaskItemStatus))]
    public TaskItemStatus Status { get; set; } = TaskItemStatus.Pending;

    /// <summary>Optional deadline (UTC).</summary>
    /// <example>2030-02-15T17:00:00Z</example>
    public DateTime? DueDate { get; set; }

    /// <summary>Optional owner. Changing it needs the <c>tasks.update.any</c> permission.</summary>
    /// <example>2</example>
    [Range(1, int.MaxValue)]
    public int? UserId { get; set; }

    /// <summary>
    /// Optional. JSON shows it as a base64 string. If you send the value from your last GET and the row has changed
    /// since, the update is refused with 409 instead of silently overwriting someone else's work.
    /// If you omit it, the last write wins (the check only covers the few milliseconds inside this request).
    /// </summary>
    /// <example>AAAAAAAAB9E=</example>
    public byte[]? RowVersion { get; set; }
}

/// <summary>A task as the API returns it.</summary>
public class TaskResponse
{
    /// <summary>Task id.</summary>
    /// <example>5</example>
    public int Id { get; init; }

    /// <summary>What has to be done.</summary>
    /// <example>Write the Session 17 Postman collection</example>
    public string Title { get; init; } = string.Empty;

    /// <summary>Pending, InProgress or Completed.</summary>
    /// <example>Pending</example>
    public string Status { get; init; } = string.Empty;

    /// <summary>Low, Medium or High.</summary>
    /// <example>High</example>
    public string Priority { get; init; } = string.Empty;

    /// <summary>Longer text, or null.</summary>
    /// <example>Cover authentication, authorization and the error contract.</example>
    public string? Description { get; init; }

    /// <summary>Deadline (UTC), or null.</summary>
    /// <example>2030-01-31T17:00:00Z</example>
    public DateTime? DueDate { get; init; }

    /// <summary>When the task was created (UTC).</summary>
    /// <example>2030-01-01T09:30:00Z</example>
    public DateTime CreatedAt { get; init; }

    /// <summary>When the task was last changed (UTC), or null if it never was.</summary>
    /// <example>2030-01-20T09:30:00Z</example>
    public DateTime? UpdatedAt { get; init; }

    /// <summary>Id of the user who created the task (taken from the token, never from the request), or null for older rows.</summary>
    /// <example>2</example>
    public int? CreatedByUserId { get; init; }

    /// <summary>Owner of the task, or null.</summary>
    /// <example>2</example>
    public int? UserId { get; init; }

    /// <summary>Opaque version of the row (base64). Send it back in PUT to detect concurrent changes.</summary>
    /// <example>AAAAAAAAB9E=</example>
    public byte[] RowVersion { get; init; } = [];
}

/// <summary>Sort column for <c>GET /api/tasks</c>.</summary>
public enum TaskSortBy
{
    Id,
    DueDate
}

/// <summary>Query string of <c>GET /api/tasks</c>: <c>?status=Pending&amp;sortBy=DueDate&amp;pageNumber=1&amp;pageSize=10</c></summary>
public class TaskListQuery
{
    /// <summary>Only tasks with this status. Leave out for all.</summary>
    /// <example>Pending</example>
    public TaskItemStatus? Status { get; set; }

    /// <summary>Id (default) or DueDate.</summary>
    /// <example>DueDate</example>
    public TaskSortBy SortBy { get; set; } = TaskSortBy.Id;

    /// <summary>Sort from high to low.</summary>
    /// <example>false</example>
    public bool Descending { get; set; }

    /// <summary>1-based page number.</summary>
    /// <example>1</example>
    // [Range] (Session 14, slide 18): out-of-range input is rejected with 400 before our code runs.
    [Range(1, int.MaxValue)]
    public int PageNumber { get; set; } = 1;

    /// <summary>Items per page, 1 to 50.</summary>
    /// <example>10</example>
    [Range(1, 50)]
    public int PageSize { get; set; } = 10;
}

/// <summary>One page of a list.</summary>
/// <param name="Items">The items of this page.</param>
/// <param name="PageNumber">This page (1-based).</param>
/// <param name="PageSize">Items per page.</param>
/// <param name="TotalCount">Items in all pages.</param>
/// <param name="TotalPages">Number of pages.</param>
public record PagedResult<T>(
    IReadOnlyList<T> Items,
    int PageNumber,
    int PageSize,
    int TotalCount,
    int TotalPages);
