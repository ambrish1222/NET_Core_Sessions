using System.ComponentModel.DataAnnotations;
using TaskMaster.Api.Domain.Enums;

namespace TaskMaster.Api.Application.DTOs;

/// <summary>Body of <c>POST /api/users</c> (Admin only). Creates a user who can log in.</summary>
public class CreateUserRequest
{
    /// <summary>Display name.</summary>
    /// <example>Kavya Rao</example>
    [Required]
    [MaxLength(100)]
    public string Name { get; set; } = string.Empty;

    // Letters, digits, dot, underscore, hyphen only: no spaces, no quotes, no markup (slide 18: validate input).
    /// <summary>Login name, 3 to 50 characters: letters, digits, '.', '_' and '-'. Must be unique.</summary>
    /// <example>kavya</example>
    [Required]
    [StringLength(50, MinimumLength = 3)]
    [RegularExpression(@"^[A-Za-z0-9._-]+$", ErrorMessage = "Username may contain only letters, digits, '.', '_' and '-'.")]
    public string Username { get; set; } = string.Empty;

    /// <summary>At least 8 characters. Stored as a hash, never returned.</summary>
    /// <example>Chang3-This-Now</example>
    [Required]
    [MinLength(8)]
    [MaxLength(100)]
    public string Password { get; set; } = string.Empty;

    /// <summary>User (the default), Manager or Admin.</summary>
    /// <example>User</example>
    [EnumDataType(typeof(UserRole))]
    public UserRole Role { get; set; } = UserRole.User;
}

/// <summary>A user. Never contains the password or its hash.</summary>
public class UserResponse
{
    /// <summary>User id.</summary>
    /// <example>2</example>
    public int Id { get; init; }

    /// <summary>Display name.</summary>
    /// <example>Rohan Mehta</example>
    public string Name { get; init; } = string.Empty;

    /// <summary>Login name.</summary>
    /// <example>rohan</example>
    public string Username { get; init; } = string.Empty;

    /// <summary>User, Manager or Admin.</summary>
    /// <example>Manager</example>
    public string Role { get; init; } = string.Empty;

    /// <summary>The user's tasks (empty when the endpoint does not load them).</summary>
    public IReadOnlyList<TaskResponse> Tasks { get; init; } = Array.Empty<TaskResponse>();
}

/// <summary>Result of the transfer-and-delete transaction.</summary>
/// <param name="FromUserId">The user who was deleted.</param>
/// <param name="ToUserId">The user who received the tasks.</param>
/// <param name="MovedTasks">How many tasks moved.</param>
public record TransferTasksResponse(int FromUserId, int ToUserId, int MovedTasks);
