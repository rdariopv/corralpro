using CorralPro.Application.Interfaces;
using CorralPro.Domain.Entities;
using CorralPro.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CorralPro.Infrastructure.Repositories;

public sealed class AdminLicenseRepository(CorralDbContext dbContext) : IAdminLicenseRepository
{
    public async Task<IReadOnlyList<Farm>> ListAllFarmsUnfilteredAsync(CancellationToken cancellationToken = default)
        => await dbContext.Farms
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(f => f.DeletedAt == null)
            .OrderByDescending(f => f.CreatedAt)
            .ToListAsync(cancellationToken);

    public async Task<Farm?> GetFarmByIdUnfilteredAsync(Guid farmId, CancellationToken cancellationToken = default)
        => await dbContext.Farms
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(f => f.Id == farmId && f.DeletedAt == null, cancellationToken);

    public async Task ConfirmPaymentTransactionAsync(
        Farm farm,
        SubscriptionPayment payment,
        IntegrationEvent auditOutboxEvent,
        CancellationToken cancellationToken = default)
    {
        if (!dbContext.Database.IsRelational())
        {
            dbContext.Farms.Update(farm);
            await dbContext.SubscriptionPayments.AddAsync(payment, cancellationToken);
            await dbContext.IntegrationEvents.AddAsync(auditOutboxEvent, cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);
            return;
        }

        var strategy = dbContext.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            await using var tx = await dbContext.Database.BeginTransactionAsync(cancellationToken);
            await dbContext.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT set_config('app.farm_id', {farm.Id.ToString()}, true);",
                cancellationToken);

            dbContext.Farms.Update(farm);
            await dbContext.SubscriptionPayments.AddAsync(payment, cancellationToken);
            await dbContext.IntegrationEvents.AddAsync(auditOutboxEvent, cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);
        });
    }
}
