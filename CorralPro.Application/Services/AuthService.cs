using CorralPro.Application.Common;
using CorralPro.Application.DTOs;
using CorralPro.Application.Interfaces;
using CorralPro.Domain.Entities;
using CorralPro.Domain.Enums;
using MapsterMapper;

namespace CorralPro.Application.Services;

public interface IAuthService
{
    Task<AuthResponseDto> RegisterFarmAsync(RegisterFarmRequest request, CancellationToken cancellationToken = default);
    Task<AuthResponseDto> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default);
}

public sealed class AuthService(
    IAuthLookupRepository authLookupRepository,
    IPasswordHasher passwordHasher,
    IJwtTokenGenerator jwtTokenGenerator,
    IMapper mapper,
    ISystemSettingsService? systemSettingsService = null) : IAuthService
{
    public async Task<AuthResponseDto> RegisterFarmAsync(RegisterFarmRequest request, CancellationToken cancellationToken = default)
    {
        var normalizedEmail = request.Email.Trim().ToLowerInvariant();
        if (await authLookupRepository.EmailExistsAsync(normalizedEmail, cancellationToken))
        {
            throw new ConflictAppException("Email is already registered.");
        }

        var country = LatamCountriesCatalog.Find(request.CountryCode)
            ?? LatamCountriesCatalog.Find("BO")!;
        var resolvedTimeZone = string.IsNullOrWhiteSpace(request.Timezone)
            ? country.DefaultTimeZone
            : request.Timezone.Trim();
        var resolvedCurrency = string.IsNullOrWhiteSpace(request.CurrencyCode)
            ? country.CurrencyCode
            : request.CurrencyCode.Trim().ToUpperInvariant();

        var settings = systemSettingsService is not null
            ? await systemSettingsService.GetSnapshotAsync(cancellationToken)
            : null;
        var defaultTrialDays = settings is { DefaultTrialDays: >= 1 }
            ? settings.DefaultTrialDays
            : SystemSettingsDefaults.DefaultTrialDays;
        var defaultRadius = settings is { DefaultAllowedRadiusMeters: >= 1 }
            ? settings.DefaultAllowedRadiusMeters
            : SystemSettingsDefaults.DefaultAllowedRadiusMeters;

        var now = DateTime.UtcNow;
        var farmId = Guid.NewGuid();
        var farm = new Farm
        {
            Id = farmId,
            Name = request.FarmName.Trim(),
            Nickname = request.Nickname.Trim(),
            OwnerName = request.OwnerName.Trim(),
            Phone = string.IsNullOrWhiteSpace(request.Phone) ? null : request.Phone.Trim(),
            CountryCode = country.Code,
            CurrencyCode = resolvedCurrency,
            Timezone = resolvedTimeZone,
            CorralLat = request.CorralLat,
            CorralLng = request.CorralLng,
            PolygonGeojson = string.IsNullOrWhiteSpace(request.PolygonGeojson) ? null : request.PolygonGeojson.Trim(),
            AllowedRadiusMeters = request.AllowedRadiusMeters is > 0 ? request.AllowedRadiusMeters.Value : defaultRadius,
            TrialEndsAt = now.AddDays(defaultTrialDays),
            SubscriptionStatus = SubscriptionStatus.Trial,
            PlanStatus = "TRIAL",
            PlanType = "FREE",
            CreatedAt = now,
            UpdatedAt = now
        };

        var defaultRoles = DefaultFarmRolesCatalog.CreateDefaultsForFarm(farmId, now);
        var defaultAnimalTypes = DefaultAnimalTypesCatalog.CreateDefaultsForFarm(farmId, now);
        var ownerRole = defaultRoles.First(r => r.Code == "OWNER");

        var owner = new User
        {
            Id = Guid.NewGuid(),
            FarmId = farmId,
            FullName = request.OwnerName.Trim(),
            Email = normalizedEmail,
            Phone = farm.Phone,
            PasswordHash = passwordHasher.Hash(request.Password),
            Role = UserRole.Owner,
            FarmRoleId = ownerRole.Id,
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now
        };

        await authLookupRepository.RegisterFarmAndOwnerAsync(farm, owner, defaultRoles, defaultAnimalTypes, cancellationToken);

        var token = jwtTokenGenerator.GenerateToken(owner.Id, farm.Id, owner.Email, owner.Role.ToString());
        return new AuthResponseDto(
            token,
            new AuthUserDto(
                owner.Id,
                owner.FullName,
                owner.Role.ToString(),
                ownerRole.Id,
                ownerRole.Code,
                ownerRole.Name,
                DefaultFarmRolesCatalog.Parse(ownerRole.PermissionsJson)),
            mapper.Map<FarmBrandingDto>(farm));
    }

    public async Task<AuthResponseDto> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default)
    {
        var normalizedEmail = request.Email.Trim().ToLowerInvariant();
        var user = await authLookupRepository.FindActiveUserByEmailAsync(normalizedEmail, cancellationToken);
        if (user is null || !passwordHasher.Verify(request.Password, user.PasswordHash))
        {
            throw new UnauthorizedAppException("Invalid email or password.");
        }

        var farm = await authLookupRepository.GetFarmByIdUnfilteredAsync(user.FarmId, cancellationToken)
            ?? throw new UnauthorizedAppException("Farm associated with this user is unavailable.");

        FarmRole? farmRole = null;
        if (user.FarmRoleId.HasValue)
        {
            farmRole = await authLookupRepository.GetFarmRoleByIdUnfilteredAsync(user.FarmRoleId.Value, cancellationToken);
        }

        var permissions = farmRole is not null
            ? DefaultFarmRolesCatalog.Parse(farmRole.PermissionsJson)
            : DefaultFarmRolesCatalog.FallbackForUserRole(user.Role);

        var token = jwtTokenGenerator.GenerateToken(user.Id, farm.Id, user.Email, user.Role.ToString());
        return new AuthResponseDto(
            token,
            new AuthUserDto(
                user.Id,
                user.FullName,
                user.Role.ToString(),
                farmRole?.Id ?? user.FarmRoleId,
                farmRole?.Code ?? user.Role.ToString().ToUpperInvariant(),
                farmRole?.Name ?? user.Role.ToString(),
                permissions),
            mapper.Map<FarmBrandingDto>(farm));
    }
}
