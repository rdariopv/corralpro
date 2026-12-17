using CorralPro.Application.DTOs;
using CorralPro.Application.Services;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CorralPro.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/users")]
[Route("api/users")]
public sealed class UsersController(
    IUsersService usersService,
    IValidator<CreateFarmUserRequest> createValidator,
    IValidator<UpdateFarmUserRequest> updateValidator) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<FarmUserDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> List(CancellationToken cancellationToken)
        => Ok(await usersService.ListAsync(cancellationToken));

    [HttpPost]
    [ProducesResponseType(typeof(FarmUserDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> Create([FromBody] CreateFarmUserRequest request, CancellationToken cancellationToken)
    {
        var validation = await createValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return BadRequest(validation.Errors.Select(e => new { e.PropertyName, e.ErrorMessage }));
        }

        var created = await usersService.CreateAsync(request, cancellationToken);
        return Created(string.Empty, created);
    }

    [HttpPut("{id:guid}")]
    [ProducesResponseType(typeof(FarmUserDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateFarmUserRequest request, CancellationToken cancellationToken)
    {
        var validation = await updateValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return BadRequest(validation.Errors.Select(e => new { e.PropertyName, e.ErrorMessage }));
        }

        return Ok(await usersService.UpdateAsync(id, request, cancellationToken));
    }

    [HttpPatch("{id:guid}/status")]
    [ProducesResponseType(typeof(FarmUserDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateStatus(Guid id, [FromBody] ToggleUserStatusRequest request, CancellationToken cancellationToken)
        => Ok(await usersService.UpdateStatusAsync(id, request.IsActive, cancellationToken));
}
