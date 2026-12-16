using CorralPro.Application.DTOs;
using CorralPro.Application.Services;
using CorralPro.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CorralPro.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/farm-events")]
[Route("api/farm-events")]
public sealed class FarmEventsController(IFarmEventsService farmEventsService) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<FarmEventDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] FarmEventCategory? category,
        [FromQuery] string? search,
        CancellationToken cancellationToken)
        => Ok(await farmEventsService.ListAsync(category, search, cancellationToken));

    [HttpPost]
    [ProducesResponseType(typeof(FarmEventDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> Create([FromBody] CreateFarmEventRequest request, CancellationToken cancellationToken)
        => Created(string.Empty, await farmEventsService.CreateAsync(request, cancellationToken));
}
