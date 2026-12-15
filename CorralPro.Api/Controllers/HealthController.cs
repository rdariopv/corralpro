using CorralPro.Application.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CorralPro.Api.Controllers;

[ApiController]
[Route("api/v1/[controller]")]
public sealed class HealthController : ControllerBase
{
    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType(typeof(HealthStatusDto), StatusCodes.Status200OK)]
    public IActionResult Get()
        => Ok(new HealthStatusDto("CorralPro.Api", "Healthy", DateTime.UtcNow));
}
