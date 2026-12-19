using CorralPro.Application.Common;
using CorralPro.Application.DTOs;
using CorralPro.Application.Interfaces;
using CorralPro.Domain.Entities;
using CorralPro.Domain.Enums;
using MapsterMapper;

namespace CorralPro.Application.Services;

public interface IFarmService
{
    Task<FarmBrandingDto> GetBrandingAsync(CancellationToken cancellationToken = default);
    Task<FarmBrandingDto> UpdateBrandingAsync(UpdateFarmBrandingRequest request, CancellationToken cancellationToken = default);
    Task<SubscriptionStatusDto> GetSubscriptionStatusAsync(CancellationToken cancellationToken = default);
    Task EnsureActiveSubscriptionForWriteAsync(CancellationToken cancellationToken = default);
}

public sealed class FarmService(
    IRepository<Farm> farmRepository,
    ITenantContext tenantContext,
    IUnitOfWork unitOfWork,
    IMapper mapper,
    SupportWhatsAppOptions? whatsAppOptions = null,
    ISystemSettingsService? systemSettingsService = null) : IFarmService
{
    public async Task<FarmBrandingDto> GetBrandingAsync(CancellationToken cancellationToken = default)
    {
        var farm = await GetCurrentFarmOrThrowAsync(cancellationToken);
        return mapper.Map<FarmBrandingDto>(farm);
    }

    public async Task<FarmBrandingDto> UpdateBrandingAsync(UpdateFarmBrandingRequest request, CancellationToken cancellationToken = default)
    {
        var farm = await GetCurrentFarmOrThrowAsync(cancellationToken);
        farm.Name = request.Name.Trim();
        farm.Nickname = request.Nickname.Trim();
        farm.LogoUrl = string.IsNullOrWhiteSpace(request.LogoUrl) ? null : request.LogoUrl.Trim();
        if (!string.IsNullOrWhiteSpace(request.CountryCode))
        {
            var country = LatamCountriesCatalog.Find(request.CountryCode);
            farm.CountryCode = country?.Code ?? request.CountryCode.Trim().ToUpperInvariant();
        }
        if (!string.IsNullOrWhiteSpace(request.TimeZone))
        {
            farm.Timezone = request.TimeZone.Trim();
        }
        if (request.Phone is not null)
        {
            farm.Phone = string.IsNullOrWhiteSpace(request.Phone) ? null : request.Phone.Trim();
        }
        if (request.CorralLat.HasValue)
        {
            farm.CorralLat = request.CorralLat;
        }
        if (request.CorralLng.HasValue)
        {
            farm.CorralLng = request.CorralLng;
        }
        if (request.PolygonGeojson is not null)
        {
            farm.PolygonGeojson = string.IsNullOrWhiteSpace(request.PolygonGeojson) ? null : request.PolygonGeojson.Trim();
        }
        if (request.AllowedRadiusMeters.HasValue && request.AllowedRadiusMeters.Value > 0)
        {
            farm.AllowedRadiusMeters = request.AllowedRadiusMeters.Value;
        }
        farm.UpdatedAt = DateTime.UtcNow;

        farmRepository.Update(farm);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return mapper.Map<FarmBrandingDto>(farm);
    }

    public async Task<SubscriptionStatusDto> GetSubscriptionStatusAsync(CancellationToken cancellationToken = default)
    {
        var farm = await GetCurrentFarmOrThrowAsync(cancellationToken);
        var settings = systemSettingsService is not null
            ? await systemSettingsService.GetSnapshotAsync(cancellationToken)
            : null;
        return await EvaluateAndSyncStatusAsync(farm, settings, cancellationToken);
    }

    public async Task EnsureActiveSubscriptionForWriteAsync(CancellationToken cancellationToken = default)
    {
        var settings = systemSettingsService is not null
            ? await systemSettingsService.GetSnapshotAsync(cancellationToken)
            : null;
        if (settings is { LockCheckEnabled: false })
        {
            return;
        }

        var farm = await GetCurrentFarmOrThrowAsync(cancellationToken);
        var status = await EvaluateAndSyncStatusAsync(farm, settings, cancellationToken);
        if (status.IsLocked)
        {
            throw new PaymentRequiredAppException(
                "Su licencia requiere activación para continuar registrando información.",
                "SUBSCRIPTION_REQUIRED",
                status.WhatsappUrl);
        }
    }

    public static string BuildWhatsAppUrl(Farm farm, SupportWhatsAppOptions? options, SystemSettingsSnapshot? settings = null)
    {
        var rawPhone = !string.IsNullOrWhiteSpace(settings?.SupportWhatsappPhone)
            ? settings.SupportWhatsappPhone
            : options?.Phone ?? SystemSettingsDefaults.DefaultPhone;
        var digits = SystemSettingsDefaults.NormalizePhoneDigits(rawPhone, SystemSettingsDefaults.DefaultPhone);

        var template = !string.IsNullOrWhiteSpace(settings?.SupportWhatsappTemplate)
            ? settings.SupportWhatsappTemplate
            : SystemSettingsDefaults.DefaultTemplate;

        var message = template
            .Replace("{farmName}", farm.Name, StringComparison.OrdinalIgnoreCase)
            .Replace("{farmId}", farm.Id.ToString(), StringComparison.OrdinalIgnoreCase)
            .Replace("{countryCode}", farm.CountryCode, StringComparison.OrdinalIgnoreCase);

        return $"https://wa.me/{digits}?text={Uri.EscapeDataString(message)}";
    }

    public static SubscriptionStatusDto BuildStatusSnapshot(
        Farm farm,
        SupportWhatsAppOptions? options,
        DateTime nowUtc,
        SystemSettingsSnapshot? settings = null)
    {
        var effectiveEnd = farm.SubscriptionEndDate ?? farm.SubscriptionExpiresAt;
        var normalizedPlanStatus = string.IsNullOrWhiteSpace(farm.PlanStatus)
            ? farm.SubscriptionStatus switch
            {
                SubscriptionStatus.Active => "ACTIVE",
                SubscriptionStatus.Expired or SubscriptionStatus.Suspended => "LOCKED",
                _ => "TRIAL"
            }
            : farm.PlanStatus.Trim().ToUpperInvariant();

        var isExpiredTrial = normalizedPlanStatus == "TRIAL" && nowUtc > farm.TrialEndsAt;
        var isExpiredActive = normalizedPlanStatus == "ACTIVE" && effectiveEnd.HasValue && nowUtc > effectiveEnd.Value;
        var isLocked = normalizedPlanStatus == "LOCKED" ||
                       farm.SubscriptionStatus is SubscriptionStatus.Expired or SubscriptionStatus.Suspended ||
                       isExpiredTrial ||
                       isExpiredActive;

        var finalStatus = isLocked ? "LOCKED" : normalizedPlanStatus;
        var isVerified = finalStatus == "ACTIVE" && (!effectiveEnd.HasValue || effectiveEnd.Value > nowUtc);
        var verifiedUntil = isVerified ? effectiveEnd : null;

        return new SubscriptionStatusDto(
            isLocked,
            finalStatus,
            isVerified,
            string.IsNullOrWhiteSpace(farm.PlanType) ? "FREE" : farm.PlanType,
            verifiedUntil,
            BuildWhatsAppUrl(farm, options, settings));
    }

    private async Task<SubscriptionStatusDto> EvaluateAndSyncStatusAsync(
        Farm farm,
        SystemSettingsSnapshot? settings,
        CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var snapshot = BuildStatusSnapshot(farm, whatsAppOptions, now, settings);

        if (snapshot.IsLocked &&
            (!string.Equals(farm.PlanStatus, "LOCKED", StringComparison.OrdinalIgnoreCase) ||
             farm.SubscriptionStatus != SubscriptionStatus.Expired))
        {
            farm.PlanStatus = "LOCKED";
            if (farm.SubscriptionStatus != SubscriptionStatus.Suspended)
            {
                farm.SubscriptionStatus = SubscriptionStatus.Expired;
            }
            farm.UpdatedAt = now;
            farmRepository.Update(farm);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return snapshot;
    }

    private async Task<Farm> GetCurrentFarmOrThrowAsync(CancellationToken cancellationToken)
    {
        if (!tenantContext.HasTenant)
        {
            throw new UnauthorizedAppException("Authenticated farm context is required.");
        }

        return await farmRepository.GetByIdAsync(tenantContext.FarmId!.Value, cancellationToken)
            ?? throw new NotFoundAppException("Farm not found.");
    }
}
