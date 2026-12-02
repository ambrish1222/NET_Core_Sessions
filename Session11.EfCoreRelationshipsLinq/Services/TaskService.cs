using TaskMaster.Api.DTOs;
using TaskMaster.Api.Models;
using TaskMaster.Api.Repositories;

namespace TaskMaster.Api.Services;

/// <summary>Application rules for creating, changing and deleting tasks. No HTTP concepts here.</summary>
public class TaskService : ITaskService
{
    private readonly ITaskRepository _repository;

    public TaskService(ITaskRepository repository)
    {
        _repository = repository;
    }

    public async Task<TaskResponse?> GetByIdAsync(int id, CancellationToken cancellationToken)
    {
        var task = await _repository.GetByIdAsync(id, cancellationToken);
        return task is null ? null : TaskMapping.ToResponse(task);
    }

    public async Task<TaskResponse> CreateAsync(CreateTaskRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Title))
            throw new ArgumentException("Title is required.");

        if (request.DueDate.HasValue && request.DueDate.Value < DateTime.UtcNow)
            throw new ArgumentException("Due date cannot be in the past.");

        var task = new TaskItem
        {
            Title = request.Title.Trim(),
            Description = request.Description?.Trim(),
            Priority = request.Priority,
            Status = TaskItemStatus.Pending,
            DueDate = request.DueDate,
            CreatedAt = DateTime.UtcNow,
            UserId = request.UserId,
            CategoryId = request.CategoryId
        };

        await _repository.AddAsync(task, cancellationToken);
        return TaskMapping.ToResponse(task);
    }

    public async Task<bool> UpdateAsync(int id, UpdateTaskRequest request, CancellationToken cancellationToken)
    {
        var existing = await _repository.GetByIdAsync(id, cancellationToken);
        if (existing is null) return false;

        if (string.IsNullOrWhiteSpace(request.Title))
            throw new ArgumentException("Title is required.");

        if (existing.Status == TaskItemStatus.Completed && request.Status == TaskItemStatus.Pending)
            throw new ArgumentException("A completed task cannot be moved back to Pending.");

        existing.Title = request.Title.Trim();
        existing.Description = request.Description?.Trim();
        existing.Priority = request.Priority;
        existing.Status = request.Status;
        existing.DueDate = request.DueDate;
        existing.UserId = request.UserId;
        existing.CategoryId = request.CategoryId;

        return await _repository.UpdateAsync(existing, cancellationToken);
    }

    public async Task<bool> DeleteAsync(int id, CancellationToken cancellationToken)
    {
        return await _repository.DeleteAsync(id, cancellationToken);
    }
}
