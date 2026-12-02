using System.Linq.Expressions;
using TaskMaster.Api.DTOs;
using TaskMaster.Api.Models;

namespace TaskMaster.Api.Services;

/// <summary>
/// One place that knows how a TaskItem becomes a TaskResponse.
///
/// ToResponseExpression is an EXPRESSION TREE: EF Core reads it and puts only these columns in the SELECT
/// (slide 12, projection). ToResponse is the same expression compiled to a normal method for objects
/// that are already in memory.
/// </summary>
public static class TaskMapping
{
    public static readonly Expression<Func<TaskItem, TaskResponse>> ToResponseExpression = t => new TaskResponse
    {
        Id = t.Id,
        Title = t.Title,
        Description = t.Description,
        Status = t.Status.ToString(),
        Priority = t.Priority.ToString(),
        DueDate = t.DueDate,
        CreatedAt = t.CreatedAt,
        UserId = t.UserId,
        CategoryId = t.CategoryId
    };

    private static readonly Func<TaskItem, TaskResponse> Compiled = ToResponseExpression.Compile();

    public static TaskResponse ToResponse(TaskItem task) => Compiled(task);
}
