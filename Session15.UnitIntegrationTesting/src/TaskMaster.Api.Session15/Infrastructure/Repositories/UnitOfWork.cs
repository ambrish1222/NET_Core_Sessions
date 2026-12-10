using TaskMaster.Api.Application.Interfaces;
using TaskMaster.Api.Infrastructure.Data;

namespace TaskMaster.Api.Infrastructure.Repositories;

/// <summary>Slide 19, written once. All repositories share the same scoped DbContext, so they share the transaction.</summary>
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
    }
}
