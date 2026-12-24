using Npgsql;
using Schoolly.BuildingBlocks.Tenancy;
using Schoolly.Students.Contracts;

namespace Schoolly.Students.Infrastructure;

/// <summary>
/// Write service for school setup entities (campuses, academic years, classes, sections)
/// under the non-bypass school_app role with PostgreSQL RLS enforcement.
/// </summary>
public sealed class SetupWriteService(ITenantContext tenantContext)
{
    public async Task<CampusDto> CreateCampusAsync(
        NpgsqlConnection connection,
        CreateCampusRequest request,
        CancellationToken cancellationToken = default)
    {
        var schoolId = RequireSchoolId();
        var id = Guid.NewGuid();

        await using var tx = await connection.BeginTransactionAsync(cancellationToken);
        await ApplyRlsContextAsync(connection, tx, cancellationToken);

        await using (var cmd = new NpgsqlCommand(
            "INSERT INTO app.campuses (school_id, id, name, code, is_main) VALUES (@schoolId, @id, @name, @code, @isMain);",
            connection, tx))
        {
            cmd.Parameters.AddWithValue("schoolId", schoolId);
            cmd.Parameters.AddWithValue("id", id);
            cmd.Parameters.AddWithValue("name", request.Name.Trim());
            cmd.Parameters.AddWithValue("code", request.Code.Trim().ToUpperInvariant());
            cmd.Parameters.AddWithValue("isMain", request.IsMain);
            await cmd.ExecuteNonQueryAsync(cancellationToken);
        }

        await tx.CommitAsync(cancellationToken);
        return new CampusDto(id, schoolId, request.Name.Trim(), request.Code.Trim().ToUpperInvariant(), request.IsMain);
    }

    public async Task<AcademicYearDto> CreateAcademicYearAsync(
        NpgsqlConnection connection,
        CreateAcademicYearRequest request,
        CancellationToken cancellationToken = default)
    {
        var schoolId = RequireSchoolId();
        var id = Guid.NewGuid();

        await using var tx = await connection.BeginTransactionAsync(cancellationToken);
        await ApplyRlsContextAsync(connection, tx, cancellationToken);

        await using (var cmd = new NpgsqlCommand(
            "INSERT INTO app.academic_years (school_id, id, name, start_date, end_date, is_current) " +
            "VALUES (@schoolId, @id, @name, @start, @end, @isCurrent);", connection, tx))
        {
            cmd.Parameters.AddWithValue("schoolId", schoolId);
            cmd.Parameters.AddWithValue("id", id);
            cmd.Parameters.AddWithValue("name", request.Name.Trim());
            cmd.Parameters.AddWithValue("start", request.StartDate);
            cmd.Parameters.AddWithValue("end", request.EndDate);
            cmd.Parameters.AddWithValue("isCurrent", request.IsCurrent);
            await cmd.ExecuteNonQueryAsync(cancellationToken);
        }

        await tx.CommitAsync(cancellationToken);
        return new AcademicYearDto(id, request.Name.Trim(), request.StartDate, request.EndDate, request.IsCurrent);
    }

    public async Task<SchoolClassDto> CreateClassAsync(
        NpgsqlConnection connection,
        CreateClassRequest request,
        CancellationToken cancellationToken = default)
    {
        var schoolId = RequireSchoolId();
        var id = Guid.NewGuid();

        await using var tx = await connection.BeginTransactionAsync(cancellationToken);
        await ApplyRlsContextAsync(connection, tx, cancellationToken);

        await using (var cmd = new NpgsqlCommand(
            "INSERT INTO app.classes (school_id, id, name, level) VALUES (@schoolId, @id, @name, @level);",
            connection, tx))
        {
            cmd.Parameters.AddWithValue("schoolId", schoolId);
            cmd.Parameters.AddWithValue("id", id);
            cmd.Parameters.AddWithValue("name", request.Name.Trim());
            cmd.Parameters.AddWithValue("level", request.Level);
            await cmd.ExecuteNonQueryAsync(cancellationToken);
        }

        await tx.CommitAsync(cancellationToken);
        return new SchoolClassDto(id, request.Name.Trim(), request.Level);
    }

    public async Task<SectionDto> CreateSectionAsync(
        NpgsqlConnection connection,
        CreateSectionRequest request,
        CancellationToken cancellationToken = default)
    {
        var schoolId = RequireSchoolId();
        var id = Guid.NewGuid();

        await using var tx = await connection.BeginTransactionAsync(cancellationToken);
        await ApplyRlsContextAsync(connection, tx, cancellationToken);

        await using (var cmd = new NpgsqlCommand(
            "INSERT INTO app.sections (school_id, id, academic_year_id, class_id, campus_id, name, capacity) " +
            "VALUES (@schoolId, @id, @yearId, @classId, @campusId, @name, @capacity);", connection, tx))
        {
            cmd.Parameters.AddWithValue("schoolId", schoolId);
            cmd.Parameters.AddWithValue("id", id);
            cmd.Parameters.AddWithValue("yearId", request.AcademicYearId);
            cmd.Parameters.AddWithValue("classId", request.ClassId);
            cmd.Parameters.AddWithValue("campusId", request.CampusId);
            cmd.Parameters.AddWithValue("name", request.Name.Trim());
            cmd.Parameters.AddWithValue("capacity", (object?)request.Capacity ?? DBNull.Value);
            await cmd.ExecuteNonQueryAsync(cancellationToken);
        }

        await tx.CommitAsync(cancellationToken);
        return new SectionDto(id, request.AcademicYearId, request.ClassId, request.CampusId, request.Name.Trim(), request.Capacity);
    }

    private Guid RequireSchoolId() =>
        tenantContext.IsResolved
            ? tenantContext.SchoolId!.Value
            : throw new InvalidOperationException("Tenant context must be resolved.");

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
