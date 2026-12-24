using Npgsql;
using Schoolly.Identity.Contracts;

namespace Schoolly.Identity.Infrastructure;

/// <summary>
/// Provisions a new school tenant with its main campus and invokes app.provision_access()
/// inside the school's transaction context (ACCESS-CONTROL.md §5).
/// </summary>
public sealed class SchoolProvisioningService
{
    public async Task<SchoolProvisioningResult> ProvisionAsync(
        NpgsqlConnection connection,
        SchoolProvisioningRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(connection);
        ArgumentNullException.ThrowIfNull(request);

        var schoolId = Guid.NewGuid();
        var campusId = Guid.NewGuid();

        await using var tx = await connection.BeginTransactionAsync(cancellationToken);

        await using (var setCtx = new NpgsqlCommand(
            "SELECT set_config('app.school_id', @schoolId, true), " +
            "set_config('app.campus_scope', 'all', true);", connection, tx))
        {
            setCtx.Parameters.AddWithValue("schoolId", schoolId.ToString());
            await setCtx.ExecuteNonQueryAsync(cancellationToken);
        }

        await using (var insertSchool = new NpgsqlCommand(
            "INSERT INTO platform.schools (id, name, subdomain, timezone, currency) " +
            "VALUES (@id, @name, @subdomain, @tz, @currency);", connection, tx))
        {
            insertSchool.Parameters.AddWithValue("id", schoolId);
            insertSchool.Parameters.AddWithValue("name", request.Name);
            insertSchool.Parameters.AddWithValue("subdomain", request.Slug);
            insertSchool.Parameters.AddWithValue("tz", request.TimeZone);
            insertSchool.Parameters.AddWithValue("currency", request.CurrencyCode);
            await insertSchool.ExecuteNonQueryAsync(cancellationToken);
        }

        await using (var insertCampus = new NpgsqlCommand(
            "INSERT INTO app.campuses (school_id, id, name, code, is_main) " +
            "VALUES (@schoolId, @id, @name, @code, true);", connection, tx))
        {
            insertCampus.Parameters.AddWithValue("schoolId", schoolId);
            insertCampus.Parameters.AddWithValue("id", campusId);
            insertCampus.Parameters.AddWithValue("name", request.MainCampusName);
            insertCampus.Parameters.AddWithValue("code", request.MainCampusCode);
            await insertCampus.ExecuteNonQueryAsync(cancellationToken);
        }

        await using (var provision = new NpgsqlCommand("SELECT app.provision_access();", connection, tx))
        {
            await provision.ExecuteNonQueryAsync(cancellationToken);
        }

        await tx.CommitAsync(cancellationToken);

        return new SchoolProvisioningResult(schoolId, campusId, AccessProvisioned: true);
    }
}
