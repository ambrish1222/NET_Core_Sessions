using TaskMaster.Api.DTOs;

namespace TaskMaster.Api.Services;

public interface IUserService
{
    Task<IReadOnlyList<UserResponse>> GetAllWithTasksAsync(CancellationToken cancellationToken);
    Task<UserResponse?> GetByIdWithTasksAsync(int id, CancellationToken cancellationToken);
    Task<UserResponse> CreateAsync(CreateUserRequest request, CancellationToken cancellationToken);

    /// <returns>null if either user does not exist.</returns>
    Task<TransferTasksResponse?> TransferTasksAndDeleteUserAsync(
        int fromUserId, int toUserId, bool simulateFailure, CancellationToken cancellationToken);
}
