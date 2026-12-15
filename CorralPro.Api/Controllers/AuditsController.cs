using CorralPro.Application.DTOs;
using CorralPro.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CorralPro.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/audits")]
public sealed class AuditsController(IAuditsService auditsService) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<FarmAuditDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> List(CancellationToken cancellationToken)
        => Ok(await auditsService.ListAsync(cancellationToken));

    [HttpPost]
    [ProducesResponseType(typeof(FarmAuditDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> Create([FromBody] CreateFarmAuditRequest request, CancellationToken cancellationToken)
        => Created(string.Empty, await auditsService.CreateAsync(request, cancellationToken));
}
