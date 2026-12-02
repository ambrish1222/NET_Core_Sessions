using TaskMaster.Api.DTOs;

namespace TaskMaster.Api.Services;

/// <summary>Read-only queries. Every method here is a LINQ query that EF Core turns into one SQL statement.</summary>
public interface ITaskQueryService
{
    // Homework (slide 27): paginated + filtered + sorted + projected GET /api/tasks
    Task<PagedResult<TaskResponse>> GetPagedAsync(TaskListQuery query, CancellationToken cancellationToken);

    // Exercise 2 (slide 24)
    Task<List<TaskResponse>> GetPendingAsync(CancellationToken cancellationToken);
    Task<List<TaskResponse>> GetHighPriorityAsync(CancellationToken cancellationToken);
    Task<List<TaskResponse>> GetPendingHighPriorityAsync(CancellationToken cancellationToken);
    Task<List<TaskResponse>> GetSortedByDueDateAsync(CancellationToken cancellationToken);
    Task<List<TaskBriefDto>> GetBriefAsync(CancellationToken cancellationToken);
    Task<List<TaskBriefDto>> GetFirstPageAsync(CancellationToken cancellationToken);
    Task<List<TaskBriefDto>> GetCombinedAsync(int pageNumber, CancellationToken cancellationToken);

    // Exercise sheet, Exercises 2 and 3
    Task<List<TaskSummaryDto>> GetEagerLoadedSummariesAsync(CancellationToken cancellationToken);
    Task<List<TaskSummaryDto>> GetSummariesAsync(CancellationToken cancellationToken);
    Task<PagedResult<TaskSummaryDto>> GetPagedSummariesAsync(int pageNumber, int pageSize, CancellationToken cancellationToken);

    // Slide 19: N+1 on purpose, then fixed
    Task<List<UserTaskCountDto>> GetUserTaskCountsAsync(bool naive, CancellationToken cancellationToken);
}
