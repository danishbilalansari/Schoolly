using Npgsql;
using Schoolly.BuildingBlocks.Tenancy;

namespace Schoolly.Exams.Infrastructure;

public sealed record ExamSummaryDto(
    Guid Id,
    Guid AcademicYearId,
    string Name,
    string Status,
    Guid? CampusId,
    DateTimeOffset? PublishedAt);

/// <summary>
/// Reads exams under the non-bypass school_app role with transaction-local
/// school_id, user_id, and campus_scope so PostgreSQL RLS enforces tenant and branch isolation.
/// </summary>
public sealed class ExamService(ITenantContext tenantContext)
{
    public async Task<IReadOnlyList<ExamSummaryDto>> ListExamsAsync(
        NpgsqlConnection connection,
        CancellationToken cancellationToken = default)
    {
        if (!tenantContext.IsResolved) return [];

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

        var results = new List<ExamSummaryDto>();
        await using (var cmd = new NpgsqlCommand(
            """
            SELECT id, academic_year_id, name, status, campus_id, published_at
            FROM app.exams
            ORDER BY created_at DESC
            LIMIT 100;
            """, connection, tx))
        await using (var reader = await cmd.ExecuteReaderAsync(cancellationToken))
        {
            while (await reader.ReadAsync(cancellationToken))
            {
                results.Add(new ExamSummaryDto(
                    reader.GetGuid(0),
                    reader.GetGuid(1),
                    reader.GetString(2),
                    reader.GetString(3),
                    reader.IsDBNull(4) ? null : reader.GetGuid(4),
                    reader.IsDBNull(5) ? null : reader.GetFieldValue<DateTimeOffset>(5)));
            }
        }

        await tx.CommitAsync(cancellationToken);
        return results;
    }

    public async Task<bool> PublishExamAsync(
        NpgsqlConnection connection,
        Guid examId,
        CancellationToken cancellationToken = default)
    {
        if (!tenantContext.IsResolved) return false;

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

        await using var cmd = new NpgsqlCommand(
            "UPDATE app.exams SET status = 'published', published_at = now() WHERE id = @id;",
            connection, tx);
        cmd.Parameters.AddWithValue("id", examId);

        var updated = await cmd.ExecuteNonQueryAsync(cancellationToken) > 0;
        await tx.CommitAsync(cancellationToken);
        return updated;
    }
}
