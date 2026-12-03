using System.ComponentModel.DataAnnotations;
using TaskMaster.Api.Domain.Enums;

namespace TaskMaster.Api.Application.DTOs;

/// <summary>POST /api/users (Admin only). Creates a user who can log in.</summary>
public class CreateUserRequest
{
    [Required]
    [MaxLength(100)]
    public string Name { get; set; } = string.Empty;

    [Required]
    [MaxLength(50)]
    public string Username { get; set; } = string.Empty;

    [Required]
    [MinLength(8)]
    [MaxLength(100)]
    public string Password { get; set; } = string.Empty;

    [EnumDataType(typeof(UserRole))]
    public UserRole Role { get; set; } = UserRole.User;
}

/// <summary>Never contains the password or its hash.</summary>
public class UserResponse
{
    public int Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string Username { get; init; } = string.Empty;
    public string Role { get; init; } = string.Empty;
    public IReadOnlyList<TaskResponse> Tasks { get; init; } = Array.Empty<TaskResponse>();
}

public record TransferTasksResponse(int FromUserId, int ToUserId, int MovedTasks);
