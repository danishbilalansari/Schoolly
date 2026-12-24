using Schoolly.BuildingBlocks.Auth;

namespace Schoolly.Analytics.Domain;

public sealed record ReportDefinition(string Key, string RequiredPermission, bool BranchScoped);

/// <summary>
/// Ensures report builder queries and AI retrieval respect the exact same permissions
/// and branch scopes as API screens (ENGINEERING-STANDARDS.md §8.8).
/// </summary>
public static class ReportAccessGuard
{
    public static AccessDecision AuthorizeReport(
        ReportDefinition report,
        IAccessDecisionService accessDecision,
        IReadOnlyCollection<EffectivePermission> grants,
        IReadOnlySet<string>? denyOverrides = null) =>
        accessDecision.Evaluate(report.RequiredPermission, grants, denyOverrides);

    public static IReadOnlyList<T> FilterByBranchScope<T>(
        IEnumerable<T> items,
        Func<T, Guid?> campusSelector,
        bool allCampuses,
        IReadOnlySet<Guid> allowedCampusIds)
    {
        if (allCampuses)
        {
            return items.ToList();
        }

        return items
            .Where(item =>
            {
                var campusId = campusSelector(item);
                return campusId.HasValue && allowedCampusIds.Contains(campusId.Value);
            })
            .ToList();
    }
}
