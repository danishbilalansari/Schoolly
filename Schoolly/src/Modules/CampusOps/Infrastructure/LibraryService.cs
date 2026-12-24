using Npgsql;
using Schoolly.BuildingBlocks.Tenancy;

namespace Schoolly.CampusOps.Infrastructure;

public sealed record BookSummaryDto(
    Guid Id,
    string? Isbn,
    string Title,
    string? Author,
    string? Category);

/// <summary>
/// Reads the library catalogue under the non-bypass school_app role with PostgreSQL RLS.
/// </summary>
public sealed class LibraryService(ITenantContext tenantContext)
{
    public async Task<IReadOnlyList<BookSummaryDto>> ListBooksAsync(
        NpgsqlConnection connection,
        int limit = 100,
        CancellationToken cancellationToken = default)
    {
        if (!tenantContext.IsResolved) return [];
        limit = Math.Clamp(limit, 1, 200);

        await using var tx = await connection.BeginTransactionAsync(cancellationToken);
        await using (var setRole = new NpgsqlCommand("SET LOCAL ROLE school_app;", connection, tx))
            await setRole.ExecuteNonQueryAsync(cancellationToken);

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

        var results = new List<BookSummaryDto>();
        await using (var cmd = new NpgsqlCommand(
            "SELECT id, isbn, title, author, category FROM app.books ORDER BY title LIMIT @limit;",
            connection, tx))
        {
            cmd.Parameters.AddWithValue("limit", limit);
            await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                results.Add(new BookSummaryDto(
                    reader.GetGuid(0),
                    reader.IsDBNull(1) ? null : reader.GetString(1),
                    reader.GetString(2),
                    reader.IsDBNull(3) ? null : reader.GetString(3),
                    reader.IsDBNull(4) ? null : reader.GetString(4)));
            }
        }

        await tx.CommitAsync(cancellationToken);
        return results;
    }
}
