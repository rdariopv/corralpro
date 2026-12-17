using CorralPro.Application.Common;
using CorralPro.Application.DTOs;
using CorralPro.Application.Interfaces;
using CorralPro.Domain.Entities;
using CorralPro.Domain.Enums;

namespace CorralPro.Application.Services;

public interface IFarmEventsService
{
    Task<IReadOnlyList<FarmEventDto>> ListAsync(FarmEventCategory? category, string? search, CancellationToken cancellationToken = default);
    Task<FarmEventDto> CreateAsync(CreateFarmEventRequest request, CancellationToken cancellationToken = default);
    Task<FarmEvent> RecordWithRulesAsync(
        Guid farmId,
        Guid workerId,
        CreateFarmEventRequest request,
        CancellationToken cancellationToken = default);
}

public sealed class FarmEventsService(
    ITenantContext tenantContext,
    IRepository<FarmEvent> farmEventRepository,
    IRepository<Farm> farmRepository,
    IRepository<Animal> animalRepository,
    IRepository<Paddock> paddockRepository,
    IOutboxWriter outboxWriter,
    IUnitOfWork unitOfWork) : IFarmEventsService
{
    public async Task<IReadOnlyList<FarmEventDto>> ListAsync(
        FarmEventCategory? category,
        string? search,
        CancellationToken cancellationToken = default)
    {
        var events = await farmEventRepository.ListAsync(
            e => !category.HasValue || e.EventCategory == category.Value,
            cancellationToken);

        var animals = (await animalRepository.ListAsync(null, cancellationToken)).ToDictionary(a => a.Id);
        var paddocks = (await paddockRepository.ListAsync(null, cancellationToken)).ToDictionary(p => p.Id);

        var term = search?.Trim().ToLowerInvariant();
        return events
            .OrderByDescending(e => e.RecordedAt)
            .Where(e =>
            {
                if (string.IsNullOrEmpty(term)) return true;
                var earTag = e.AnimalId.HasValue && animals.TryGetValue(e.AnimalId.Value, out var a)
                    ? a.EarTag.ToLowerInvariant()
                    : string.Empty;
                return e.Title.ToLowerInvariant().Contains(term) ||
                       (e.Notes?.ToLowerInvariant().Contains(term) ?? false) ||
                       earTag.Contains(term);
            })
            .Select(e => new FarmEventDto(
                e.Id,
                e.WorkerId,
                e.AnimalId,
                e.AnimalId.HasValue && animals.TryGetValue(e.AnimalId.Value, out var a) ? a.EarTag : null,
                e.PaddockId,
                e.PaddockId.HasValue && paddocks.TryGetValue(e.PaddockId.Value, out var p) ? p.Code : null,
                e.EventCategory.ToString(),
                e.Title,
                e.Notes,
                e.CalfGender,
                e.CalfTagNumber,
                e.PhotoUrl,
                e.RecordedAt,
                e.GpsLat,
                e.GpsLng,
                e.CreatedAt))
            .ToList();
    }

    public async Task<FarmEventDto> CreateAsync(CreateFarmEventRequest request, CancellationToken cancellationToken = default)
    {
        if (!tenantContext.HasTenant || !tenantContext.UserId.HasValue)
            throw new UnauthorizedAppException("Authenticated farm and user context required.");
        if (string.IsNullOrWhiteSpace(request.Title))
            throw new BadRequestAppException("Event title is required.");

        var evt = await RecordWithRulesAsync(
            tenantContext.FarmId!.Value,
            tenantContext.UserId.Value,
            request,
            cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        string? earTag = null;
        if (evt.AnimalId.HasValue)
        {
            earTag = (await animalRepository.GetByIdAsync(evt.AnimalId.Value, cancellationToken))?.EarTag;
        }
        string? paddockCode = null;
        if (evt.PaddockId.HasValue)
        {
            paddockCode = (await paddockRepository.GetByIdAsync(evt.PaddockId.Value, cancellationToken))?.Code;
        }

        return new FarmEventDto(
            evt.Id,
            evt.WorkerId,
            evt.AnimalId,
            earTag,
            evt.PaddockId,
            paddockCode,
            evt.EventCategory.ToString(),
            evt.Title,
            evt.Notes,
            evt.CalfGender,
            evt.CalfTagNumber,
            evt.PhotoUrl,
            evt.RecordedAt,
            evt.GpsLat,
            evt.GpsLng,
            evt.CreatedAt);
    }

    public async Task<FarmEvent> RecordWithRulesAsync(
        Guid farmId,
        Guid workerId,
        CreateFarmEventRequest request,
        CancellationToken cancellationToken = default)
    {
        var recordedAt = (request.RecordedAt ?? DateTime.UtcNow).ToUniversalTime();
        var farm = await farmRepository.GetByIdAsync(farmId, cancellationToken);
        var isOutsideFarm = farm is not null && GeoFenceHelper.IsOutsideFarm(
            farm.CorralLat, farm.CorralLng, farm.AllowedRadiusMeters, request.GpsLat, request.GpsLng);

        var evt = new FarmEvent
        {
            Id = request.Id ?? Guid.NewGuid(),
            FarmId = farmId,
            WorkerId = workerId,
            AnimalId = request.AnimalId,
            PaddockId = request.PaddockId,
            EventCategory = request.EventCategory,
            Title = request.Title.Trim(),
            Notes = request.Notes?.Trim(),
            CalfGender = NormalizeCalfGender(request.CalfGender),
            CalfTagNumber = string.IsNullOrWhiteSpace(request.CalfTagNumber) ? null : request.CalfTagNumber.Trim(),
            PhotoUrl = request.PhotoUrl,
            RecordedAt = recordedAt,
            GpsLat = request.GpsLat,
            GpsLng = request.GpsLng,
            IsOutsideFarm = isOutsideFarm
        };

        await farmEventRepository.AddAsync(evt, cancellationToken);

        Animal? targetAnimal = null;
        if (evt.AnimalId.HasValue)
        {
            targetAnimal = await animalRepository.GetByIdAsync(evt.AnimalId.Value, cancellationToken);
        }

        var costCenter = targetAnimal?.CostCenterCode ?? "FARM-GEN";

        if (evt.EventCategory == FarmEventCategory.BIRTH && targetAnimal is not null)
        {
            targetAnimal.BirthCount += 1;
            targetAnimal.LastBirthDate = recordedAt;
            targetAnimal.ProductiveStatus = ProductiveStatus.MILKING;
            targetAnimal.Stage = AnimalStage.MilkingCow;
            targetAnimal.UpdatedAt = DateTime.UtcNow;
            animalRepository.Update(targetAnimal);

            if (!string.IsNullOrWhiteSpace(evt.CalfTagNumber))
            {
                var existingCalf = await animalRepository.ListAsync(
                    a => a.EarTag == evt.CalfTagNumber,
                    cancellationToken);

                if (existingCalf.Count == 0)
                {
                    var calfSex = evt.CalfGender == "M" ? AnimalSex.M : AnimalSex.F;
                    var calf = new Animal
                    {
                        Id = Guid.NewGuid(),
                        FarmId = farmId,
                        CurrentPaddockId = evt.PaddockId ?? targetAnimal.CurrentPaddockId,
                        EarTag = evt.CalfTagNumber,
                        Breed = targetAnimal.Breed,
                        Sex = calfSex,
                        BirthDate = DateOnly.FromDateTime(recordedAt),
                        Stage = AnimalStage.Calf,
                        ProductiveStatus = ProductiveStatus.GROWING,
                        IsActive = true,
                        Status = AnimalStatus.Active,
                        CostCenterCode = costCenter
                    };
                    await animalRepository.AddAsync(calf, cancellationToken);
                }
            }

            await outboxWriter.EnqueueAsync(
                farmId,
                "ANIMAL_BIRTH",
                costCenter,
                "FarmEvent",
                evt.Id,
                new
                {
                    farmEventId = evt.Id,
                    motherAnimalId = targetAnimal.Id,
                    motherEarTag = targetAnimal.EarTag,
                    birthCount = targetAnimal.BirthCount,
                    calfGender = evt.CalfGender,
                    calfTagNumber = evt.CalfTagNumber,
                    recordedAt = evt.RecordedAt
                },
                evt.RecordedAt,
                cancellationToken);
        }
        else if (evt.EventCategory == FarmEventCategory.DEATH && targetAnimal is not null)
        {
            targetAnimal.IsActive = false;
            targetAnimal.Status = AnimalStatus.Dead;
            targetAnimal.UpdatedAt = DateTime.UtcNow;
            animalRepository.Update(targetAnimal);

            await outboxWriter.EnqueueAsync(
                farmId,
                "ANIMAL_DEATH",
                costCenter,
                "FarmEvent",
                evt.Id,
                new
                {
                    farmEventId = evt.Id,
                    animalId = targetAnimal.Id,
                    earTag = targetAnimal.EarTag,
                    cause = evt.Notes ?? evt.Title,
                    recordedAt = evt.RecordedAt
                },
                evt.RecordedAt,
                cancellationToken);
        }
        else
        {
            var eventType = evt.EventCategory switch
            {
                FarmEventCategory.BIRTH => "ANIMAL_BIRTH",
                FarmEventCategory.DEATH => "ANIMAL_DEATH",
                _ => "FARM_EVENT_RECORDED"
            };

            await outboxWriter.EnqueueAsync(
                farmId,
                eventType,
                costCenter,
                "FarmEvent",
                evt.Id,
                new
                {
                    farmEventId = evt.Id,
                    eventCategory = evt.EventCategory.ToString(),
                    animalId = evt.AnimalId,
                    paddockId = evt.PaddockId,
                    title = evt.Title,
                    notes = evt.Notes,
                    recordedAt = evt.RecordedAt
                },
                evt.RecordedAt,
                cancellationToken);
        }

        return evt;
    }

    private static string? NormalizeCalfGender(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        return raw.Trim().ToUpperInvariant() switch
        {
            "M" or "MALE" or "MACHO" => "M",
            "F" or "FEMALE" or "HEMBRA" => "F",
            _ => raw.Trim().ToUpperInvariant()
        };
    }
}
