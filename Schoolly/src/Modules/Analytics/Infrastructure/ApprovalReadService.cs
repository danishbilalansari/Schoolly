using Npgsql;
using Schoolly.BuildingBlocks.Tenancy;

namespace Schoolly.Analytics.Infrastructure;

public sealed record WorkflowApprovalSummaryDto(
    Guid Id,
    string Entity,
    Guid EntityId,
    Guid RequestedBy,
    string Status,
    DateTimeOffset CreatedAt);

/// <summary>
/// Reads pending/decided approval requests under the non-bypass school_app role.
/// </summary>
public sealed class ApprovalReadService(ITenantContext tenantContext)
{
    public async Task<IReadOnlyList<WorkflowApprovalSummaryDto>> ListAsync(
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

        var results = new List<WorkflowApprovalSummaryDto>();
        await using (var cmd = new NpgsqlCommand(
            "SELECT id, entity, entity_id, requested_by, status, created_at FROM app.approval_requests ORDER BY created_at DESC LIMIT @limit;",
            connection, tx))
        {
            cmd.Parameters.AddWithValue("limit", limit);
            await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                results.Add(new WorkflowApprovalSummaryDto(
                    reader.GetGuid(0),
                    reader.GetString(1),
                    reader.GetGuid(2),
                    reader.GetGuid(3),
                    reader.GetString(4),
                    reader.GetFieldValue<DateTimeOffset>(5)));
            }
        }

        await tx.CommitAsync(cancellationToken);
        return results;
    }
}
