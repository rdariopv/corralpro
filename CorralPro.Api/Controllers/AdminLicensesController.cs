using System.Security.Cryptography;
using System.Text;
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
        if (!IsAuthorizedAdmin()) return Unauthorized(new { message = "Invalid or missing X-Admin-Key." });
        return Ok(await adminLicensesService.ListFarmsAsync(cancellationToken));
    }

    [HttpPost("payments/confirm")]
    [ProducesResponseType(typeof(ConfirmAdminPaymentResponseDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> ConfirmPayment(
        [FromBody] ConfirmAdminPaymentRequest request,
        CancellationToken cancellationToken)
    {
        if (!IsAuthorizedAdmin()) return Unauthorized(new { message = "Invalid or missing X-Admin-Key." });
        var approvedBy = User.Identity?.Name ?? "SuperAdmin";
        return Ok(await adminLicensesService.ConfirmPaymentAsync(request, approvedBy, cancellationToken));
    }

    private bool IsAuthorizedAdmin()
    {
        if (User.Identity?.IsAuthenticated == true && User.IsInRole("SuperAdmin"))
            return true;

        var expectedKey = configuration["SuperAdminApiKey"];
        if (string.IsNullOrWhiteSpace(expectedKey))
            return false;

        if (!Request.Headers.TryGetValue("X-Admin-Key", out var providedValues))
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
