using Microsoft.AspNetCore.Mvc;
using Nuvanta.API.Authorization;
using Nuvanta.Application.DTOs;
using Nuvanta.Application.Interfaces;

namespace Nuvanta.API.Controllers;

[Route("api/v1/payments")]
public class PaymentsController : ApiControllerBase
{
    private readonly IPaymentService _payments;
    public PaymentsController(IPaymentService payments) => _payments = payments;

    [HasPermission("Payment.Record")]
    [HttpPost]
    public async Task<ActionResult<PaymentDetailDto>> Create([FromBody] CreatePaymentDto dto, CancellationToken ct)
    {
        var result = await _payments.CreateAsync(dto, ct);
        if (!result.IsSuccess) return ToError(result.ErrorCode!, result.Error!);
        return CreatedAtAction(nameof(GetById), new { id = result.Value!.Payment.PaymentID }, result.Value);
    }

    [HasPermission("Payment.View")]
    [HttpGet]
    public async Task<ActionResult<PagedResult<PaymentDto>>> GetAll(
        [FromQuery] int? supplierId, [FromQuery] string? status, [FromQuery] DateTime? fromDate, [FromQuery] DateTime? toDate,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
    {
        if (page < 1 || pageSize < 1 || pageSize > 100)
            return BadRequest("page must be >= 1 and pageSize must be between 1 and 100.");
        return Ok(await _payments.GetPagedAsync(supplierId, status, fromDate, toDate, page, pageSize, ct));
    }

    [HasPermission("Payment.View")]
    [HttpGet("{id:int}")]
    public async Task<ActionResult<PaymentDetailDto>> GetById(int id, CancellationToken ct)
    {
        var payment = await _payments.GetDetailAsync(id, ct);
        return payment is null ? NotFound() : Ok(payment);
    }

    [HasPermission("Payment.Approve")]
    [HttpPost("{id:int}/confirm")]
    public async Task<ActionResult<PaymentDetailDto>> Confirm(int id, [FromBody] ConfirmPaymentDto dto, CancellationToken ct)
        => Respond(await _payments.ConfirmAsync(id, dto, ct));

    /// <summary>Pending to Processing: handed to the bank or provider, outcome not known yet.</summary>
    [HasPermission("Payment.Record", "Payment.Approve")]
    [HttpPost("{id:int}/process")]
    public async Task<ActionResult<PaymentDetailDto>> Process(int id, CancellationToken ct)
        => Respond(await _payments.ProcessAsync(id, ct));

    /// <summary>Reverses a Paid payment (ledger, cash, invoices). Whoever recorded the payment cannot do it.</summary>
    [HasPermission("Payment.Approve")]
    [HttpPost("{id:int}/refund")]
    public async Task<ActionResult<PaymentDetailDto>> Refund(int id, [FromBody] RefundPaymentDto dto, CancellationToken ct)
        => Respond(await _payments.RefundAsync(id, dto, ct));

    [HasPermission("Payment.Record", "Payment.Approve")]
    [HttpPost("{id:int}/fail")]
    public async Task<ActionResult<PaymentDetailDto>> Fail(int id, [FromBody] FailPaymentDto dto, CancellationToken ct)
        => Respond(await _payments.FailAsync(id, dto, ct));
}
