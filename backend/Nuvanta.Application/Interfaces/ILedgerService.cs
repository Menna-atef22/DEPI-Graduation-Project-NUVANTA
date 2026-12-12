using Nuvanta.Application.DTOs;
using Nuvanta.Application.Services;

namespace Nuvanta.Application.Interfaces;

/// <summary>Read access to the chart of accounts and journal entries, and reversal of posted entries.</summary>
public interface ILedgerService
{
    /// <summary>
    /// Lists the accounts of the company.
    /// </summary>
    /// <returns>The accounts.</returns>
    Task<IReadOnlyList<AccountDto>> GetAccountsAsync(CancellationToken ct = default);
    /// <summary>
    /// Lists journal entries with date, source and status filters.
    /// </summary>
    /// <returns>One page of entries.</returns>
    Task<PagedResult<JournalEntryDto>> GetEntriesAsync(DateOnly? fromDate, DateOnly? toDate, string? sourceType, string? status, int page, int pageSize, CancellationToken ct = default);
    /// <summary>
    /// Gets an entry with its lines.
    /// </summary>
    /// <returns>The entry, or <c>null</c>.</returns>
    Task<JournalEntryDetailDto?> GetEntryAsync(int id, CancellationToken ct = default);
    /// <summary>
    /// Corrects a posted entry by posting its mirror image. Posted entries are never edited.
    /// </summary>
    /// <returns>The reversing entry or a failure.</returns>
    Task<GenericResult<JournalEntryDetailDto>> ReverseAsync(int id, ReverseJournalEntryDto dto, CancellationToken ct = default);
}

/// <summary>Cash and bank accounts and their transactions.</summary>
public interface ICashService
{
    /// <summary>
    /// Lists the cash accounts with their balances.
    /// </summary>
    /// <returns>The accounts.</returns>
    Task<IReadOnlyList<CashAccountDto>> GetAccountsAsync(CancellationToken ct = default);
    /// <summary>
    /// Lists cash transactions with filters.
    /// </summary>
    /// <returns>One page.</returns>
    Task<PagedResult<CashTransactionDto>> GetTransactionsAsync(int? cashAccountId, string? type, DateTime? fromDate, DateTime? toDate, int page, int pageSize, CancellationToken ct = default);
    /// <summary>
    /// Records a manual cash movement and posts it to the ledger.
    /// </summary>
    /// <returns>The transaction or a failure.</returns>
    Task<GenericResult<CashTransactionDto>> CreateAsync(CreateCashTransactionDto dto, CancellationToken ct = default);
}
