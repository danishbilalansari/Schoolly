using Npgsql;
using Schoolly.BuildingBlocks.Tenancy;
using Schoolly.Fees.Contracts;

namespace Schoolly.Fees.Infrastructure;

/// <summary>
/// Reads invoices under the non-bypass school_app role with transaction-local
/// school_id, user_id, and campus_scope so PostgreSQL RLS enforces tenant and branch isolation.
/// </summary>
public sealed class FeeService(ITenantContext tenantContext)
{
    public async Task<IReadOnlyList<InvoiceSummaryDto>> ListInvoicesAsync(
        NpgsqlConnection connection,
        int limit = 100,
        CancellationToken cancellationToken = default)
    {
        if (!tenantContext.IsResolved) return [];

        limit = Math.Clamp(limit, 1, 200);

        await using var tx = await connection.BeginTransactionAsync(cancellationToken);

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

        var results = new List<InvoiceSummaryDto>();
        await using (var cmd = new NpgsqlCommand(
            """
            SELECT id, school_id, campus_id, student_id, invoice_no, total, status, due_date
            FROM app.invoices
            ORDER BY issued_on DESC, created_at DESC
            LIMIT @limit;
            """, connection, tx))
        {
            cmd.Parameters.AddWithValue("limit", limit);
            await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                var total = reader.GetDecimal(5);
                var status = reader.GetString(6);
                results.Add(new InvoiceSummaryDto(
                    reader.GetGuid(0),
                    reader.GetGuid(1),
                    reader.GetGuid(2),
                    reader.GetGuid(3),
                    reader.GetString(4),
                    total,
                    status == "paid" ? 0m : total,
                    "PKR",
                    status,
                    reader.GetFieldValue<DateOnly>(7)));
            }
        }

        await tx.CommitAsync(cancellationToken);
        return results;
    }

    public async Task<InvoiceSummaryDto> IssueInvoiceAsync(
        NpgsqlConnection connection,
        IssueInvoiceRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!tenantContext.IsResolved)
            throw new InvalidOperationException("Tenant context must be resolved.");

        if (request.Lines.Count == 0)
            throw new ArgumentException("An invoice must have at least one line item.", nameof(request));

        var schoolId = tenantContext.SchoolId!.Value;
        var id = Guid.NewGuid();
        var invoiceNo = $"INV-{DateTimeOffset.UtcNow:yyyyMMdd}-{id.ToString("N")[..6].ToUpperInvariant()}";
        var total = request.Lines.Sum(l => decimal.Round(l.Amount, 2, MidpointRounding.AwayFromZero));

        await using var tx = await connection.BeginTransactionAsync(cancellationToken);

        await using (var setRole = new NpgsqlCommand("SET LOCAL ROLE school_app;", connection, tx))
        {
            await setRole.ExecuteNonQueryAsync(cancellationToken);
        }

        await using (var setCtx = new NpgsqlCommand(
            "SELECT set_config('app.school_id', @schoolId, true), " +
            "set_config('app.user_id', @userId, true), " +
            "set_config('app.campus_scope', @campusScope, true);", connection, tx))
        {
            setCtx.Parameters.AddWithValue("schoolId", schoolId.ToString());
            setCtx.Parameters.AddWithValue("userId", tenantContext.UserId!.Value.ToString());
            setCtx.Parameters.AddWithValue("campusScope", tenantContext.CampusScopeValue);
            await setCtx.ExecuteNonQueryAsync(cancellationToken);
        }

        await using (var insertInv = new NpgsqlCommand(
            """
            INSERT INTO app.invoices
              (school_id, id, student_id, invoice_no, issued_on, due_date, total, status, campus_id)
            VALUES
              (@schoolId, @id, @studentId, @invoiceNo, CURRENT_DATE, @dueDate, @total, 'open', @campusId);
            """, connection, tx))
        {
            insertInv.Parameters.AddWithValue("schoolId", schoolId);
            insertInv.Parameters.AddWithValue("id", id);
            insertInv.Parameters.AddWithValue("studentId", request.StudentId);
            insertInv.Parameters.AddWithValue("invoiceNo", invoiceNo);
            insertInv.Parameters.AddWithValue("dueDate", request.DueDate);
            insertInv.Parameters.AddWithValue("total", total);
            insertInv.Parameters.AddWithValue("campusId", request.CampusId);
            await insertInv.ExecuteNonQueryAsync(cancellationToken);
        }

        await tx.CommitAsync(cancellationToken);

        return new InvoiceSummaryDto(id, schoolId, request.CampusId, request.StudentId, invoiceNo, total, total, "PKR", "open", request.DueDate);
    }
}
