using Microsoft.EntityFrameworkCore;
using TaskMaster.Api.Application.DTOs;
using TaskMaster.Api.Application.Interfaces;
using TaskMaster.Api.Application.Mapping;
using TaskMaster.Api.Domain.Entities;
using TaskMaster.Api.Domain.Exceptions;
using TaskMaster.Api.Infrastructure.Data;

namespace TaskMaster.Api.Infrastructure.Repositories;

/// <summary>Slides 7-9. The only class (with UserRepository) that talks to TaskDbContext about tasks.</summary>
public class TaskRepository : ITaskRepository
{
    private readonly TaskDbContext _db;

    public TaskRepository(TaskDbContext db)
    {
        _db = db;
    }

    // Slide 8
    public async Task<IReadOnlyList<TaskItem>> GetAllAsync(CancellationToken cancellationToken)
    {
        return await _db.Tasks
            .AsNoTracking()
            .OrderBy(t => t.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task<TaskItem?> GetByIdAsync(int id, CancellationToken cancellationToken)
    {
        return await _db.Tasks
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.Id == id, cancellationToken);
    }

    // Exercise 3 (slide 26): filter + sort + paginate + project, read-only so AsNoTracking.
    public async Task<PagedResult<TaskResponse>> GetPagedAsync(TaskListQuery query, CancellationToken cancellationToken)
    {
        var page = Math.Max(1, query.PageNumber);
        var size = Math.Clamp(query.PageSize, 1, 50);

        IQueryable<TaskItem> tasks = _db.Tasks.AsNoTracking();

        if (query.Status.HasValue)
        {
            var status = query.Status.Value;
            tasks = tasks.Where(t => t.Status == status);
        }

        var totalCount = await tasks.CountAsync(cancellationToken);

        // Skip/Take need a stable ORDER BY; ThenBy(Id) breaks ties so a row never shows on two pages.
        IOrderedQueryable<TaskItem> ordered = query.SortBy == TaskSortBy.DueDate
            ? (query.Descending ? tasks.OrderByDescending(t => t.DueDate) : tasks.OrderBy(t => t.DueDate)).ThenBy(t => t.Id)
            : (query.Descending ? tasks.OrderByDescending(t => t.Id) : tasks.OrderBy(t => t.Id));

        var items = await ordered
            .Skip((page - 1) * size)
            .Take(size)
            .Select(TaskMapping.ToResponseExpression)
            .ToListAsync(cancellationToken);

        var totalPages = (int)Math.Ceiling(totalCount / (double)size);
        return new PagedResult<TaskResponse>(items, page, size, totalCount, totalPages);
    }

    // Exercise 2 (slide 25): GET tasks for a user
    public async Task<IReadOnlyList<TaskResponse>> GetByUserAsync(int userId, CancellationToken cancellationToken)
    {
        return await _db.Tasks
            .AsNoTracking()
            .Where(t => t.UserId == userId)
            .OrderBy(t => t.Id)
            .Select(TaskMapping.ToResponseExpression)
            .ToListAsync(cancellationToken);
    }

    // Slide 9. IDENTITY fills task.Id when SaveChangesAsync runs.
    public async Task AddAsync(TaskItem task, CancellationToken cancellationToken)
    {
        await _db.Tasks.AddAsync(task, cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);
    }

    // Load a TRACKED copy, change it, save. The row version the caller holds is set as the ORIGINAL value, so
    // EF Core generates:  UPDATE ... WHERE Id = @id AND RowVersion = @originalRowVersion
    public async Task<bool> UpdateAsync(TaskItem task, CancellationToken cancellationToken)
    {
        var existing = await _db.Tasks.FirstOrDefaultAsync(t => t.Id == task.Id, cancellationToken);
        if (existing is null)
            return false;

        existing.Title = task.Title;
        existing.Status = task.Status;
        existing.Priority = task.Priority;
        existing.DueDate = task.DueDate;
        existing.UserId = task.UserId;

        _db.Entry(existing).Property(t => t.RowVersion).OriginalValue = task.RowVersion;

        try
        {
            await _db.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateConcurrencyException ex)
        {
            // 0 rows matched: the row was changed (or deleted) by someone else since this client read it.
            throw new ConcurrencyConflictException(
                "The task was changed by someone else. Reload it and try again.", ex);
        }
    }

    public async Task<bool> DeleteAsync(int id, CancellationToken cancellationToken)
    {
        var task = await _db.Tasks.FirstOrDefaultAsync(t => t.Id == id, cancellationToken);
        if (task is null)
            return false;

        _db.Tasks.Remove(task);
        await _db.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<int> ReassignTasksAsync(int fromUserId, int toUserId, CancellationToken cancellationToken)
    {
        var tasks = await _db.Tasks
            .Where(t => t.UserId == fromUserId)
            .ToListAsync(cancellationToken);      // tracked on purpose: we modify and save them

        foreach (var task in tasks)
        {
            task.UserId = toUserId;
        }

        await _db.SaveChangesAsync(cancellationToken);
        return tasks.Count;
    }
}
