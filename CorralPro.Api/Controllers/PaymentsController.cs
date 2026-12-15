using CorralPro.Application.DTOs;
using CorralPro.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CorralPro.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/payments")]
public sealed class PaymentsController(IPaymentsService paymentsService) : ControllerBase
{
    [HttpGet("status")]
    [ProducesResponseType(typeof(PaymentStatusResponseDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetStatus(CancellationToken cancellationToken)
        => Ok(await paymentsService.GetStatusAsync(cancellationToken));

    [HttpPost("qr-intent")]
    [ProducesResponseType(typeof(SubscriptionPaymentDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> CreateQrIntent([FromBody] CreateQrIntentRequest request, CancellationToken cancellationToken)
        => Created(string.Empty, await paymentsService.CreateQrIntentAsync(request, cancellationToken));

    [HttpPost("{id:guid}/receipt")]
    [ProducesResponseType(typeof(SubscriptionPaymentDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> UploadReceipt(Guid id, [FromBody] UploadReceiptRequest request, CancellationToken cancellationToken)
        => Ok(await paymentsService.AttachReceiptAsync(id, request, cancellationToken));

    [HttpPost("{id:guid}/approve")]
    [ProducesResponseType(typeof(SubscriptionPaymentDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Approve(Guid id, CancellationToken cancellationToken)
        => Ok(await paymentsService.ApproveAsync(id, cancellationToken));
}
