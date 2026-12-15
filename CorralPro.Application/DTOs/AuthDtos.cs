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
