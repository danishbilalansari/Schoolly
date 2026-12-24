using Npgsql;
using Schoolly.BuildingBlocks.Tenancy;
using Schoolly.Identity.Contracts;

namespace Schoolly.Identity.Infrastructure;

/// <summary>
/// Admin read/write service for roles and audit logs under the non-bypass school_app role.
/// </summary>
public sealed class AdminService(ITenantContext tenantContext)
{
    public async Task<IReadOnlyList<RoleDto>> ListRolesAsync(
        NpgsqlConnection connection,
        CancellationToken cancellationToken = default)
    {
        if (!tenantContext.IsResolved) return [];

        await using var tx = await connection.BeginTransactionAsync(cancellationToken);
        await ApplyRlsContextAsync(connection, tx, cancellationToken);

        var results = new List<RoleDto>();
        await using (var cmd = new NpgsqlCommand(
            "SELECT id, school_id, name, is_system FROM app.roles ORDER BY name;",
            connection, tx))
        await using (var reader = await cmd.ExecuteReaderAsync(cancellationToken))
        {
            while (await reader.ReadAsync(cancellationToken))
            {
                results.Add(new RoleDto(
                    reader.GetGuid(0),
                    reader.GetGuid(1),
                    reader.GetString(2),
                    reader.GetBoolean(3)));
            }
        }

        await tx.CommitAsync(cancellationToken);
        return results;
    }

    public async Task<IReadOnlyList<AuditLogDto>> ListAuditLogsAsync(
        NpgsqlConnection connection,
        int limit = 100,
        CancellationToken cancellationToken = default)
    {
        if (!tenantContext.IsResolved) return [];
        limit = Math.Clamp(limit, 1, 200);

        await using var tx = await connection.BeginTransactionAsync(cancellationToken);
        await ApplyRlsContextAsync(connection, tx, cancellationToken);

        var results = new List<AuditLogDto>();
        await using (var cmd = new NpgsqlCommand(
            """
            SELECT id, school_id, actor_id, action, entity_type, entity_id, created_at
            FROM app.audit_logs
            ORDER BY created_at DESC
            LIMIT @limit;
            """, connection, tx))
        {
            cmd.Parameters.AddWithValue("limit", limit);
            await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                results.Add(new AuditLogDto(
                    reader.GetGuid(0),
                    reader.GetGuid(1),
                    reader.IsDBNull(2) ? null : reader.GetGuid(2),
                    reader.GetString(3),
                    reader.GetString(4),
                    reader.IsDBNull(5) ? null : reader.GetGuid(5),
                    reader.GetFieldValue<DateTimeOffset>(6)));
            }
        }

        await tx.CommitAsync(cancellationToken);
        return results;
    }

    private async Task ApplyRlsContextAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction tx,
        CancellationToken cancellationToken)
    {
        await using (var setRole = new NpgsqlCommand("SET LOCAL ROLE school_app;", connection, tx))
        {
            await setRole.ExecuteNonQueryAsync(cancellationToken);
        }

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
    }
}
