using CorralPro.Application.DTOs;
using CorralPro.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CorralPro.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/feeding")]
public sealed class FeedingController(IFeedingService feedingService) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<FeedingRationDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> List(CancellationToken cancellationToken)
        => Ok(await feedingService.ListAsync(cancellationToken));

    [HttpPost]
    [ProducesResponseType(typeof(FeedingRationDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> Give([FromBody] CreateFeedingRationRequest request, CancellationToken cancellationToken)
        => Created(string.Empty, await feedingService.GiveRationAsync(request, cancellationToken));
}
