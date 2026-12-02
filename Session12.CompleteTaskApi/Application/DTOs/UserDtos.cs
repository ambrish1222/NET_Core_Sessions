using System.ComponentModel.DataAnnotations;

namespace TaskMaster.Api.Application.DTOs;

public class CreateUserRequest
{
    [Required]
    [MaxLength(100)]
    public string Name { get; set; } = string.Empty;
}

/// <summary>A user with their tasks. A DTO, because serialising User -> Tasks -> User entities would loop.</summary>
public class UserResponse
{
    public int Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public IReadOnlyList<TaskResponse> Tasks { get; init; } = Array.Empty<TaskResponse>();
}

public record TransferTasksResponse(int FromUserId, int ToUserId, int MovedTasks);
