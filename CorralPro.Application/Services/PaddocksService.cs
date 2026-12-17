using CorralPro.Application.Common;
using CorralPro.Application.DTOs;
using CorralPro.Application.Interfaces;
using CorralPro.Domain.Entities;
using CorralPro.Domain.Enums;

namespace CorralPro.Application.Services;

public interface IPaddocksService
{
    Task<IReadOnlyList<PaddockDto>> ListAsync(CancellationToken cancellationToken = default);
    Task<PaddockDto> CreateAsync(CreatePaddockRequest request, CancellationToken cancellationToken = default);
    Task<MovePaddockResponseDto> MoveAsync(Guid paddockId, MovePaddockRequest request, CancellationToken cancellationToken = default);
}

public sealed class PaddocksService(
    ITenantContext tenantContext,
    IRepository<Paddock> paddockRepository,
    IRepository<PaddockMovement> movementRepository,
    IRepository<Animal> animalRepository,
    IRepository<Farm> farmRepository,
    IOutboxWriter outboxWriter,
    IUnitOfWork unitOfWork) : IPaddocksService
{
    public async Task<IReadOnlyList<PaddockDto>> ListAsync(CancellationToken cancellationToken = default)
    {
        var paddocks = await paddockRepository.ListAsync(null, cancellationToken);
        var now = DateTime.UtcNow;

        return paddocks.Select(p =>
        {
            var restDays = p.Status == PaddockStatus.Resting && p.LastExitAt.HasValue
                ? Math.Max(0, (int)(now - p.LastExitAt.Value).TotalDays)
                : 0;
            return new PaddockDto(
                p.Id, p.Code, p.Name, p.AreaHectares, p.ForageType, p.TargetRestDays,
                restDays, p.Status.ToString(), p.CostCenterCode, p.PolygonGeojson,
                p.LastEntryAt, p.LastExitAt);
        }).ToList();
    }

    public async Task<PaddockDto> CreateAsync(CreatePaddockRequest request, CancellationToken cancellationToken = default)
    {
        if (!tenantContext.HasTenant)
            throw new UnauthorizedAppException("Authenticated farm context required.");

        var farmId = tenantContext.FarmId!.Value;
        var code = request.Code.Trim().ToUpperInvariant();
        var existing = await paddockRepository.ListAsync(p => p.Code == code, cancellationToken);
        if (existing.Count > 0)
        {
            throw new ConflictAppException($"Paddock with code '{code}' already exists.");
        }

        var paddock = new Paddock
        {
            Id = Guid.NewGuid(),
            FarmId = farmId,
            Code = code,
            Name = request.Name.Trim(),
            AreaHectares = request.AreaHectares,
            ForageType = request.ForageType?.Trim(),
            TargetRestDays = request.TargetRestDays > 0 ? request.TargetRestDays : 30,
            Status = PaddockStatus.Resting,
            CostCenterCode = string.IsNullOrWhiteSpace(request.CostCenterCode) ? "GRAZING" : request.CostCenterCode.Trim(),
            PolygonGeojson = request.PolygonGeojson
        };

        await paddockRepository.AddAsync(paddock, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return new PaddockDto(
            paddock.Id, paddock.Code, paddock.Name, paddock.AreaHectares, paddock.ForageType,
            paddock.TargetRestDays, 0, paddock.Status.ToString(), paddock.CostCenterCode,
            paddock.PolygonGeojson, paddock.LastEntryAt, paddock.LastExitAt);
    }

    public async Task<MovePaddockResponseDto> MoveAsync(Guid paddockId, MovePaddockRequest request, CancellationToken cancellationToken = default)
    {
        if (!tenantContext.HasTenant || !tenantContext.UserId.HasValue)
            throw new UnauthorizedAppException("Authenticated farm and user context required.");

        var farmId = tenantContext.FarmId!.Value;
        var paddock = await paddockRepository.GetByIdAsync(paddockId, cancellationToken)
            ?? throw new NotFoundAppException("Paddock not found.");

        var movedAt = request.MovedAt ?? DateTime.UtcNow;
        int? restDaysAchieved = null;
        var earlyEntryWarning = false;

        if (request.MovementType == MovementType.Entry)
        {
            if (paddock.LastExitAt.HasValue)
            {
                restDaysAchieved = Math.Max(0, (int)(movedAt - paddock.LastExitAt.Value).TotalDays);
                earlyEntryWarning = restDaysAchieved.Value < paddock.TargetRestDays;
            }
            paddock.Status = PaddockStatus.Occupied;
            paddock.LastEntryAt = movedAt;
        }
        else
        {
            paddock.Status = PaddockStatus.Resting;
            paddock.LastExitAt = movedAt;
        }

        paddock.UpdatedAt = DateTime.UtcNow;
        paddockRepository.Update(paddock);

        var farm = await farmRepository.GetByIdAsync(farmId, cancellationToken);
        var isOutsideFarm = farm is not null && GeoFenceHelper.IsOutsideFarm(
            farm.CorralLat, farm.CorralLng, farm.AllowedRadiusMeters, request.Latitude, request.Longitude);

        var movement = new PaddockMovement
        {
            Id = Guid.NewGuid(),
            FarmId = farmId,
            PaddockId = paddockId,
            AnimalId = request.AnimalId,
            MovedByUserId = tenantContext.UserId.Value,
            MovementType = request.MovementType,
            HeadCount = request.HeadCount > 0 ? request.HeadCount : 1,
            RestDaysAchieved = restDaysAchieved,
            ForageKgSqm = request.ForageKgSqm,
            Latitude = request.Latitude,
            Longitude = request.Longitude,
            IsOutsideFarm = isOutsideFarm,
            Notes = request.Notes,
            MovedAt = movedAt
        };
        await movementRepository.AddAsync(movement, cancellationToken);

        if (request.AnimalId.HasValue)
        {
            var animal = await animalRepository.GetByIdAsync(request.AnimalId.Value, cancellationToken)
                ?? throw new NotFoundAppException("Animal not found.");
            animal.CurrentPaddockId = request.MovementType == MovementType.Entry ? paddockId : null;
            animal.UpdatedAt = DateTime.UtcNow;
            animalRepository.Update(animal);
        }

        await outboxWriter.EnqueueAsync(
            farmId,
            "ANIMAL_MOVED",
            paddock.CostCenterCode,
            "PaddockMovement",
            movement.Id,
            new
            {
                paddockMovementId = movement.Id,
                paddockId,
                paddockCode = paddock.Code,
                animalId = request.AnimalId,
                movementType = movement.MovementType.ToString(),
                headCount = movement.HeadCount,
                restDaysAchieved,
                earlyEntryWarning
            },
            movedAt,
            cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return new MovePaddockResponseDto(
            movement.Id,
            paddockId,
            movement.MovementType.ToString(),
            restDaysAchieved,
            earlyEntryWarning,
            paddock.Status.ToString());
    }
}
