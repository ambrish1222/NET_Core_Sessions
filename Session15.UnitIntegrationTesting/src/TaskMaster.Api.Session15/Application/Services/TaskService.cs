using TaskMaster.Api.Application.DTOs;
using TaskMaster.Api.Application.Interfaces;
using TaskMaster.Api.Application.Mapping;
using TaskMaster.Api.Domain.Entities;
using TaskMaster.Api.Domain.Constants;
using TaskMaster.Api.Domain.Enums;
using TaskMaster.Api.Domain.Exceptions;

namespace TaskMaster.Api.Application.Services;

/// <summary>
/// Slides 10-12. Application logic: receive DTOs, validate rules, load entities, map, call repositories.
/// No HTTP concepts (no IActionResult, no status codes) and no EF Core.
/// </summary>
public class TaskService : ITaskService
{
    private readonly ITaskRepository _tasks;
    private readonly IUserRepository _users;
    private readonly ICurrentUser _currentUser;

    public TaskService(ITaskRepository tasks, IUserRepository users, ICurrentUser currentUser)
    {
        _tasks = tasks;
        _users = users;
        _currentUser = currentUser;
    }

    // (Session 14) the rule asks for a PERMISSION, not a role. Which roles hold it is configuration, not code.
    // Holders of tasks.update.any may work with anyone's tasks; everyone else only with their own.
    private bool IsPrivileged => _currentUser.HasPermission(Permissions.TasksUpdateAny);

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
        // Session 15: defence in depth. [Required] on the DTO already rejects this with 400 at the controller, but the
        // service must not rely on its caller (a background job or a unit test calls it without model validation).
        if (string.IsNullOrWhiteSpace(request.Title))
            throw new ArgumentException("Title is required.");

        if (request.DueDate.HasValue && request.DueDate.Value < DateTime.UtcNow)
            throw new ArgumentException("Due date cannot be in the past.");

        // Whose task is it? The caller's own unless they say otherwise. Only holders of tasks.update.any may create for someone else.
        var ownerId = request.UserId ?? _currentUser.UserId;
        if (ownerId != _currentUser.UserId && !IsPrivileged)
            throw new ForbiddenException("You can only create tasks for yourself.");

        await EnsureUserExistsAsync(ownerId, cancellationToken);

        var task = new TaskItem
        {
            Title = request.Title.Trim(),
            Status = TaskItemStatus.Pending,        // server-controlled: every new task starts Pending
            Priority = request.Priority,
            DueDate = request.DueDate,
            CreatedAt = DateTime.UtcNow,
            UserId = ownerId
        };

        await _tasks.AddAsync(task, cancellationToken);
        return TaskMapping.ToResponse(task);        // task.Id was filled in by SQL Server (IDENTITY)
    }

    // Slide 12
    public async Task<bool> UpdateAsync(int id, UpdateTaskRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Title))
            throw new ArgumentException("Title is required.");

        var task = await _tasks.GetByIdAsync(id, cancellationToken);
        if (task is null) return false;

        // Authentication said WHO is calling; this decides whether THIS caller may change THIS task (403 if not).
        if (!IsPrivileged && task.UserId != _currentUser.UserId)
            throw new ForbiddenException("You can only change your own tasks.");

        if (!IsPrivileged && request.UserId.HasValue && request.UserId != task.UserId)
            throw new ForbiddenException("Only a user with the tasks.update.any permission can reassign a task.");

        if (task.Status == TaskItemStatus.Completed && request.Status == TaskItemStatus.Pending)
            throw new ArgumentException("A completed task cannot be moved back to Pending.");

        await EnsureUserExistsAsync(request.UserId, cancellationToken);

        task.Title = request.Title.Trim();
        task.Status = request.Status;
        task.Priority = request.Priority;
        task.DueDate = request.DueDate;
        if (IsPrivileged)
            task.UserId = request.UserId;           // a normal user keeps the current owner

        // The version the client last saw (Session 12, slide 21). If it is stale, the repository throws a conflict.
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
