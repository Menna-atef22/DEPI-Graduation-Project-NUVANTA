using Nuvanta.Application.DTOs;
using Nuvanta.Application.Services;

namespace Nuvanta.Application.Interfaces;

public interface ILedgerService
{
    Task<IReadOnlyList<AccountDto>> GetAccountsAsync(CancellationToken ct = default);
    Task<PagedResult<JournalEntryDto>> GetEntriesAsync(DateOnly? fromDate, DateOnly? toDate, string? sourceType, string? status, int page, int pageSize, CancellationToken ct = default);
    Task<JournalEntryDetailDto?> GetEntryAsync(int id, CancellationToken ct = default);
    Task<GenericResult<JournalEntryDetailDto>> ReverseAsync(int id, ReverseJournalEntryDto dto, CancellationToken ct = default);
}

public interface ICashService
{
    Task<IReadOnlyList<CashAccountDto>> GetAccountsAsync(CancellationToken ct = default);
    Task<PagedResult<CashTransactionDto>> GetTransactionsAsync(int? cashAccountId, string? type, DateTime? fromDate, DateTime? toDate, int page, int pageSize, CancellationToken ct = default);
    Task<GenericResult<CashTransactionDto>> CreateAsync(CreateCashTransactionDto dto, CancellationToken ct = default);
}
