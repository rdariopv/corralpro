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
    Task<AnimalDto> UpdateAsync(Guid animalId, UpdateAnimalRequest request, CancellationToken cancellationToken = default);
    Task<BatchLoadAnimalsResponseDto> BatchLoadAsync(BatchLoadAnimalsRequest request, CancellationToken cancellationToken = default);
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
    IUnitOfWork unitOfWork,
    IRepository<AnimalType>? animalTypeRepository = null) : IAnimalsService
{
    public async Task<IReadOnlyList<AnimalDto>> ListAsync(
        string? search,
        AnimalStage? stage,
        Guid? paddockId,
        AnimalStatus? status,
        CancellationToken cancellationToken = default)
    {
        var animals = await animalQueryRepository.SearchAsync(search, stage, paddockId, status, cancellationToken);
        var typeNames = await LoadAnimalTypeNamesAsync(cancellationToken);
        return animals.Select(a => MapAnimal(a, ResolveTypeName(a.AnimalTypeId, typeNames))).ToList();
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

        var animalType = await ResolveAnimalTypeAsync(request.AnimalTypeId, cancellationToken);
        var animal = new Animal
        {
            Id = Guid.NewGuid(),
            FarmId = farmId,
            CurrentPaddockId = request.CurrentPaddockId,
            AnimalTypeId = animalType?.Id ?? request.AnimalTypeId,
            EarTag = request.EarTag.Trim(),
            Name = request.Name?.Trim(),
            Breed = request.Breed?.Trim(),
            Sex = request.Sex,
            BirthDate = request.BirthDate,
            WeightKg = request.WeightKg,
            Stage = request.Stage,
            ProductiveStatus = request.ProductiveStatus,
            BatchCode = string.IsNullOrWhiteSpace(request.BatchCode) ? null : request.BatchCode.Trim(),
            IsActive = true,
            Status = AnimalStatus.Active,
            CostCenterCode = string.IsNullOrWhiteSpace(request.CostCenterCode) ? "HERD" : request.CostCenterCode.Trim()
        };

        await animalRepository.AddAsync(animal, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return MapAnimal(animal, animalType?.Name);
    }

    public async Task<AnimalDto> UpdateAsync(Guid animalId, UpdateAnimalRequest request, CancellationToken cancellationToken = default)
    {
        if (!tenantContext.HasTenant)
            throw new UnauthorizedAppException("Authenticated farm context required.");
        if (!string.Equals(tenantContext.Role, UserRole.Owner.ToString(), StringComparison.OrdinalIgnoreCase))
            throw new ForbiddenAppException("Solo el dueño (Owner) de la finca puede editar la información de los animales.");

        var earTag = (request.EarTag ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(earTag))
            throw new BadRequestAppException("EarTag is required.");
        if (request.WeightKg is < 0)
            throw new BadRequestAppException("WeightKg cannot be negative.");

        var animal = await animalRepository.GetByIdAsync(animalId, cancellationToken)
            ?? throw new NotFoundAppException("Animal not found.");

        if (!string.Equals(animal.EarTag, earTag, StringComparison.OrdinalIgnoreCase))
        {
            var normalizedTag = earTag.ToLowerInvariant();
            var duplicates = await animalRepository.ListAsync(
                a => a.Id != animalId && a.EarTag.ToLower() == normalizedTag,
                cancellationToken);
            if (duplicates.Count > 0)
                throw new ConflictAppException($"Animal with ear tag '{earTag}' already exists in this farm.");
        }

        var animalType = await ResolveAnimalTypeAsync(request.AnimalTypeId, cancellationToken);

        animal.EarTag = earTag;
        animal.Name = string.IsNullOrWhiteSpace(request.Name) ? null : request.Name.Trim();
        animal.Breed = string.IsNullOrWhiteSpace(request.Breed) ? null : request.Breed.Trim();
        animal.Sex = request.Sex;
        animal.BirthDate = request.BirthDate;
        animal.WeightKg = request.WeightKg;
        animal.Stage = request.Stage;
        animal.ProductiveStatus = request.ProductiveStatus;
        animal.CurrentPaddockId = request.CurrentPaddockId;
        animal.AnimalTypeId = request.AnimalTypeId.HasValue ? (animalType?.Id ?? request.AnimalTypeId) : null;
        animal.Status = request.Status;
        animal.IsActive = request.Status == AnimalStatus.Active && request.IsActive;
        if (!string.IsNullOrWhiteSpace(request.CostCenterCode))
        {
            animal.CostCenterCode = request.CostCenterCode.Trim();
        }
        if (request.PhotoUrl is not null)
        {
            animal.PhotoUrl = string.IsNullOrWhiteSpace(request.PhotoUrl) ? null : request.PhotoUrl.Trim();
        }
        animal.UpdatedAt = DateTime.UtcNow;

        animalRepository.Update(animal);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return MapAnimal(animal, animalType?.Name);
    }

    public async Task<BatchLoadAnimalsResponseDto> BatchLoadAsync(BatchLoadAnimalsRequest request, CancellationToken cancellationToken = default)
    {
        if (!tenantContext.HasTenant)
            throw new UnauthorizedAppException("Authenticated farm context required.");
        if (request.Quantity <= 0 || request.Quantity > 500)
            throw new BadRequestAppException("Quantity must be between 1 and 500.");
        if (string.IsNullOrWhiteSpace(request.TagPrefix))
            throw new BadRequestAppException("TagPrefix is required.");
        if (request.StartNumber < 0)
            throw new BadRequestAppException("StartNumber must be zero or greater.");

        var farmId = tenantContext.FarmId!.Value;
        var prefix = request.TagPrefix.Trim().ToUpperInvariant();
        var sex = ParseGender(request.Gender);
        var stage = ParseGroupType(request.GroupType);
        var costCenter = string.IsNullOrWhiteSpace(request.CostCenterCode) ? "HERD" : request.CostCenterCode.Trim();
        var birthDate = DateOnly.FromDateTime(DateTime.UtcNow.AddMonths(-Math.Max(0, request.EstimatedAgeMonths)));
        var batchCode = $"{prefix}-{DateTime.UtcNow:yyyyMMddHHmmss}-{Guid.NewGuid().ToString("N")[..4].ToUpperInvariant()}";

        var generatedTags = Enumerable.Range(0, request.Quantity)
            .Select(i => $"{prefix}-{(request.StartNumber + i):D3}")
            .ToList();

        var existingInFarm = await animalRepository.ListAsync(a => generatedTags.Contains(a.EarTag), cancellationToken);
        if (existingInFarm.Count > 0)
        {
            var duplicates = string.Join(", ", existingInFarm.Select(a => a.EarTag).Take(5));
            throw new ConflictAppException($"One or more generated ear tags already exist in this farm: {duplicates}");
        }

        var animalType = await ResolveAnimalTypeAsync(request.AnimalTypeId, cancellationToken);
        var createdAnimals = new List<Animal>(request.Quantity);
        foreach (var earTag in generatedTags)
        {
            var animal = new Animal
            {
                Id = Guid.NewGuid(),
                FarmId = farmId,
                CurrentPaddockId = request.PaddockId,
                AnimalTypeId = animalType?.Id ?? request.AnimalTypeId,
                EarTag = earTag,
                Breed = request.Breed?.Trim(),
                Sex = sex,
                BirthDate = birthDate,
                WeightKg = request.AverageWeightKg,
                Stage = stage,
                ProductiveStatus = request.ProductiveStatus,
                BatchCode = batchCode,
                IsActive = true,
                Status = AnimalStatus.Active,
                CostCenterCode = costCenter
            };
            createdAnimals.Add(animal);
            await animalRepository.AddAsync(animal, cancellationToken);
        }

        await outboxWriter.EnqueueAsync(
            farmId,
            "ANIMALS_BATCH_CREATED",
            costCenter,
            "AnimalBatch",
            createdAnimals[0].Id,
            new
            {
                batchCode,
                quantity = createdAnimals.Count,
                tagPrefix = prefix,
                startNumber = request.StartNumber,
                groupType = stage.ToString(),
                productiveStatus = request.ProductiveStatus.ToString(),
                breed = request.Breed?.Trim(),
                averageWeightKg = request.AverageWeightKg,
                paddockId = request.PaddockId,
                animalTypeId = request.AnimalTypeId
            },
            DateTime.UtcNow,
            cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return new BatchLoadAnimalsResponseDto(
            batchCode,
            createdAnimals.Count,
            createdAnimals.Select(a => MapAnimal(a, animalType?.Name)).ToList());
    }

    public async Task<AnimalKardexResponseDto> GetKardexAsync(Guid animalId, CancellationToken cancellationToken = default)
    {
        var animal = await animalRepository.GetByIdAsync(animalId, cancellationToken)
            ?? throw new NotFoundAppException("Animal not found.");

        var animalType = await ResolveAnimalTypeAsync(animal.AnimalTypeId, cancellationToken);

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
        return new AnimalKardexResponseDto(MapAnimal(animal, animalType?.Name), ordered);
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
            animal.IsActive = false;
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

    private static AnimalSex ParseGender(string gender) => gender.Trim().ToUpperInvariant() switch
    {
        "F" or "FEMALE" => AnimalSex.F,
        "M" or "MALE" => AnimalSex.M,
        _ => throw new BadRequestAppException($"Unsupported gender '{gender}'. Use FEMALE or MALE.")
    };

    private static AnimalStage ParseGroupType(string groupType) => groupType.Trim().ToUpperInvariant() switch
    {
        "MILK_COW" or "MILKINGCOW" or "DAIRY_COW" or "TAMBERA" => AnimalStage.MilkingCow,
        "DRY_COW" or "DRYCOW" or "VACA_SECA" => AnimalStage.DryCow,
        "COW" or "VACA" => AnimalStage.Cow,
        "CALF" or "TERNERO" => AnimalStage.Calf,
        "HEIFER" or "VAQUILLA" => AnimalStage.Heifer,
        "BULL" or "TORO" => AnimalStage.Bull,
        "YOUNG_BULL" or "YOUNGBULL" or "TORILLO" => AnimalStage.YoungBull,
        "SHEEP" or "OVEJO" => AnimalStage.Sheep,
        _ => throw new BadRequestAppException($"Unsupported groupType '{groupType}'.")
    };

    private async Task<AnimalType?> ResolveAnimalTypeAsync(Guid? animalTypeId, CancellationToken cancellationToken)
    {
        if (!animalTypeId.HasValue || animalTypeRepository is null)
            return null;

        return await animalTypeRepository.GetByIdAsync(animalTypeId.Value, cancellationToken)
            ?? throw new BadRequestAppException("Selected animal type does not exist in this farm.");
    }

    private async Task<IReadOnlyDictionary<Guid, string>> LoadAnimalTypeNamesAsync(CancellationToken cancellationToken)
    {
        if (animalTypeRepository is null)
            return new Dictionary<Guid, string>();

        var types = await animalTypeRepository.ListAsync(null, cancellationToken);
        return types.ToDictionary(t => t.Id, t => t.Name);
    }

    private static string? ResolveTypeName(Guid? animalTypeId, IReadOnlyDictionary<Guid, string> map)
        => animalTypeId.HasValue && map.TryGetValue(animalTypeId.Value, out var name) ? name : null;

    internal static AnimalDto MapAnimal(Animal a) => MapAnimal(a, null);

    internal static AnimalDto MapAnimal(Animal a, string? animalTypeName) => new(
        a.Id, a.CurrentPaddockId, a.EarTag, a.Name, a.Breed, a.Sex.ToString(),
        a.BirthDate, a.WeightKg, a.Stage.ToString(), a.ProductiveStatus.ToString(),
        a.BatchCode, a.BirthCount, a.LastBirthDate, a.IsActive,
        a.Status.ToString(), a.CostCenterCode, a.PhotoUrl, a.UpdatedAt,
        a.AnimalTypeId, animalTypeName);
}
