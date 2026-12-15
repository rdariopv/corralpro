using CorralPro.Domain.Enums;

namespace CorralPro.Application.DTOs;

public sealed record FarmBrandingDto(
    Guid Id,
    string Name,
    string Nickname,
    string? LogoUrl,
    SubscriptionStatus SubscriptionStatus,
    DateTime TrialEndsAt);

public sealed record HealthStatusDto(
    string Service,
    string Status,
    DateTime ServerTimeUtc);
