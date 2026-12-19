using CorralPro.Domain.Enums;

namespace CorralPro.Application.DTOs;

public sealed record DashboardAlertDto(string Type, string AnimalEarTag, string Message);

public sealed record WorkerTrackingDto(
    Guid WorkerId,
    string FullName,
    string Role,
    int MilkingCount,
    decimal LitersMilked,
    int EventsRecordedCount,
    int MovementsCount);

public sealed record DashboardSummaryDto(
    FarmBrandingDto Farm,
    int TrialDaysRemaining,
    string SubscriptionStatus,
    decimal TodayLiters,
    int MilkingCowsCount,
    decimal AvgLitersPerCow,
    int ActiveAnimalsCount,
    int PaddocksReadyCount,
    int PaddocksOccupiedCount,
    decimal RecentAuditsAverageScore,
    IReadOnlyList<DashboardAlertDto> Alerts,
    IReadOnlyList<WorkerTrackingDto>? WorkerTrackings = null);

public sealed record CreateAnimalRequest(
    string EarTag,
    string? Name,
    string? Breed,
    AnimalSex Sex,
    DateOnly? BirthDate,
    decimal? WeightKg,
    AnimalStage Stage,
    Guid? CurrentPaddockId,
    string? CostCenterCode,
    ProductiveStatus ProductiveStatus = ProductiveStatus.MILKING,
    string? BatchCode = null,
    Guid? AnimalTypeId = null);

public sealed record UpdateAnimalRequest(
    string EarTag,
    string? Name,
    string? Breed,
    AnimalSex Sex,
    DateOnly? BirthDate,
    decimal? WeightKg,
    AnimalStage Stage,
    ProductiveStatus ProductiveStatus,
    Guid? CurrentPaddockId,
    AnimalStatus Status = AnimalStatus.Active,
    bool IsActive = true,
    string? CostCenterCode = null,
    string? PhotoUrl = null,
    Guid? AnimalTypeId = null);

public sealed record BatchLoadAnimalsRequest(
    int Quantity,
    string TagPrefix,
    int StartNumber,
    string Gender,
    string GroupType,
    ProductiveStatus ProductiveStatus,
    string? Breed,
    int EstimatedAgeMonths,
    decimal? AverageWeightKg,
    Guid? PaddockId,
    string? CostCenterCode = null,
    Guid? AnimalTypeId = null);

public sealed record BatchLoadAnimalsResponseDto(
    string BatchCode,
    int CreatedCount,
    IReadOnlyList<AnimalDto> Animals);

public sealed record AnimalDto(
    Guid Id,
    Guid? CurrentPaddockId,
    string EarTag,
    string? Name,
    string? Breed,
    string Sex,
    DateOnly? BirthDate,
    decimal? WeightKg,
    string Stage,
    string ProductiveStatus,
    string? BatchCode,
    int BirthCount,
    DateTime? LastBirthDate,
    bool IsActive,
    string Status,
    string CostCenterCode,
    string? PhotoUrl,
    DateTime UpdatedAt,
    Guid? AnimalTypeId = null,
    string? AnimalTypeName = null);

public sealed record AnimalTypeDto(
    Guid Id,
    string Code,
    string Name,
    string DefaultStage,
    string? DefaultSex,
    bool IsSystemDefault,
    bool IsActive,
    DateTime UpdatedAt);

public sealed record CreateAnimalTypeRequest(
    string Name,
    AnimalStage DefaultStage,
    AnimalSex? DefaultSex = null,
    string? Code = null);

public sealed record UpdateAnimalTypeRequest(
    string Name,
    AnimalStage DefaultStage,
    AnimalSex? DefaultSex = null,
    bool IsActive = true);

public sealed record CreateKardexEventRequest(
    KardexEventType EventType,
    string Title,
    string? Description,
    decimal? QuantityValue,
    string? Unit,
    decimal CostAmount,
    string? PhotoUrl,
    decimal? Latitude,
    decimal? Longitude,
    DateTime? OccurredAt);

public sealed record KardexTimelineItemDto(
    Guid Id,
    string SourceType,
    string EventType,
    string Title,
    string? Description,
    decimal? QuantityValue,
    string? Unit,
    decimal CostAmount,
    string? PhotoUrl,
    DateTime OccurredAt);

public sealed record AnimalKardexResponseDto(
    AnimalDto Animal,
    IReadOnlyList<KardexTimelineItemDto> Timeline);

public sealed record CreatePaddockRequest(
    string Code,
    string Name,
    decimal AreaHectares,
    string? ForageType,
    int TargetRestDays,
    string? CostCenterCode,
    string? PolygonGeojson);

public sealed record UpdatePaddockRequest(
    string Code,
    string Name,
    decimal AreaHectares,
    string? ForageType,
    int TargetRestDays,
    PaddockStatus Status = PaddockStatus.Resting,
    string? CostCenterCode = null,
    string? PolygonGeojson = null);

public sealed record PaddockDto(
    Guid Id,
    string Code,
    string Name,
    decimal AreaHectares,
    string? ForageType,
    int TargetRestDays,
    int RestDaysCurrent,
    string Status,
    string CostCenterCode,
    string? PolygonGeojson,
    DateTime? LastEntryAt,
    DateTime? LastExitAt);

public sealed record MovePaddockRequest(
    Guid? AnimalId,
    MovementType MovementType,
    int HeadCount,
    decimal? ForageKgSqm,
    decimal? Latitude,
    decimal? Longitude,
    string? Notes,
    DateTime? MovedAt);

public sealed record MovePaddockResponseDto(
    Guid MovementId,
    Guid PaddockId,
    string MovementType,
    int? RestDaysAchieved,
    bool EarlyEntryWarning,
    string PaddockStatus);

public sealed record CreateFarmEventRequest(
    Guid? Id,
    Guid? AnimalId,
    Guid? PaddockId,
    FarmEventCategory EventCategory,
    string Title,
    string? Notes,
    string? CalfGender,
    string? CalfTagNumber,
    string? PhotoUrl,
    DateTime? RecordedAt,
    decimal? GpsLat,
    decimal? GpsLng);

public sealed record FarmEventDto(
    Guid Id,
    Guid WorkerId,
    Guid? AnimalId,
    string? AnimalEarTag,
    Guid? PaddockId,
    string? PaddockCode,
    string EventCategory,
    string Title,
    string? Notes,
    string? CalfGender,
    string? CalfTagNumber,
    string? PhotoUrl,
    DateTime RecordedAt,
    decimal? GpsLat,
    decimal? GpsLng,
    DateTime CreatedAt);
