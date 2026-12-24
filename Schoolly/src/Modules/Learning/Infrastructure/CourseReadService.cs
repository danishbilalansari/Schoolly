using Npgsql;
using Schoolly.BuildingBlocks.Tenancy;

namespace Schoolly.Learning.Infrastructure;

public sealed record CourseSummaryDto(
    Guid Id,
    Guid AssignmentId,
    string Title);

/// <summary>
/// Reads LMS courses under the non-bypass school_app role with PostgreSQL RLS.
/// </summary>
public sealed class CourseReadService(ITenantContext tenantContext)
{
    public async Task<IReadOnlyList<CourseSummaryDto>> ListCoursesAsync(
        NpgsqlConnection connection,
        int limit = 100,
        CancellationToken cancellationToken = default)
    {
        if (!tenantContext.IsResolved) return [];
        limit = Math.Clamp(limit, 1, 200);

        await using var tx = await connection.BeginTransactionAsync(cancellationToken);
        await using (var setRole = new NpgsqlCommand("SET LOCAL ROLE school_app;", connection, tx))
            await setRole.ExecuteNonQueryAsync(cancellationToken);

        await using (var setCtx = new NpgsqlCommand(
            "SELECT set_config('app.school_id', @schoolId, true), " +
            "set_config('app.user_id', @userId, true), " +
            "set_config('app.campus_scope', @campusScope, true);", connection, tx))
        {
            setCtx.Parameters.AddWithValue("schoolId", tenantContext.SchoolId!.Value.ToString());
            setCtx.Parameters.AddWithValue("userId", tenantContext.UserId!.Value.ToString());
            setCtx.Parameters.AddWithValue("campusScope", tenantContext.CampusScopeValue);
            await setCtx.ExecuteNonQueryAsync(cancellationToken);
        }

        var results = new List<CourseSummaryDto>();
        await using (var cmd = new NpgsqlCommand(
            "SELECT id, assignment_id, title FROM app.courses ORDER BY title LIMIT @limit;",
            connection, tx))
        {
            cmd.Parameters.AddWithValue("limit", limit);
            await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                results.Add(new CourseSummaryDto(
                    reader.GetGuid(0),
                    reader.GetGuid(1),
                    reader.GetString(2)));
            }
        }

        await tx.CommitAsync(cancellationToken);
        return results;
    }
}
