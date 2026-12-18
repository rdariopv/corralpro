using CorralPro.Application.DTOs;
using CorralPro.Application.Services;
using CorralPro.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CorralPro.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/animals")]
[Route("api/animals")]
public sealed class AnimalsController(IAnimalsService animalsService) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<AnimalDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] string? search,
        [FromQuery] AnimalStage? stage,
        [FromQuery] Guid? paddockId,
        [FromQuery] AnimalStatus? status,
        CancellationToken cancellationToken)
        => Ok(await animalsService.ListAsync(search, stage, paddockId, status, cancellationToken));

    [HttpPost]
    [ProducesResponseType(typeof(AnimalDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> Create([FromBody] CreateAnimalRequest request, CancellationToken cancellationToken)
    {
        var created = await animalsService.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetKardex), new { id = created.Id }, created);
    }

    [HttpPut("{id:guid}")]
    [ProducesResponseType(typeof(AnimalDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateAnimalRequest request, CancellationToken cancellationToken)
        => Ok(await animalsService.UpdateAsync(id, request, cancellationToken));

    [HttpPost("batch-load")]
    [ProducesResponseType(typeof(BatchLoadAnimalsResponseDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> BatchLoad([FromBody] BatchLoadAnimalsRequest request, CancellationToken cancellationToken)
        => Created(string.Empty, await animalsService.BatchLoadAsync(request, cancellationToken));

    [HttpGet("{id:guid}/kardex")]
    [ProducesResponseType(typeof(AnimalKardexResponseDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetKardex(Guid id, CancellationToken cancellationToken)
        => Ok(await animalsService.GetKardexAsync(id, cancellationToken));

    [HttpPost("{id:guid}/kardex")]
    [ProducesResponseType(typeof(KardexTimelineItemDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> AddKardexEvent(Guid id, [FromBody] CreateKardexEventRequest request, CancellationToken cancellationToken)
        => Created(string.Empty, await animalsService.AddKardexEventAsync(id, request, cancellationToken));
}
