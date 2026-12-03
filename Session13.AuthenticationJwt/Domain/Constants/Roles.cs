namespace TaskMaster.Api.Domain.Constants;

/// <summary>
/// Role names as constants, so [Authorize(Roles = Roles.Admin)] cannot be mistyped.
/// They must match the UserRole enum names, because the token carries UserRole.ToString().
/// </summary>
public static class Roles
{
    public const string Admin = "Admin";
    public const string Manager = "Manager";
    public const string User = "User";
}

/// <summary>Named authorization policies (slide 17: "policies can express more precise requirements than roles").</summary>
public static class Policies
{
    public const string AdminOnly = "AdminOnly";
}
