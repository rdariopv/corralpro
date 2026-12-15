using System.Data.Common;
using CorralPro.Application.Interfaces;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace CorralPro.Infrastructure.Persistence;

/// <summary>
/// Sets PostgreSQL transaction-local variable app.farm_id so Neon/PgBouncer transaction pooling
/// enforces Row-Level Security (RLS) on every opened transaction.
/// </summary>
public sealed class TenantConnectionInterceptor(ITenantContext tenantContext) : DbTransactionInterceptor
{
    public override DbTransaction TransactionStarted(
        DbConnection connection,
        TransactionEndEventData eventData,
        DbTransaction result)
    {
        if (tenantContext.HasTenant)
        {
            ApplyTenantSetting(connection, result, tenantContext.FarmId!.Value);
        }

        return result;
    }

    public override async ValueTask<DbTransaction> TransactionStartedAsync(
        DbConnection connection,
        TransactionEndEventData eventData,
        DbTransaction result,
        CancellationToken cancellationToken = default)
    {
        if (tenantContext.HasTenant)
        {
            await ApplyTenantSettingAsync(connection, result, tenantContext.FarmId!.Value, cancellationToken);
        }

        return result;
    }

    private static void ApplyTenantSetting(DbConnection connection, DbTransaction transaction, Guid farmId)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT set_config('app.farm_id', @farmId, true);";
        var param = command.CreateParameter();
        param.ParameterName = "@farmId";
        param.Value = farmId.ToString();
        command.Parameters.Add(param);
        command.ExecuteNonQuery();
    }

    private static async Task ApplyTenantSettingAsync(
        DbConnection connection,
        DbTransaction transaction,
        Guid farmId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT set_config('app.farm_id', @farmId, true);";
        var param = command.CreateParameter();
        param.ParameterName = "@farmId";
        param.Value = farmId.ToString();
        command.Parameters.Add(param);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
