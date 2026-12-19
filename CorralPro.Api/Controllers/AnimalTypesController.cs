using CorralPro.Application.DTOs;
using CorralPro.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CorralPro.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/animal-types")]
[Route("api/animal-types")]
public sealed class AnimalTypesController(IAnimalTypesService animalTypesService) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<AnimalTypeDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> List([FromQuery] bool includeInactive = false, CancellationToken cancellationToken = default)
        => Ok(await animalTypesService.ListAsync(includeInactive, cancellationToken));

    [HttpPost]
    [ProducesResponseType(typeof(AnimalTypeDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> Create([FromBody] CreateAnimalTypeRequest request, CancellationToken cancellationToken)
        => Created(string.Empty, await animalTypesService.CreateAsync(request, cancellationToken));

    [HttpPut("{id:guid}")]
    [ProducesResponseType(typeof(AnimalTypeDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateAnimalTypeRequest request, CancellationToken cancellationToken)
        => Ok(await animalTypesService.UpdateAsync(id, request, cancellationToken));

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await animalTypesService.DeleteAsync(id, cancellationToken);
        return NoContent();
    }
}
