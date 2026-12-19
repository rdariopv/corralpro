using CorralPro.Application.Common;
using CorralPro.Application.DTOs;
using CorralPro.Application.Interfaces;
using CorralPro.Domain.Entities;
using CorralPro.Domain.Enums;

namespace CorralPro.Application.Services;

public interface IAnimalTypesService
{
    Task<IReadOnlyList<AnimalTypeDto>> ListAsync(bool includeInactive = false, CancellationToken cancellationToken = default);
    Task<AnimalTypeDto> CreateAsync(CreateAnimalTypeRequest request, CancellationToken cancellationToken = default);
    Task<AnimalTypeDto> UpdateAsync(Guid animalTypeId, UpdateAnimalTypeRequest request, CancellationToken cancellationToken = default);
    Task DeleteAsync(Guid animalTypeId, CancellationToken cancellationToken = default);
}

public sealed class AnimalTypesService(
    ITenantContext tenantContext,
    IRepository<AnimalType> animalTypeRepository,
    IRepository<Animal> animalRepository,
    IUnitOfWork unitOfWork) : IAnimalTypesService
{
    public async Task<IReadOnlyList<AnimalTypeDto>> ListAsync(bool includeInactive = false, CancellationToken cancellationToken = default)
    {
        if (!tenantContext.HasTenant)
            throw new UnauthorizedAppException("Authenticated farm context required.");

        var farmId = tenantContext.FarmId!.Value;
        var all = await animalTypeRepository.ListAsync(null, cancellationToken);
        if (all.Count == 0)
        {
            var seeded = DefaultAnimalTypesCatalog.CreateDefaultsForFarm(farmId);
            foreach (var item in seeded)
            {
                await animalTypeRepository.AddAsync(item, cancellationToken);
            }
            await unitOfWork.SaveChangesAsync(cancellationToken);
            all = seeded;
        }

        return all
            .Where(t => includeInactive || t.IsActive)
            .OrderByDescending(t => t.IsSystemDefault)
            .ThenBy(t => t.Name)
            .Select(MapType)
            .ToList();
    }

    public async Task<AnimalTypeDto> CreateAsync(CreateAnimalTypeRequest request, CancellationToken cancellationToken = default)
    {
        EnsureCanManageCatalog();

        var name = (request.Name ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(name))
            throw new BadRequestAppException("Animal type name is required.");

        var code = string.IsNullOrWhiteSpace(request.Code)
            ? NormalizeCode(name)
            : NormalizeCode(request.Code);

        var existing = await animalTypeRepository.ListAsync(t => t.Code == code, cancellationToken);
        if (existing.Count > 0)
            throw new ConflictAppException($"Animal type with code '{code}' already exists in this farm.");

        var now = DateTime.UtcNow;
        var entity = new AnimalType
        {
            Id = Guid.NewGuid(),
            FarmId = tenantContext.FarmId!.Value,
            Code = code,
            Name = name,
            DefaultStage = request.DefaultStage,
            DefaultSex = request.DefaultSex,
            IsSystemDefault = false,
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now
        };

        await animalTypeRepository.AddAsync(entity, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return MapType(entity);
    }

    public async Task<AnimalTypeDto> UpdateAsync(Guid animalTypeId, UpdateAnimalTypeRequest request, CancellationToken cancellationToken = default)
    {
        EnsureCanManageCatalog();

        var name = (request.Name ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(name))
            throw new BadRequestAppException("Animal type name is required.");

        var entity = await animalTypeRepository.GetByIdAsync(animalTypeId, cancellationToken)
            ?? throw new NotFoundAppException("Animal type not found.");

        entity.Name = name;
        entity.DefaultStage = request.DefaultStage;
        entity.DefaultSex = request.DefaultSex;
        entity.IsActive = request.IsActive;
        entity.UpdatedAt = DateTime.UtcNow;

        animalTypeRepository.Update(entity);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return MapType(entity);
    }

    public async Task DeleteAsync(Guid animalTypeId, CancellationToken cancellationToken = default)
    {
        EnsureCanManageCatalog();

        var entity = await animalTypeRepository.GetByIdAsync(animalTypeId, cancellationToken)
            ?? throw new NotFoundAppException("Animal type not found.");

        if (entity.IsSystemDefault)
            throw new ConflictAppException("System default animal types cannot be deleted; deactivate them instead.");

        var inUse = await animalRepository.ListAsync(a => a.AnimalTypeId == animalTypeId && a.IsActive, cancellationToken);
        if (inUse.Count > 0)
            throw new ConflictAppException("Cannot delete an animal type assigned to active animals.");

        entity.IsActive = false;
        entity.UpdatedAt = DateTime.UtcNow;
        animalTypeRepository.Update(entity);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private void EnsureCanManageCatalog()
    {
        if (!tenantContext.HasTenant)
            throw new UnauthorizedAppException("Authenticated farm context required.");

        var isAllowed = string.Equals(tenantContext.Role, UserRole.Owner.ToString(), StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(tenantContext.Role, UserRole.Manager.ToString(), StringComparison.OrdinalIgnoreCase);
        if (!isAllowed)
            throw new ForbiddenAppException("Only farm Owner or Manager can register or edit animal types.");
    }

    private static string NormalizeCode(string raw)
    {
        var chars = raw.Trim().ToUpperInvariant()
            .Select(c => char.IsLetterOrDigit(c) ? c : '_')
            .ToArray();
        var collapsed = string.Join('_', new string(chars).Split('_', StringSplitOptions.RemoveEmptyEntries));
        if (string.IsNullOrWhiteSpace(collapsed))
            collapsed = $"TYPE_{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}";
        return collapsed.Length > 40 ? collapsed[..40] : collapsed;
    }

    private static AnimalTypeDto MapType(AnimalType t) => new(
        t.Id,
        t.Code,
        t.Name,
        t.DefaultStage.ToString(),
        t.DefaultSex?.ToString(),
        t.IsSystemDefault,
        t.IsActive,
        t.UpdatedAt);
}
