using Npgsql;
using Schoolly.BuildingBlocks.Tenancy;
using Schoolly.Students.Contracts;

namespace Schoolly.Students.Infrastructure;

/// <summary>
/// Reads branches (campuses) under the non-bypass school_app role with transaction-local
/// school_id and campus_scope so PostgreSQL RLS enforces isolation.
/// </summary>
public sealed class CampusReadService(ITenantContext tenantContext)
{
    public async Task<IReadOnlyList<CampusDto>> ListAsync(
        NpgsqlConnection connection,
        CancellationToken cancellationToken = default)
    {
        if (!tenantContext.IsResolved)
        {
            return [];
        }

        await using var tx = await connection.BeginTransactionAsync(cancellationToken);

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

        var results = new List<CampusDto>();
        await using (var cmd = new NpgsqlCommand(
            "SELECT id, school_id, name, code, is_main FROM app.campuses ORDER BY is_main DESC, name;",
            connection, tx))
        await using (var reader = await cmd.ExecuteReaderAsync(cancellationToken))
        {
            while (await reader.ReadAsync(cancellationToken))
            {
                results.Add(new CampusDto(
                    reader.GetGuid(0),
                    reader.GetGuid(1),
                    reader.GetString(2),
                    reader.GetString(3),
                    reader.GetBoolean(4)));
            }
        }

        await tx.CommitAsync(cancellationToken);
        return results;
    }
}
