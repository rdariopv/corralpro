using CorralPro.Domain.Enums;

namespace CorralPro.Application.DTOs;

public sealed record DashboardAlertDto(string Type, string AnimalEarTag, string Message);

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
    IReadOnlyList<DashboardAlertDto> Alerts);

public sealed record CreateAnimalRequest(
    string EarTag,
    string? Name,
    string? Breed,
    AnimalSex Sex,
    DateOnly? BirthDate,
    decimal? WeightKg,
    AnimalStage Stage,
    Guid? CurrentPaddockId,
    string? CostCenterCode);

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
    string Status,
    string CostCenterCode,
    string? PhotoUrl,
    DateTime UpdatedAt);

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
