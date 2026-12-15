using CorralPro.Application.DTOs;
using CorralPro.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CorralPro.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/media")]
public sealed class MediaController(ITenantContext tenantContext, IConfiguration configuration) : ControllerBase
{
    [HttpPost("upload-url")]
    [ProducesResponseType(typeof(MediaUploadUrlResponseDto), StatusCodes.Status200OK)]
    public IActionResult CreateUploadUrl([FromBody] MediaUploadUrlRequest request)
    {
        var farmId = tenantContext.FarmId ?? Guid.Empty;
        var bucket = configuration["STORAGE_BUCKET"] ?? "corralpro-media-dev";
        var endpoint = (configuration["STORAGE_ENDPOINT"] ?? "https://storage.corralpro.local").TrimEnd('/');
        var sanitizedCategory = string.IsNullOrWhiteSpace(request.Category) ? "general" : request.Category.Trim().ToLowerInvariant();
        var ext = Path.GetExtension(request.FileName);
        var objectKey = $"farms/{farmId}/{sanitizedCategory}/{Guid.NewGuid():N}{ext}";

        var publicUrl = $"{endpoint}/{bucket}/{objectKey}";
        var uploadUrl = $"{publicUrl}?uploadToken={Guid.NewGuid():N}";
        return Ok(new MediaUploadUrlResponseDto(uploadUrl, publicUrl, objectKey, DateTime.UtcNow.AddMinutes(15)));
    }
}
