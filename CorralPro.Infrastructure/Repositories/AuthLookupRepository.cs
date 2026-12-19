using CorralPro.Application.Interfaces;
using CorralPro.Domain.Entities;
using CorralPro.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CorralPro.Infrastructure.Repositories;

public sealed class AuthLookupRepository(CorralDbContext dbContext) : IAuthLookupRepository
{
    public async Task<User?> FindActiveUserByEmailAsync(string email, CancellationToken cancellationToken = default)
        => await dbContext.Users
            .IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Email == email && u.DeletedAt == null && u.IsActive, cancellationToken);

    public async Task<Farm?> GetFarmByIdUnfilteredAsync(Guid farmId, CancellationToken cancellationToken = default)
        => await dbContext.Farms
            .IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(f => f.Id == farmId && f.DeletedAt == null, cancellationToken);

    public async Task<FarmRole?> GetFarmRoleByIdUnfilteredAsync(Guid farmRoleId, CancellationToken cancellationToken = default)
        => await dbContext.FarmRoles
            .IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(r => r.Id == farmRoleId && r.IsActive, cancellationToken);

    public async Task<bool> EmailExistsAsync(string email, CancellationToken cancellationToken = default)
        => await dbContext.Users
            .IgnoreQueryFilters()
            .AnyAsync(u => u.Email == email && u.DeletedAt == null, cancellationToken);

    public async Task RegisterFarmAndOwnerAsync(
        Farm farm,
        User owner,
        IReadOnlyList<FarmRole>? defaultRoles = null,
        IReadOnlyList<AnimalType>? defaultAnimalTypes = null,
        CancellationToken cancellationToken = default)
    {
        if (!dbContext.Database.IsRelational())
        {
            await dbContext.Farms.AddAsync(farm, cancellationToken);
            if (defaultRoles is { Count: > 0 })
            {
                await dbContext.FarmRoles.AddRangeAsync(defaultRoles, cancellationToken);
            }
            if (defaultAnimalTypes is { Count: > 0 })
            {
                await dbContext.AnimalTypes.AddRangeAsync(defaultAnimalTypes, cancellationToken);
            }
            await dbContext.Users.AddAsync(owner, cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);
            return;
        }

        var strategy = dbContext.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            await using var tx = await dbContext.Database.BeginTransactionAsync(cancellationToken);
            // Set app.farm_id within the transaction so strict PostgreSQL RLS allows inserting the initial roles and owner user.
            await dbContext.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT set_config('app.farm_id', {farm.Id.ToString()}, true);",
                cancellationToken);

            await dbContext.Farms.AddAsync(farm, cancellationToken);
            if (defaultRoles is { Count: > 0 })
            {
                await dbContext.FarmRoles.AddRangeAsync(defaultRoles, cancellationToken);
            }
            if (defaultAnimalTypes is { Count: > 0 })
            {
                await dbContext.AnimalTypes.AddRangeAsync(defaultAnimalTypes, cancellationToken);
            }
            await dbContext.Users.AddAsync(owner, cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);
        });
    }
}
