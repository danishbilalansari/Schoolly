using Schoolly.BuildingBlocks.Auth;

namespace Schoolly.Api.Auth;

/// <summary>
/// Enforces PermissionMetadata on endpoints using IAccessDecisionService (deny by default).
/// Reads granted permissions from the "perm" claim in format "{code}:{scope}" (e.g. "students.profile.view:branch").
/// </summary>
public sealed class PermissionEnforcementFilter(IAccessDecisionService accessDecision) : IEndpointFilter
{
    public const string PermissionClaimType = "perm";
    public const string DenyClaimType = "perm_deny";

    public ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var metadata = context.HttpContext.GetEndpoint()?.Metadata.GetMetadata<PermissionMetadata>();
        if (metadata is null)
        {
            return next(context);
        }

        if (context.HttpContext.User.Identity?.IsAuthenticated != true)
        {
            return ValueTask.FromResult<object?>(Results.Unauthorized());
        }

        var grants = context.HttpContext.User.FindAll(PermissionClaimType)
            .Select(c => ParseGrant(c.Value))
            .Where(g => g is not null)
            .Select(g => g!)
            .ToList();

        var denies = context.HttpContext.User.FindAll(DenyClaimType)
            .Select(c => c.Value)
            .ToHashSet(StringComparer.Ordinal);

        var decision = accessDecision.Evaluate(metadata.Permission, grants, denies);
        if (!decision.Allowed)
        {
            return ValueTask.FromResult<object?>(Results.Problem(
                title: "Forbidden",
                detail: $"Access denied ({decision.ReasonCode}).",
                statusCode: StatusCodes.Status403Forbidden));
        }

        return next(context);
    }

    private static EffectivePermission? ParseGrant(string value)
    {
        var parts = value.Split(':', 2);
        if (parts.Length != 2)
        {
            return null;
        }

        return Enum.TryParse<AccessScope>(parts[1], ignoreCase: true, out var scope)
            ? new EffectivePermission(parts[0], scope)
            : null;
    }
}
