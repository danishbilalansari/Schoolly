using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Schoolly.BuildingBlocks.Tenancy;

namespace Schoolly.BuildingBlocks.Persistence;

/// <summary>
/// Sets PostgreSQL transaction-local RLS context variables whenever a transaction starts:
///   app.school_id, app.user_id, and app.campus_scope ("all" or comma-separated UUIDs).
/// Uses set_config(..., true) so pooled connections can never leak tenant context.
/// Fails closed when TenantContext is unresolved.
/// </summary>
public sealed class TenantRlsInterceptor(ITenantContext tenantContext) : DbTransactionInterceptor
{
    public override DbTransaction TransactionStarted(DbConnection connection, TransactionEndEventData eventData, DbTransaction result)
    {
        ApplyContext(result);
        return result;
    }

    public override async ValueTask<DbTransaction> TransactionStartedAsync(
        DbConnection connection,
        TransactionEndEventData eventData,
        DbTransaction result,
        CancellationToken cancellationToken = default)
    {
        await ApplyContextAsync(result, cancellationToken);
        return result;
    }

    private void ApplyContext(DbTransaction transaction)
    {
        using var command = CreateSetConfigCommand(transaction);
        command.ExecuteNonQuery();
    }

    private async Task ApplyContextAsync(DbTransaction transaction, CancellationToken cancellationToken)
    {
        await using var command = CreateSetConfigCommand(transaction);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private DbCommand CreateSetConfigCommand(DbTransaction transaction)
    {
        var command = transaction.Connection!.CreateCommand();
        command.Transaction = transaction;
        command.CommandText =
            "SELECT set_config('app.school_id', @schoolId, true), " +
            "set_config('app.user_id', @userId, true), " +
            "set_config('app.campus_scope', @campusScope, true);";

        var schoolId = command.CreateParameter();
        schoolId.ParameterName = "schoolId";
        schoolId.Value = tenantContext.SchoolId?.ToString() ?? string.Empty;
        command.Parameters.Add(schoolId);

        var userId = command.CreateParameter();
        userId.ParameterName = "userId";
        userId.Value = tenantContext.UserId?.ToString() ?? string.Empty;
        command.Parameters.Add(userId);

        var campusScope = command.CreateParameter();
        campusScope.ParameterName = "campusScope";
        campusScope.Value = tenantContext.CampusScopeValue;
        command.Parameters.Add(campusScope);

        return command;
    }
}
