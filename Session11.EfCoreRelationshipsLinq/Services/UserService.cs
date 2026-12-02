using Microsoft.EntityFrameworkCore;
using TaskMaster.Api.Data;
using TaskMaster.Api.DTOs;
using TaskMaster.Api.Models;

namespace TaskMaster.Api.Services;

/// <summary>
/// Users and their tasks: Exercise 1 (Include) and Exercise 3 (transaction).
///
/// This service uses TaskDbContext directly. A transaction belongs to ONE DbContext, so the two operations
/// must share it. (A real project might hide this behind a "unit of work"; that is a later topic.)
/// </summary>
public class UserService : IUserService
{
    private readonly TaskDbContext _db;

    public UserService(TaskDbContext db)
    {
        _db = db;
    }

    // Slide 7: Include loads each user's tasks in the SAME query (one SQL statement with a LEFT JOIN).
    public async Task<IReadOnlyList<UserResponse>> GetAllWithTasksAsync(CancellationToken cancellationToken)
    {
        var users = await _db.Users
            .Include(u => u.Tasks)
            .AsNoTracking()
            .OrderBy(u => u.Id)
            .ToListAsync(cancellationToken);

        return users.Select(MapUser).ToList();
    }

    public async Task<UserResponse?> GetByIdWithTasksAsync(int id, CancellationToken cancellationToken)
    {
        var user = await _db.Users
            .Include(u => u.Tasks)
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == id, cancellationToken);

        return user is null ? null : MapUser(user);
    }

    public async Task<UserResponse> CreateAsync(CreateUserRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
            throw new ArgumentException("Name is required.");

        var user = new User { Name = request.Name.Trim() };
        _db.Users.Add(user);
        await _db.SaveChangesAsync(cancellationToken);

        return MapUser(user);
    }

    // ------------------------------------------------------------------
    // Exercise 3 (slides 16-17, 25): two related changes in ONE transaction.
    //   Operation 1: move every task of user A to user B      (SaveChanges #1)
    //   Operation 2: delete user A                            (SaveChanges #2)
    // Each SaveChanges is atomic on its own, but without the transaction a crash between them would leave
    // the tasks moved and user A still present. With the transaction it is all or nothing.
    // ------------------------------------------------------------------
    public async Task<TransferTasksResponse?> TransferTasksAndDeleteUserAsync(
        int fromUserId, int toUserId, bool simulateFailure, CancellationToken cancellationToken)
    {
        if (fromUserId == toUserId)
            throw new ArgumentException("The source and target users must be different.");

        var fromExists = await _db.Users.AnyAsync(u => u.Id == fromUserId, cancellationToken);
        var toExists = await _db.Users.AnyAsync(u => u.Id == toUserId, cancellationToken);
        if (!fromExists || !toExists)
            return null;

        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            // Operation 1. These tasks are loaded WITH tracking on purpose: we change them and save.
            var tasks = await _db.Tasks
                .Where(t => t.UserId == fromUserId)
                .ToListAsync(cancellationToken);

            foreach (var task in tasks)
            {
                task.UserId = toUserId;
            }
            await _db.SaveChangesAsync(cancellationToken);

            // The teaching hook: fail BETWEEN the two operations. The catch block rolls operation 1 back.
            if (simulateFailure)
                throw new InvalidOperationException("Simulated failure between the two operations.");

            // Operation 2
            var user = await _db.Users.FirstAsync(u => u.Id == fromUserId, cancellationToken);
            _db.Users.Remove(user);
            await _db.SaveChangesAsync(cancellationToken);

            await transaction.CommitAsync(cancellationToken);
            return new TransferTasksResponse(fromUserId, toUserId, tasks.Count);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;      // let the exception middleware report it
        }
    }

    private static UserResponse MapUser(User user)
    {
        return new UserResponse
        {
            Id = user.Id,
            Name = user.Name,
            Tasks = user.Tasks.OrderBy(t => t.Id).Select(TaskMapping.ToResponse).ToList()
        };
    }
}
