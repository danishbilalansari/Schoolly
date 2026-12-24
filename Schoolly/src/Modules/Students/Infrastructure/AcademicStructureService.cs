using Npgsql;
using Schoolly.BuildingBlocks.Tenancy;
using Schoolly.Students.Contracts;

namespace Schoolly.Students.Infrastructure;

/// <summary>
/// Reads academic years, classes, and branch-scoped sections under the non-bypass school_app role.
/// </summary>
public sealed class AcademicStructureService(ITenantContext tenantContext)
{
    public async Task<IReadOnlyList<AcademicYearDto>> ListAcademicYearsAsync(
        NpgsqlConnection connection,
        CancellationToken cancellationToken = default)
    {
        if (!tenantContext.IsResolved) return [];

        await using var tx = await connection.BeginTransactionAsync(cancellationToken);
        await ApplyRlsContextAsync(connection, tx, cancellationToken);

        var results = new List<AcademicYearDto>();
        await using (var cmd = new NpgsqlCommand(
            "SELECT id, name, start_date, end_date, is_current FROM app.academic_years ORDER BY start_date DESC;",
            connection, tx))
        await using (var reader = await cmd.ExecuteReaderAsync(cancellationToken))
        {
            while (await reader.ReadAsync(cancellationToken))
            {
                results.Add(new AcademicYearDto(
                    reader.GetGuid(0),
                    reader.GetString(1),
                    reader.GetFieldValue<DateOnly>(2),
                    reader.GetFieldValue<DateOnly>(3),
                    reader.GetBoolean(4)));
            }
        }

        await tx.CommitAsync(cancellationToken);
        return results;
    }

    public async Task<IReadOnlyList<SchoolClassDto>> ListClassesAsync(
        NpgsqlConnection connection,
        CancellationToken cancellationToken = default)
    {
        if (!tenantContext.IsResolved) return [];

        await using var tx = await connection.BeginTransactionAsync(cancellationToken);
        await ApplyRlsContextAsync(connection, tx, cancellationToken);

        var results = new List<SchoolClassDto>();
        await using (var cmd = new NpgsqlCommand(
            "SELECT id, name, level FROM app.classes ORDER BY level, name;",
            connection, tx))
        await using (var reader = await cmd.ExecuteReaderAsync(cancellationToken))
        {
            while (await reader.ReadAsync(cancellationToken))
            {
                results.Add(new SchoolClassDto(
                    reader.GetGuid(0),
                    reader.GetString(1),
                    reader.GetInt32(2)));
            }
        }

        await tx.CommitAsync(cancellationToken);
        return results;
    }

    public async Task<IReadOnlyList<SectionDto>> ListSectionsAsync(
        NpgsqlConnection connection,
        CancellationToken cancellationToken = default)
    {
        if (!tenantContext.IsResolved) return [];

        await using var tx = await connection.BeginTransactionAsync(cancellationToken);
        await ApplyRlsContextAsync(connection, tx, cancellationToken);

        var results = new List<SectionDto>();
        await using (var cmd = new NpgsqlCommand(
            "SELECT id, academic_year_id, class_id, campus_id, name, capacity FROM app.sections ORDER BY name;",
            connection, tx))
        await using (var reader = await cmd.ExecuteReaderAsync(cancellationToken))
        {
            while (await reader.ReadAsync(cancellationToken))
            {
                results.Add(new SectionDto(
                    reader.GetGuid(0),
                    reader.GetGuid(1),
                    reader.GetGuid(2),
                    reader.GetGuid(3),
                    reader.GetString(4),
                    reader.IsDBNull(5) ? null : reader.GetInt32(5)));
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
