using Microsoft.AspNetCore.Mvc;
using Nuvanta.API.Authorization;
using Nuvanta.Application.DTOs;
using Nuvanta.Application.Interfaces;

namespace Nuvanta.API.Controllers;

[Route("api/v1/ledger")]
public class LedgerController : ApiControllerBase
{
    private readonly ILedgerService _ledger;
    public LedgerController(ILedgerService ledger) => _ledger = ledger;

    [HasPermission("Ledger.View")]
    [HttpGet("accounts")]
    public async Task<ActionResult<IReadOnlyList<AccountDto>>> GetAccounts(CancellationToken ct)
        => Ok(await _ledger.GetAccountsAsync(ct));

    [HasPermission("Ledger.View")]
    [HttpGet("journal-entries")]
    public async Task<ActionResult<PagedResult<JournalEntryDto>>> GetEntries(
        [FromQuery] DateOnly? fromDate, [FromQuery] DateOnly? toDate, [FromQuery] string? sourceType, [FromQuery] string? status,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
    {
        if (page < 1 || pageSize < 1 || pageSize > 100)
            return BadRequest("page must be >= 1 and pageSize must be between 1 and 100.");
        return Ok(await _ledger.GetEntriesAsync(fromDate, toDate, sourceType, status, page, pageSize, ct));
    }

    [HasPermission("Ledger.View")]
    [HttpGet("journal-entries/{id:int}")]
    public async Task<ActionResult<JournalEntryDetailDto>> GetEntry(int id, CancellationToken ct)
    {
        var entry = await _ledger.GetEntryAsync(id, ct);
        return entry is null ? NotFound() : Ok(entry);
    }

    [HasPermission("Ledger.Post")]
    [HttpPost("journal-entries/{id:int}/reverse")]
    public async Task<ActionResult<JournalEntryDetailDto>> Reverse(int id, [FromBody] ReverseJournalEntryDto dto, CancellationToken ct)
        => Respond(await _ledger.ReverseAsync(id, dto, ct));
}
