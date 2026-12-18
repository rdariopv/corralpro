using CorralPro.Domain.Enums;

namespace CorralPro.Application.DTOs;

public sealed record CreateMilkingRecordRequest(
    Guid AnimalId,
    MilkingShift SessionShift,
    decimal Liters,
    CaptureMethod CaptureMethod,
    string? VoiceTranscript,
    string? OcrRawText,
    string? PhotoUrl,
    decimal? FatPercent,
    decimal? ProteinPercent,
    decimal? Latitude,
    decimal? Longitude,
    DateTime? MilkedAt);

public sealed record AdjustMilkingRecordRequest(decimal NewLiters, string AdjustmentReason);

public sealed record MilkingRecordDto(
    Guid Id,
    Guid AnimalId,
    string SessionShift,
    DateTime MilkedAt,
    decimal Liters,
    string CaptureMethod,
    string? VoiceTranscript,
    string? OcrRawText,
    string? PhotoUrl,
    bool IsAdjusted,
    string? AdjustmentReason);

public sealed record CreateFeedingRationRequest(
    Guid? AnimalId,
    Guid? PaddockId,
    string FeedName,
    decimal QuantityKg,
    decimal UnitCost,
    string? CostCenterCode,
    string? Notes,
    DateTime? GivenAt);

public sealed record FeedingRationDto(
    Guid Id,
    Guid? AnimalId,
    Guid? PaddockId,
    string CostCenterCode,
    string FeedName,
    decimal QuantityKg,
    decimal UnitCost,
    decimal TotalCost,
    DateTime GivenAt,
    string? Notes);

public sealed record CreateFarmAuditRequest(
    Guid? PaddockId,
    AuditType AuditType,
    decimal ScorePercent,
    AuditStatus Status,
    string? FindingsSummary,
    string ChecklistJson,
    string PhotoUrlsJson,
    decimal? Latitude,
    decimal? Longitude,
    DateTime? AuditedAt);

public sealed record FarmAuditDto(
    Guid Id,
    Guid? PaddockId,
    string AuditType,
    decimal ScorePercent,
    string Status,
    string? FindingsSummary,
    string ChecklistJson,
    string PhotoUrlsJson,
    decimal? Latitude,
    decimal? Longitude,
    DateTime AuditedAt);

public sealed record MediaUploadUrlRequest(string FileName, string ContentType, string Category);
public sealed record MediaUploadUrlResponseDto(string UploadUrl, string PublicUrl, string ObjectKey, DateTime ExpiresAtUtc);

public sealed record CreateQrIntentRequest(string PlanCode, string? CurrencyCode = null);
public sealed record UploadReceiptRequest(string ReceiptUrl);

public sealed record SubscriptionPaymentDto(
    Guid Id,
    string PlanCode,
    decimal Amount,
    string CurrencyCode,
    string ReferenceCode,
    string QrPayload,
    string? ReceiptUrl,
    string Status,
    DateTime? PaidAt,
    DateTime CreatedAt);

public sealed record PaymentStatusResponseDto(
    string SubscriptionStatus,
    DateTime TrialEndsAt,
    int TrialDaysRemaining,
    DateTime? SubscriptionExpiresAt,
    IReadOnlyList<SubscriptionPaymentDto> Payments);

public sealed record SubscriptionStatusDto(
    bool IsLocked,
    string Status,
    bool IsVerified,
    string PlanType,
    DateTime? VerifiedUntil,
    string WhatsappUrl);

public sealed record AdminFarmSummaryDto(
    Guid Id,
    string Name,
    string Nickname,
    string CountryCode,
    string? Phone,
    string PlanStatus,
    string PlanType,
    DateTime? SubscriptionEndDate,
    bool IsLocked,
    bool IsVerified,
    string WhatsappUrl,
    DateTime CreatedAt);

public sealed record ConfirmAdminPaymentRequest(
    Guid FarmId,
    decimal AmountBob,
    int Months,
    string PaymentMethod,
    string? QrCodeRef,
    string? Notes,
    string? PlanType = "PRO");

public sealed record ConfirmAdminPaymentResponseDto(
    AdminFarmSummaryDto Farm,
    SubscriptionPaymentDto Payment);
