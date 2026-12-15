using CorralPro.Application.DTOs;
using CorralPro.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CorralPro.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/milking")]
public sealed class MilkingController(IMilkingService milkingService) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<MilkingRecordDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> List([FromQuery] DateOnly? date, [FromQuery] Guid? animalId, CancellationToken cancellationToken)
        => Ok(await milkingService.ListAsync(date, animalId, cancellationToken));

    [HttpPost]
    [ProducesResponseType(typeof(MilkingRecordDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> Record([FromBody] CreateMilkingRecordRequest request, CancellationToken cancellationToken)
        => Created(string.Empty, await milkingService.RecordAsync(request, cancellationToken));

    [HttpPatch("{id:guid}/adjust")]
    [ProducesResponseType(typeof(MilkingRecordDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Adjust(Guid id, [FromBody] AdjustMilkingRecordRequest request, CancellationToken cancellationToken)
        => Ok(await milkingService.AdjustAsync(id, request, cancellationToken));
}
