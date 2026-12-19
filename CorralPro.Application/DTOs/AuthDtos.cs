using CorralPro.Domain.Enums;

namespace CorralPro.Application.DTOs;

public sealed record RegisterFarmRequest(
    string FarmName,
    string Nickname,
    string OwnerName,
    string Email,
    string Password,
    string CurrencyCode = "BOB",
    string Timezone = "America/La_Paz",
    string CountryCode = "BO",
    string? Phone = null,
    decimal? CorralLat = null,
    decimal? CorralLng = null,
    int? AllowedRadiusMeters = null,
    string? PolygonGeojson = null);

public sealed record LoginRequest(
    string Email,
    string Password);

public sealed record AuthUserDto(
    Guid Id,
    string FullName,
    string Role,
    Guid? FarmRoleId = null,
    string? FarmRoleCode = null,
    string? FarmRoleName = null,
    IReadOnlyDictionary<string, bool>? Permissions = null);

public sealed record AuthResponseDto(
    string AccessToken,
    AuthUserDto User,
    FarmBrandingDto Farm);

public sealed record UpdateFarmBrandingRequest(
    string Name,
    string Nickname,
    string? LogoUrl,
    string? CountryCode = null,
    string? TimeZone = null,
    string? Phone = null,
    decimal? CorralLat = null,
    decimal? CorralLng = null,
    int? AllowedRadiusMeters = null,
    string? PolygonGeojson = null);

public sealed record FarmUserDto(
    Guid Id,
    string FullName,
    string Email,
    string? Phone,
    string Role,
    bool IsActive,
    DateTime CreatedAt,
    Guid? FarmRoleId = null,
    string? FarmRoleCode = null,
    string? FarmRoleName = null);

public sealed record CreateFarmUserRequest(
    string FullName,
    string Email,
    string? Phone,
    string Password,
    UserRole Role,
    Guid? FarmRoleId = null);

public sealed record UpdateFarmUserRequest(
    string FullName,
    string? Phone,
    UserRole Role,
    bool IsActive,
    Guid? FarmRoleId = null);

public sealed record ToggleUserStatusRequest(bool IsActive);

public sealed record FarmRoleDto(
    Guid Id,
    string Code,
    string Name,
    string? Description,
    IReadOnlyDictionary<string, bool> Permissions,
    bool IsSystemDefault,
    bool IsActive,
    DateTime UpdatedAt);

public sealed record CreateFarmRoleRequest(
    string Code,
    string Name,
    string? Description,
    IReadOnlyDictionary<string, bool> Permissions);

public sealed record UpdateFarmRoleRequest(
    string Name,
    string? Description,
    IReadOnlyDictionary<string, bool> Permissions,
    bool IsActive = true);
