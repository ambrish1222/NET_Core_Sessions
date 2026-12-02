using System.ComponentModel.DataAnnotations;
using TaskMaster.Api.Models;

namespace TaskMaster.Api.DTOs;

/// <summary>PUT /api/tasks/{id}. The id comes from the route.</summary>
public class UpdateTaskRequest
{
    [StringLength(100)]
    public string Title { get; init; } = string.Empty;

    [StringLength(500)]
    public string? Description { get; init; }

    [EnumDataType(typeof(TaskPriority))]
    public TaskPriority Priority { get; init; } = TaskPriority.Medium;

    [EnumDataType(typeof(TaskItemStatus))]
    public TaskItemStatus Status { get; init; } = TaskItemStatus.Pending;

    public DateTime? DueDate { get; init; }

    public int? UserId { get; init; }

    public int? CategoryId { get; init; }
}
