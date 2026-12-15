using TaskMaster.Api.Application.Interfaces;
using TaskMaster.Api.Domain.Enums;

namespace TaskMaster.Api.Infrastructure.Security;

/// <summary>
/// Role -> permissions, read from the "Security:RolePermissions" section of appsettings.json.
/// Changing that section changes what newly issued tokens carry, with NO code change and no change to any controller.
/// That is the flexibility slide 9 talks about. Existing tokens keep their old permissions until they expire.
/// </summary>
public class ConfigPermissionCatalog : IPermissionCatalog
{
    private readonly Dictionary<UserRole, string[]> _map = new();

    public ConfigPermissionCatalog(IDictionary<string, string[]>? configured)
    {
        if (configured is null) return;

        foreach (var (roleName, permissions) in configured)
        {
            if (Enum.TryParse<UserRole>(roleName, ignoreCase: true, out var role))
                _map[role] = permissions.Where(p => !string.IsNullOrWhiteSpace(p)).Distinct().ToArray();
        }
    }

    public IReadOnlyList<string> GetPermissions(UserRole role)
        => _map.TryGetValue(role, out var permissions) ? permissions : Array.Empty<string>();
}
