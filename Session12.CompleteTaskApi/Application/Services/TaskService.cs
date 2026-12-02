using TaskMaster.Api.Application.DTOs;
using TaskMaster.Api.Application.Interfaces;
using TaskMaster.Api.Application.Mapping;
using TaskMaster.Api.Domain.Entities;
using TaskMaster.Api.Domain.Enums;

namespace TaskMaster.Api.Application.Services;

/// <summary>
/// Slides 10-12. Application logic: receive DTOs, validate rules, load entities, map, call repositories.
/// No HTTP concepts (no IActionResult, no status codes) and no EF Core.
/// </summary>
public class TaskService : ITaskService
{
    private readonly ITaskRepository _tasks;
    private readonly IUserRepository _users;

    public TaskService(ITaskRepository tasks, IUserRepository users)
    {
        _tasks = tasks;
        _users = users;
    }

    public Task<PagedResult<TaskResponse>> GetAllAsync(TaskListQuery query, CancellationToken cancellationToken)
    {
        return _tasks.GetPagedAsync(query, cancellationToken);
    }

    public async Task<TaskResponse?> GetByIdAsync(int id, CancellationToken cancellationToken)
    {
        var task = await _tasks.GetByIdAsync(id, cancellationToken);
        return task is null ? null : TaskMapping.ToResponse(task);
    }

    public async Task<IReadOnlyList<TaskResponse>?> GetByUserAsync(int userId, CancellationToken cancellationToken)
    {
        // The user is part of the URL (/api/users/5/tasks). If it does not exist, THAT resource is missing: 404.
        if (!await _users.ExistsAsync(userId, cancellationToken))
            return null;

        return await _tasks.GetByUserAsync(userId, cancellationToken);
    }

    // Slide 11
    public async Task<TaskResponse> CreateAsync(CreateTaskRequest request, CancellationToken cancellationToken)
    {
        if (request.DueDate.HasValue && request.DueDate.Value < DateTime.UtcNow)
            throw new ArgumentException("Due date cannot be in the past.");

        await EnsureUserExistsAsync(request.UserId, cancellationToken);

        var task = new TaskItem
        {
            Title = request.Title.Trim(),
            Status = TaskItemStatus.Pending,        // server-controlled: every new task starts Pending
            Priority = request.Priority,
            DueDate = request.DueDate,
            CreatedAt = DateTime.UtcNow,
            UserId = request.UserId
        };

        await _tasks.AddAsync(task, cancellationToken);
        return TaskMapping.ToResponse(task);        // task.Id was filled in by SQL Server (IDENTITY)
    }

    // Slide 12
    public async Task<bool> UpdateAsync(int id, UpdateTaskRequest request, CancellationToken cancellationToken)
    {
        var task = await _tasks.GetByIdAsync(id, cancellationToken);
        if (task is null) return false;

        if (task.Status == TaskItemStatus.Completed && request.Status == TaskItemStatus.Pending)
            throw new ArgumentException("A completed task cannot be moved back to Pending.");

        await EnsureUserExistsAsync(request.UserId, cancellationToken);

        task.Title = request.Title.Trim();
        task.Status = request.Status;
        task.Priority = request.Priority;
        task.DueDate = request.DueDate;
        task.UserId = request.UserId;

        // The version the client last saw (slide 21). If it is stale, the repository throws a conflict.
        if (request.RowVersion is { Length: > 0 })
            task.RowVersion = request.RowVersion;

        return await _tasks.UpdateAsync(task, cancellationToken);
    }

    public Task<bool> DeleteAsync(int id, CancellationToken cancellationToken)
    {
        return _tasks.DeleteAsync(id, cancellationToken);
    }

    // A UserId inside a request BODY that points at nothing is the caller's mistake: 400 Bad Request.
    private async Task EnsureUserExistsAsync(int? userId, CancellationToken cancellationToken)
    {
        if (userId.HasValue && !await _users.ExistsAsync(userId.Value, cancellationToken))
            throw new ArgumentException($"User {userId.Value} does not exist.");
    }
}
