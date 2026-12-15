using TaskMaster.Api.Application.DTOs;

namespace TaskMaster.Api.Application.Interfaces;

/// <summary>What the controller may ask for. Results are DTOs, bool or null, never IActionResult (Session 12).</summary>
public interface ITaskService
{
    Task<PagedResult<TaskResponse>> GetAllAsync(TaskListQuery query, CancellationToken cancellationToken);
    Task<TaskResponse?> GetByIdAsync(int id, CancellationToken cancellationToken);

    /// <returns>null if the user does not exist.</returns>
    Task<IReadOnlyList<TaskResponse>?> GetByUserAsync(int userId, CancellationToken cancellationToken);

    Task<TaskResponse> CreateAsync(CreateTaskRequest request, CancellationToken cancellationToken);
    Task<bool> UpdateAsync(int id, UpdateTaskRequest request, CancellationToken cancellationToken);
    Task<bool> DeleteAsync(int id, CancellationToken cancellationToken);
}

public interface IUserService
{
    Task<UserResponse> CreateAsync(CreateUserRequest request, CancellationToken cancellationToken);
    Task<UserResponse?> GetByIdAsync(int id, CancellationToken cancellationToken);

    /// <returns>null if either user does not exist.</returns>
    Task<TransferTasksResponse?> TransferTasksAndDeleteUserAsync(
        int fromUserId, int toUserId, bool simulateFailure, CancellationToken cancellationToken);
}
