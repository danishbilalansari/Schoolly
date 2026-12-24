using Npgsql;
using Schoolly.BuildingBlocks.Tenancy;

namespace Schoolly.HrPayroll.Infrastructure;

public sealed record StaffSummaryDto(
    Guid Id,
    Guid CampusId,
    string EmployeeNo,
    string FullName,
    string Designation,
    string Status);

/// <summary>
/// Reads staff directory under the non-bypass school_app role with PostgreSQL RLS.
/// Salary fields are intentionally excluded from general staff listings.
/// </summary>
public sealed class StaffReadService(ITenantContext tenantContext)
{
    public async Task<IReadOnlyList<StaffSummaryDto>> ListAsync(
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

        var results = new List<StaffSummaryDto>();
        await using (var cmd = new NpgsqlCommand(
            "SELECT id, campus_id, employee_no, full_name, designation, status FROM app.staff ORDER BY full_name LIMIT @limit;",
            connection, tx))
        {
            cmd.Parameters.AddWithValue("limit", limit);
            await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                results.Add(new StaffSummaryDto(
                    reader.GetGuid(0),
                    reader.GetGuid(1),
                    reader.GetString(2),
                    reader.GetString(3),
                    reader.GetString(4),
                    reader.GetString(5)));
            }
        }

        await tx.CommitAsync(cancellationToken);
        return results;
    }
}
