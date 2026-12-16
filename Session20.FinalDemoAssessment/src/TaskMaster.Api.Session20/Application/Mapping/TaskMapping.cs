using System.Linq.Expressions;
using TaskMaster.Api.Application.DTOs;
using TaskMaster.Api.Domain.Entities;

namespace TaskMaster.Api.Application.Mapping;

/// <summary>
/// The single place that turns a TaskItem into a TaskResponse.
/// The expression is used inside Select() so EF Core fetches only these columns (Session 11, slide 26: "project directly").
/// The compiled version maps entities that are already in memory.
/// </summary>
public static class TaskMapping
{
    public static readonly Expression<Func<TaskItem, TaskResponse>> ToResponseExpression = t => new TaskResponse
    {
        Id = t.Id,
        Title = t.Title,
        Status = t.Status.ToString(),
        Priority = t.Priority.ToString(),
        DueDate = t.DueDate,
        Description = t.Description,
        CreatedAt = t.CreatedAt,
        UpdatedAt = t.UpdatedAt,
        CreatedByUserId = t.CreatedByUserId,
        UserId = t.UserId,
        RowVersion = t.RowVersion
    };

    private static readonly Func<TaskItem, TaskResponse> Compiled = ToResponseExpression.Compile();

    public static TaskResponse ToResponse(TaskItem task) => Compiled(task);
}
