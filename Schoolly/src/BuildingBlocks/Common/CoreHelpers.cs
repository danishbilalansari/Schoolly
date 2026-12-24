namespace Schoolly.BuildingBlocks.Common;

public interface IClock
{
    DateTimeOffset UtcNow { get; }
}

public sealed class SystemClock : IClock
{
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
}

/// <summary>
/// Builds tenant-prefixed cache keys so cached values can never collide across schools or branches.
/// </summary>
public static class TenantCacheKeyBuilder
{
    public static string ForSchool(Guid schoolId, string area, string key) =>
        $"school:{schoolId}:{area}:{key}";

    public static string ForBranch(Guid schoolId, Guid campusId, string area, string key) =>
        $"school:{schoolId}:campus:{campusId}:{area}:{key}";
}

/// <summary>
/// Masks sensitive personal identifiers (CNIC/B-form, phone numbers) by default for logs and UI lists.
/// </summary>
public static class FieldMasking
{
    public static string MaskIdentifier(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;
        var trimmed = value.Trim();
        if (trimmed.Length <= 4) return new string('*', trimmed.Length);
        return $"{new string('*', trimmed.Length - 4)}{trimmed[^4..]}";
    }
}
