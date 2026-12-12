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
    private readonly IPasswordHasher _hasher;
    private readonly ILogger<UserService> _logger;

    public UserService(
        IUserRepository users, ITaskRepository tasks, IUnitOfWork unitOfWork, IPasswordHasher hasher, ILogger<UserService> logger)
    {
        _users = users;
        _tasks = tasks;
        _unitOfWork = unitOfWork;
        _hasher = hasher;
        _logger = logger;
    }

    public async Task<UserResponse> CreateAsync(CreateUserRequest request, CancellationToken cancellationToken)
    {
        var username = request.Username.Trim();
        if (await _users.GetByUsernameAsync(username, cancellationToken) is not null)
            throw new ArgumentException($"The username '{username}' is already taken.");

        var user = new User
        {
            Name = request.Name.Trim(),
            Username = username,
            PasswordHash = _hasher.Hash(request.Password),     // only the hash is stored
            Role = request.Role
        };
        await _users.AddAsync(user, cancellationToken);
        _logger.LogInformation("User {UserId} created with role {Role}", user.Id, user.Role);   // never the password or its hash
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

        _logger.LogInformation(
            "Moved {MovedTasks} tasks from user {FromUserId} to user {ToUserId} and deleted the source user",
            moved, fromUserId, toUserId);

        return new TransferTasksResponse(fromUserId, toUserId, moved);
    }

    private static UserResponse Map(User user)
    {
        return new UserResponse
        {
            Id = user.Id,
            Name = user.Name,
            Username = user.Username,
            Role = user.Role.ToString(),
            Tasks = user.Tasks.OrderBy(t => t.Id).Select(TaskMapping.ToResponse).ToList()
        };
    }
}
