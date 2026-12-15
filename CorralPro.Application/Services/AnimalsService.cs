using CorralPro.Application.Common;
using CorralPro.Application.DTOs;
using CorralPro.Application.Interfaces;
using CorralPro.Domain.Entities;
using CorralPro.Domain.Enums;

namespace CorralPro.Application.Services;

public interface IAnimalsService
{
    Task<IReadOnlyList<AnimalDto>> ListAsync(string? search, AnimalStage? stage, Guid? paddockId, AnimalStatus? status, CancellationToken cancellationToken = default);
    Task<AnimalDto> CreateAsync(CreateAnimalRequest request, CancellationToken cancellationToken = default);
    Task<AnimalKardexResponseDto> GetKardexAsync(Guid animalId, CancellationToken cancellationToken = default);
    Task<KardexTimelineItemDto> AddKardexEventAsync(Guid animalId, CreateKardexEventRequest request, CancellationToken cancellationToken = default);
}

public sealed class AnimalsService(
    ITenantContext tenantContext,
    IAnimalQueryRepository animalQueryRepository,
    IRepository<Animal> animalRepository,
    IRepository<AnimalKardexEvent> kardexRepository,
    IRepository<MilkingRecord> milkingRepository,
    IRepository<FeedingRation> feedingRepository,
    IRepository<PaddockMovement> movementRepository,
    IOutboxWriter outboxWriter,
    IUnitOfWork unitOfWork) : IAnimalsService
{
    public async Task<IReadOnlyList<AnimalDto>> ListAsync(
        string? search,
        AnimalStage? stage,
        Guid? paddockId,
        AnimalStatus? status,
        CancellationToken cancellationToken = default)
    {
        var animals = await animalQueryRepository.SearchAsync(search, stage, paddockId, status, cancellationToken);
        return animals.Select(MapAnimal).ToList();
    }

    public async Task<AnimalDto> CreateAsync(CreateAnimalRequest request, CancellationToken cancellationToken = default)
    {
        if (!tenantContext.HasTenant)
            throw new UnauthorizedAppException("Authenticated farm context required.");

        var farmId = tenantContext.FarmId!.Value;
        var existing = await animalQueryRepository.SearchAsync(request.EarTag.Trim(), null, null, null, cancellationToken);
        if (existing.Any(a => a.EarTag.Equals(request.EarTag.Trim(), StringComparison.OrdinalIgnoreCase)))
        {
            throw new ConflictAppException($"Animal with ear tag '{request.EarTag}' already exists in this farm.");
        }

        var animal = new Animal
        {
            Id = Guid.NewGuid(),
            FarmId = farmId,
            CurrentPaddockId = request.CurrentPaddockId,
            EarTag = request.EarTag.Trim(),
            Name = request.Name?.Trim(),
            Breed = request.Breed?.Trim(),
            Sex = request.Sex,
            BirthDate = request.BirthDate,
            WeightKg = request.WeightKg,
            Stage = request.Stage,
            Status = AnimalStatus.Active,
            CostCenterCode = string.IsNullOrWhiteSpace(request.CostCenterCode) ? "HERD" : request.CostCenterCode.Trim()
        };

        await animalRepository.AddAsync(animal, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return MapAnimal(animal);
    }

    public async Task<AnimalKardexResponseDto> GetKardexAsync(Guid animalId, CancellationToken cancellationToken = default)
    {
        var animal = await animalRepository.GetByIdAsync(animalId, cancellationToken)
            ?? throw new NotFoundAppException("Animal not found.");

        var kardexEvents = await kardexRepository.ListAsync(k => k.AnimalId == animalId, cancellationToken);
        var milkings = await milkingRepository.ListAsync(m => m.AnimalId == animalId, cancellationToken);
        var rations = await feedingRepository.ListAsync(f => f.AnimalId == animalId, cancellationToken);
        var movements = await movementRepository.ListAsync(m => m.AnimalId == animalId, cancellationToken);

        var timeline = new List<KardexTimelineItemDto>();

        timeline.AddRange(kardexEvents.Select(k => new KardexTimelineItemDto(
            k.Id, "KardexEvent", k.EventType.ToString(), k.Title, k.Description,
            k.QuantityValue, k.Unit, k.CostAmount, k.PhotoUrl, k.OccurredAt)));

        timeline.AddRange(milkings.Select(m => new KardexTimelineItemDto(
            m.Id, "MilkingRecord", "Milking", $"{m.SessionShift} Milking ({m.CaptureMethod})",
            m.VoiceTranscript ?? m.OcrRawText, m.Liters, "L", 0m, m.PhotoUrl, m.MilkedAt)));

        timeline.AddRange(rations.Select(r => new KardexTimelineItemDto(
            r.Id, "FeedingRation", "Feeding", r.FeedName, r.Notes,
            r.QuantityKg, "kg", r.TotalCost, null, r.GivenAt)));

        timeline.AddRange(movements.Select(mv => new KardexTimelineItemDto(
            mv.Id, "PaddockMovement", mv.MovementType.ToString(), $"Paddock {mv.MovementType}",
            mv.Notes, mv.ForageKgSqm, "kg/m2", 0m, null, mv.MovedAt)));

        var ordered = timeline.OrderByDescending(t => t.OccurredAt).ToList();
        return new AnimalKardexResponseDto(MapAnimal(animal), ordered);
    }

    public async Task<KardexTimelineItemDto> AddKardexEventAsync(Guid animalId, CreateKardexEventRequest request, CancellationToken cancellationToken = default)
    {
        if (!tenantContext.HasTenant || !tenantContext.UserId.HasValue)
            throw new UnauthorizedAppException("Authenticated farm and user context required.");

        var animal = await animalRepository.GetByIdAsync(animalId, cancellationToken)
            ?? throw new NotFoundAppException("Animal not found.");

        var occurredAt = request.OccurredAt ?? DateTime.UtcNow;
        var evt = new AnimalKardexEvent
        {
            Id = Guid.NewGuid(),
            FarmId = tenantContext.FarmId!.Value,
            AnimalId = animalId,
            RecordedByUserId = tenantContext.UserId.Value,
            EventType = request.EventType,
            Title = request.Title.Trim(),
            Description = request.Description,
            QuantityValue = request.QuantityValue,
            Unit = request.Unit,
            CostAmount = request.CostAmount,
            PhotoUrl = request.PhotoUrl,
            Latitude = request.Latitude,
            Longitude = request.Longitude,
            OccurredAt = occurredAt
        };

        await kardexRepository.AddAsync(evt, cancellationToken);

        if (request.EventType == KardexEventType.Weight && request.QuantityValue.HasValue)
        {
            animal.WeightKg = request.QuantityValue.Value;
            animal.UpdatedAt = DateTime.UtcNow;
            animalRepository.Update(animal);
        }
        else if (request.EventType is KardexEventType.Sale or KardexEventType.Death)
        {
            animal.Status = request.EventType == KardexEventType.Sale ? AnimalStatus.Sold : AnimalStatus.Dead;
            animal.UpdatedAt = DateTime.UtcNow;
            animalRepository.Update(animal);
        }

        await outboxWriter.EnqueueAsync(
            tenantContext.FarmId.Value,
            "KARDEX_RECORDED",
            animal.CostCenterCode,
            "AnimalKardexEvent",
            evt.Id,
            new
            {
                kardexEventId = evt.Id,
                animalId = animal.Id,
                earTag = animal.EarTag,
                eventType = evt.EventType.ToString(),
                title = evt.Title,
                costAmount = evt.CostAmount
            },
            evt.OccurredAt,
            cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return new KardexTimelineItemDto(
            evt.Id, "KardexEvent", evt.EventType.ToString(), evt.Title, evt.Description,
            evt.QuantityValue, evt.Unit, evt.CostAmount, evt.PhotoUrl, evt.OccurredAt);
    }

    private static AnimalDto MapAnimal(Animal a) => new(
        a.Id, a.CurrentPaddockId, a.EarTag, a.Name, a.Breed, a.Sex.ToString(),
        a.BirthDate, a.WeightKg, a.Stage.ToString(), a.Status.ToString(),
        a.CostCenterCode, a.PhotoUrl, a.UpdatedAt);
}
