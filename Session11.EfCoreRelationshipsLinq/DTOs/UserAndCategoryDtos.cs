using System.ComponentModel.DataAnnotations;

namespace TaskMaster.Api.DTOs;

/// <summary>
/// A user with their tasks (slide 7). We return a DTO, not the User entity: with Include() EF Core links
/// User.Tasks and Task.User to each other, and serialising that loop to JSON throws a cycle error.
/// </summary>
public class UserResponse
{
    public int Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public IReadOnlyList<TaskResponse> Tasks { get; init; } = Array.Empty<TaskResponse>();
}

public class CreateUserRequest
{
    [StringLength(100)]
    public string Name { get; init; } = string.Empty;
}

public record TransferTasksResponse(int FromUserId, int ToUserId, int MovedTasks);

public record CategoryResponse(int Id, string Name, string? Description, int TaskCount);

public class CreateCategoryRequest
{
    [StringLength(100)]
    public string Name { get; init; } = string.Empty;

    [StringLength(300)]
    public string? Description { get; init; }
}
