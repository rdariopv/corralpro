using CorralPro.Application.Common;
using CorralPro.Application.DTOs;
using CorralPro.Application.Interfaces;
using CorralPro.Domain.Entities;
using CorralPro.Domain.Enums;

namespace CorralPro.Application.Services;

public interface IMilkingService
{
    Task<IReadOnlyList<MilkingRecordDto>> ListAsync(DateOnly? date, Guid? animalId, CancellationToken cancellationToken = default);
    Task<MilkingRecordDto> RecordAsync(CreateMilkingRecordRequest request, CancellationToken cancellationToken = default);
    Task<MilkingRecordDto> AdjustAsync(Guid recordId, AdjustMilkingRecordRequest request, CancellationToken cancellationToken = default);
}

public interface IFeedingService
{
    Task<IReadOnlyList<FeedingRationDto>> ListAsync(CancellationToken cancellationToken = default);
    Task<FeedingRationDto> GiveRationAsync(CreateFeedingRationRequest request, CancellationToken cancellationToken = default);
}

public interface IAuditsService
{
    Task<IReadOnlyList<FarmAuditDto>> ListAsync(CancellationToken cancellationToken = default);
    Task<FarmAuditDto> CreateAsync(CreateFarmAuditRequest request, CancellationToken cancellationToken = default);
}

public sealed class MilkingService(
    ITenantContext tenantContext,
    IRepository<MilkingRecord> milkingRepository,
    IRepository<Animal> animalRepository,
    IRepository<Farm> farmRepository,
    IOutboxWriter outboxWriter,
    IUnitOfWork unitOfWork) : IMilkingService
{
    public async Task<IReadOnlyList<MilkingRecordDto>> ListAsync(DateOnly? date, Guid? animalId, CancellationToken cancellationToken = default)
    {
        var dayStart = date?.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var dayEnd = dayStart?.AddDays(1);

        var items = await milkingRepository.ListAsync(
            m => (!animalId.HasValue || m.AnimalId == animalId.Value) &&
                 (!dayStart.HasValue || (m.MilkedAt >= dayStart.Value && m.MilkedAt < dayEnd!.Value)),
            cancellationToken);

        return items.OrderByDescending(m => m.MilkedAt).Select(Map).ToList();
    }

    public async Task<MilkingRecordDto> RecordAsync(CreateMilkingRecordRequest request, CancellationToken cancellationToken = default)
    {
        if (!tenantContext.HasTenant || !tenantContext.UserId.HasValue)
            throw new UnauthorizedAppException("Authenticated farm and user context required.");

        if (request.Liters < 0)
            throw new BadRequestAppException("Liters must be non-negative.");

        var animal = await animalRepository.GetByIdAsync(request.AnimalId, cancellationToken)
            ?? throw new NotFoundAppException("Animal not found.");

        var farmId = tenantContext.FarmId!.Value;
        var farm = await farmRepository.GetByIdAsync(farmId, cancellationToken);
        var isOutsideFarm = farm is not null && GeoFenceHelper.IsOutsideFarm(
            farm.CorralLat, farm.CorralLng, farm.AllowedRadiusMeters, request.Latitude, request.Longitude);

        var record = new MilkingRecord
        {
            Id = Guid.NewGuid(),
            FarmId = farmId,
            AnimalId = animal.Id,
            RecordedByUserId = tenantContext.UserId.Value,
            SessionShift = request.SessionShift,
            MilkedAt = request.MilkedAt ?? DateTime.UtcNow,
            Liters = request.Liters,
            CaptureMethod = request.CaptureMethod,
            VoiceTranscript = request.VoiceTranscript,
            OcrRawText = request.OcrRawText,
            PhotoUrl = request.PhotoUrl,
            FatPercent = request.FatPercent,
            ProteinPercent = request.ProteinPercent,
            Latitude = request.Latitude,
            Longitude = request.Longitude,
            IsOutsideFarm = isOutsideFarm
        };

        await milkingRepository.AddAsync(record, cancellationToken);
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
            cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Map(record);
    }

    public async Task<MilkingRecordDto> AdjustAsync(Guid recordId, AdjustMilkingRecordRequest request, CancellationToken cancellationToken = default)
    {
        if (!tenantContext.HasTenant)
            throw new UnauthorizedAppException("Authenticated farm context required.");
        if (string.IsNullOrWhiteSpace(request.AdjustmentReason))
            throw new BadRequestAppException("Adjustment reason is required.");
        if (request.NewLiters < 0)
            throw new BadRequestAppException("NewLiters must be non-negative.");

        var record = await milkingRepository.GetByIdAsync(recordId, cancellationToken)
            ?? throw new NotFoundAppException("Milking record not found.");
        var animal = await animalRepository.GetByIdAsync(record.AnimalId, cancellationToken)
            ?? throw new NotFoundAppException("Animal not found.");

        var previousLiters = record.Liters;
        record.Liters = request.NewLiters;
        record.IsAdjusted = true;
        record.AdjustmentReason = request.AdjustmentReason.Trim();
        record.UpdatedAt = DateTime.UtcNow;
        milkingRepository.Update(record);

        await outboxWriter.EnqueueAsync(
            tenantContext.FarmId!.Value,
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
                previousLiters,
                liters = record.Liters,
                isAdjusted = true,
                adjustmentReason = record.AdjustmentReason
            },
            record.UpdatedAt,
            cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Map(record);
    }

    private static MilkingRecordDto Map(MilkingRecord m) => new(
        m.Id, m.AnimalId, m.SessionShift.ToString(), m.MilkedAt, m.Liters,
        m.CaptureMethod.ToString(), m.VoiceTranscript, m.OcrRawText, m.PhotoUrl,
        m.IsAdjusted, m.AdjustmentReason);
}

public sealed class FeedingService(
    ITenantContext tenantContext,
    IRepository<FeedingRation> feedingRepository,
    IOutboxWriter outboxWriter,
    IUnitOfWork unitOfWork) : IFeedingService
{
    public async Task<IReadOnlyList<FeedingRationDto>> ListAsync(CancellationToken cancellationToken = default)
    {
        var items = await feedingRepository.ListAsync(null, cancellationToken);
        return items.OrderByDescending(f => f.GivenAt).Select(Map).ToList();
    }

    public async Task<FeedingRationDto> GiveRationAsync(CreateFeedingRationRequest request, CancellationToken cancellationToken = default)
    {
        if (!tenantContext.HasTenant || !tenantContext.UserId.HasValue)
            throw new UnauthorizedAppException("Authenticated farm and user context required.");
        if (request.AnimalId is null && request.PaddockId is null)
            throw new BadRequestAppException("AnimalId or PaddockId must be provided.");
        if (request.QuantityKg <= 0)
            throw new BadRequestAppException("QuantityKg must be greater than zero.");

        var farmId = tenantContext.FarmId!.Value;
        var costCenter = string.IsNullOrWhiteSpace(request.CostCenterCode) ? "FEEDING" : request.CostCenterCode.Trim();
        var totalCost = Math.Round(request.QuantityKg * request.UnitCost, 2);

        var ration = new FeedingRation
        {
            Id = Guid.NewGuid(),
            FarmId = farmId,
            AnimalId = request.AnimalId,
            PaddockId = request.PaddockId,
            RecordedByUserId = tenantContext.UserId.Value,
            CostCenterCode = costCenter,
            FeedName = request.FeedName.Trim(),
            QuantityKg = request.QuantityKg,
            UnitCost = request.UnitCost,
            TotalCost = totalCost,
            GivenAt = request.GivenAt ?? DateTime.UtcNow,
            Notes = request.Notes
        };

        await feedingRepository.AddAsync(ration, cancellationToken);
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
            cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Map(ration);
    }

    private static FeedingRationDto Map(FeedingRation f) => new(
        f.Id, f.AnimalId, f.PaddockId, f.CostCenterCode, f.FeedName,
        f.QuantityKg, f.UnitCost, f.TotalCost, f.GivenAt, f.Notes);
}

public sealed class AuditsService(
    ITenantContext tenantContext,
    IRepository<FarmAudit> auditRepository,
    IRepository<Farm> farmRepository,
    IOutboxWriter outboxWriter,
    IUnitOfWork unitOfWork) : IAuditsService
{
    public async Task<IReadOnlyList<FarmAuditDto>> ListAsync(CancellationToken cancellationToken = default)
    {
        var items = await auditRepository.ListAsync(null, cancellationToken);
        return items.OrderByDescending(a => a.AuditedAt).Select(Map).ToList();
    }

    public async Task<FarmAuditDto> CreateAsync(CreateFarmAuditRequest request, CancellationToken cancellationToken = default)
    {
        if (!tenantContext.HasTenant || !tenantContext.UserId.HasValue)
            throw new UnauthorizedAppException("Authenticated farm and user context required.");
        if (request.ScorePercent is < 0 or > 100)
            throw new BadRequestAppException("ScorePercent must be between 0 and 100.");

        var farmId = tenantContext.FarmId!.Value;
        var farm = await farmRepository.GetByIdAsync(farmId, cancellationToken);
        var isOutsideFarm = farm is not null && GeoFenceHelper.IsOutsideFarm(
            farm.CorralLat, farm.CorralLng, farm.AllowedRadiusMeters, request.Latitude, request.Longitude);

        var audit = new FarmAudit
        {
            Id = Guid.NewGuid(),
            FarmId = farmId,
            AuditorUserId = tenantContext.UserId.Value,
            PaddockId = request.PaddockId,
            AuditType = request.AuditType,
            ScorePercent = request.ScorePercent,
            Status = request.Status,
            FindingsSummary = request.FindingsSummary,
            ChecklistJson = string.IsNullOrWhiteSpace(request.ChecklistJson) ? "{}" : request.ChecklistJson,
            PhotoUrlsJson = string.IsNullOrWhiteSpace(request.PhotoUrlsJson) ? "[]" : request.PhotoUrlsJson,
            Latitude = request.Latitude,
            Longitude = request.Longitude,
            IsOutsideFarm = isOutsideFarm,
            AuditedAt = request.AuditedAt ?? DateTime.UtcNow
        };

        await auditRepository.AddAsync(audit, cancellationToken);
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
            cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Map(audit);
    }

    private static FarmAuditDto Map(FarmAudit a) => new(
        a.Id, a.PaddockId, a.AuditType.ToString(), a.ScorePercent, a.Status.ToString(),
        a.FindingsSummary, a.ChecklistJson, a.PhotoUrlsJson, a.Latitude, a.Longitude, a.AuditedAt);
}
