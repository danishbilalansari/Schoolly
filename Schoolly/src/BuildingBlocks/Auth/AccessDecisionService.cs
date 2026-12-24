namespace Schoolly.BuildingBlocks.Auth;

/// <summary>
/// Deny-by-default permission evaluator.
/// Deny overrides always win over role grants; multiple grants resolve to the widest scope.
/// </summary>
public sealed class AccessDecisionService : IAccessDecisionService
{
    public AccessDecision Evaluate(
        string permission,
        IReadOnlyCollection<EffectivePermission> grants,
        IReadOnlySet<string>? denyOverrides = null)
    {
        if (string.IsNullOrWhiteSpace(permission) || !Permissions.All.Contains(permission))
        {
            return AccessDecision.Deny("unknown_permission");
        }

        if (denyOverrides is not null && denyOverrides.Contains(permission))
        {
            return AccessDecision.Deny("denied_by_override");
        }

        EffectivePermission? best = null;
        foreach (var grant in grants)
        {
            if (!string.Equals(grant.Code, permission, StringComparison.Ordinal))
            {
                continue;
            }

            if (best is null || grant.Scope > best.Scope)
            {
                best = grant;
            }
        }

        return best is null
            ? AccessDecision.Deny("missing_permission")
            : AccessDecision.Allow(best.Scope);
    }
}
