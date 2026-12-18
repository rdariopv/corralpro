using CorralPro.Application.Interfaces;
using CorralPro.Domain.Entities;
using CorralPro.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CorralPro.Infrastructure.Repositories;

public sealed class SystemSettingsRepository(CorralDbContext dbContext) : ISystemSettingsRepository
{
    public async Task<IReadOnlyList<SystemSetting>> ListAllAsync(CancellationToken cancellationToken = default)
        => await dbContext.SystemSettings
            .AsNoTracking()
            .OrderBy(s => s.Key)
            .ToListAsync(cancellationToken);

    public async Task UpsertManyAsync(IReadOnlyList<SystemSetting> settings, CancellationToken cancellationToken = default)
    {
        var keys = settings.Select(s => s.Key).ToList();
        var existing = await dbContext.SystemSettings
            .Where(s => keys.Contains(s.Key))
            .ToDictionaryAsync(s => s.Key, StringComparer.OrdinalIgnoreCase, cancellationToken);

        foreach (var item in settings)
        {
            if (existing.TryGetValue(item.Key, out var row))
            {
                row.Value = item.Value;
                row.UpdatedAt = item.UpdatedAt;
                row.UpdatedBy = item.UpdatedBy;
            }
            else
            {
                await dbContext.SystemSettings.AddAsync(item, cancellationToken);
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
