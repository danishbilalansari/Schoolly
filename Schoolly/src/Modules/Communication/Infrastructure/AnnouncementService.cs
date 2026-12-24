using Npgsql;
using Schoolly.BuildingBlocks.Tenancy;

namespace Schoolly.Communication.Infrastructure;

public sealed record AnnouncementDto(
    Guid Id,
    string Title,
    string Body,
    Guid? CampusId,
    DateTimeOffset PublishAt);

/// <summary>
/// Reads school-wide and branch-scoped announcements under the non-bypass school_app role.
/// </summary>
public sealed class AnnouncementService(ITenantContext tenantContext)
{
    public async Task<IReadOnlyList<AnnouncementDto>> ListAsync(
        NpgsqlConnection connection,
        int limit = 50,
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

        var results = new List<AnnouncementDto>();
        await using (var cmd = new NpgsqlCommand(
            "SELECT id, title, body, campus_id, publish_at FROM app.announcements ORDER BY publish_at DESC LIMIT @limit;",
            connection, tx))
        {
            cmd.Parameters.AddWithValue("limit", limit);
            await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                results.Add(new AnnouncementDto(
                    reader.GetGuid(0),
                    reader.GetString(1),
                    reader.GetString(2),
                    reader.IsDBNull(3) ? null : reader.GetGuid(3),
                    reader.GetFieldValue<DateTimeOffset>(4)));
            }
        }

        await tx.CommitAsync(cancellationToken);
        return results;
    }
}
