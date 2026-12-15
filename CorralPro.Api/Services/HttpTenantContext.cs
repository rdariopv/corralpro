using System.Security.Claims;
using CorralPro.Application.Interfaces;

namespace CorralPro.Api.Services;

public sealed class HttpTenantContext(IHttpContextAccessor httpContextAccessor) : ITenantContext
{
    public Guid? FarmId
    {
        get
        {
            var claim = httpContextAccessor.HttpContext?.User?.FindFirstValue("farm_id");
            return Guid.TryParse(claim, out var id) ? id : null;
        }
    }

    public Guid? UserId
    {
        get
        {
            var claim = httpContextAccessor.HttpContext?.User?.FindFirstValue(ClaimTypes.NameIdentifier)
                ?? httpContextAccessor.HttpContext?.User?.FindFirstValue("sub");
            return Guid.TryParse(claim, out var id) ? id : null;
        }
    }

    public string? Role => httpContextAccessor.HttpContext?.User?.FindFirstValue(ClaimTypes.Role)
        ?? httpContextAccessor.HttpContext?.User?.FindFirstValue("role");

    public bool HasTenant => FarmId.HasValue && FarmId.Value != Guid.Empty;
}
