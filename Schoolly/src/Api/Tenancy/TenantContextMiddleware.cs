using System.Security.Claims;
using Schoolly.BuildingBlocks.Tenancy;

namespace Schoolly.Api.Tenancy;

/// <summary>
/// Resolves per-request TenantContext strictly from validated authenticated claims.
/// Never reads school_id or campus_scope from headers, query string, or request body.
/// Fails closed if required claims are absent or malformed.
/// </summary>
public sealed class TenantContextMiddleware(RequestDelegate next)
{
    public const string SchoolIdClaim = "school_id";
    public const string AllCampusesClaim = "all_campuses";
    public const string CampusIdClaim = "campus_id";

    public async Task InvokeAsync(HttpContext context, TenantContext tenantContext)
    {
        tenantContext.Clear();

        if (context.User.Identity?.IsAuthenticated == true)
        {
            var schoolIdValue = context.User.FindFirstValue(SchoolIdClaim);
            var userIdValue = context.User.FindFirstValue(ClaimTypes.NameIdentifier)
                              ?? context.User.FindFirstValue("sub");

            if (Guid.TryParse(schoolIdValue, out var schoolId) &&
                Guid.TryParse(userIdValue, out var userId))
            {
                var allCampuses = bool.TryParse(
                    context.User.FindFirstValue(AllCampusesClaim), out var all) && all;

                var campusIds = context.User.FindAll(CampusIdClaim)
                    .Select(c => Guid.TryParse(c.Value, out var id) ? id : (Guid?)null)
                    .Where(id => id.HasValue)
                    .Select(id => id!.Value);

                tenantContext.Set(schoolId, userId, allCampuses, campusIds);
            }
        }

        await next(context);
    }
}
