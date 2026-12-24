using Schoolly.BuildingBlocks.Auth;

namespace Schoolly.UnitTests;

public class AccessDecisionTests
{
    private readonly AccessDecisionService _service = new();

    [Fact]
    public void Unknown_permission_is_denied()
    {
        var result = _service.Evaluate("not.a.real.permission", []);

        Assert.False(result.Allowed);
        Assert.Equal("unknown_permission", result.ReasonCode);
    }

    [Fact]
    public void Missing_grant_is_denied_by_default()
    {
        var permission = Permissions.All.First();

        var result = _service.Evaluate(permission, []);

        Assert.False(result.Allowed);
        Assert.Equal("missing_permission", result.ReasonCode);
    }

    [Fact]
    public void Deny_override_wins_over_role_grant()
    {
        var permission = Permissions.All.First();
        var grants = new[] { new EffectivePermission(permission, AccessScope.School) };
        var denies = new HashSet<string>(StringComparer.Ordinal) { permission };

        var result = _service.Evaluate(permission, grants, denies);

        Assert.False(result.Allowed);
        Assert.Equal("denied_by_override", result.ReasonCode);
    }

    [Fact]
    public void Multiple_grants_resolve_to_widest_scope()
    {
        var permission = Permissions.All.First();
        var grants = new[]
        {
            new EffectivePermission(permission, AccessScope.Section),
            new EffectivePermission(permission, AccessScope.Branch),
        };

        var result = _service.Evaluate(permission, grants);

        Assert.True(result.Allowed);
        Assert.Equal(AccessScope.Branch, result.EffectiveScope);
    }
}
