using Npgsql;

namespace Schoolly.TenantIsolationTests;

public class StudentBranchIsolationTests
{
    private const string ConnectionString =
        "Host=127.0.0.1;Port=5432;Database=schoolly;Username=postgres;Password=schoolly_dev_change_me";

    [Fact]
    public async Task Branch_scoped_user_cannot_see_other_branch_or_school_students()
    {
        await using var conn = new NpgsqlConnection(ConnectionString);
        await conn.OpenAsync();

        await using var tx = await conn.BeginTransactionAsync();

        var schoolA = Guid.NewGuid();
        var schoolB = Guid.NewGuid();
        var branchA1 = Guid.NewGuid();
        var branchA2 = Guid.NewGuid();
        var branchB1 = Guid.NewGuid();
        var studentA1 = Guid.NewGuid();
        var studentA2 = Guid.NewGuid();
        var studentB1 = Guid.NewGuid();

        await using (var seed = new NpgsqlCommand(
            """
            INSERT INTO platform.schools (id, name, subdomain, timezone, currency) VALUES
              (@sA, 'School A', @subA, 'Asia/Karachi', 'PKR'),
              (@sB, 'School B', @subB, 'Asia/Karachi', 'PKR');

            INSERT INTO app.campuses (school_id, id, name, code, is_main) VALUES
              (@sA, @bA1, 'North', 'NRT', true),
              (@sA, @bA2, 'South', 'STH', false),
              (@sB, @bB1, 'Main',  'MN',  true);

            INSERT INTO app.students (school_id, id, campus_id, admission_no, first_name, date_of_birth, admission_date) VALUES
              (@sA, @stA1, @bA1, 'A-001', 'Ali',    DATE '2014-05-01', DATE '2026-04-01'),
              (@sA, @stA2, @bA2, 'A-002', 'Sara',   DATE '2014-06-01', DATE '2026-04-01'),
              (@sB, @stB1, @bB1, 'B-001', 'Zainab', DATE '2014-07-01', DATE '2026-04-01');
            """, conn, tx))
        {
            seed.Parameters.AddWithValue("sA", schoolA);
            seed.Parameters.AddWithValue("sB", schoolB);
            seed.Parameters.AddWithValue("subA", $"stu-a-{schoolA:N}"[..24]);
            seed.Parameters.AddWithValue("subB", $"stu-b-{schoolB:N}"[..24]);
            seed.Parameters.AddWithValue("bA1", branchA1);
            seed.Parameters.AddWithValue("bA2", branchA2);
            seed.Parameters.AddWithValue("bB1", branchB1);
            seed.Parameters.AddWithValue("stA1", studentA1);
            seed.Parameters.AddWithValue("stA2", studentA2);
            seed.Parameters.AddWithValue("stB1", studentB1);
            await seed.ExecuteNonQueryAsync();
        }

        await using (var setRole = new NpgsqlCommand("SET LOCAL ROLE school_app;", conn, tx))
        {
            await setRole.ExecuteNonQueryAsync();
        }

        await using (var setCtx = new NpgsqlCommand(
            "SELECT set_config('app.school_id', @sA, true), set_config('app.campus_scope', @bA1, true);",
            conn, tx))
        {
            setCtx.Parameters.AddWithValue("sA", schoolA.ToString());
            setCtx.Parameters.AddWithValue("bA1", branchA1.ToString());
            await setCtx.ExecuteNonQueryAsync();
        }

        await using (var cmd = new NpgsqlCommand("SELECT id FROM app.students;", conn, tx))
        {
            var seen = new List<Guid>();
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync()) seen.Add(reader.GetGuid(0));

            Assert.Single(seen);
            Assert.Equal(studentA1, seen[0]);
        }

        await tx.RollbackAsync();
    }
}
