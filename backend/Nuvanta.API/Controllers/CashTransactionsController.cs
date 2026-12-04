using Microsoft.AspNetCore.Mvc;
using Nuvanta.API.Authorization;
using Nuvanta.Application.DTOs;
using Nuvanta.Application.Interfaces;

namespace Nuvanta.API.Controllers;

[Route("api/v1/cash-transactions")]
public class CashTransactionsController : ApiControllerBase
{
    private readonly ICashService _cash;
    public CashTransactionsController(ICashService cash) => _cash = cash;

    [HasPermission("Cash.View", "Payment.Approve")]
    [HttpGet("accounts")]
    public async Task<ActionResult<IReadOnlyList<CashAccountDto>>> GetAccounts(CancellationToken ct)
        => Ok(await _cash.GetAccountsAsync(ct));

    [HasPermission("Cash.View")]
    [HttpGet]
    public async Task<ActionResult<PagedResult<CashTransactionDto>>> GetAll(
        [FromQuery] int? cashAccountId, [FromQuery] string? type, [FromQuery] DateTime? fromDate, [FromQuery] DateTime? toDate,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
    {
        if (page < 1 || pageSize < 1 || pageSize > 100)
            return BadRequest("page must be >= 1 and pageSize must be between 1 and 100.");
        return Ok(await _cash.GetTransactionsAsync(cashAccountId, type, fromDate, toDate, page, pageSize, ct));
    }

    [HasPermission("Cash.Manage")]
    [HttpPost]
    public async Task<ActionResult<CashTransactionDto>> Create([FromBody] CreateCashTransactionDto dto, CancellationToken ct)
    {
        var result = await _cash.CreateAsync(dto, ct);
        if (!result.IsSuccess) return ToError(result.ErrorCode!, result.Error!);
        return Created($"/api/v1/cash-transactions?cashAccountId={result.Value!.CashAccountID}", result.Value);
    }
}
