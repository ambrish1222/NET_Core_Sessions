using TaskMaster.Api.Application.DTOs;
using TaskMaster.Api.Domain.Entities;

namespace TaskMaster.Api.Application.Interfaces;

/// <summary>
/// Persistence contract (Session 10). It returns data and booleans, never IActionResult or HTTP status codes.
/// The interface lives in Application and the implementation in Infrastructure: the service depends on the
/// abstraction, and only Infrastructure knows about EF Core.
/// </summary>
public interface ITaskRepository
{
    Task<IReadOnlyList<TaskItem>> GetAllAsync(CancellationToken cancellationToken);
    Task<TaskItem?> GetByIdAsync(int id, CancellationToken cancellationToken);

    // Read-optimised queries project straight to the response (Session 11, slide 26).
    Task<PagedResult<TaskResponse>> GetPagedAsync(TaskListQuery query, CancellationToken cancellationToken);
    Task<IReadOnlyList<TaskResponse>> GetByUserAsync(int userId, CancellationToken cancellationToken);

    Task AddAsync(TaskItem task, CancellationToken cancellationToken);

    /// <returns>false if the task no longer exists. Throws ConcurrencyConflictException if the row version is stale.</returns>
    Task<bool> UpdateAsync(TaskItem task, CancellationToken cancellationToken);

    Task<bool> DeleteAsync(int id, CancellationToken cancellationToken);

    /// <summary>Moves every task of one user to another and saves. Returns how many were moved.</summary>
    Task<int> ReassignTasksAsync(int fromUserId, int toUserId, CancellationToken cancellationToken);
}

public interface IUserRepository
{
    Task<bool> ExistsAsync(int id, CancellationToken cancellationToken);
    Task<User?> GetByIdWithTasksAsync(int id, CancellationToken cancellationToken);

    /// <summary>Used by login. Not tracked: we only read it.</summary>
    Task<User?> GetByUsernameAsync(string username, CancellationToken cancellationToken);
    Task AddAsync(User user, CancellationToken cancellationToken);
    Task<bool> DeleteAsync(int id, CancellationToken cancellationToken);
}

/// <summary>
/// Runs several repository calls as one all-or-nothing unit (Session 11, slides 18-19). Keeps BeginTransaction/Commit/Rollback
/// out of the service, so the service stays free of EF Core.
/// </summary>
public interface IUnitOfWork
{
    Task<T> ExecuteInTransactionAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken cancellationToken);
}
