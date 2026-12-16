using CorralPro.Application.DTOs;
using CorralPro.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CorralPro.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/sync")]
[Route("api/sync")]
public sealed class SyncController(ISyncService syncService) : ControllerBase
{
    [HttpPost("batch")]
    [ProducesResponseType(typeof(SyncBatchResponseDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> PushBatch([FromBody] SyncBatchRequest request, CancellationToken cancellationToken)
        => Ok(await syncService.ProcessBatchAsync(request, cancellationToken));

    [HttpGet("pull")]
    [ProducesResponseType(typeof(SyncPullResponseDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Pull([FromQuery] DateTime? sinceUtc, CancellationToken cancellationToken)
        => Ok(await syncService.PullChangesAsync(sinceUtc, cancellationToken));
}
