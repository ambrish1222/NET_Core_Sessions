using TaskMaster.Api.Domain.Enums;

namespace TaskMaster.Api.Domain.Entities;

public class User
{
    public int Id { get; set; }

    /// <summary>Display name (shown in the token as the "name" claim).</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Login name. Unique.</summary>
    public string Username { get; set; } = string.Empty;

    /// <summary>
    /// A salted, slow hash of the password, never the password itself (slide 20: never store or log passwords).
    /// Format: PBKDF2$SHA256$iterations$salt$hash
    /// </summary>
    public string PasswordHash { get; set; } = string.Empty;

    public UserRole Role { get; set; } = UserRole.User;

    public ICollection<TaskItem> Tasks { get; set; } = new List<TaskItem>();
}
