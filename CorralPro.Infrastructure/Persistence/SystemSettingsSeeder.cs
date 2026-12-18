using CorralPro.Application.Common;
using Microsoft.EntityFrameworkCore;

namespace CorralPro.Infrastructure.Persistence;

public static class SystemSettingsSeeder
{
    public static async Task SeedDefaultsAsync(
        CorralDbContext dbContext,
        SupportWhatsAppOptions? whatsAppOptions = null,
        CancellationToken cancellationToken = default)
    {
        var existingKeys = await dbContext.SystemSettings
            .AsNoTracking()
            .Select(s => s.Key)
            .ToListAsync(cancellationToken);

        var existingSet = new HashSet<string>(existingKeys, StringComparer.OrdinalIgnoreCase);
        var missing = SystemSettingsDefaults.CreateSeedSettings(whatsAppOptions)
            .Where(s => !existingSet.Contains(s.Key))
            .ToList();

        if (missing.Count == 0)
            return;

        await dbContext.SystemSettings.AddRangeAsync(missing, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
