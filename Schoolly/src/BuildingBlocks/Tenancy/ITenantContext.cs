namespace Schoolly.BuildingBlocks.Tenancy;

/// <summary>
/// Per-request tenant and branch context.
/// Maps directly to PostgreSQL transaction settings:
/// app.school_id, app.user_id, and app.campus_scope ("all" or comma-separated UUIDs).
/// Fails closed when missing.
/// </summary>
public interface ITenantContext
{
    Guid? SchoolId { get; }
    Guid? UserId { get; }
    bool AllCampuses { get; }
    IReadOnlyList<Guid> CampusIds { get; }
    bool IsResolved { get; }

    /// <summary>
    /// Returns the value to pass to set_config('app.campus_scope', value, true).
    /// Returns empty string when unresolved so RLS hides all branch rows (fail closed).
    /// </summary>
    string CampusScopeValue { get; }
}
