using TaskMaster.Api.DTOs;

namespace TaskMaster.Api.Services;

/// <summary>
/// Write side and single-task reads. The list endpoint (filter, sort, paginate) moved to ITaskQueryService.
/// </summary>
public interface ITaskService
{
    Task<TaskResponse?> GetByIdAsync(int id, CancellationToken cancellationToken);

    Task<TaskResponse> CreateAsync(CreateTaskRequest request, CancellationToken cancellationToken);

    /// <returns>true if updated; false if the task does not exist.</returns>
    Task<bool> UpdateAsync(int id, UpdateTaskRequest request, CancellationToken cancellationToken);

    /// <returns>true if deleted; false if the task does not exist.</returns>
    Task<bool> DeleteAsync(int id, CancellationToken cancellationToken);
}
