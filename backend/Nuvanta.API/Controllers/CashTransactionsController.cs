using Microsoft.AspNetCore.Mvc;
using Nuvanta.API.Authorization;
using Nuvanta.Application.DTOs;
using Nuvanta.Application.Interfaces;

namespace Nuvanta.API.Controllers;

/// <summary>Cash and bank accounts and their transactions.</summary>
[Route("api/v1/cash-transactions")]
public class CashTransactionsController : ApiControllerBase
{
    private readonly ICashService _cash;
    /// <summary>Creates the controller with the services it uses.</summary>
    public CashTransactionsController(ICashService cash) => _cash = cash;

    /// <summary>Lists the cash accounts with their balances.</summary>
    /// <remarks>Route: <c>GET /api/v1/cash-transactions/accounts</c>. Requires permission <c>Cash.View</c> or <c>Payment.Approve</c>.</remarks>
    [HasPermission("Cash.View", "Payment.Approve")]
    [HttpGet("accounts")]
    public async Task<ActionResult<IReadOnlyList<CashAccountDto>>> GetAccounts(CancellationToken ct)
        => Ok(await _cash.GetAccountsAsync(ct));

    /// <summary>Lists cash transactions with filters.</summary>
    /// <remarks>Route: <c>GET /api/v1/cash-transactions</c>. Requires permission <c>Cash.View</c>.</remarks>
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

    /// <summary>Records a manual cash movement.</summary>
    /// <remarks>Route: <c>POST /api/v1/cash-transactions</c>. Requires permission <c>Cash.Manage</c>.</remarks>
    [HasPermission("Cash.Manage")]
    [HttpPost]
    public async Task<ActionResult<CashTransactionDto>> Create([FromBody] CreateCashTransactionDto dto, CancellationToken ct)
    {
        var result = await _cash.CreateAsync(dto, ct);
        if (!result.IsSuccess) return ToError(result.ErrorCode!, result.Error!);
        return Created($"/api/v1/cash-transactions?cashAccountId={result.Value!.CashAccountID}", result.Value);
    }
}
