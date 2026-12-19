using CorralPro.Domain.Common;
using CorralPro.Domain.Enums;

namespace CorralPro.Domain.Entities;

public class Farm : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public string Nickname { get; set; } = string.Empty;
    public string? LogoUrl { get; set; }
    public string OwnerName { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string CountryCode { get; set; } = "BO";
    public string DefaultCostCenterCode { get; set; } = "FARM-GEN";
    public string CurrencyCode { get; set; } = "COP";
    public string Timezone { get; set; } = "America/La_Paz";
    public decimal? CorralLat { get; set; }
    public decimal? CorralLng { get; set; }
    public string? PolygonGeojson { get; set; }
    public int AllowedRadiusMeters { get; set; } = 500;
    public DateTime TrialEndsAt { get; set; }
    public SubscriptionStatus SubscriptionStatus { get; set; } = SubscriptionStatus.Trial;
    public DateTime? SubscriptionExpiresAt { get; set; }
    public DateTime? SubscriptionEndDate { get; set; }
    public string PlanStatus { get; set; } = "TRIAL";
    public string PlanType { get; set; } = "FREE";
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? DeletedAt { get; set; }
}

public class User : TenantSoftDeleteEntity
{
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string PasswordHash { get; set; } = string.Empty;
    public UserRole Role { get; set; } = UserRole.Milker;
    public Guid? FarmRoleId { get; set; }
    public bool IsActive { get; set; } = true;
}

public class Paddock : TenantSoftDeleteEntity
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public decimal AreaHectares { get; set; }
    public string? ForageType { get; set; }
    public int TargetRestDays { get; set; } = 30;
    public PaddockStatus Status { get; set; } = PaddockStatus.Resting;
    public string CostCenterCode { get; set; } = "GRAZING";
    public string? PolygonGeojson { get; set; }
    public DateTime? LastEntryAt { get; set; }
    public DateTime? LastExitAt { get; set; }
}

public class Animal : TenantSoftDeleteEntity
{
    public Guid? CurrentPaddockId { get; set; }
    public Guid? AnimalTypeId { get; set; }
    public string EarTag { get; set; } = string.Empty;
    public string? Name { get; set; }
    public string? Breed { get; set; }
    public AnimalSex Sex { get; set; } = AnimalSex.F;
    public DateOnly? BirthDate { get; set; }
    public decimal? WeightKg { get; set; }
    public AnimalStage Stage { get; set; } = AnimalStage.MilkingCow;
    public ProductiveStatus ProductiveStatus { get; set; } = ProductiveStatus.MILKING;
    public string? BatchCode { get; set; }
    public int BirthCount { get; set; }
    public DateTime? LastBirthDate { get; set; }
    public bool IsActive { get; set; } = true;
    public AnimalStatus Status { get; set; } = AnimalStatus.Active;
    public string CostCenterCode { get; set; } = "HERD";
    public string? PhotoUrl { get; set; }
}

public class PaddockMovement : BaseEntity, ITenantEntity
{
    public Guid FarmId { get; set; }
    public Guid PaddockId { get; set; }
    public Guid? AnimalId { get; set; }
    public Guid MovedByUserId { get; set; }
    public MovementType MovementType { get; set; }
    public int HeadCount { get; set; } = 1;
    public int? RestDaysAchieved { get; set; }
    public decimal? ForageKgSqm { get; set; }
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
    public bool IsOutsideFarm { get; set; }
    public string? Notes { get; set; }
    public DateTime MovedAt { get; set; } = DateTime.UtcNow;
}

public class MilkingRecord : BaseEntity, ITenantEntity
{
    public Guid FarmId { get; set; }
    public Guid AnimalId { get; set; }
    public Guid RecordedByUserId { get; set; }
    public MilkingShift SessionShift { get; set; }
    public DateTime MilkedAt { get; set; } = DateTime.UtcNow;
    public decimal Liters { get; set; }
    public CaptureMethod CaptureMethod { get; set; } = CaptureMethod.Manual;
    public string? VoiceTranscript { get; set; }
    public string? OcrRawText { get; set; }
    public string? PhotoUrl { get; set; }
    public decimal? FatPercent { get; set; }
    public decimal? ProteinPercent { get; set; }
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
    public bool IsOutsideFarm { get; set; }
    public bool IsAdjusted { get; set; }
    public string? AdjustmentReason { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

public class FeedingRation : BaseEntity, ITenantEntity
{
    public Guid FarmId { get; set; }
    public Guid? AnimalId { get; set; }
    public Guid? PaddockId { get; set; }
    public Guid RecordedByUserId { get; set; }
    public string CostCenterCode { get; set; } = "FEEDING";
    public string FeedName { get; set; } = string.Empty;
    public decimal QuantityKg { get; set; }
    public decimal UnitCost { get; set; }
    public decimal TotalCost { get; set; }
    public DateTime GivenAt { get; set; } = DateTime.UtcNow;
    public string? Notes { get; set; }
}

public class AnimalKardexEvent : BaseEntity, ITenantEntity
{
    public Guid FarmId { get; set; }
    public Guid AnimalId { get; set; }
    public Guid RecordedByUserId { get; set; }
    public KardexEventType EventType { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public decimal? QuantityValue { get; set; }
    public string? Unit { get; set; }
    public decimal CostAmount { get; set; }
    public string? PhotoUrl { get; set; }
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
    public DateTime OccurredAt { get; set; } = DateTime.UtcNow;
}

public class FarmAudit : BaseEntity, ITenantEntity
{
    public Guid FarmId { get; set; }
    public Guid AuditorUserId { get; set; }
    public Guid? PaddockId { get; set; }
    public AuditType AuditType { get; set; }
    public decimal ScorePercent { get; set; }
    public AuditStatus Status { get; set; } = AuditStatus.Submitted;
    public string? FindingsSummary { get; set; }
    public string ChecklistJson { get; set; } = "{}";
    public string PhotoUrlsJson { get; set; } = "[]";
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
    public bool IsOutsideFarm { get; set; }
    public DateTime AuditedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

public class SubscriptionPayment : BaseEntity, ITenantEntity
{
    public Guid FarmId { get; set; }
    public string PlanCode { get; set; } = "MONTHLY_PRO";
    public decimal Amount { get; set; }
    public string CurrencyCode { get; set; } = "COP";
    public string PaymentMethod { get; set; } = "QR";
    public string ReferenceCode { get; set; } = string.Empty;
    public string QrPayload { get; set; } = string.Empty;
    public string? ReceiptUrl { get; set; }
    public PaymentStatus Status { get; set; } = PaymentStatus.Pending;
    public DateTime? PaidAt { get; set; }
    public DateTime? PeriodStart { get; set; }
    public DateTime? PeriodEnd { get; set; }
    public string? Notes { get; set; }
    public string? ApprovedBy { get; set; }
    public Guid? VerifiedByUserId { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

public class IntegrationEvent : BaseEntity, ITenantEntity
{
    public Guid FarmId { get; set; }
    public string EventType { get; set; } = string.Empty;
    public string EventVersion { get; set; } = "v1";
    public string CostCenterCode { get; set; } = string.Empty;
    public string AggregateType { get; set; } = string.Empty;
    public Guid AggregateId { get; set; }
    public string Payload { get; set; } = "{}";
    public IntegrationEventStatus Status { get; set; } = IntegrationEventStatus.Pending;
    public int RetryCount { get; set; }
    public string? LastError { get; set; }
    public DateTime OccurredAt { get; set; } = DateTime.UtcNow;
    public DateTime? PublishedAt { get; set; }
}

public class FarmEvent : BaseEntity, ITenantEntity
{
    public Guid FarmId { get; set; }
    public Guid WorkerId { get; set; }
    public Guid? AnimalId { get; set; }
    public Guid? PaddockId { get; set; }
    public FarmEventCategory EventCategory { get; set; } = FarmEventCategory.GENERAL;
    public string Title { get; set; } = string.Empty;
    public string? Notes { get; set; }
    public string? CalfGender { get; set; }
    public string? CalfTagNumber { get; set; }
    public string? PhotoUrl { get; set; }
    public DateTime RecordedAt { get; set; } = DateTime.UtcNow;
    public decimal? GpsLat { get; set; }
    public decimal? GpsLng { get; set; }
    public bool IsOutsideFarm { get; set; }
}

public class FarmRole : BaseEntity, ITenantEntity
{
    public Guid FarmId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string PermissionsJson { get; set; } = "{}";
    public bool IsSystemDefault { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// Platform-wide configuration setting managed by SuperAdmin (no farm_id).
/// </summary>
public class SystemSetting
{
    public string Key { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
    public SystemSettingValueType ValueType { get; set; } = SystemSettingValueType.STRING;
    public string Description { get; set; } = string.Empty;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public string? UpdatedBy { get; set; }
}

public class AnimalType : BaseEntity, ITenantEntity
{
    public Guid FarmId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public AnimalStage DefaultStage { get; set; } = AnimalStage.Cow;
    public AnimalSex? DefaultSex { get; set; }
    public bool IsSystemDefault { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
