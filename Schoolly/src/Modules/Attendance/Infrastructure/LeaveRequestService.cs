using Npgsql;
using Schoolly.BuildingBlocks.Tenancy;

namespace Schoolly.Attendance.Infrastructure;

public sealed record LeaveRequestDto(
    Guid Id,
    Guid? StudentId,
    Guid? StaffId,
    Guid CampusId,
    DateOnly FromDate,
    DateOnly ToDate,
    string Status,
    string? Reason);

public sealed record CreateLeaveRequest(
    Guid? StudentId,
    Guid? StaffId,
    Guid CampusId,
    DateOnly FromDate,
    DateOnly ToDate,
    string? Reason = null);

/// <summary>
/// Manages student/staff leave requests under the non-bypass school_app role with RLS.
/// </summary>
public sealed class LeaveRequestService(ITenantContext tenantContext)
{
    public async Task<IReadOnlyList<LeaveRequestDto>> ListAsync(
        NpgsqlConnection connection,
        int limit = 100,
        CancellationToken cancellationToken = default)
    {
        if (!tenantContext.IsResolved) return [];
        limit = Math.Clamp(limit, 1, 200);

        await using var tx = await connection.BeginTransactionAsync(cancellationToken);
        await ApplyRlsContextAsync(connection, tx, cancellationToken);

        var results = new List<LeaveRequestDto>();
        await using (var cmd = new NpgsqlCommand(
            """
            SELECT id, student_id, staff_id, campus_id, from_date, to_date, status, reason
            FROM app.leave_requests
            ORDER BY created_at DESC
            LIMIT @limit;
            """, connection, tx))
        {
            cmd.Parameters.AddWithValue("limit", limit);
            await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                results.Add(new LeaveRequestDto(
                    reader.GetGuid(0),
                    reader.IsDBNull(1) ? null : reader.GetGuid(1),
                    reader.IsDBNull(2) ? null : reader.GetGuid(2),
                    reader.GetGuid(3),
                    reader.GetFieldValue<DateOnly>(4),
                    reader.GetFieldValue<DateOnly>(5),
                    reader.GetString(6),
                    reader.IsDBNull(7) ? null : reader.GetString(7)));
            }
        }

        await tx.CommitAsync(cancellationToken);
        return results;
    }

    public async Task<LeaveRequestDto> CreateAsync(
        NpgsqlConnection connection,
        CreateLeaveRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!tenantContext.IsResolved)
            throw new InvalidOperationException("Tenant context must be resolved.");

        var schoolId = tenantContext.SchoolId!.Value;
        var id = Guid.NewGuid();

        await using var tx = await connection.BeginTransactionAsync(cancellationToken);
        await ApplyRlsContextAsync(connection, tx, cancellationToken);

        await using (var cmd = new NpgsqlCommand(
            """
            INSERT INTO app.leave_requests
              (school_id, id, student_id, staff_id, campus_id, from_date, to_date, reason)
            VALUES
              (@schoolId, @id, @studentId, @staffId, @campusId, @from, @to, @reason);
            """, connection, tx))
        {
            cmd.Parameters.AddWithValue("schoolId", schoolId);
            cmd.Parameters.AddWithValue("id", id);
            cmd.Parameters.AddWithValue("studentId", (object?)request.StudentId ?? DBNull.Value);
            cmd.Parameters.AddWithValue("staffId", (object?)request.StaffId ?? DBNull.Value);
            cmd.Parameters.AddWithValue("campusId", request.CampusId);
            cmd.Parameters.AddWithValue("from", request.FromDate);
            cmd.Parameters.AddWithValue("to", request.ToDate);
            cmd.Parameters.AddWithValue("reason", (object?)request.Reason?.Trim() ?? DBNull.Value);
            await cmd.ExecuteNonQueryAsync(cancellationToken);
        }

        await tx.CommitAsync(cancellationToken);
        return new LeaveRequestDto(id, request.StudentId, request.StaffId, request.CampusId, request.FromDate, request.ToDate, "pending", request.Reason?.Trim());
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
