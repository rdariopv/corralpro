using CorralPro.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Filters;

namespace CorralPro.Api.Filters;

/// <summary>
/// Blocks write HTTP operations (POST, PUT, PATCH, DELETE) when the farm's 45-day trial or subscription
/// has expired, while allowing read operations and /api/v1/payments/* endpoints.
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

        if (!isReadOnly &&
            !path.StartsWith("/api/v1/payments", StringComparison.OrdinalIgnoreCase) &&
            !path.StartsWith("/api/v1/auth", StringComparison.OrdinalIgnoreCase))
        {
            await farmService.EnsureActiveSubscriptionForWriteAsync(context.HttpContext.RequestAborted);
        }

        await next();
    }
}
