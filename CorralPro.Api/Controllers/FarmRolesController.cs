using CorralPro.Application.DTOs;
using CorralPro.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CorralPro.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/farm-roles")]
[Route("api/farm-roles")]
public sealed class FarmRolesController(IFarmRolesService farmRolesService) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<FarmRoleDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> List(CancellationToken cancellationToken)
        => Ok(await farmRolesService.ListAsync(cancellationToken));

    [HttpPost]
    [ProducesResponseType(typeof(FarmRoleDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> Create([FromBody] CreateFarmRoleRequest request, CancellationToken cancellationToken)
        => Created(string.Empty, await farmRolesService.CreateAsync(request, cancellationToken));

    [HttpPut("{id:guid}")]
    [ProducesResponseType(typeof(FarmRoleDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateFarmRoleRequest request, CancellationToken cancellationToken)
        => Ok(await farmRolesService.UpdateAsync(id, request, cancellationToken));

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await farmRolesService.DeleteAsync(id, cancellationToken);
        return NoContent();
    }
}
