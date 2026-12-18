namespace CorralPro.Application.DTOs;

public sealed record SystemSettingDto(
    string Key,
    string Value,
    string ValueType,
    string Description,
    DateTime UpdatedAt,
    string? UpdatedBy);

public sealed record SystemSettingsSnapshot(
    string SupportWhatsappPhone,
    string SupportWhatsappTemplate,
    int DefaultTrialDays,
    int ExpiringWarningDays,
    decimal DefaultPlanPriceBob,
    int DefaultAllowedRadiusMeters,
    bool LockCheckEnabled);

public sealed record UpdateSystemSettingItemRequest(
    string Key,
    string Value);

public sealed record UpdateSystemSettingsRequest(
    IReadOnlyList<UpdateSystemSettingItemRequest> Settings);

public sealed record SuperAdminOverviewDto(
    int TotalFarms,
    int TrialCount,
    int ActiveCount,
    int LockedCount,
    int ExpiringSoonCount,
    decimal MonthRevenueBob,
    int ExpiringWarningDays,
    decimal DefaultPlanPriceBob);

public sealed record SuperAdminFarmDto(
    Guid Id,
    string Name,
    string Nickname,
    string OwnerName,
    string CountryCode,
    string? Phone,
    string PlanStatus,
    string PlanType,
    DateTime TrialEndDate,
    DateTime? SubscriptionEndDate,
    int AnimalsCount,
    int UsersCount,
    int DaysRemaining,
    bool IsExpiringSoon,
    bool IsLocked,
    bool IsVerified,
    decimal? LastPaymentAmount,
    DateTime? LastPaymentDate,
    string? LastPaymentMethod,
    string WhatsappUrl,
    string RenewalWhatsappUrl,
    DateTime CreatedAt);

public sealed record UpdateFarmLicenseStatusRequest(
    string Action,
    int? ExtendDays = null,
    string? Reason = null);

public sealed record SuperAdminPaymentDto(
    Guid Id,
    Guid FarmId,
    string FarmName,
    string FarmNickname,
    string PlanCode,
    decimal Amount,
    string CurrencyCode,
    string PaymentMethod,
    string ReferenceCode,
    string Status,
    DateTime? PaidAt,
    DateTime? PeriodStart,
    DateTime? PeriodEnd,
    string? Notes,
    string? ApprovedBy,
    DateTime CreatedAt);
