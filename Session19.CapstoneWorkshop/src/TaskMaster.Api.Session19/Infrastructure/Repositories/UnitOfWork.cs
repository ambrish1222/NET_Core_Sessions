using Microsoft.EntityFrameworkCore;
using TaskMaster.Api.Application.Interfaces;
using TaskMaster.Api.Infrastructure.Data;

namespace TaskMaster.Api.Infrastructure.Repositories;

/// <summary>Session 11, slide 19, written once. All repositories share the same scoped DbContext, so they share the transaction.</summary>
public class UnitOfWork : IUnitOfWork
{
    private readonly TaskDbContext _db;

    public UnitOfWork(TaskDbContext db)
    {
        _db = db;
    }

    public async Task<T> ExecuteInTransactionAsync<T>(
        Func<CancellationToken, Task<T>> work, CancellationToken cancellationToken)
    {
        // Session 16 (slide 21: "database connection resilience"). With EnableRetryOnFailure, EF Core refuses to run a
        // transaction that it started itself, because after a transient error it could not know how much was already done.
        // The rule: put the WHOLE transaction inside an execution strategy, so a retry starts it again from the beginning.
        var strategy = _db.Database.CreateExecutionStrategy();

        return await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
            try
            {
                var result = await work(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                return result;
            }
            catch
            {
                await transaction.RollbackAsync(cancellationToken);
                throw;
            }
        });
    }
}
