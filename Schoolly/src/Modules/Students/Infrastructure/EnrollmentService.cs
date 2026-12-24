using Npgsql;
using Schoolly.BuildingBlocks.Tenancy;
using Schoolly.Students.Contracts;

namespace Schoolly.Students.Infrastructure;

/// <summary>
/// Manages student enrollments under the non-bypass school_app role with transaction-local
/// school_id, user_id, and campus_scope. Database FK enforces section.campus_id == enrollment.campus_id.
/// </summary>
public sealed class EnrollmentService(ITenantContext tenantContext)
{
    public async Task<IReadOnlyList<EnrollmentSummaryDto>> ListAsync(
        NpgsqlConnection connection,
        Guid? academicYearId = null,
        CancellationToken cancellationToken = default)
    {
        if (!tenantContext.IsResolved) return [];

        await using var tx = await connection.BeginTransactionAsync(cancellationToken);
        await ApplyRlsContextAsync(connection, tx, cancellationToken);

        var sql = academicYearId.HasValue
            ? "SELECT id, student_id, academic_year_id, section_id, campus_id, roll_no, status FROM app.enrollments WHERE academic_year_id = @yearId ORDER BY created_at DESC;"
            : "SELECT id, student_id, academic_year_id, section_id, campus_id, roll_no, status FROM app.enrollments ORDER BY created_at DESC LIMIT 200;";

        var results = new List<EnrollmentSummaryDto>();
        await using (var cmd = new NpgsqlCommand(sql, connection, tx))
        {
            if (academicYearId.HasValue)
            {
                cmd.Parameters.AddWithValue("yearId", academicYearId.Value);
            }

            await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                results.Add(new EnrollmentSummaryDto(
                    reader.GetGuid(0),
                    reader.GetGuid(1),
                    reader.GetGuid(2),
                    reader.GetGuid(3),
                    reader.GetGuid(4),
                    reader.IsDBNull(5) ? null : reader.GetString(5),
                    reader.GetString(6)));
            }
        }

        await tx.CommitAsync(cancellationToken);
        return results;
    }

    public async Task<EnrollmentSummaryDto> EnrollAsync(
        NpgsqlConnection connection,
        EnrollStudentRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!tenantContext.IsResolved)
        {
            throw new InvalidOperationException("Tenant context must be resolved before enrolling a student.");
        }

        var id = Guid.NewGuid();
        var schoolId = tenantContext.SchoolId!.Value;

        await using var tx = await connection.BeginTransactionAsync(cancellationToken);
        await ApplyRlsContextAsync(connection, tx, cancellationToken);

        await using (var cmd = new NpgsqlCommand(
            """
            INSERT INTO app.enrollments
              (school_id, id, student_id, academic_year_id, section_id, campus_id, roll_no)
            VALUES
              (@schoolId, @id, @studentId, @academicYearId, @sectionId, @campusId, @rollNo);
            """, connection, tx))
        {
            cmd.Parameters.AddWithValue("schoolId", schoolId);
            cmd.Parameters.AddWithValue("id", id);
            cmd.Parameters.AddWithValue("studentId", request.StudentId);
            cmd.Parameters.AddWithValue("academicYearId", request.AcademicYearId);
            cmd.Parameters.AddWithValue("sectionId", request.SectionId);
            cmd.Parameters.AddWithValue("campusId", request.CampusId);
            cmd.Parameters.AddWithValue("rollNo", (object?)request.RollNo?.Trim() ?? DBNull.Value);
            await cmd.ExecuteNonQueryAsync(cancellationToken);
        }

        await tx.CommitAsync(cancellationToken);

        return new EnrollmentSummaryDto(
            id, request.StudentId, request.AcademicYearId, request.SectionId, request.CampusId, request.RollNo?.Trim(), "active");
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
