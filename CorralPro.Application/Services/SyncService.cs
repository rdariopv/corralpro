using System.Text.Json;
using System.Text.Json.Serialization;
using CorralPro.Application.Common;
using CorralPro.Application.DTOs;
using CorralPro.Application.Interfaces;
using CorralPro.Domain.Entities;
using CorralPro.Domain.Enums;
using MapsterMapper;

namespace CorralPro.Application.Services;

public interface ISyncService
{
    Task<SyncBatchResponseDto> ProcessBatchAsync(SyncBatchRequest request, CancellationToken cancellationToken = default);
    Task<SyncPullResponseDto> PullChangesAsync(DateTime? sinceUtc, CancellationToken cancellationToken = default);
}

public sealed class SyncService(
    ITenantContext tenantContext,
    IRepository<Farm> farmRepository,
    IRepository<Animal> animalRepository,
    IRepository<Paddock> paddockRepository,
    IRepository<PaddockMovement> movementRepository,
    IRepository<MilkingRecord> milkingRepository,
    IRepository<FeedingRation> feedingRepository,
    IRepository<AnimalKardexEvent> kardexRepository,
    IRepository<FarmAudit> auditRepository,
    IRepository<FarmEvent> farmEventRepository,
    IFarmEventsService farmEventsService,
    IOutboxWriter outboxWriter,
    IUnitOfWork unitOfWork,
    IMapper mapper) : ISyncService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private static readonly Dictionary<string, int> EntityProcessingOrder = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Animal"] = 1,
        ["Paddock"] = 2,
        ["PaddockMovement"] = 3,
        ["MilkingRecord"] = 4,
        ["FeedingRation"] = 5,
        ["AnimalKardexEvent"] = 6,
        ["FarmAudit"] = 7,
        ["FarmEvent"] = 8
    };

    public async Task<SyncBatchResponseDto> ProcessBatchAsync(SyncBatchRequest request, CancellationToken cancellationToken = default)
    {
        if (!tenantContext.HasTenant || !tenantContext.UserId.HasValue)
        {
            throw new UnauthorizedAppException("Authenticated farm and user context required.");
        }

        var farmId = tenantContext.FarmId!.Value;
        var userId = tenantContext.UserId.Value;

        var orderedItems = request.Items
            .OrderBy(i => EntityProcessingOrder.GetValueOrDefault(i.EntityType, 99))
            .ToList();

        var results = new List<SyncBatchItemResultDto>(orderedItems.Count);
        var seenInBatch = new HashSet<(string Type, Guid Id)>();

        foreach (var item in orderedItems)
        {
            var result = await ProcessSingleItemAsync(item, farmId, userId, seenInBatch, cancellationToken);
            results.Add(result);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return new SyncBatchResponseDto(DateTime.UtcNow, results);
    }

    public async Task<SyncPullResponseDto> PullChangesAsync(DateTime? sinceUtc, CancellationToken cancellationToken = default)
    {
        if (!tenantContext.HasTenant)
        {
            throw new UnauthorizedAppException("Authenticated farm context required.");
        }

        var farmId = tenantContext.FarmId!.Value;
        var farm = await farmRepository.GetByIdAsync(farmId, cancellationToken)
            ?? throw new NotFoundAppException("Farm not found.");

        var cutoff = sinceUtc?.ToUniversalTime();

        var paddocks = await paddockRepository.ListAsync(
            p => cutoff == null || p.UpdatedAt >= cutoff, cancellationToken);
        var animals = await animalRepository.ListAsync(
            a => cutoff == null || a.UpdatedAt >= cutoff, cancellationToken);
        var movements = await movementRepository.ListAsync(
            m => cutoff == null || m.CreatedAt >= cutoff, cancellationToken);
        var milkings = await milkingRepository.ListAsync(
            m => cutoff == null || m.UpdatedAt >= cutoff, cancellationToken);
        var rations = await feedingRepository.ListAsync(
            f => cutoff == null || f.CreatedAt >= cutoff, cancellationToken);
        var kardex = await kardexRepository.ListAsync(
            k => cutoff == null || k.CreatedAt >= cutoff, cancellationToken);
        var audits = await auditRepository.ListAsync(
            a => cutoff == null || a.UpdatedAt >= cutoff, cancellationToken);
        var farmEvents = await farmEventRepository.ListAsync(
            e => cutoff == null || e.CreatedAt >= cutoff, cancellationToken);

        return new SyncPullResponseDto(
            DateTime.UtcNow,
            mapper.Map<FarmBrandingDto>(farm),
            paddocks.Cast<object>().ToList(),
            animals.Cast<object>().ToList(),
            movements.Cast<object>().ToList(),
            milkings.Cast<object>().ToList(),
            rations.Cast<object>().ToList(),
            kardex.Cast<object>().ToList(),
            audits.Cast<object>().ToList(),
            farmEvents.Cast<object>().ToList());
    }

    private async Task<SyncBatchItemResultDto> ProcessSingleItemAsync(
        SyncBatchItemRequest item,
        Guid farmId,
        Guid userId,
        HashSet<(string Type, Guid Id)> seenInBatch,
        CancellationToken cancellationToken)
    {
        try
        {
            return item.EntityType switch
            {
                "Animal" => await HandleAnimalAsync(item, farmId, seenInBatch, cancellationToken),
                "Paddock" => await HandlePaddockAsync(item, farmId, seenInBatch, cancellationToken),
                "PaddockMovement" => await HandlePaddockMovementAsync(item, farmId, userId, seenInBatch, cancellationToken),
                "MilkingRecord" => await HandleMilkingRecordAsync(item, farmId, userId, seenInBatch, cancellationToken),
                "FeedingRation" => await HandleFeedingRationAsync(item, farmId, userId, seenInBatch, cancellationToken),
                "AnimalKardexEvent" => await HandleKardexEventAsync(item, farmId, userId, seenInBatch, cancellationToken),
                "FarmAudit" => await HandleFarmAuditAsync(item, farmId, userId, seenInBatch, cancellationToken),
                "FarmEvent" => await HandleFarmEventAsync(item, farmId, userId, seenInBatch, cancellationToken),
                _ => new SyncBatchItemResultDto(item.QueueId, Guid.Empty, "Rejected", $"Unsupported entityType '{item.EntityType}'.")
            };
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            return new SyncBatchItemResultDto(item.QueueId, Guid.Empty, "Rejected", ex.Message);
        }
    }

    private async Task<SyncBatchItemResultDto> HandleAnimalAsync(
        SyncBatchItemRequest item, Guid farmId, HashSet<(string, Guid)> seenInBatch, CancellationToken ct)
    {
        var dto = item.Payload.Deserialize<AnimalSyncPayload>(JsonOptions)
            ?? throw new InvalidOperationException("Invalid Animal payload.");
        if (!seenInBatch.Add(("Animal", dto.Id)))
            return new SyncBatchItemResultDto(item.QueueId, dto.Id, "AlreadyProcessed");

        var existing = await animalRepository.GetByIdAsync(dto.Id, ct);
        if (existing is null)
        {
            var created = new Animal
            {
                Id = dto.Id,
                FarmId = farmId,
                CurrentPaddockId = dto.CurrentPaddockId,
                EarTag = dto.EarTag.Trim(),
                Name = dto.Name?.Trim(),
                Breed = dto.Breed?.Trim(),
                Sex = dto.Sex,
                BirthDate = dto.BirthDate,
                WeightKg = dto.WeightKg,
                Stage = dto.Stage,
                ProductiveStatus = dto.ProductiveStatus ?? ProductiveStatus.MILKING,
                BatchCode = dto.BatchCode?.Trim(),
                BirthCount = dto.BirthCount ?? 0,
                LastBirthDate = dto.LastBirthDate,
                IsActive = dto.IsActive ?? true,
                Status = dto.Status,
                CostCenterCode = string.IsNullOrWhiteSpace(dto.CostCenterCode) ? "HERD" : dto.CostCenterCode.Trim(),
                PhotoUrl = dto.PhotoUrl,
                UpdatedAt = dto.UpdatedAt ?? DateTime.UtcNow
            };
            await animalRepository.AddAsync(created, ct);
            return new SyncBatchItemResultDto(item.QueueId, dto.Id, "Applied");
        }

        if (existing.Status is AnimalStatus.Sold or AnimalStatus.Dead && dto.Status == AnimalStatus.Active)
        {
            return new SyncBatchItemResultDto(item.QueueId, dto.Id, "Conflict", "Animal is already Sold or Dead on server.");
        }

        if (dto.UpdatedAt.HasValue && dto.UpdatedAt.Value < existing.UpdatedAt)
        {
            return new SyncBatchItemResultDto(item.QueueId, dto.Id, "Conflict", "Server holds a newer Animal version.");
        }

        existing.CurrentPaddockId = dto.CurrentPaddockId ?? existing.CurrentPaddockId;
        existing.Name = dto.Name ?? existing.Name;
        existing.WeightKg = dto.WeightKg ?? existing.WeightKg;
        existing.Stage = dto.Stage;
        if (dto.ProductiveStatus.HasValue) existing.ProductiveStatus = dto.ProductiveStatus.Value;
        if (!string.IsNullOrWhiteSpace(dto.BatchCode)) existing.BatchCode = dto.BatchCode.Trim();
        if (dto.IsActive.HasValue) existing.IsActive = dto.IsActive.Value;
        existing.Status = dto.Status;
        existing.PhotoUrl = dto.PhotoUrl ?? existing.PhotoUrl;
        existing.UpdatedAt = DateTime.UtcNow;
        animalRepository.Update(existing);
        return new SyncBatchItemResultDto(item.QueueId, dto.Id, "Applied");
    }

    private async Task<SyncBatchItemResultDto> HandlePaddockAsync(
        SyncBatchItemRequest item, Guid farmId, HashSet<(string, Guid)> seenInBatch, CancellationToken ct)
    {
        var dto = item.Payload.Deserialize<PaddockSyncPayload>(JsonOptions)
            ?? throw new InvalidOperationException("Invalid Paddock payload.");
        if (!seenInBatch.Add(("Paddock", dto.Id)))
            return new SyncBatchItemResultDto(item.QueueId, dto.Id, "AlreadyProcessed");

        var existing = await paddockRepository.GetByIdAsync(dto.Id, ct);
        if (existing is null)
        {
            var created = new Paddock
            {
                Id = dto.Id,
                FarmId = farmId,
                Code = dto.Code.Trim(),
                Name = dto.Name.Trim(),
                AreaHectares = dto.AreaHectares,
                ForageType = dto.ForageType,
                TargetRestDays = dto.TargetRestDays > 0 ? dto.TargetRestDays : 30,
                Status = dto.Status,
                CostCenterCode = string.IsNullOrWhiteSpace(dto.CostCenterCode) ? "GRAZING" : dto.CostCenterCode.Trim(),
                PolygonGeojson = dto.PolygonGeojson,
                UpdatedAt = dto.UpdatedAt ?? DateTime.UtcNow
            };
            await paddockRepository.AddAsync(created, ct);
            return new SyncBatchItemResultDto(item.QueueId, dto.Id, "Applied");
        }

        if (dto.UpdatedAt.HasValue && dto.UpdatedAt.Value < existing.UpdatedAt)
        {
            return new SyncBatchItemResultDto(item.QueueId, dto.Id, "Conflict", "Server holds a newer Paddock version.");
        }

        existing.Name = dto.Name.Trim();
        existing.ForageType = dto.ForageType ?? existing.ForageType;
        existing.TargetRestDays = dto.TargetRestDays > 0 ? dto.TargetRestDays : existing.TargetRestDays;
        existing.Status = dto.Status;
        existing.PolygonGeojson = dto.PolygonGeojson ?? existing.PolygonGeojson;
        existing.UpdatedAt = DateTime.UtcNow;
        paddockRepository.Update(existing);
        return new SyncBatchItemResultDto(item.QueueId, dto.Id, "Applied");
    }

    private async Task<SyncBatchItemResultDto> HandlePaddockMovementAsync(
        SyncBatchItemRequest item, Guid farmId, Guid userId, HashSet<(string, Guid)> seenInBatch, CancellationToken ct)
    {
        var dto = item.Payload.Deserialize<PaddockMovementSyncPayload>(JsonOptions)
            ?? throw new InvalidOperationException("Invalid PaddockMovement payload.");
        if (!seenInBatch.Add(("PaddockMovement", dto.Id)) || await movementRepository.ExistsAsync(dto.Id, ct))
            return new SyncBatchItemResultDto(item.QueueId, dto.Id, "AlreadyProcessed");

        var paddock = await paddockRepository.GetByIdAsync(dto.PaddockId, ct);
        if (paddock is null)
            return new SyncBatchItemResultDto(item.QueueId, dto.Id, "Rejected", "Referenced Paddock does not exist.");

        int? restDaysAchieved = null;
        if (dto.MovementType == MovementType.Entry && paddock.LastExitAt.HasValue)
        {
            restDaysAchieved = Math.Max(0, (int)(dto.MovedAt - paddock.LastExitAt.Value).TotalDays);
        }

        var farm = await farmRepository.GetByIdAsync(farmId, ct);
        var isOutsideFarm = farm is not null && GeoFenceHelper.IsOutsideFarm(
            farm.CorralLat, farm.CorralLng, farm.AllowedRadiusMeters, dto.Latitude, dto.Longitude);

        var movement = new PaddockMovement
        {
            Id = dto.Id,
            FarmId = farmId,
            PaddockId = dto.PaddockId,
            AnimalId = dto.AnimalId,
            MovedByUserId = userId,
            MovementType = dto.MovementType,
            HeadCount = dto.HeadCount > 0 ? dto.HeadCount : 1,
            RestDaysAchieved = restDaysAchieved,
            ForageKgSqm = dto.ForageKgSqm,
            Latitude = dto.Latitude,
            Longitude = dto.Longitude,
            IsOutsideFarm = isOutsideFarm,
            Notes = dto.Notes,
            MovedAt = dto.MovedAt
        };
        await movementRepository.AddAsync(movement, ct);

        if (dto.MovementType == MovementType.Entry)
        {
            paddock.Status = PaddockStatus.Occupied;
            paddock.LastEntryAt = dto.MovedAt;
        }
        else
        {
            paddock.Status = PaddockStatus.Resting;
            paddock.LastExitAt = dto.MovedAt;
        }
        paddock.UpdatedAt = DateTime.UtcNow;
        paddockRepository.Update(paddock);

        if (dto.AnimalId.HasValue)
        {
            var animal = await animalRepository.GetByIdAsync(dto.AnimalId.Value, ct);
            if (animal is not null)
            {
                animal.CurrentPaddockId = dto.MovementType == MovementType.Entry ? dto.PaddockId : null;
                animal.UpdatedAt = DateTime.UtcNow;
                animalRepository.Update(animal);
            }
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
                paddockId = movement.PaddockId,
                animalId = movement.AnimalId,
                movementType = movement.MovementType.ToString(),
                headCount = movement.HeadCount,
                restDaysAchieved
            },
            movement.MovedAt,
            ct);

        return new SyncBatchItemResultDto(item.QueueId, dto.Id, "Applied");
    }

    private async Task<SyncBatchItemResultDto> HandleMilkingRecordAsync(
        SyncBatchItemRequest item, Guid farmId, Guid userId, HashSet<(string, Guid)> seenInBatch, CancellationToken ct)
    {
        var dto = item.Payload.Deserialize<MilkingRecordSyncPayload>(JsonOptions)
            ?? throw new InvalidOperationException("Invalid MilkingRecord payload.");
        if (!seenInBatch.Add(("MilkingRecord", dto.Id)) || await milkingRepository.ExistsAsync(dto.Id, ct))
            return new SyncBatchItemResultDto(item.QueueId, dto.Id, "AlreadyProcessed");

        var animal = await animalRepository.GetByIdAsync(dto.AnimalId, ct);
        if (animal is null)
            return new SyncBatchItemResultDto(item.QueueId, dto.Id, "Rejected", "Referenced Animal does not exist.");

        var farm = await farmRepository.GetByIdAsync(farmId, ct);
        var isOutsideFarm = farm is not null && GeoFenceHelper.IsOutsideFarm(
            farm.CorralLat, farm.CorralLng, farm.AllowedRadiusMeters, dto.Latitude, dto.Longitude);

        var record = new MilkingRecord
        {
            Id = dto.Id,
            FarmId = farmId,
            AnimalId = dto.AnimalId,
            RecordedByUserId = userId,
            SessionShift = dto.SessionShift,
            MilkedAt = dto.MilkedAt,
            Liters = dto.Liters,
            CaptureMethod = dto.CaptureMethod,
            VoiceTranscript = dto.VoiceTranscript,
            OcrRawText = dto.OcrRawText,
            PhotoUrl = dto.PhotoUrl,
            FatPercent = dto.FatPercent,
            ProteinPercent = dto.ProteinPercent,
            Latitude = dto.Latitude,
            Longitude = dto.Longitude,
            IsOutsideFarm = isOutsideFarm
        };
        await milkingRepository.AddAsync(record, ct);

        await outboxWriter.EnqueueAsync(
            farmId,
            "MILK_RECORDED",
            animal.CostCenterCode,
            "MilkingRecord",
            record.Id,
            new
            {
                milkingRecordId = record.Id,
                animalId = animal.Id,
                earTag = animal.EarTag,
                sessionShift = record.SessionShift.ToString(),
                liters = record.Liters,
                captureMethod = record.CaptureMethod.ToString(),
                isAdjusted = false
            },
            record.MilkedAt,
            ct);

        return new SyncBatchItemResultDto(item.QueueId, dto.Id, "Applied");
    }

    private async Task<SyncBatchItemResultDto> HandleFeedingRationAsync(
        SyncBatchItemRequest item, Guid farmId, Guid userId, HashSet<(string, Guid)> seenInBatch, CancellationToken ct)
    {
        var dto = item.Payload.Deserialize<FeedingRationSyncPayload>(JsonOptions)
            ?? throw new InvalidOperationException("Invalid FeedingRation payload.");
        if (!seenInBatch.Add(("FeedingRation", dto.Id)) || await feedingRepository.ExistsAsync(dto.Id, ct))
            return new SyncBatchItemResultDto(item.QueueId, dto.Id, "AlreadyProcessed");

        if (dto.AnimalId is null && dto.PaddockId is null)
            return new SyncBatchItemResultDto(item.QueueId, dto.Id, "Rejected", "AnimalId or PaddockId is required.");

        var costCenter = string.IsNullOrWhiteSpace(dto.CostCenterCode) ? "FEEDING" : dto.CostCenterCode.Trim();
        var totalCost = dto.TotalCost > 0 ? dto.TotalCost : dto.QuantityKg * dto.UnitCost;

        var ration = new FeedingRation
        {
            Id = dto.Id,
            FarmId = farmId,
            AnimalId = dto.AnimalId,
            PaddockId = dto.PaddockId,
            RecordedByUserId = userId,
            CostCenterCode = costCenter,
            FeedName = dto.FeedName.Trim(),
            QuantityKg = dto.QuantityKg,
            UnitCost = dto.UnitCost,
            TotalCost = totalCost,
            GivenAt = dto.GivenAt,
            Notes = dto.Notes
        };
        await feedingRepository.AddAsync(ration, ct);

        await outboxWriter.EnqueueAsync(
            farmId,
            "FEED_GIVEN",
            costCenter,
            "FeedingRation",
            ration.Id,
            new
            {
                feedingRationId = ration.Id,
                animalId = ration.AnimalId,
                paddockId = ration.PaddockId,
                feedName = ration.FeedName,
                quantityKg = ration.QuantityKg,
                unitCost = ration.UnitCost,
                totalCost = ration.TotalCost
            },
            ration.GivenAt,
            ct);

        return new SyncBatchItemResultDto(item.QueueId, dto.Id, "Applied");
    }

    private async Task<SyncBatchItemResultDto> HandleKardexEventAsync(
        SyncBatchItemRequest item, Guid farmId, Guid userId, HashSet<(string, Guid)> seenInBatch, CancellationToken ct)
    {
        var dto = item.Payload.Deserialize<KardexSyncPayload>(JsonOptions)
            ?? throw new InvalidOperationException("Invalid AnimalKardexEvent payload.");
        if (!seenInBatch.Add(("AnimalKardexEvent", dto.Id)) || await kardexRepository.ExistsAsync(dto.Id, ct))
            return new SyncBatchItemResultDto(item.QueueId, dto.Id, "AlreadyProcessed");

        var animal = await animalRepository.GetByIdAsync(dto.AnimalId, ct);
        if (animal is null)
            return new SyncBatchItemResultDto(item.QueueId, dto.Id, "Rejected", "Referenced Animal does not exist.");

        var evt = new AnimalKardexEvent
        {
            Id = dto.Id,
            FarmId = farmId,
            AnimalId = dto.AnimalId,
            RecordedByUserId = userId,
            EventType = dto.EventType,
            Title = dto.Title.Trim(),
            Description = dto.Description,
            QuantityValue = dto.QuantityValue,
            Unit = dto.Unit,
            CostAmount = dto.CostAmount,
            PhotoUrl = dto.PhotoUrl,
            Latitude = dto.Latitude,
            Longitude = dto.Longitude,
            OccurredAt = dto.OccurredAt
        };
        await kardexRepository.AddAsync(evt, ct);

        await outboxWriter.EnqueueAsync(
            farmId,
            "KARDEX_RECORDED",
            animal.CostCenterCode,
            "AnimalKardexEvent",
            evt.Id,
            new
            {
                kardexEventId = evt.Id,
                animalId = evt.AnimalId,
                earTag = animal.EarTag,
                eventType = evt.EventType.ToString(),
                title = evt.Title,
                costAmount = evt.CostAmount
            },
            evt.OccurredAt,
            ct);

        return new SyncBatchItemResultDto(item.QueueId, dto.Id, "Applied");
    }

    private async Task<SyncBatchItemResultDto> HandleFarmAuditAsync(
        SyncBatchItemRequest item, Guid farmId, Guid userId, HashSet<(string, Guid)> seenInBatch, CancellationToken ct)
    {
        var dto = item.Payload.Deserialize<FarmAuditSyncPayload>(JsonOptions)
            ?? throw new InvalidOperationException("Invalid FarmAudit payload.");
        if (!seenInBatch.Add(("FarmAudit", dto.Id)) || await auditRepository.ExistsAsync(dto.Id, ct))
            return new SyncBatchItemResultDto(item.QueueId, dto.Id, "AlreadyProcessed");

        var farm = await farmRepository.GetByIdAsync(farmId, ct);
        var isOutsideFarm = farm is not null && GeoFenceHelper.IsOutsideFarm(
            farm.CorralLat, farm.CorralLng, farm.AllowedRadiusMeters, dto.Latitude, dto.Longitude);

        var audit = new FarmAudit
        {
            Id = dto.Id,
            FarmId = farmId,
            AuditorUserId = userId,
            PaddockId = dto.PaddockId,
            AuditType = dto.AuditType,
            ScorePercent = dto.ScorePercent,
            Status = dto.Status,
            FindingsSummary = dto.FindingsSummary,
            ChecklistJson = string.IsNullOrWhiteSpace(dto.ChecklistJson) ? "{}" : dto.ChecklistJson,
            PhotoUrlsJson = string.IsNullOrWhiteSpace(dto.PhotoUrlsJson) ? "[]" : dto.PhotoUrlsJson,
            Latitude = dto.Latitude,
            Longitude = dto.Longitude,
            IsOutsideFarm = isOutsideFarm,
            AuditedAt = dto.AuditedAt
        };
        await auditRepository.AddAsync(audit, ct);

        await outboxWriter.EnqueueAsync(
            farmId,
            "AUDIT_COMPLETED",
            "AUDIT-COMP",
            "FarmAudit",
            audit.Id,
            new
            {
                farmAuditId = audit.Id,
                auditType = audit.AuditType.ToString(),
                scorePercent = audit.ScorePercent,
                status = audit.Status.ToString()
            },
            audit.AuditedAt,
            ct);

        return new SyncBatchItemResultDto(item.QueueId, dto.Id, "Applied");
    }

    private async Task<SyncBatchItemResultDto> HandleFarmEventAsync(
        SyncBatchItemRequest item, Guid farmId, Guid userId, HashSet<(string, Guid)> seenInBatch, CancellationToken ct)
    {
        var dto = item.Payload.Deserialize<FarmEventSyncPayload>(JsonOptions)
            ?? throw new InvalidOperationException("Invalid FarmEvent payload.");
        if (!seenInBatch.Add(("FarmEvent", dto.Id)) || await farmEventRepository.ExistsAsync(dto.Id, ct))
            return new SyncBatchItemResultDto(item.QueueId, dto.Id, "AlreadyProcessed");

        var request = new CreateFarmEventRequest(
            dto.Id,
            dto.AnimalId,
            dto.PaddockId,
            dto.EventCategory,
            dto.Title,
            dto.Notes,
            dto.CalfGender,
            dto.CalfTagNumber,
            dto.PhotoUrl,
            dto.RecordedAt,
            dto.GpsLat,
            dto.GpsLng);

        await farmEventsService.RecordWithRulesAsync(farmId, userId, request, ct);
        return new SyncBatchItemResultDto(item.QueueId, dto.Id, "Applied");
    }

    private sealed record AnimalSyncPayload(Guid Id, Guid? CurrentPaddockId, string EarTag, string? Name, string? Breed, AnimalSex Sex, DateOnly? BirthDate, decimal? WeightKg, AnimalStage Stage, AnimalStatus Status, string? CostCenterCode, string? PhotoUrl, DateTime? UpdatedAt, ProductiveStatus? ProductiveStatus = null, string? BatchCode = null, int? BirthCount = null, DateTime? LastBirthDate = null, bool? IsActive = null);
    private sealed record PaddockSyncPayload(Guid Id, string Code, string Name, decimal AreaHectares, string? ForageType, int TargetRestDays, PaddockStatus Status, string? CostCenterCode, string? PolygonGeojson, DateTime? UpdatedAt);
    private sealed record PaddockMovementSyncPayload(Guid Id, Guid PaddockId, Guid? AnimalId, MovementType MovementType, int HeadCount, decimal? ForageKgSqm, decimal? Latitude, decimal? Longitude, string? Notes, DateTime MovedAt);
    private sealed record MilkingRecordSyncPayload(Guid Id, Guid AnimalId, MilkingShift SessionShift, DateTime MilkedAt, decimal Liters, CaptureMethod CaptureMethod, string? VoiceTranscript, string? OcrRawText, string? PhotoUrl, decimal? FatPercent, decimal? ProteinPercent, decimal? Latitude, decimal? Longitude);
    private sealed record FeedingRationSyncPayload(Guid Id, Guid? AnimalId, Guid? PaddockId, string? CostCenterCode, string FeedName, decimal QuantityKg, decimal UnitCost, decimal TotalCost, DateTime GivenAt, string? Notes);
    private sealed record KardexSyncPayload(Guid Id, Guid AnimalId, KardexEventType EventType, string Title, string? Description, decimal? QuantityValue, string? Unit, decimal CostAmount, string? PhotoUrl, decimal? Latitude, decimal? Longitude, DateTime OccurredAt);
    private sealed record FarmAuditSyncPayload(Guid Id, Guid? PaddockId, AuditType AuditType, decimal ScorePercent, AuditStatus Status, string? FindingsSummary, string? ChecklistJson, string? PhotoUrlsJson, decimal? Latitude, decimal? Longitude, DateTime AuditedAt);
    private sealed record FarmEventSyncPayload(Guid Id, Guid? AnimalId, Guid? PaddockId, FarmEventCategory EventCategory, string Title, string? Notes, string? CalfGender, string? CalfTagNumber, string? PhotoUrl, DateTime RecordedAt, decimal? GpsLat, decimal? GpsLng);
}
