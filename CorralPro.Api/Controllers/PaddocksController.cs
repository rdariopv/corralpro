using CorralPro.Application.DTOs;
using CorralPro.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CorralPro.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/paddocks")]
[Route("api/paddocks")]
public sealed class PaddocksController(IPaddocksService paddocksService) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<PaddockDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> List(CancellationToken cancellationToken)
        => Ok(await paddocksService.ListAsync(cancellationToken));

    [HttpPost]
    [ProducesResponseType(typeof(PaddockDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> Create([FromBody] CreatePaddockRequest request, CancellationToken cancellationToken)
    {
        var created = await paddocksService.CreateAsync(request, cancellationToken);
        return Created(string.Empty, created);
    }

    [HttpPut("{id:guid}")]
    [ProducesResponseType(typeof(PaddockDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdatePaddockRequest request, CancellationToken cancellationToken)
        => Ok(await paddocksService.UpdateAsync(id, request, cancellationToken));

    [HttpPost("{id:guid}/move")]
    [ProducesResponseType(typeof(MovePaddockResponseDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Move(Guid id, [FromBody] MovePaddockRequest request, CancellationToken cancellationToken)
        => Ok(await paddocksService.MoveAsync(id, request, cancellationToken));
}
