using TaskMaster.Api.Application.DTOs;
using TaskMaster.Api.Application.Interfaces;
using TaskMaster.Api.Application.Mapping;
using TaskMaster.Api.Domain.Entities;

namespace TaskMaster.Api.Application.Services;

public class UserService : IUserService
{
    private readonly IUserRepository _users;
    private readonly ITaskRepository _tasks;
    private readonly IUnitOfWork _unitOfWork;

    public UserService(IUserRepository users, ITaskRepository tasks, IUnitOfWork unitOfWork)
    {
        _users = users;
        _tasks = tasks;
        _unitOfWork = unitOfWork;
    }

    public async Task<UserResponse> CreateAsync(CreateUserRequest request, CancellationToken cancellationToken)
    {
        var user = new User { Name = request.Name.Trim() };
        await _users.AddAsync(user, cancellationToken);
        return Map(user);
    }

    public async Task<UserResponse?> GetByIdAsync(int id, CancellationToken cancellationToken)
    {
        var user = await _users.GetByIdWithTasksAsync(id, cancellationToken);
        return user is null ? null : Map(user);
    }

    // Slides 18-19: two related changes that must succeed together.
    //   1. move the tasks of user A to user B     2. delete user A
    // Each repository call saves on its own, so without the transaction a failure between them would leave
    // the tasks moved but user A still there.
    public async Task<TransferTasksResponse?> TransferTasksAndDeleteUserAsync(
        int fromUserId, int toUserId, bool simulateFailure, CancellationToken cancellationToken)
    {
        if (fromUserId == toUserId)
            throw new ArgumentException("The source and target users must be different.");

        if (!await _users.ExistsAsync(fromUserId, cancellationToken) ||
            !await _users.ExistsAsync(toUserId, cancellationToken))
            return null;

        var moved = await _unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var count = await _tasks.ReassignTasksAsync(fromUserId, toUserId, token);

            // Teaching hook (Exercise: "force an error between the two operations"): the rollback undoes step 1.
            if (simulateFailure)
                throw new InvalidOperationException("Simulated failure between the two operations.");

            await _users.DeleteAsync(fromUserId, token);
            return count;
        }, cancellationToken);

        return new TransferTasksResponse(fromUserId, toUserId, moved);
    }

    private static UserResponse Map(User user)
    {
        return new UserResponse
        {
            Id = user.Id,
            Name = user.Name,
            Tasks = user.Tasks.OrderBy(t => t.Id).Select(TaskMapping.ToResponse).ToList()
        };
    }
}
