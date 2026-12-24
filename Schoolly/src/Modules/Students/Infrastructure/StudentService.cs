using Npgsql;
using Schoolly.BuildingBlocks.Tenancy;
using Schoolly.Students.Contracts;

namespace Schoolly.Students.Infrastructure;

/// <summary>
/// Lists and creates students under the non-bypass school_app role with transaction-local
/// school_id, user_id, and campus_scope so PostgreSQL RLS enforces tenant and branch isolation.
/// </summary>
public sealed class StudentService(ITenantContext tenantContext)
{
    public async Task<IReadOnlyList<StudentSummaryDto>> ListAsync(
        NpgsqlConnection connection,
        int limit = 50,
        CancellationToken cancellationToken = default)
    {
        if (!tenantContext.IsResolved)
        {
            return [];
        }

        limit = Math.Clamp(limit, 1, 200);

        await using var tx = await connection.BeginTransactionAsync(cancellationToken);
        await ApplyRlsContextAsync(connection, tx, cancellationToken);

        var results = new List<StudentSummaryDto>();
        await using (var cmd = new NpgsqlCommand(
            """
            SELECT id, school_id, campus_id, admission_no,
                   trim(first_name || ' ' || COALESCE(last_name, '')) AS full_name,
                   status
            FROM app.students
            ORDER BY created_at DESC
            LIMIT @limit;
            """, connection, tx))
        {
            cmd.Parameters.AddWithValue("limit", limit);
            await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                results.Add(new StudentSummaryDto(
                    reader.GetGuid(0),
                    reader.GetGuid(1),
                    reader.GetGuid(2),
                    reader.GetString(3),
                    reader.GetString(4),
                    reader.GetString(5)));
            }
        }

        await tx.CommitAsync(cancellationToken);
        return results;
    }

    public async Task<StudentSummaryDto> CreateAsync(
        NpgsqlConnection connection,
        CreateStudentRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!tenantContext.IsResolved)
        {
            throw new InvalidOperationException("Tenant context must be resolved before creating a student.");
        }

        var id = Guid.NewGuid();
        var schoolId = tenantContext.SchoolId!.Value;

        await using var tx = await connection.BeginTransactionAsync(cancellationToken);
        await ApplyRlsContextAsync(connection, tx, cancellationToken);

        await using (var cmd = new NpgsqlCommand(
            """
            INSERT INTO app.students
              (school_id, id, campus_id, admission_no, first_name, last_name, date_of_birth, gender, admission_date)
            VALUES
              (@schoolId, @id, @campusId, @admissionNo, @firstName, @lastName, @dob, @gender, @admissionDate);
            """, connection, tx))
        {
            cmd.Parameters.AddWithValue("schoolId", schoolId);
            cmd.Parameters.AddWithValue("id", id);
            cmd.Parameters.AddWithValue("campusId", request.CampusId);
            cmd.Parameters.AddWithValue("admissionNo", request.AdmissionNo.Trim());
            cmd.Parameters.AddWithValue("firstName", request.FirstName.Trim());
            cmd.Parameters.AddWithValue("lastName", (object?)request.LastName?.Trim() ?? DBNull.Value);
            cmd.Parameters.AddWithValue("dob", request.DateOfBirth);
            cmd.Parameters.AddWithValue("gender", (object?)request.Gender?.Trim() ?? DBNull.Value);
            cmd.Parameters.AddWithValue("admissionDate", request.AdmissionDate);
            await cmd.ExecuteNonQueryAsync(cancellationToken);
        }

        await tx.CommitAsync(cancellationToken);

        var fullName = string.IsNullOrWhiteSpace(request.LastName)
            ? request.FirstName.Trim()
            : $"{request.FirstName.Trim()} {request.LastName.Trim()}";

        return new StudentSummaryDto(id, schoolId, request.CampusId, request.AdmissionNo.Trim(), fullName, "active");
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
