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
    private readonly ILogger<TaskService> _logger;

    // Session 16 (slides 12-13): ILogger<T> comes from dependency injection. The T becomes the log "category",
    // so every entry says which class wrote it ("TaskMaster.Api.Application.Services.TaskService").
    public TaskService(ITaskRepository tasks, IUserRepository users, ICurrentUser currentUser, ILogger<TaskService> logger)
    {
        _tasks = tasks;
        _users = users;
        _currentUser = currentUser;
        _logger = logger;
    }

    // (Session 14) the rule asks for a PERMISSION, not a role. Which roles hold it is configuration, not code.
    // Holders of tasks.update.any may work with anyone's tasks; everyone else only with their own.
    private bool IsPrivileged => _currentUser.HasPermission(Permissions.TasksUpdateAny);

    public Task<PagedResult<TaskResponse>> GetAllAsync(TaskListQuery query, CancellationToken cancellationToken)
    {
        // Debug: developer-focused detail (slide 14). Off by default in production.
        _logger.LogDebug("Listing tasks: status {Status}, page {PageNumber}, page size {PageSize}",
            query.Status, query.PageNumber, query.PageSize);
        return _tasks.GetPagedAsync(query, cancellationToken);
    }

    public async Task<TaskResponse?> GetByIdAsync(int id, CancellationToken cancellationToken)
    {
        var task = await _tasks.GetByIdAsync(id, cancellationToken);
        if (task is null)
        {
            // Warning: an unusual condition worth seeing, but not a failure of ours (slide 14). The controller answers 404.
            _logger.LogWarning("Task {TaskId} was not found", id);
            return null;
        }

        return TaskMapping.ToResponse(task);
    }

    public async Task<IReadOnlyList<TaskResponse>?> GetByUserAsync(int userId, CancellationToken cancellationToken)
    {
        // The user is part of the URL (/api/users/5/tasks). If it does not exist, THAT resource is missing: 404.
        if (!await _users.ExistsAsync(userId, cancellationToken))
        {
            _logger.LogWarning("User {UserId} was not found when listing their tasks", userId);
            return null;
        }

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
            Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
            CreatedAt = DateTime.UtcNow,
            CreatedByUserId = _currentUser.UserId,  // from the token, never from the request (slide 14)
            UserId = ownerId
        };

        await _tasks.AddAsync(task, cancellationToken);

        // Information: a normal, significant event (slide 14). Ids only: the title is user content, and the
        // placeholders {TaskId} and {UserId} become searchable fields (slide 16), not text glued together.
        _logger.LogInformation("Task {TaskId} created for user {UserId}", task.Id, ownerId);
        return TaskMapping.ToResponse(task);        // task.Id was filled in by SQL Server (IDENTITY)
    }

    // Slide 12
    public async Task<bool> UpdateAsync(int id, UpdateTaskRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Title))
            throw new ArgumentException("Title is required.");

        var task = await _tasks.GetByIdAsync(id, cancellationToken);
        if (task is null)
        {
            _logger.LogWarning("Task {TaskId} was not found for update", id);
            return false;
        }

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
        task.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
        task.UpdatedAt = DateTime.UtcNow;           // server-controlled, like CreatedAt
        if (IsPrivileged)
            task.UserId = request.UserId;           // a normal user keeps the current owner

        // The version the client last saw (Session 12, slide 21). If it is stale, the repository throws a conflict.
        if (request.RowVersion is { Length: > 0 })
            task.RowVersion = request.RowVersion;

        var updated = await _tasks.UpdateAsync(task, cancellationToken);
        if (updated)
            _logger.LogInformation("Task {TaskId} updated by user {UserId}", id, _currentUser.UserId);
        else
            _logger.LogWarning("Task {TaskId} disappeared while it was being updated", id);

        return updated;
    }

    public async Task<bool> DeleteAsync(int id, CancellationToken cancellationToken)
    {
        var deleted = await _tasks.DeleteAsync(id, cancellationToken);
        if (deleted)
            _logger.LogInformation("Task {TaskId} deleted by user {UserId}", id, _currentUser.UserId);
        else
            _logger.LogWarning("Task {TaskId} was not found for deletion", id);

        return deleted;
    }

    // A UserId inside a request BODY that points at nothing is the caller's mistake: 400 Bad Request.
    private async Task EnsureUserExistsAsync(int? userId, CancellationToken cancellationToken)
    {
        if (userId.HasValue && !await _users.ExistsAsync(userId.Value, cancellationToken))
            throw new ArgumentException($"User {userId.Value} does not exist.");
    }
}
