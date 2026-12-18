using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authorization;

namespace CorralPro.Api.Security;

public sealed class SuperAdminRequirement : IAuthorizationRequirement;

public sealed class SuperAdminAuthorizationHandler(
    IHttpContextAccessor httpContextAccessor,
    IConfiguration configuration) : AuthorizationHandler<SuperAdminRequirement>
{
    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        SuperAdminRequirement requirement)
    {
        var httpContext = httpContextAccessor.HttpContext
            ?? context.Resource as HttpContext;

        if (SuperAdminAuthHelper.IsAuthorizedSuperAdmin(context.User, httpContext, configuration))
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }
}

public static class SuperAdminAuthHelper
{
    public static bool IsAuthorizedSuperAdmin(
        System.Security.Claims.ClaimsPrincipal? user,
        HttpContext? httpContext,
        IConfiguration configuration)
    {
        if (user?.Identity?.IsAuthenticated == true &&
            (user.IsInRole("SuperAdmin") || user.IsInRole("SUPER_ADMIN")))
        {
            return true;
        }

        if (httpContext is null)
            return false;

        var expectedKey = configuration["SuperAdminApiKey"];
        if (string.IsNullOrWhiteSpace(expectedKey))
            return false;

        if (!httpContext.Request.Headers.TryGetValue("X-Admin-Key", out var providedValues))
            return false;

        var providedKey = providedValues.FirstOrDefault();
        if (string.IsNullOrWhiteSpace(providedKey))
            return false;

        var expectedBytes = Encoding.UTF8.GetBytes(expectedKey.Trim());
        var providedBytes = Encoding.UTF8.GetBytes(providedKey.Trim());
        return expectedBytes.Length == providedBytes.Length &&
               CryptographicOperations.FixedTimeEquals(expectedBytes, providedBytes);
    }
}
