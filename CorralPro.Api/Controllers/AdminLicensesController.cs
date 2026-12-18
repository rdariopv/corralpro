using CorralPro.Api.Security;
using CorralPro.Application.DTOs;
using CorralPro.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CorralPro.Api.Controllers;

[ApiController]
[AllowAnonymous]
[Route("api/v1/admin")]
[Route("api/admin")]
public sealed class AdminLicensesController(
    IAdminLicensesService adminLicensesService,
    IConfiguration configuration) : ControllerBase
{
    [HttpGet("farms")]
    [ProducesResponseType(typeof(IReadOnlyList<AdminFarmSummaryDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ListFarms(CancellationToken cancellationToken)
    {
        if (!SuperAdminAuthHelper.IsAuthorizedSuperAdmin(User, HttpContext, configuration))
            return Unauthorized(new { message = "Invalid or missing X-Admin-Key." });
        return Ok(await adminLicensesService.ListFarmsAsync(cancellationToken));
    }

    [HttpPost("payments/confirm")]
    [ProducesResponseType(typeof(ConfirmAdminPaymentResponseDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> ConfirmPayment(
        [FromBody] ConfirmAdminPaymentRequest request,
        CancellationToken cancellationToken)
    {
        if (!SuperAdminAuthHelper.IsAuthorizedSuperAdmin(User, HttpContext, configuration))
            return Unauthorized(new { message = "Invalid or missing X-Admin-Key." });
        var approvedBy = User.Identity?.Name ?? "SuperAdmin";
        return Ok(await adminLicensesService.ConfirmPaymentAsync(request, approvedBy, cancellationToken));
    }
}
