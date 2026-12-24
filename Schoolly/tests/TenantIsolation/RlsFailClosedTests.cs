using Npgsql;

namespace Schoolly.TenantIsolationTests;

public class RlsFailClosedTests
{
    private const string ConnectionString =
        "Host=127.0.0.1;Port=5432;Database=schoolly;Username=postgres;Password=schoolly_dev_change_me";

    [Fact]
    public async Task School_app_role_cannot_bypass_rls()
    {
        await using var conn = new NpgsqlConnection(ConnectionString);
        await conn.OpenAsync();

        await using var cmd = new NpgsqlCommand(
            "SELECT rolsuper, rolbypassrls FROM pg_roles WHERE rolname = 'school_app';", conn);
        await using var reader = await cmd.ExecuteReaderAsync();

        Assert.True(await reader.ReadAsync(), "school_app role must exist.");
        Assert.False(reader.GetBoolean(0), "school_app must not be a superuser.");
        Assert.False(reader.GetBoolean(1), "school_app must not have BYPASSRLS.");
    }

    [Fact]
    public async Task Querying_campuses_without_tenant_context_fails_closed()
    {
        await using var conn = new NpgsqlConnection(ConnectionString);
        await conn.OpenAsync();

        await using var tx = await conn.BeginTransactionAsync();
        await using (var setRole = new NpgsqlCommand("SET LOCAL ROLE school_app;", conn, tx))
        {
            await setRole.ExecuteNonQueryAsync();
        }

        await using var cmd = new NpgsqlCommand("SELECT count(*) FROM app.campuses;", conn, tx);
        var count = Convert.ToInt64(await cmd.ExecuteScalarAsync());

        Assert.Equal(0L, count);
    }

    [Fact]
    public async Task Querying_campuses_with_empty_campus_scope_returns_zero_rows()
    {
        await using var conn = new NpgsqlConnection(ConnectionString);
        await conn.OpenAsync();

        await using var tx = await conn.BeginTransactionAsync();
        await using (var setRole = new NpgsqlCommand("SET LOCAL ROLE school_app;", conn, tx))
        {
            await setRole.ExecuteNonQueryAsync();
        }

        await using (var setCtx = new NpgsqlCommand(
            "SELECT set_config('app.school_id', @schoolId, true), " +
            "set_config('app.user_id', @userId, true), " +
            "set_config('app.campus_scope', '', true);", conn, tx))
        {
            setCtx.Parameters.AddWithValue("schoolId", Guid.NewGuid().ToString());
            setCtx.Parameters.AddWithValue("userId", Guid.NewGuid().ToString());
            await setCtx.ExecuteNonQueryAsync();
        }

        await using var cmd = new NpgsqlCommand("SELECT count(*) FROM app.campuses;", conn, tx);
        var count = Convert.ToInt64(await cmd.ExecuteScalarAsync());

        Assert.Equal(0L, count);
    }
}
