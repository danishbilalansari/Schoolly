using Npgsql;
using Schoolly.Attendance.Contracts;
using Schoolly.BuildingBlocks.Tenancy;

namespace Schoolly.Attendance.Infrastructure;

/// <summary>
/// Idempotent batch attendance marking under the non-bypass school_app role.
/// PostgreSQL trigger set_campus automatically populates campus_id from enrollment.
/// Unique constraint (school_id, enrollment_id, on_date, period_id) ensures offline retries never duplicate rows.
/// </summary>
public sealed class AttendanceService(ITenantContext tenantContext)
{
    public async Task<AttendanceBatchResult> MarkBatchAsync(
        NpgsqlConnection connection,
        MarkAttendanceBatchRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!tenantContext.IsResolved)
        {
            throw new InvalidOperationException("Tenant context must be resolved before marking attendance.");
        }

        var schoolId = tenantContext.SchoolId!.Value;
        var userId = tenantContext.UserId!.Value;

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
            setCtx.Parameters.AddWithValue("schoolId", schoolId.ToString());
            setCtx.Parameters.AddWithValue("userId", userId.ToString());
            setCtx.Parameters.AddWithValue("campusScope", tenantContext.CampusScopeValue);
            await setCtx.ExecuteNonQueryAsync(cancellationToken);
        }

        var recorded = 0;
        var ignored = 0;

        foreach (var entry in request.Entries)
        {
            await using var cmd = new NpgsqlCommand(
                """
                INSERT INTO app.student_attendance
                  (school_id, enrollment_id, on_date, status, source, marked_by)
                VALUES
                  (@schoolId, @enrollmentId, @onDate, @status, 'manual', @markedBy)
                ON CONFLICT (school_id, enrollment_id, on_date, period_id) DO NOTHING;
                """, connection, tx);

            cmd.Parameters.AddWithValue("schoolId", schoolId);
            cmd.Parameters.AddWithValue("enrollmentId", entry.EnrollmentId);
            cmd.Parameters.AddWithValue("onDate", request.Date);
            cmd.Parameters.AddWithValue("status", entry.Status.ToString().ToLowerInvariant());
            cmd.Parameters.AddWithValue("markedBy", userId);

            var affected = await cmd.ExecuteNonQueryAsync(cancellationToken);
            if (affected > 0) recorded++;
            else ignored++;
        }

        await tx.CommitAsync(cancellationToken);

        return new AttendanceBatchResult(recorded, ignored, WasReplayed: recorded == 0 && ignored > 0);
    }

    public async Task<IReadOnlyList<AttendanceRecordDto>> ListByDateAsync(
        NpgsqlConnection connection,
        DateOnly date,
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

        var results = new List<AttendanceRecordDto>();
        await using (var cmd = new NpgsqlCommand(
            """
            SELECT id, enrollment_id, campus_id, on_date, status
            FROM app.student_attendance
            WHERE on_date = @onDate
            ORDER BY created_at DESC
            LIMIT 500;
            """, connection, tx))
        {
            cmd.Parameters.AddWithValue("onDate", date);
            await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                results.Add(new AttendanceRecordDto(
                    reader.GetGuid(0),
                    reader.GetGuid(1),
                    reader.GetGuid(2),
                    reader.GetFieldValue<DateOnly>(3),
                    reader.GetString(4)));
            }
        }

        await tx.CommitAsync(cancellationToken);
        return results;
    }
}
