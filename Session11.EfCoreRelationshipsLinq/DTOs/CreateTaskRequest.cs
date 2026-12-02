using System.ComponentModel.DataAnnotations;
using TaskMaster.Api.Models;

namespace TaskMaster.Api.DTOs;

/// <summary>POST /api/tasks. Id and Status are server-controlled, so they are not here.</summary>
public class CreateTaskRequest
{
    [StringLength(100)]
    public string Title { get; init; } = string.Empty;

    [StringLength(500)]
    public string? Description { get; init; }

    [EnumDataType(typeof(TaskPriority))]
    public TaskPriority Priority { get; init; } = TaskPriority.Medium;

    public DateTime? DueDate { get; init; }

    /// <summary>Optional owner. An id that does not exist is rejected by SQL Server's foreign key (HTTP 409).</summary>
    public int? UserId { get; init; }

    public int? CategoryId { get; init; }
}
