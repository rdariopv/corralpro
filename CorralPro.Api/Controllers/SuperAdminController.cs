using CorralPro.Application.DTOs;
using CorralPro.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CorralPro.Api.Controllers;

[ApiController]
[Authorize(Policy = "RequireSuperAdmin")]
[Route("api/v1/superadmin")]
[Route("api/superadmin")]
public sealed class SuperAdminController(
    ISuperAdminService superAdminService,
    ISystemSettingsService systemSettingsService) : ControllerBase
{
    [HttpGet("overview")]
    [ProducesResponseType(typeof(SuperAdminOverviewDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetOverview(CancellationToken cancellationToken)
        => Ok(await superAdminService.GetOverviewAsync(cancellationToken));

    [HttpGet("farms")]
    [ProducesResponseType(typeof(IReadOnlyList<SuperAdminFarmDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ListFarms(
        [FromQuery] string? filter,
        [FromQuery] string? search,
        CancellationToken cancellationToken)
        => Ok(await superAdminService.ListFarmsAsync(filter, search, cancellationToken));

    [HttpPost("farms/{farmId:guid}/activate")]
    [ProducesResponseType(typeof(ConfirmAdminPaymentResponseDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> ActivateFarm(
        Guid farmId,
        [FromBody] ConfirmAdminPaymentRequest request,
        CancellationToken cancellationToken)
    {
        var approvedBy = User.Identity?.Name ?? "SuperAdmin";
        return Ok(await superAdminService.ActivateFarmAsync(farmId, request, approvedBy, cancellationToken));
    }

    [HttpPost("farms/{farmId:guid}/status")]
    [ProducesResponseType(typeof(SuperAdminFarmDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateFarmStatus(
        Guid farmId,
        [FromBody] UpdateFarmLicenseStatusRequest request,
        CancellationToken cancellationToken)
        => Ok(await superAdminService.UpdateFarmStatusAsync(farmId, request, cancellationToken));

    [HttpGet("payments")]
    [ProducesResponseType(typeof(IReadOnlyList<SuperAdminPaymentDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ListPayments(
        [FromQuery] Guid? farmId,
        [FromQuery] DateTime? from,
        [FromQuery] DateTime? to,
        CancellationToken cancellationToken)
        => Ok(await superAdminService.ListPaymentsAsync(farmId, from, to, cancellationToken));

    [HttpGet("settings")]
    [ProducesResponseType(typeof(IReadOnlyList<SystemSettingDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetSettings(CancellationToken cancellationToken)
        => Ok(await systemSettingsService.GetAllAsync(cancellationToken));

    [HttpPut("settings")]
    [ProducesResponseType(typeof(IReadOnlyList<SystemSettingDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateSettings(
        [FromBody] UpdateSystemSettingsRequest request,
        CancellationToken cancellationToken)
    {
        var updatedBy = User.Identity?.Name ?? "SuperAdmin";
        return Ok(await systemSettingsService.UpdateManyAsync(request, updatedBy, cancellationToken));
    }
}
