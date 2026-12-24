using Schoolly.BuildingBlocks.Auth;

namespace Schoolly.Api.Auth;

public sealed record PermissionMetadata(string Permission);

public static class PermissionExtensions
{
    /// <summary>
    /// Declares the required catalogue permission for an endpoint and attaches PermissionEnforcementFilter.
    /// Fails fast at startup if the permission code is not in the generated catalogue.
    /// </summary>
    public static RouteHandlerBuilder RequirePermission(this RouteHandlerBuilder builder, string permission)
    {
        if (!Permissions.All.Contains(permission))
        {
            throw new ArgumentException($"Permission '{permission}' is not in the generated catalogue.", nameof(permission));
        }

        builder.WithMetadata(new PermissionMetadata(permission));
        builder.AddEndpointFilter<PermissionEnforcementFilter>();
        return builder;
    }
}
