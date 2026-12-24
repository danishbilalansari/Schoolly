namespace Schoolly.BuildingBlocks.Auth;

/// <summary>
/// Data reach scope ordered from widest to narrowest: school > branch > section > self.
/// Children is a separate relationship scope for guardians.
/// </summary>
public enum AccessScope
{
    Self = 1,
    Children = 2,
    Section = 3,
    Branch = 4,
    School = 5,
}

public sealed record EffectivePermission(string Code, AccessScope Scope);

public sealed record AccessDecision(
    bool Allowed,
    string ReasonCode,
    AccessScope? EffectiveScope = null,
    IReadOnlyList<string>? Obligations = null)
{
    public static AccessDecision Allow(AccessScope scope, IReadOnlyList<string>? obligations = null) =>
        new(true, "allowed", scope, obligations ?? []);

    public static AccessDecision Deny(string reasonCode) =>
        new(false, reasonCode);
}

public interface IAccessDecisionService
{
    AccessDecision Evaluate(
        string permission,
        IReadOnlyCollection<EffectivePermission> grants,
        IReadOnlySet<string>? denyOverrides = null);
}
