namespace TaskMaster.Api.Domain.Constants;

/// <summary>Role names as constants. They must match the UserRole enum names, because the token carries UserRole.ToString().</summary>
public static class Roles
{
    public const string Admin = "Admin";
    public const string Manager = "Manager";
    public const string User = "User";
}

/// <summary>
/// Permissions (slide 9): fine-grained "what may be done", carried in the token as "permission" claims.
/// A role is a bundle of permissions; the bundles are configured in appsettings.json (Security:RolePermissions).
/// </summary>
public static class Permissions
{
    public const string ClaimType = "permission";

    public const string TasksDelete = "tasks.delete";
    public const string TasksUpdateAny = "tasks.update.any";
    public const string UsersManage = "users.manage";
}

/// <summary>Named, reusable authorization rules (slides 6-8, 10, Exercise 1). Controllers refer to them by name only.</summary>
public static class Policies
{
    public const string AdminOnly = "AdminOnly";
    public const string CanDeleteTask = "CanDeleteTask";
    public const string CanManageUsers = "CanManageUsers";
}

/// <summary>Names of the CORS policy and the rate-limiting policies.</summary>
public static class SecurityPolicyNames
{
    public const string Cors = "Frontend";
    public const string LoginRateLimit = "login";
}
