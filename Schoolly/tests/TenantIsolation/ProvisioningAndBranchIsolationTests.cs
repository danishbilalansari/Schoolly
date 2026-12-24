using Npgsql;

namespace Schoolly.TenantIsolationTests;

public class ProvisioningAndBranchIsolationTests
{
    private const string ConnectionString =
        "Host=127.0.0.1;Port=5432;Database=schoolly;Username=postgres;Password=schoolly_dev_change_me";

    [Fact]
    public async Task School_and_branch_isolation_enforced_by_rls()
    {
        await using var conn = new NpgsqlConnection(ConnectionString);
        await conn.OpenAsync();

        // Roll back at the end so no test data persists.
        await using var tx = await conn.BeginTransactionAsync();

        var schoolA = Guid.NewGuid();
        var schoolB = Guid.NewGuid();
        var branchA1 = Guid.NewGuid();
        var branchA2 = Guid.NewGuid();
        var branchB1 = Guid.NewGuid();

        await using (var seed = new NpgsqlCommand(
            """
            INSERT INTO platform.schools (id, name, subdomain, timezone, currency) VALUES
              (@sA, 'School A', @subA, 'Asia/Karachi', 'PKR'),
              (@sB, 'School B', @subB, 'Asia/Karachi', 'PKR');

            INSERT INTO app.campuses (school_id, id, name, code, is_main) VALUES
              (@sA, @bA1, 'North Campus', 'NRT', true),
              (@sA, @bA2, 'South Campus', 'STH', false),
              (@sB, @bB1, 'Main Campus', 'MN', true);
            """, conn, tx))
        {
            seed.Parameters.AddWithValue("sA", schoolA);
            seed.Parameters.AddWithValue("sB", schoolB);
            seed.Parameters.AddWithValue("subA", $"school-a-{schoolA:N}"[..24]);
            seed.Parameters.AddWithValue("subB", $"school-b-{schoolB:N}"[..24]);
            seed.Parameters.AddWithValue("bA1", branchA1);
            seed.Parameters.AddWithValue("bA2", branchA2);
            seed.Parameters.AddWithValue("bB1", branchB1);
            await seed.ExecuteNonQueryAsync();
        }

        // Provision access templates for School A.
        await using (var prov = new NpgsqlCommand(
            "SELECT set_config('app.school_id', @sA, true), set_config('app.campus_scope', 'all', true); SELECT app.provision_access();",
            conn, tx))
        {
            prov.Parameters.AddWithValue("sA", schoolA.ToString());
            await prov.ExecuteNonQueryAsync();
        }

        await using (var roleCountCmd = new NpgsqlCommand("SELECT count(*) FROM app.roles WHERE school_id = @sA;", conn, tx))
        {
            roleCountCmd.Parameters.AddWithValue("sA", schoolA);
            var roleCount = Convert.ToInt64(await roleCountCmd.ExecuteScalarAsync());
            Assert.Equal(27L, roleCount);
        }

        // Drop privileges to non-bypass school_app role.
        await using (var setRole = new NpgsqlCommand("SET LOCAL ROLE school_app;", conn, tx))
        {
            await setRole.ExecuteNonQueryAsync();
        }

        // School A with 'all' branches sees exactly 2 campuses (not School B's).
        await using (var setCtx = new NpgsqlCommand(
            "SELECT set_config('app.school_id', @sA, true), set_config('app.campus_scope', 'all', true);", conn, tx))
        {
            setCtx.Parameters.AddWithValue("sA", schoolA.ToString());
            await setCtx.ExecuteNonQueryAsync();
        }

        await using (var countCmd = new NpgsqlCommand("SELECT count(*) FROM app.campuses;", conn, tx))
        {
            Assert.Equal(2L, Convert.ToInt64(await countCmd.ExecuteScalarAsync()));
        }

        // School A scoped to Branch A1 sees only 1 campus (not Branch A2 or School B).
        await using (var setBranch = new NpgsqlCommand(
            "SELECT set_config('app.campus_scope', @bA1, true);", conn, tx))
        {
            setBranch.Parameters.AddWithValue("bA1", branchA1.ToString());
            await setBranch.ExecuteNonQueryAsync();
        }

        await using (var onlyA1 = new NpgsqlCommand("SELECT id FROM app.campuses;", conn, tx))
        {
            var seen = new List<Guid>();
            await using var reader = await onlyA1.ExecuteReaderAsync();
            while (await reader.ReadAsync()) seen.Add(reader.GetGuid(0));
            Assert.Single(seen);
            Assert.Equal(branchA1, seen[0]);
        }

        // School B sees only Branch B1.
        await using (var setB = new NpgsqlCommand(
            "SELECT set_config('app.school_id', @sB, true), set_config('app.campus_scope', 'all', true);", conn, tx))
        {
            setB.Parameters.AddWithValue("sB", schoolB.ToString());
            await setB.ExecuteNonQueryAsync();
        }

        await using (var countB = new NpgsqlCommand("SELECT count(*) FROM app.campuses;", conn, tx))
        {
            Assert.Equal(1L, Convert.ToInt64(await countB.ExecuteScalarAsync()));
        }

        await tx.RollbackAsync();
    }
}
