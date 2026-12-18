using CorralPro.Application.DTOs;
using CorralPro.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CorralPro.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/subscription")]
[Route("api/subscription")]
public sealed class SubscriptionController(IFarmService farmService) : ControllerBase
{
    [HttpGet("status")]
    [ProducesResponseType(typeof(SubscriptionStatusDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetStatus(CancellationToken cancellationToken)
        => Ok(await farmService.GetSubscriptionStatusAsync(cancellationToken));
}
