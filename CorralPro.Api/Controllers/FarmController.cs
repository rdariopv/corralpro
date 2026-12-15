using CorralPro.Application.DTOs;
using CorralPro.Application.Services;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CorralPro.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/farm")]
public sealed class FarmController(
    IFarmService farmService,
    IValidator<UpdateFarmBrandingRequest> brandingValidator) : ControllerBase
{
    [HttpGet("branding")]
    [ProducesResponseType(typeof(FarmBrandingDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetBranding(CancellationToken cancellationToken)
        => Ok(await farmService.GetBrandingAsync(cancellationToken));

    [HttpPut("branding")]
    [ProducesResponseType(typeof(FarmBrandingDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateBranding([FromBody] UpdateFarmBrandingRequest request, CancellationToken cancellationToken)
    {
        var validation = await brandingValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return BadRequest(validation.Errors.Select(e => new { e.PropertyName, e.ErrorMessage }));
        }

        return Ok(await farmService.UpdateBrandingAsync(request, cancellationToken));
    }
}
