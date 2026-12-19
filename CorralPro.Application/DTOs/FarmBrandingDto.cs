using CorralPro.Domain.Enums;

namespace CorralPro.Application.DTOs;

public sealed record FarmBrandingDto(
    Guid Id,
    string Name,
    string Nickname,
    string? LogoUrl,
    SubscriptionStatus SubscriptionStatus,
    DateTime TrialEndsAt,
    string CountryCode = "BO",
    string TimeZone = "America/La_Paz",
    string? Phone = null,
    decimal? CorralLat = null,
    decimal? CorralLng = null,
    int AllowedRadiusMeters = 500,
    string? PolygonGeojson = null);

public sealed record HealthStatusDto(
    string Service,
    string Status,
    DateTime ServerTimeUtc);
