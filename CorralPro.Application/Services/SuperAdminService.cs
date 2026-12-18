using CorralPro.Application.Common;
using CorralPro.Application.DTOs;
using CorralPro.Application.Interfaces;
using CorralPro.Domain.Entities;
using CorralPro.Domain.Enums;

namespace CorralPro.Application.Services;

public interface ISuperAdminService
{
    Task<SuperAdminOverviewDto> GetOverviewAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<SuperAdminFarmDto>> ListFarmsAsync(
        string? filter = null,
        string? search = null,
        CancellationToken cancellationToken = default);
    Task<ConfirmAdminPaymentResponseDto> ActivateFarmAsync(
        Guid farmId,
        ConfirmAdminPaymentRequest request,
        string? approvedBy = null,
        CancellationToken cancellationToken = default);
    Task<SuperAdminFarmDto> UpdateFarmStatusAsync(
        Guid farmId,
        UpdateFarmLicenseStatusRequest request,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<SuperAdminPaymentDto>> ListPaymentsAsync(
        Guid? farmId = null,
        DateTime? from = null,
        DateTime? to = null,
        CancellationToken cancellationToken = default);
}

public sealed class SuperAdminService(
    IAdminLicenseRepository repository,
    IAdminLicensesService adminLicensesService,
    ISystemSettingsService? systemSettingsService = null,
    SupportWhatsAppOptions? whatsAppOptions = null) : ISuperAdminService
{
    public async Task<SuperAdminOverviewDto> GetOverviewAsync(CancellationToken cancellationToken = default)
    {
        var settings = await ResolveSnapshotAsync(cancellationToken);
        var farms = await repository.ListAllFarmsUnfilteredAsync(cancellationToken);
        var payments = await repository.ListPaymentsUnfilteredAsync(cancellationToken: cancellationToken);
        var now = DateTime.UtcNow;
        var monthStart = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc);

        var trialCount = 0;
        var activeCount = 0;
        var lockedCount = 0;
        var expiringSoonCount = 0;

        foreach (var farm in farms)
        {
            var eval = EvaluateFarm(farm, settings, now);
            if (eval.Snapshot.IsLocked)
                lockedCount++;
            else if (eval.Snapshot.Status == "ACTIVE")
                activeCount++;
            else if (eval.Snapshot.Status == "TRIAL")
                trialCount++;

            if (eval.IsExpiringSoon)
                expiringSoonCount++;
        }

        var monthRevenueBob = payments
            .Where(p => p.Status == PaymentStatus.Paid && (p.PaidAt ?? p.CreatedAt) >= monthStart)
            .Sum(p => p.Amount);

        return new SuperAdminOverviewDto(
            farms.Count,
            trialCount,
            activeCount,
            lockedCount,
            expiringSoonCount,
            monthRevenueBob,
            settings.ExpiringWarningDays,
            settings.DefaultPlanPriceBob);
    }

    public async Task<IReadOnlyList<SuperAdminFarmDto>> ListFarmsAsync(
        string? filter = null,
        string? search = null,
        CancellationToken cancellationToken = default)
    {
        var settings = await ResolveSnapshotAsync(cancellationToken);
        var farms = await repository.ListAllFarmsUnfilteredAsync(cancellationToken);
        var animalCounts = await repository.GetAnimalCountsByFarmAsync(cancellationToken);
        var userCounts = await repository.GetUserCountsByFarmAsync(cancellationToken);
        var payments = await repository.ListPaymentsUnfilteredAsync(cancellationToken: cancellationToken);

        var latestPaidByFarm = payments
            .Where(p => p.Status == PaymentStatus.Paid)
            .GroupBy(p => p.FarmId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(p => p.PaidAt ?? p.CreatedAt).First());

        var now = DateTime.UtcNow;
        var normalizedFilter = string.IsNullOrWhiteSpace(filter) ? "ALL" : filter.Trim().ToUpperInvariant();
        var term = string.IsNullOrWhiteSpace(search) ? null : search.Trim();

        var results = new List<SuperAdminFarmDto>();
        foreach (var farm in farms)
        {
            if (term is not null &&
                !farm.Name.Contains(term, StringComparison.OrdinalIgnoreCase) &&
                !farm.Nickname.Contains(term, StringComparison.OrdinalIgnoreCase) &&
                !farm.OwnerName.Contains(term, StringComparison.OrdinalIgnoreCase) &&
                !farm.CountryCode.Contains(term, StringComparison.OrdinalIgnoreCase) &&
                !(farm.Phone?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false))
            {
                continue;
            }

            var eval = EvaluateFarm(farm, settings, now);

            var matches = normalizedFilter switch
            {
                "ACTIVE" => !eval.Snapshot.IsLocked && eval.Snapshot.Status == "ACTIVE",
                "EXPIRING_SOON" => eval.IsExpiringSoon,
                "TRIAL" => !eval.Snapshot.IsLocked && eval.Snapshot.Status == "TRIAL",
                "LOCKED" => eval.Snapshot.IsLocked,
                _ => true
            };

            if (!matches) continue;

            latestPaidByFarm.TryGetValue(farm.Id, out var lastPayment);
            animalCounts.TryGetValue(farm.Id, out var animalsCount);
            userCounts.TryGetValue(farm.Id, out var usersCount);

            results.Add(MapToSuperAdminDto(farm, eval, animalsCount, usersCount, lastPayment));
        }

        return results;
    }

    public async Task<ConfirmAdminPaymentResponseDto> ActivateFarmAsync(
        Guid farmId,
        ConfirmAdminPaymentRequest request,
        string? approvedBy = null,
        CancellationToken cancellationToken = default)
    {
        var normalizedRequest = request with { FarmId = farmId };
        return await adminLicensesService.ConfirmPaymentAsync(normalizedRequest, approvedBy, cancellationToken);
    }

    public async Task<SuperAdminFarmDto> UpdateFarmStatusAsync(
        Guid farmId,
        UpdateFarmLicenseStatusRequest request,
        CancellationToken cancellationToken = default)
    {
        var farm = await repository.GetFarmByIdUnfilteredAsync(farmId, cancellationToken)
            ?? throw new NotFoundAppException("Farm not found.");

        var action = string.IsNullOrWhiteSpace(request.Action)
            ? throw new BadRequestAppException("Action is required ('LOCK' or 'EXTEND').")
            : request.Action.Trim().ToUpperInvariant();

        var now = DateTime.UtcNow;

        switch (action)
        {
            case "LOCK":
            case "SUSPEND":
                farm.PlanStatus = "LOCKED";
                farm.SubscriptionStatus = SubscriptionStatus.Suspended;
                farm.UpdatedAt = now;
                break;

            case "EXTEND":
                var extendDays = request.ExtendDays ?? 0;
                if (extendDays < 1 || extendDays > 365)
                    throw new BadRequestAppException("ExtendDays must be between 1 and 365.");

                var existingPaidEnd = farm.SubscriptionEndDate ?? farm.SubscriptionExpiresAt;
                if (existingPaidEnd.HasValue || string.Equals(farm.PlanType, "PRO", StringComparison.OrdinalIgnoreCase))
                {
                    var baseDate = existingPaidEnd.HasValue && existingPaidEnd.Value > now
                        ? existingPaidEnd.Value
                        : now;
                    var nextEnd = baseDate.AddDays(extendDays);
                    farm.SubscriptionEndDate = nextEnd;
                    farm.SubscriptionExpiresAt = nextEnd;
                    farm.PlanStatus = "ACTIVE";
                    farm.SubscriptionStatus = SubscriptionStatus.Active;
                }
                else
                {
                    var baseTrial = farm.TrialEndsAt > now ? farm.TrialEndsAt : now;
                    farm.TrialEndsAt = baseTrial.AddDays(extendDays);
                    farm.PlanStatus = "TRIAL";
                    farm.SubscriptionStatus = SubscriptionStatus.Trial;
                }

                farm.UpdatedAt = now;
                break;

            default:
                throw new BadRequestAppException("Unsupported status action. Use 'LOCK' or 'EXTEND'.");
        }

        await repository.UpdateFarmStatusAsync(farm, cancellationToken);

        var settings = await ResolveSnapshotAsync(cancellationToken);
        var animalCounts = await repository.GetAnimalCountsByFarmAsync(cancellationToken);
        var userCounts = await repository.GetUserCountsByFarmAsync(cancellationToken);
        var payments = await repository.ListPaymentsUnfilteredAsync(farmId: farm.Id, cancellationToken: cancellationToken);
        var lastPaid = payments.FirstOrDefault(p => p.Status == PaymentStatus.Paid);

        var eval = EvaluateFarm(farm, settings, now);
        animalCounts.TryGetValue(farm.Id, out var animalsCount);
        userCounts.TryGetValue(farm.Id, out var usersCount);

        return MapToSuperAdminDto(farm, eval, animalsCount, usersCount, lastPaid);
    }

    public async Task<IReadOnlyList<SuperAdminPaymentDto>> ListPaymentsAsync(
        Guid? farmId = null,
        DateTime? from = null,
        DateTime? to = null,
        CancellationToken cancellationToken = default)
    {
        var farms = await repository.ListAllFarmsUnfilteredAsync(cancellationToken);
        var farmMap = farms.ToDictionary(f => f.Id);

        DateTime? fromUtc = from?.Kind == DateTimeKind.Utc ? from : from?.ToUniversalTime();
        DateTime? toUtc = to?.Kind == DateTimeKind.Utc ? to : to?.ToUniversalTime();

        var payments = await repository.ListPaymentsUnfilteredAsync(farmId, fromUtc, toUtc, cancellationToken);
        return payments.Select(p =>
        {
            farmMap.TryGetValue(p.FarmId, out var farm);
            return new SuperAdminPaymentDto(
                p.Id,
                p.FarmId,
                farm?.Name ?? "Finca",
                farm?.Nickname ?? string.Empty,
                p.PlanCode,
                p.Amount,
                p.CurrencyCode,
                p.PaymentMethod,
                p.ReferenceCode,
                p.Status.ToString().ToUpperInvariant(),
                p.PaidAt,
                p.PeriodStart,
                p.PeriodEnd,
                p.Notes,
                p.ApprovedBy,
                p.CreatedAt);
        }).ToList();
    }

    private async Task<SystemSettingsSnapshot> ResolveSnapshotAsync(CancellationToken cancellationToken)
    {
        if (systemSettingsService is not null)
            return await systemSettingsService.GetSnapshotAsync(cancellationToken);

        return new SystemSettingsSnapshot(
            SystemSettingsDefaults.NormalizePhoneDigits(whatsAppOptions?.Phone),
            SystemSettingsDefaults.DefaultTemplate,
            SystemSettingsDefaults.DefaultTrialDays,
            SystemSettingsDefaults.DefaultExpiringWarningDays,
            whatsAppOptions is { DefaultPlanPriceBob: > 0 } ? whatsAppOptions.DefaultPlanPriceBob : SystemSettingsDefaults.DefaultPlanPriceBob,
            SystemSettingsDefaults.DefaultAllowedRadiusMeters,
            SystemSettingsDefaults.DefaultLockCheckEnabled);
    }

    private sealed record FarmEvaluation(
        SubscriptionStatusDto Snapshot,
        int DaysRemaining,
        bool IsExpiringSoon);

    private FarmEvaluation EvaluateFarm(Farm farm, SystemSettingsSnapshot settings, DateTime now)
    {
        var snapshot = FarmService.BuildStatusSnapshot(farm, whatsAppOptions, now, settings);
        var activeEnd = farm.SubscriptionEndDate ?? farm.SubscriptionExpiresAt;

        DateTime? effectiveEnd = snapshot.Status switch
        {
            "ACTIVE" => activeEnd,
            "TRIAL" => farm.TrialEndsAt,
            _ => activeEnd.HasValue && activeEnd.Value > farm.TrialEndsAt ? activeEnd.Value : farm.TrialEndsAt
        };

        var daysRemaining = 0;
        if (effectiveEnd.HasValue)
        {
            var diff = effectiveEnd.Value - now;
            daysRemaining = diff >= TimeSpan.Zero
                ? (int)Math.Ceiling(diff.TotalDays)
                : Math.Min(-1, (int)Math.Floor(diff.TotalDays));
        }

        var isExpiringSoon = !snapshot.IsLocked &&
                             effectiveEnd.HasValue &&
                             effectiveEnd.Value >= now &&
                             effectiveEnd.Value <= now.AddDays(settings.ExpiringWarningDays);

        return new FarmEvaluation(snapshot, daysRemaining, isExpiringSoon);
    }

    private static SuperAdminFarmDto MapToSuperAdminDto(
        Farm farm,
        FarmEvaluation eval,
        int animalsCount,
        int usersCount,
        SubscriptionPayment? lastPayment)
    {
        var renewalUrl = BuildRenewalWhatsappUrl(farm, eval.DaysRemaining);

        return new SuperAdminFarmDto(
            farm.Id,
            farm.Name,
            farm.Nickname,
            farm.OwnerName,
            farm.CountryCode,
            farm.Phone,
            eval.Snapshot.Status,
            eval.Snapshot.PlanType,
            farm.TrialEndsAt,
            farm.SubscriptionEndDate ?? farm.SubscriptionExpiresAt,
            animalsCount,
            usersCount,
            eval.DaysRemaining,
            eval.IsExpiringSoon,
            eval.Snapshot.IsLocked,
            eval.Snapshot.IsVerified,
            lastPayment?.Amount,
            lastPayment?.PaidAt ?? lastPayment?.CreatedAt,
            lastPayment?.PaymentMethod,
            eval.Snapshot.WhatsappUrl,
            renewalUrl,
            farm.CreatedAt);
    }

    private static string BuildRenewalWhatsappUrl(Farm farm, int daysRemaining)
    {
        var ownerName = string.IsNullOrWhiteSpace(farm.OwnerName) ? farm.Nickname : farm.OwnerName.Trim();
        var expiryPhrase = daysRemaining >= 0
            ? $"vence en {daysRemaining} días"
            : $"venció hace {Math.Abs(daysRemaining)} días";

        var message =
            $"Hola {ownerName}, te escribimos de soporte CorralPro. La licencia de tu finca {farm.Name} {expiryPhrase}. ¿Deseas renovarla para seguir operando sin interrupciones?";

        var ownerDigits = NormalizeOwnerWhatsAppDigits(farm.Phone, farm.CountryCode);
        return string.IsNullOrWhiteSpace(ownerDigits)
            ? $"https://wa.me/?text={Uri.EscapeDataString(message)}"
            : $"https://wa.me/{ownerDigits}?text={Uri.EscapeDataString(message)}";
    }

    private static string NormalizeOwnerWhatsAppDigits(string? rawPhone, string countryCode)
    {
        if (string.IsNullOrWhiteSpace(rawPhone))
            return string.Empty;

        var trimmed = rawPhone.Trim();
        var digits = new string(trimmed.Where(char.IsDigit).ToArray());
        if (string.IsNullOrWhiteSpace(digits))
            return string.Empty;

        if (trimmed.StartsWith('+'))
            return digits;

        var dialDigits = new string((LatamCountriesCatalog.Find(countryCode)?.PhoneDialCode ?? string.Empty)
            .Where(char.IsDigit)
            .ToArray());

        if (!string.IsNullOrEmpty(dialDigits) && !digits.StartsWith(dialDigits, StringComparison.Ordinal))
            return dialDigits + digits;

        return digits;
    }
}
