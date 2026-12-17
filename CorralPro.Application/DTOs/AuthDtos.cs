using CorralPro.Domain.Enums;

namespace CorralPro.Application.DTOs;

public sealed record RegisterFarmRequest(
    string FarmName,
    string Nickname,
    string OwnerName,
    string Email,
    string Password,
    string CurrencyCode = "COP",
    string Timezone = "America/Bogota");

public sealed record LoginRequest(
    string Email,
    string Password);

public sealed record AuthUserDto(
    Guid Id,
    string FullName,
    string Role);

public sealed record AuthResponseDto(
    string AccessToken,
    AuthUserDto User,
    FarmBrandingDto Farm);

public sealed record UpdateFarmBrandingRequest(
    string Name,
    string Nickname,
    string? LogoUrl);

public sealed record FarmUserDto(
    Guid Id,
    string FullName,
    string Email,
    string? Phone,
    string Role,
    bool IsActive,
    DateTime CreatedAt);

public sealed record CreateFarmUserRequest(
    string FullName,
    string Email,
    string? Phone,
    string Password,
    UserRole Role);

public sealed record UpdateFarmUserRequest(
    string FullName,
    string? Phone,
    UserRole Role,
    bool IsActive);

public sealed record ToggleUserStatusRequest(bool IsActive);
