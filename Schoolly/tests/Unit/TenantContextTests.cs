using Schoolly.BuildingBlocks.Tenancy;

namespace Schoolly.UnitTests;

public class TenantContextTests
{
    [Fact]
    public void Unresolved_context_fails_closed()
    {
        var context = new TenantContext();

        Assert.False(context.IsResolved);
        Assert.Equal(string.Empty, context.CampusScopeValue);
    }

    [Fact]
    public void All_campuses_returns_all_scope()
    {
        var context = new TenantContext();
        context.Set(Guid.NewGuid(), Guid.NewGuid(), allCampuses: true);

        Assert.True(context.IsResolved);
        Assert.Equal("all", context.CampusScopeValue);
    }

    [Fact]
    public void Specific_campuses_returns_deduplicated_csv()
    {
        var campus1 = Guid.NewGuid();
        var campus2 = Guid.NewGuid();
        var context = new TenantContext();

        context.Set(Guid.NewGuid(), Guid.NewGuid(), allCampuses: false, [campus1, campus2, campus1]);

        Assert.True(context.IsResolved);
        Assert.Equal($"{campus1},{campus2}", context.CampusScopeValue);
    }

    [Fact]
    public void No_assigned_campuses_fails_closed()
    {
        var context = new TenantContext();
        context.Set(Guid.NewGuid(), Guid.NewGuid(), allCampuses: false, []);

        Assert.True(context.IsResolved);
        Assert.Equal(string.Empty, context.CampusScopeValue);
    }
}
