using CorralPro.Application.Interfaces;
using CorralPro.Domain.Entities;
using CorralPro.Domain.Enums;
using CorralPro.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CorralPro.Infrastructure.Repositories;

public sealed class OutboxRepository(CorralDbContext dbContext) : IOutboxRepository
{
    public async Task<IReadOnlyList<IntegrationEvent>> GetPendingBatchAsync(int batchSize, CancellationToken cancellationToken = default)
        => await dbContext.IntegrationEvents
            .IgnoreQueryFilters()
            .Where(e => e.Status == IntegrationEventStatus.Pending)
            .OrderBy(e => e.OccurredAt)
            .Take(batchSize)
            .ToListAsync(cancellationToken);

    public async Task SaveBatchChangesAsync(CancellationToken cancellationToken = default)
        => await dbContext.SaveChangesAsync(cancellationToken);
}
