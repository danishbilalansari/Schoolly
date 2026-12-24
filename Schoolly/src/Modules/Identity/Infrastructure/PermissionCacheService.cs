using System.Collections.Concurrent;

namespace Schoolly.Identity.Infrastructure;

/// <summary>
/// Tenant-prefixed, versioned effective-permissions cache keyed by school_id:user_id:permissions_version.
/// Bumping permissions_version automatically invalidates stale access entries.
/// </summary>
public sealed class PermissionCacheService
{
    private readonly ConcurrentDictionary<string, IReadOnlyList<string>> _store = new(StringComparer.Ordinal);

    private static string BuildKey(Guid schoolId, Guid userId, int permissionsVersion) =>
        $"school:{schoolId}:user:{userId}:perm_v:{permissionsVersion}";

    public IReadOnlyList<string>? Get(Guid schoolId, Guid userId, int permissionsVersion) =>
        _store.TryGetValue(BuildKey(schoolId, userId, permissionsVersion), out var perms) ? perms : null;

    public void Set(Guid schoolId, Guid userId, int permissionsVersion, IReadOnlyList<string> permissions) =>
        _store[BuildKey(schoolId, userId, permissionsVersion)] = permissions;

    public void InvalidateUser(Guid schoolId, Guid userId)
    {
        var prefix = $"school:{schoolId}:user:{userId}:";
        foreach (var key in _store.Keys.Where(k => k.StartsWith(prefix, StringComparison.Ordinal)))
        {
            _store.TryRemove(key, out _);
        }
    }
}
