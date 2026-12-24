using Schoolly.Analytics.Domain;
using Schoolly.BuildingBlocks.Auth;

namespace Schoolly.UnitTests;

public class AnalyticsTests
{
    [Fact]
    public void Report_access_guard_denies_without_permission_and_filters_by_branch()
    {
        var decisionService = new AccessDecisionService();
        var def = new ReportDefinition("fee_collection", Permissions.FeesInvoicesView, BranchScoped: true);

        Assert.False(ReportAccessGuard.AuthorizeReport(def, decisionService, []).Allowed);

        var grants = new[] { new EffectivePermission(Permissions.FeesInvoicesView, AccessScope.Branch) };
        Assert.True(ReportAccessGuard.AuthorizeReport(def, decisionService, grants).Allowed);

        var b1 = Guid.NewGuid();
        var b2 = Guid.NewGuid();
        var rows = new (string Name, Guid? CampusId)[] { ("Row1", b1), ("Row2", b2) };

        var filtered = ReportAccessGuard.FilterByBranchScope(
            rows, r => r.CampusId, allCampuses: false, new HashSet<Guid> { b1 });

        Assert.Single(filtered);
        Assert.Equal("Row1", filtered[0].Name);
    }
}
