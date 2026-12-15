namespace CorralPro.Application.Interfaces;

/// <summary>
/// Provides the authenticated farm_id and user_id extracted from JWT claims for the current request scope.
/// </summary>
public interface ITenantContext
{
    Guid? FarmId { get; }
    Guid? UserId { get; }
    string? Role { get; }
    bool HasTenant { get; }
}
