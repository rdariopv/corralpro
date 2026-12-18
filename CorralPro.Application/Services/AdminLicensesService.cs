using System.Text.Json;
using CorralPro.Application.Common;
using CorralPro.Application.DTOs;
using CorralPro.Application.Interfaces;
using CorralPro.Domain.Entities;
using CorralPro.Domain.Enums;

namespace CorralPro.Application.Services;

public interface IAdminLicensesService
{
    Task<IReadOnlyList<AdminFarmSummaryDto>> ListFarmsAsync(CancellationToken cancellationToken = default);
    Task<ConfirmAdminPaymentResponseDto> ConfirmPaymentAsync(
        ConfirmAdminPaymentRequest request,
        string? approvedBy = null,
        CancellationToken cancellationToken = default);
}

public sealed class AdminLicensesService(
    IAdminLicenseRepository adminLicenseRepository,
    SupportWhatsAppOptions? whatsAppOptions = null) : IAdminLicensesService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<IReadOnlyList<AdminFarmSummaryDto>> ListFarmsAsync(CancellationToken cancellationToken = default)
    {
        var farms = await adminLicenseRepository.ListAllFarmsUnfilteredAsync(cancellationToken);
        var now = DateTime.UtcNow;
        return farms.Select(f => MapFarm(f, now)).ToList();
    }

    public async Task<ConfirmAdminPaymentResponseDto> ConfirmPaymentAsync(
        ConfirmAdminPaymentRequest request,
        string? approvedBy = null,
        CancellationToken cancellationToken = default)
    {
        if (request.Months <= 0 || request.Months > 36)
            throw new BadRequestAppException("Months must be between 1 and 36.");
        if (request.AmountBob <= 0)
            throw new BadRequestAppException("AmountBob must be greater than zero.");

        var farm = await adminLicenseRepository.GetFarmByIdUnfilteredAsync(request.FarmId, cancellationToken)
            ?? throw new NotFoundAppException("Farm not found.");

        var now = DateTime.UtcNow;
        var currentEnd = farm.SubscriptionEndDate ?? farm.SubscriptionExpiresAt;
        var periodStart = string.Equals(farm.PlanStatus, "ACTIVE", StringComparison.OrdinalIgnoreCase) &&
                          currentEnd.HasValue && currentEnd.Value > now
            ? currentEnd.Value
            : now;
        var periodEnd = periodStart.AddMonths(request.Months);

        var planType = string.IsNullOrWhiteSpace(request.PlanType) ? "PRO" : request.PlanType.Trim().ToUpperInvariant();
        var method = string.IsNullOrWhiteSpace(request.PaymentMethod) ? "WHATSAPP_QR" : request.PaymentMethod.Trim().ToUpperInvariant();
        var referenceCode = string.IsNullOrWhiteSpace(request.QrCodeRef)
            ? $"WA-{now:yyyyMMddHHmmss}-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}"
            : request.QrCodeRef.Trim();

        var payment = new SubscriptionPayment
        {
            Id = Guid.NewGuid(),
            FarmId = farm.Id,
            PlanCode = planType,
            Amount = request.AmountBob,
            CurrencyCode = "BOB",
            PaymentMethod = method,
            ReferenceCode = referenceCode,
            QrPayload = $"WHATSAPP|{referenceCode}|{request.AmountBob:0.00}|BOB|{farm.Id}",
            Status = PaymentStatus.Paid,
            PaidAt = now,
            PeriodStart = periodStart,
            PeriodEnd = periodEnd,
            Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim(),
            ApprovedBy = string.IsNullOrWhiteSpace(approvedBy) ? "SuperAdmin" : approvedBy.Trim(),
            CreatedAt = now,
            UpdatedAt = now
        };

        farm.PlanStatus = "ACTIVE";
        farm.PlanType = planType;
        farm.SubscriptionEndDate = periodEnd;
        farm.SubscriptionStatus = SubscriptionStatus.Active;
        farm.SubscriptionExpiresAt = periodEnd;
        farm.UpdatedAt = now;

        var outboxId = Guid.NewGuid();
        var outboxEvent = new IntegrationEvent
        {
            Id = outboxId,
            FarmId = farm.Id,
            EventType = "SUBSCRIPTION_PAID",
            EventVersion = "v1",
            CostCenterCode = "CC-ADMIN-SAAS",
            AggregateType = "SubscriptionPayment",
            AggregateId = payment.Id,
            Payload = JsonSerializer.Serialize(new
            {
                eventId = outboxId,
                eventType = "SUBSCRIPTION_PAID",
                eventVersion = "v1",
                farmId = farm.Id,
                costCenterCode = "CC-ADMIN-SAAS",
                occurredAt = now,
                data = new
                {
                    paymentId = payment.Id,
                    referenceCode = payment.ReferenceCode,
                    planType,
                    amountBob = payment.Amount,
                    months = request.Months,
                    paymentMethod = method,
                    periodStart,
                    periodEnd,
                    approvedBy = payment.ApprovedBy
                }
            }, JsonOptions),
            Status = IntegrationEventStatus.Pending,
            OccurredAt = now
        };

        await adminLicenseRepository.ConfirmPaymentTransactionAsync(farm, payment, outboxEvent, cancellationToken);

        return new ConfirmAdminPaymentResponseDto(
            MapFarm(farm, now),
            new SubscriptionPaymentDto(
                payment.Id,
                payment.PlanCode,
                payment.Amount,
                payment.CurrencyCode,
                payment.ReferenceCode,
                payment.QrPayload,
                payment.ReceiptUrl,
                "PAID",
                payment.PaidAt,
                payment.CreatedAt));
    }

    private AdminFarmSummaryDto MapFarm(Farm f, DateTime now)
    {
        var snapshot = FarmService.BuildStatusSnapshot(f, whatsAppOptions, now);
        return new AdminFarmSummaryDto(
            f.Id,
            f.Name,
            f.Nickname,
            f.CountryCode,
            f.Phone,
            snapshot.Status,
            snapshot.PlanType,
            f.SubscriptionEndDate ?? f.SubscriptionExpiresAt,
            snapshot.IsLocked,
            snapshot.IsVerified,
            snapshot.WhatsappUrl,
            f.CreatedAt);
    }
}
