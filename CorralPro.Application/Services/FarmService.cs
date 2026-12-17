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
    Task EnsureActiveSubscriptionForWriteAsync(CancellationToken cancellationToken = default);
}

public sealed class FarmService(
    IRepository<Farm> farmRepository,
    ITenantContext tenantContext,
    IUnitOfWork unitOfWork,
    IMapper mapper) : IFarmService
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
        if (request.AllowedRadiusMeters.HasValue && request.AllowedRadiusMeters.Value > 0)
        {
            farm.AllowedRadiusMeters = request.AllowedRadiusMeters.Value;
        }
        farm.UpdatedAt = DateTime.UtcNow;

        farmRepository.Update(farm);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return mapper.Map<FarmBrandingDto>(farm);
    }

    public async Task EnsureActiveSubscriptionForWriteAsync(CancellationToken cancellationToken = default)
    {
        var farm = await GetCurrentFarmOrThrowAsync(cancellationToken);
        var now = DateTime.UtcNow;

        if (farm.SubscriptionStatus == SubscriptionStatus.Suspended)
        {
            throw new PaymentRequiredAppException("Farm subscription is suspended. Please contact support or complete payment.");
        }

        if (farm.SubscriptionStatus == SubscriptionStatus.Expired)
        {
            throw new PaymentRequiredAppException("Trial or subscription has expired. Complete QR payment to resume write operations.");
        }

        if (farm.SubscriptionStatus == SubscriptionStatus.Trial && farm.TrialEndsAt < now)
        {
            farm.SubscriptionStatus = SubscriptionStatus.Expired;
            farm.UpdatedAt = now;
            farmRepository.Update(farm);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            throw new PaymentRequiredAppException("45-day trial has ended. Complete QR payment to continue.");
        }

        if (farm.SubscriptionStatus == SubscriptionStatus.Active &&
            farm.SubscriptionExpiresAt.HasValue &&
            farm.SubscriptionExpiresAt.Value < now)
        {
            farm.SubscriptionStatus = SubscriptionStatus.Expired;
            farm.UpdatedAt = now;
            farmRepository.Update(farm);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            throw new PaymentRequiredAppException("Subscription period expired. Complete QR payment to renew.");
        }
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
