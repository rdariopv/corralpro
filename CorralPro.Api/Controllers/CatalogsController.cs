using CorralPro.Application.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CorralPro.Api.Controllers;

[ApiController]
[Route("api/v1/catalogs")]
[Route("api/catalogs")]
public sealed class CatalogsController : ControllerBase
{
    [HttpGet("latam-countries")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(IReadOnlyList<LatamCountryCatalogItem>), StatusCodes.Status200OK)]
    public IActionResult GetLatamCountries()
        => Ok(LatamCountriesCatalog.All);
}
