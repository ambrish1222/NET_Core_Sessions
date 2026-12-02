using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using TaskMaster.Api.Data;
using TaskMaster.Api.DTOs;
using TaskMaster.Api.Models;

namespace TaskMaster.Api.Services;

/// <summary>
/// The read side of the API. It uses TaskDbContext directly: for read-only queries that join and project,
/// a generic "repository" would only get in the way. Writes still go through ITaskRepository.
///
/// Rules used everywhere (slides 8, 15, 18):
///   - AsNoTracking: we never modify what we read here
///   - filter with Where BEFORE ToListAsync, so SQL Server does the filtering
///   - project with Select, so only the needed columns travel
///   - paginate with an ORDER BY first, then Skip/Take, then ToListAsync
/// </summary>
public class TaskQueryService : ITaskQueryService
{
    private const int MaxPageSize = 50;     // slide 13: always validate pageSize

    private readonly TaskDbContext _db;

    public TaskQueryService(TaskDbContext db)
    {
        _db = db;
    }

    // Reused inside Select(): EF Core reads the expression and builds the SELECT list from it.
    private static readonly Expression<Func<TaskItem, TaskSummaryDto>> ToSummary = t => new TaskSummaryDto(
        t.Id,
        t.Title,
        t.Status.ToString(),
        t.Category != null ? t.Category.Name : "Uncategorized");   // becomes COALESCE(...) in SQL

    private static readonly Expression<Func<TaskItem, TaskBriefDto>> ToBrief = t => new TaskBriefDto(
        t.Id,
        t.Title,
        t.Status.ToString());

    // ------------------------------------------------------------------
    // Homework (slides 13-14, 27): filter + sort + paginate + project
    // ------------------------------------------------------------------
    public async Task<PagedResult<TaskResponse>> GetPagedAsync(TaskListQuery query, CancellationToken cancellationToken)
    {
        // Never trust paging input from the client.
        var page = Math.Max(1, query.PageNumber);
        var size = Math.Clamp(query.PageSize, 1, MaxPageSize);

        IQueryable<TaskItem> tasks = _db.Tasks.AsNoTracking();

        // Filters are added only when the client sent them. Nothing runs yet: this is still just a query description.
        if (query.Status.HasValue)
        {
            var status = query.Status.Value;
            tasks = tasks.Where(t => t.Status == status);
        }

        if (query.Priority.HasValue)
        {
            var priority = query.Priority.Value;
            tasks = tasks.Where(t => t.Priority == priority);
        }

        // Count BEFORE Skip/Take, using the same filters (one extra COUNT query).
        var totalCount = await tasks.CountAsync(cancellationToken);

        // Skip/Take need a stable ORDER BY. ThenBy(Id) breaks ties so the same row never appears on two pages.
        IOrderedQueryable<TaskItem> ordered = query.SortBy == TaskSortBy.DueDate
            ? (query.Descending ? tasks.OrderByDescending(t => t.DueDate) : tasks.OrderBy(t => t.DueDate)).ThenBy(t => t.Id)
            : (query.Descending ? tasks.OrderByDescending(t => t.Id) : tasks.OrderBy(t => t.Id));

        var items = await ordered
            .Skip((page - 1) * size)       // OFFSET
            .Take(size)                    // FETCH NEXT
            .Select(TaskMapping.ToResponseExpression)
            .ToListAsync(cancellationToken);

        var totalPages = (int)Math.Ceiling(totalCount / (double)size);
        return new PagedResult<TaskResponse>(items, page, size, totalCount, totalPages);
    }

    // ------------------------------------------------------------------
    // Exercise 2 (slides 9, 10, 12, 14, 24)
    // ------------------------------------------------------------------
    public async Task<List<TaskResponse>> GetPendingAsync(CancellationToken cancellationToken)
    {
        return await _db.Tasks
            .AsNoTracking()
            .Where(t => t.Status == TaskItemStatus.Pending)
            .Select(TaskMapping.ToResponseExpression)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<TaskResponse>> GetHighPriorityAsync(CancellationToken cancellationToken)
    {
        return await _db.Tasks
            .AsNoTracking()
            .Where(t => t.Priority == TaskPriority.High)
            .Select(TaskMapping.ToResponseExpression)
            .ToListAsync(cancellationToken);
    }

    // Slide 9: two Where calls are combined into one WHERE ... AND ... in SQL.
    public async Task<List<TaskResponse>> GetPendingHighPriorityAsync(CancellationToken cancellationToken)
    {
        return await _db.Tasks
            .Where(t => t.Status == TaskItemStatus.Pending)
            .Where(t => t.Priority == TaskPriority.High)
            .AsNoTracking()
            .Select(TaskMapping.ToResponseExpression)
            .ToListAsync(cancellationToken);
    }

    // Slide 10. SQL Server puts NULL DueDates first when sorting ascending.
    public async Task<List<TaskResponse>> GetSortedByDueDateAsync(CancellationToken cancellationToken)
    {
        return await _db.Tasks
            .AsNoTracking()
            .OrderBy(t => t.DueDate)
            .ThenBy(t => t.Priority)
            .Select(TaskMapping.ToResponseExpression)
            .ToListAsync(cancellationToken);
    }

    // "Return only Id + Title + Status": the SQL SELECT lists just those three columns.
    public async Task<List<TaskBriefDto>> GetBriefAsync(CancellationToken cancellationToken)
    {
        return await _db.Tasks
            .AsNoTracking()
            .OrderBy(t => t.Id)
            .Select(ToBrief)
            .ToListAsync(cancellationToken);
    }

    // "Return the first page of 10 tasks" (slide 14 with pageNumber = 1, pageSize = 10)
    public async Task<List<TaskBriefDto>> GetFirstPageAsync(CancellationToken cancellationToken)
    {
        const int pageNumber = 1;
        const int pageSize = 10;

        return await _db.Tasks
            .AsNoTracking()
            .OrderBy(t => t.Id)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .Select(ToBrief)
            .ToListAsync(cancellationToken);
    }

    // "Combine filtering + sorting + projection + pagination"
    public async Task<List<TaskBriefDto>> GetCombinedAsync(int pageNumber, CancellationToken cancellationToken)
    {
        const int pageSize = 10;
        var page = Math.Max(1, pageNumber);

        return await _db.Tasks
            .AsNoTracking()
            .Where(t => t.Status == TaskItemStatus.Pending)          // filter
            .OrderBy(t => t.DueDate).ThenBy(t => t.Id)               // sort
            .Skip((page - 1) * pageSize).Take(pageSize)              // paginate
            .Select(ToBrief)                                         // project
            .ToListAsync(cancellationToken);
    }

    // ------------------------------------------------------------------
    // Exercise sheet, Exercise 2: Include (A) versus projection (B). Same result, different SQL.
    // ------------------------------------------------------------------

    // Approach A: Include loads the WHOLE Task row and the WHOLE Category row, then we map in memory.
    // Use it when you need the full entity graph. For a read-only list it fetches more than needed.
    public async Task<List<TaskSummaryDto>> GetEagerLoadedSummariesAsync(CancellationToken cancellationToken)
    {
        var tasks = await _db.Tasks
            .AsNoTracking()
            .Include(t => t.Category)                         // LEFT JOIN Categories
            .Where(t => t.Status != TaskItemStatus.Completed)
            .ToListAsync(cancellationToken);

        return tasks
            .Select(t => new TaskSummaryDto(t.Id, t.Title, t.Status.ToString(), t.Category?.Name ?? "Uncategorized"))
            .ToList();
    }

    // Approach B: projection. SQL selects only Id, Title, Status and the category name.
    public async Task<List<TaskSummaryDto>> GetSummariesAsync(CancellationToken cancellationToken)
    {
        return await _db.Tasks
            .AsNoTracking()
            .Where(t => t.Status != TaskItemStatus.Completed)
            .Select(ToSummary)
            .ToListAsync(cancellationToken);
    }

    // Exercise sheet, Exercise 3
    public async Task<PagedResult<TaskSummaryDto>> GetPagedSummariesAsync(int pageNumber, int pageSize, CancellationToken cancellationToken)
    {
        var page = Math.Max(1, pageNumber);
        var size = Math.Clamp(pageSize, 1, MaxPageSize);

        var query = _db.Tasks
            .AsNoTracking()
            .OrderByDescending(t => t.CreatedAt)
            .ThenByDescending(t => t.Id);        // tie-breaker: many rows can share a CreatedAt

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .Skip((page - 1) * size)
            .Take(size)
            .Select(ToSummary)
            .ToListAsync(cancellationToken);

        var totalPages = (int)Math.Ceiling(totalCount / (double)size);
        return new PagedResult<TaskSummaryDto>(items, page, size, totalCount, totalPages);
    }

    // ------------------------------------------------------------------
    // Slide 19: N+1
    // ------------------------------------------------------------------
    public async Task<List<UserTaskCountDto>> GetUserTaskCountsAsync(bool naive, CancellationToken cancellationToken)
    {
        if (naive)
        {
            // BAD: 1 query for the users + 1 more query for EVERY user. With 100 users that is 101 round trips.
            // Watch the console: you will see one SELECT COUNT per user.
            var users = await _db.Users.AsNoTracking().OrderBy(u => u.Id).ToListAsync(cancellationToken);

            var result = new List<UserTaskCountDto>();
            foreach (var user in users)
            {
                var count = await _db.Tasks.CountAsync(t => t.UserId == user.Id, cancellationToken);
                result.Add(new UserTaskCountDto(user.Name, count));
            }
            return result;
        }

        // GOOD: one query. SQL Server counts the tasks of every user in the same statement.
        return await _db.Users
            .AsNoTracking()
            .OrderBy(u => u.Id)
            .Select(u => new UserTaskCountDto(u.Name, u.Tasks.Count))
            .ToListAsync(cancellationToken);
    }
}
