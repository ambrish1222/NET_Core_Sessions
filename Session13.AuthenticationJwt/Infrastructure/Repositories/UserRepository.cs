using Microsoft.EntityFrameworkCore;
using TaskMaster.Api.Application.Interfaces;
using TaskMaster.Api.Domain.Entities;
using TaskMaster.Api.Infrastructure.Data;

namespace TaskMaster.Api.Infrastructure.Repositories;

public class UserRepository : IUserRepository
{
    private readonly TaskDbContext _db;

    public UserRepository(TaskDbContext db)
    {
        _db = db;
    }

    public async Task<bool> ExistsAsync(int id, CancellationToken cancellationToken)
    {
        return await _db.Users.AnyAsync(u => u.Id == id, cancellationToken);
    }

    // Session 11, slide 7: Include loads the user's tasks in the same query.
    public async Task<User?> GetByIdWithTasksAsync(int id, CancellationToken cancellationToken)
    {
        return await _db.Users
            .Include(u => u.Tasks)
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == id, cancellationToken);
    }

    public async Task<User?> GetByUsernameAsync(string username, CancellationToken cancellationToken)
    {
        return await _db.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Username == username, cancellationToken);
    }

    public async Task AddAsync(User user, CancellationToken cancellationToken)
    {
        await _db.Users.AddAsync(user, cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<bool> DeleteAsync(int id, CancellationToken cancellationToken)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == id, cancellationToken);
        if (user is null)
            return false;

        _db.Users.Remove(user);
        await _db.SaveChangesAsync(cancellationToken);
        return true;
    }
}
