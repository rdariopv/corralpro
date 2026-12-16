using CorralPro.Application.Interfaces;
using CorralPro.Domain.Entities;
using CorralPro.Domain.Enums;
using CorralPro.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CorralPro.Infrastructure.Repositories;

public sealed class AnimalQueryRepository(CorralDbContext dbContext) : IAnimalQueryRepository
{
    public async Task<IReadOnlyList<Animal>> SearchAsync(
        string? search,
        AnimalStage? stage,
        Guid? paddockId,
        AnimalStatus? status,
        CancellationToken cancellationToken = default)
    {
        IQueryable<Animal> query = dbContext.Animals.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(a =>
                a.EarTag.ToLower().Contains(term) ||
                (a.Name != null && a.Name.ToLower().Contains(term)) ||
                (a.BatchCode != null && a.BatchCode.ToLower().Contains(term)));
        }

        if (stage.HasValue)
            query = query.Where(a => a.Stage == stage.Value);

        if (paddockId.HasValue)
            query = query.Where(a => a.CurrentPaddockId == paddockId.Value);

        if (status.HasValue)
            query = query.Where(a => a.Status == status.Value);

        return await query.OrderBy(a => a.EarTag).ToListAsync(cancellationToken);
    }
}
