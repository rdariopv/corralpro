using CorralPro.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Filters;

namespace CorralPro.Api.Filters;

/// <summary>
/// Blocks write HTTP operations (POST, PUT, PATCH, DELETE, including /sync/batch) when the farm's
/// 7-day silent trial or active subscription has expired, returning 402 with WhatsApp activation URL.
/// </summary>
public sealed class SubscriptionGuardFilter(IFarmService farmService) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var endpoint = context.HttpContext.GetEndpoint();
        if (endpoint?.Metadata.GetMetadata<IAllowAnonymous>() is not null)
        {
            await next();
            return;
        }

        var method = context.HttpContext.Request.Method;
        var isReadOnly = HttpMethods.IsGet(method) || HttpMethods.IsHead(method) || HttpMethods.IsOptions(method);
        var path = context.HttpContext.Request.Path.Value ?? string.Empty;

        var isExcluded =
            path.StartsWith("/api/v1/auth", StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith("/api/auth", StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith("/api/v1/catalogs", StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith("/api/catalogs", StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith("/api/v1/admin", StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith("/api/admin", StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith("/api/v1/superadmin", StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith("/api/superadmin", StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith("/api/v1/subscription/status", StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith("/api/subscription/status", StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith("/api/v1/payments", StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith("/api/payments", StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith("/api/v1/health", StringComparison.OrdinalIgnoreCase);

        if (!isReadOnly && !isExcluded)
        {
            await farmService.EnsureActiveSubscriptionForWriteAsync(context.HttpContext.RequestAborted);
        }

        await next();
    }
}
