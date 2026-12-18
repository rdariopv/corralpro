using CorralPro.Application.Common;
using CorralPro.Application.DTOs;
using CorralPro.Application.Interfaces;
using CorralPro.Domain.Entities;
using CorralPro.Domain.Enums;

namespace CorralPro.Application.Services;

public interface IPaymentsService
{
    Task<PaymentStatusResponseDto> GetStatusAsync(CancellationToken cancellationToken = default);
    Task<SubscriptionPaymentDto> CreateQrIntentAsync(CreateQrIntentRequest request, CancellationToken cancellationToken = default);
    Task<SubscriptionPaymentDto> AttachReceiptAsync(Guid paymentId, UploadReceiptRequest request, CancellationToken cancellationToken = default);
    Task<SubscriptionPaymentDto> ApproveAsync(Guid paymentId, CancellationToken cancellationToken = default);
}

public sealed class PaymentsService(
    ITenantContext tenantContext,
    IRepository<Farm> farmRepository,
    IRepository<SubscriptionPayment> paymentRepository,
    IOutboxWriter outboxWriter,
    IUnitOfWork unitOfWork) : IPaymentsService
{
    private static readonly Dictionary<string, (decimal Amount, int Days)> PlanCatalog = new(StringComparer.OrdinalIgnoreCase)
    {
        ["MONTHLY_PRO"] = (149000m, 30),
        ["ANNUAL_PRO"] = (1490000m, 365)
    };

    public async Task<PaymentStatusResponseDto> GetStatusAsync(CancellationToken cancellationToken = default)
    {
        var farm = await GetCurrentFarmOrThrowAsync(cancellationToken);
        var payments = await paymentRepository.ListAsync(null, cancellationToken);
        var daysLeft = Math.Max(0, (int)Math.Ceiling((farm.TrialEndsAt - DateTime.UtcNow).TotalDays));

        return new PaymentStatusResponseDto(
            farm.SubscriptionStatus.ToString(),
            farm.TrialEndsAt,
            daysLeft,
            farm.SubscriptionExpiresAt,
            payments.OrderByDescending(p => p.CreatedAt).Select(Map).ToList());
    }

    public async Task<SubscriptionPaymentDto> CreateQrIntentAsync(CreateQrIntentRequest request, CancellationToken cancellationToken = default)
    {
        var farm = await GetCurrentFarmOrThrowAsync(cancellationToken);
        var planCode = request.PlanCode.Trim().ToUpperInvariant();
        if (!PlanCatalog.TryGetValue(planCode, out var plan))
        {
            throw new BadRequestAppException($"Unsupported plan '{request.PlanCode}'. Valid values: MONTHLY_PRO, ANNUAL_PRO.");
        }

        var referenceCode = $"CP-{DateTime.UtcNow:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..8].ToUpperInvariant()}";
        var currency = string.IsNullOrWhiteSpace(request.CurrencyCode) ? farm.CurrencyCode : request.CurrencyCode.Trim().ToUpperInvariant();
        var qrPayload = $"CORRALPRO|PAY|{referenceCode}|{planCode}|{plan.Amount:0.00}|{currency}|{farm.Id}";

        var payment = new SubscriptionPayment
        {
            Id = Guid.NewGuid(),
            FarmId = farm.Id,
            PlanCode = planCode,
            Amount = plan.Amount,
            CurrencyCode = currency,
            PaymentMethod = "QR",
            ReferenceCode = referenceCode,
            QrPayload = qrPayload,
            Status = PaymentStatus.Pending
        };

        await paymentRepository.AddAsync(payment, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Map(payment);
    }

    public async Task<SubscriptionPaymentDto> AttachReceiptAsync(Guid paymentId, UploadReceiptRequest request, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.ReceiptUrl))
            throw new BadRequestAppException("ReceiptUrl is required.");

        var payment = await paymentRepository.GetByIdAsync(paymentId, cancellationToken)
            ?? throw new NotFoundAppException("Payment not found.");

        payment.ReceiptUrl = request.ReceiptUrl.Trim();
        payment.UpdatedAt = DateTime.UtcNow;
        paymentRepository.Update(payment);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Map(payment);
    }

    public async Task<SubscriptionPaymentDto> ApproveAsync(Guid paymentId, CancellationToken cancellationToken = default)
    {
        var farm = await GetCurrentFarmOrThrowAsync(cancellationToken);
        var payment = await paymentRepository.GetByIdAsync(paymentId, cancellationToken)
            ?? throw new NotFoundAppException("Payment not found.");

        if (payment.Status == PaymentStatus.Approved)
        {
            return Map(payment);
        }

        var now = DateTime.UtcNow;
        var durationDays = PlanCatalog.TryGetValue(payment.PlanCode, out var plan) ? plan.Days : 30;
        var baseDate = farm.SubscriptionExpiresAt.HasValue && farm.SubscriptionExpiresAt.Value > now
            ? farm.SubscriptionExpiresAt.Value
            : (farm.TrialEndsAt > now ? farm.TrialEndsAt : now);

        payment.Status = PaymentStatus.Approved;
        payment.PaidAt = now;
        payment.VerifiedByUserId = tenantContext.UserId;
        payment.UpdatedAt = now;
        paymentRepository.Update(payment);

        farm.SubscriptionStatus = SubscriptionStatus.Active;
        farm.SubscriptionExpiresAt = baseDate.AddDays(durationDays);
        farm.SubscriptionEndDate = farm.SubscriptionExpiresAt;
        farm.PlanStatus = "ACTIVE";
        farm.PlanType = "PRO";
        farm.UpdatedAt = now;
        farmRepository.Update(farm);

        await outboxWriter.EnqueueAsync(
            farm.Id,
            "SUBSCRIPTION_PAID",
            "CC-ADMIN-SAAS",
            "SubscriptionPayment",
            payment.Id,
            new
            {
                paymentId = payment.Id,
                referenceCode = payment.ReferenceCode,
                planCode = payment.PlanCode,
                amount = payment.Amount,
                currencyCode = payment.CurrencyCode,
                subscriptionExpiresAt = farm.SubscriptionExpiresAt
            },
            now,
            cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Map(payment);
    }

    private async Task<Farm> GetCurrentFarmOrThrowAsync(CancellationToken cancellationToken)
    {
        if (!tenantContext.HasTenant)
            throw new UnauthorizedAppException("Authenticated farm context required.");

        return await farmRepository.GetByIdAsync(tenantContext.FarmId!.Value, cancellationToken)
            ?? throw new NotFoundAppException("Farm not found.");
    }

    private static SubscriptionPaymentDto Map(SubscriptionPayment p) => new(
        p.Id, p.PlanCode, p.Amount, p.CurrencyCode, p.ReferenceCode,
        p.QrPayload, p.ReceiptUrl, p.Status.ToString(), p.PaidAt, p.CreatedAt);
}
