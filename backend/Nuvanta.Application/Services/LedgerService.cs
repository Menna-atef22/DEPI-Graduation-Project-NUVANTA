#pragma warning disable CS1591 // property names are self-describing; the types are documented
using Microsoft.Extensions.Options;
using Nuvanta.Application.Common;
using Nuvanta.Application.Common.Security;
using Nuvanta.Application.DTOs;
using Nuvanta.Application.Interfaces;
using Nuvanta.Domain.Entities;
using Nuvanta.Domain.Interfaces;

namespace Nuvanta.Application.Services;

/// <summary>Read access to the chart of accounts and journal, plus reversal. Posted entries are never edited or deleted.</summary>
public sealed class LedgerService : ILedgerService
{
    public const string ReversalSourceType = "Reversal";

    private readonly IUnitOfWork _uow;
    private readonly ICurrentUserService _currentUser;
    private readonly ILedgerPostingService _posting;

    /// <summary>Creates the service with the dependencies it needs.</summary>
    public LedgerService(IUnitOfWork uow, ICurrentUserService currentUser, ILedgerPostingService posting)
    {
        _uow = uow;
        _currentUser = currentUser;
        _posting = posting;
    }

    private int CompanyId => _currentUser.CompanyId ?? throw new InvalidOperationException("No company in token.");
    private int UserId => _currentUser.UserId ?? throw new InvalidOperationException("No user in token.");

    /// <inheritdoc />
    public async Task<IReadOnlyList<AccountDto>> GetAccountsAsync(CancellationToken ct = default)
    {
        var companyId = CompanyId;
        var accounts = await _uow.Repository<Account>().FindAsync(a => a.CompanyID == companyId, ct);
        return accounts.OrderBy(a => a.AccountCode)
            .Select(a => new AccountDto(a.AccountID, a.ParentAccountID, a.AccountCode, a.AccountName, a.AccountType, a.IsActive)).ToList();
    }

    /// <inheritdoc />
    public async Task<PagedResult<JournalEntryDto>> GetEntriesAsync(
        DateOnly? fromDate, DateOnly? toDate, string? sourceType, string? status, int page, int pageSize, CancellationToken ct = default)
    {
        var companyId = CompanyId;
        var result = await _uow.Repository<LedgerEntry>().GetPageAsync(
            e => e.CompanyID == companyId
                 && (fromDate == null || e.EntryDate >= fromDate)
                 && (toDate == null || e.EntryDate <= toDate)
                 && (sourceType == null || e.SourceType == sourceType)
                 && (status == null || e.Status == status),
            q => q.OrderByDescending(e => e.EntryDate).ThenByDescending(e => e.LedgerEntryID), page, pageSize, ct);
        var pageItems = result.Items;
        var ids = pageItems.Select(e => e.LedgerEntryID).ToList();
        var lines = (await _uow.Repository<LedgerEntryLine>().FindAsync(l => ids.Contains(l.LedgerEntryID), ct))
            .GroupBy(l => l.LedgerEntryID).ToDictionary(g => g.Key, g => g.ToList());

        return new PagedResult<JournalEntryDto>(page, pageSize, result.TotalCount,
            pageItems.Select(e => ToDto(e, lines.GetValueOrDefault(e.LedgerEntryID) ?? new List<LedgerEntryLine>())).ToList());
    }

    /// <inheritdoc />
    public async Task<JournalEntryDetailDto?> GetEntryAsync(int id, CancellationToken ct = default)
    {
        var entry = await _uow.Repository<LedgerEntry>().GetByIdAsync(id, ct);
        if (entry is null || !_currentUser.IsInCompany(entry.CompanyID)) return null;

        var lines = await _uow.Repository<LedgerEntryLine>().FindAsync(l => l.LedgerEntryID == id, ct);
        var accountIds = lines.Select(l => l.AccountID).Distinct().ToList();
        var accounts = (await _uow.Repository<Account>().FindAsync(a => accountIds.Contains(a.AccountID), ct))
            .ToDictionary(a => a.AccountID);

        return new JournalEntryDetailDto(ToDto(entry, lines),
            lines.Select(l => new JournalEntryLineDto(l.LedgerEntryLineID, l.AccountID,
                accounts[l.AccountID].AccountCode, accounts[l.AccountID].AccountName, l.DebitAmount, l.CreditAmount, l.Description)).ToList());
    }

    /// <inheritdoc />
    public async Task<GenericResult<JournalEntryDetailDto>> ReverseAsync(int id, ReverseJournalEntryDto dto, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(dto.Reason))
            return Fail("VALIDATION", "A reversal reason is required.");

        var entry = await _uow.Repository<LedgerEntry>().GetByIdAsync(id, ct);
        if (entry is null || !_currentUser.IsInCompany(entry.CompanyID))
            return Fail("NOT_FOUND", "Journal entry not found.");
        if (entry.Status != "Posted")
            return Fail("INVALID_STATE", "Only a posted entry can be reversed.");
        if (entry.SourceType == ReversalSourceType)
            return Fail("INVALID_STATE", "A reversal entry cannot itself be reversed.");
        if (entry.ReversedByEntryID is not null)
            return Fail("INVALID_STATE", "This entry has already been reversed.");
        if (entry.CreatedBy == UserId)
            return Fail("MAKER_CANNOT_APPROVE", "The user who created an entry cannot reverse it.");

        var lines = await _uow.Repository<LedgerEntryLine>().FindAsync(l => l.LedgerEntryID == id, ct);

        var outcome = await _uow.ExecuteInTransactionAsync(async () =>
        {
            // The reversal is a new posted entry with the sides swapped; the original keeps its amounts and only gets a link.
            var posted = await _posting.PostAsync(entry.CompanyID, DateOnly.FromDateTime(DateTime.UtcNow),
                $"Reversal of entry {entry.LedgerEntryID}: {dto.Reason.Trim()}", ReversalSourceType, entry.LedgerEntryID,
                entry.CurrencyCode, UserId,
                lines.Select(l => new PostingLine(l.AccountID, l.CreditAmount, l.DebitAmount, "Reversal")).ToList(), ct);
            if (!posted.IsSuccess) return posted;

            entry.ReversedByEntryID = posted.Value;
            await _uow.SaveChangesAsync(ct);
            return posted;
        }, ct);

        if (!outcome.IsSuccess) return Fail(outcome.ErrorCode!, outcome.Error!);
        return GenericResult<JournalEntryDetailDto>.Success((await GetEntryAsync(outcome.Value, ct))!);
    }

    private static JournalEntryDto ToDto(LedgerEntry e, IEnumerable<LedgerEntryLine> lines) => new(
        e.LedgerEntryID, e.CompanyID, e.FinancialPeriodID, e.EntryDate, e.Description, e.SourceType, e.SourceID,
        e.Status, e.CreatedBy, e.PostedAt, e.ReversedByEntryID, e.CurrencyCode,
        lines.Sum(l => l.DebitAmount), lines.Sum(l => l.CreditAmount));

    private static GenericResult<JournalEntryDetailDto> Fail(string code, string message)
        => GenericResult<JournalEntryDetailDto>.Failure(code, message);
}

/// <summary>Cash accounts and manual cash movements.</summary>
public sealed class CashService : ICashService
{
    private static readonly string[] Types = { "Incoming", "Outgoing" };

    private readonly IUnitOfWork _uow;
    private readonly ICurrentUserService _currentUser;
    private readonly ILedgerPostingService _posting;
    private readonly FinanceSettings _settings;

    /// <summary>Creates the service with the dependencies it needs.</summary>
    public CashService(IUnitOfWork uow, ICurrentUserService currentUser, ILedgerPostingService posting, IOptions<FinanceSettings> settings)
    {
        _uow = uow;
        _currentUser = currentUser;
        _posting = posting;
        _settings = settings.Value;
    }

    private int CompanyId => _currentUser.CompanyId ?? throw new InvalidOperationException("No company in token.");
    private int UserId => _currentUser.UserId ?? throw new InvalidOperationException("No user in token.");

    /// <inheritdoc />
    public async Task<IReadOnlyList<CashAccountDto>> GetAccountsAsync(CancellationToken ct = default)
    {
        var accounts = await _uow.Repository<CashAccount>().FindAsync(a => a.CompanyID == CompanyId, ct);
        var ids = accounts.Select(a => a.CashAccountID).ToList();
        var transactions = await _uow.Repository<CashTransaction>().FindAsync(t => ids.Contains(t.CashAccountID) && t.Status == "Completed", ct);

        // balance = opening balance + completed incoming - completed outgoing
        return accounts.OrderBy(a => a.AccountName).Select(a => new CashAccountDto(
            a.CashAccountID, a.AccountName, a.AccountType, a.CurrencyCode, a.IsActive,
            a.OpeningBalance
            + transactions.Where(t => t.CashAccountID == a.CashAccountID && t.TransactionType == "Incoming").Sum(t => t.Amount)
            - transactions.Where(t => t.CashAccountID == a.CashAccountID && t.TransactionType == "Outgoing").Sum(t => t.Amount))).ToList();
    }

    /// <inheritdoc />
    public async Task<PagedResult<CashTransactionDto>> GetTransactionsAsync(
        int? cashAccountId, string? type, DateTime? fromDate, DateTime? toDate, int page, int pageSize, CancellationToken ct = default)
    {
        var accounts = (await _uow.Repository<CashAccount>().FindAsync(a => a.CompanyID == CompanyId, ct)).ToDictionary(a => a.CashAccountID);
        var accountIds = accounts.Keys.ToList();
        var toExclusive = toDate?.Date.AddDays(1);

        var result = await _uow.Repository<CashTransaction>().GetPageAsync(
            t => accountIds.Contains(t.CashAccountID)
                 && (cashAccountId == null || t.CashAccountID == cashAccountId)
                 && (type == null || t.TransactionType == type)
                 && (fromDate == null || t.TransactionDate >= fromDate)
                 && (toExclusive == null || t.TransactionDate < toExclusive),
            q => q.OrderByDescending(t => t.TransactionDate).ThenByDescending(t => t.CashTransactionID), page, pageSize, ct);

        var items = result.Items
            .Select(t => new CashTransactionDto(t.CashTransactionID, t.CashAccountID, accounts[t.CashAccountID].AccountName,
                t.PaymentID, t.TransactionDate, t.TransactionType, t.Amount, t.ReferenceNumber, t.Status)).ToList();
        return new PagedResult<CashTransactionDto>(page, pageSize, result.TotalCount, items);
    }

    /// <inheritdoc />
    public async Task<GenericResult<CashTransactionDto>> CreateAsync(CreateCashTransactionDto dto, CancellationToken ct = default)
    {
        if (!Types.Contains(dto.TransactionType, StringComparer.OrdinalIgnoreCase))
            return Fail("VALIDATION", "TransactionType must be Incoming or Outgoing.");
        if (dto.Amount <= 0)
            return Fail("VALIDATION", "Amount must be greater than zero.");

        var cashAccount = await _uow.Repository<CashAccount>().GetByIdAsync(dto.CashAccountID, ct);
        if (cashAccount is null || !_currentUser.IsInCompany(cashAccount.CompanyID) || !cashAccount.IsActive)
            return Fail("VALIDATION", "The cash account does not exist or is inactive.");

        var cashLedger = await _posting.ResolveAccountIdAsync(cashAccount.CompanyID, _settings.CashAccountCode, ct);
        var counter = await _uow.Repository<Account>().GetByIdAsync(dto.CounterAccountID, ct);
        if (cashLedger is null) return Fail("ACCOUNT_NOT_CONFIGURED", "The cash ledger account is not configured.");
        if (counter is null || counter.CompanyID != cashAccount.CompanyID || !counter.IsActive || counter.AccountID == cashLedger)
            return Fail("VALIDATION", "The counter account is invalid.");

        var incoming = dto.TransactionType.Equals("Incoming", StringComparison.OrdinalIgnoreCase);
        var date = dto.TransactionDate ?? DateTime.UtcNow;
        var tx = new CashTransaction
        {
            CashAccountID = cashAccount.CashAccountID,
            TransactionDate = date,
            TransactionType = incoming ? "Incoming" : "Outgoing",
            Amount = dto.Amount,
            ReferenceNumber = dto.ReferenceNumber?.Trim(),
            Status = "Completed"
        };

        try
        {
        await _uow.ExecuteInTransactionAsync(async () =>
        {
            await _uow.Repository<CashTransaction>().AddAsync(tx, ct);
            await _uow.SaveChangesAsync(ct);

            var amount = dto.Amount;
            var posted = await _posting.PostAsync(cashAccount.CompanyID, DateOnly.FromDateTime(date),
                string.IsNullOrWhiteSpace(dto.Description) ? $"Cash {tx.TransactionType.ToLowerInvariant()} {tx.ReferenceNumber}".Trim() : dto.Description.Trim(),
                "CashTransaction", tx.CashTransactionID, cashAccount.CurrencyCode, UserId,
                new[]
                {
                    new PostingLine(incoming ? cashLedger.Value : counter.AccountID, amount, 0m),
                    new PostingLine(incoming ? counter.AccountID : cashLedger.Value, 0m, amount)
                }, ct);
            if (!posted.IsSuccess) throw new PostingRejectedException(posted.ErrorCode!, posted.Error!);
            return true;
        }, ct);
        }
        catch (PostingRejectedException ex)
        {
            return Fail(ex.Code, ex.Message); // the transaction was rolled back, no cash row is left behind
        }

        return GenericResult<CashTransactionDto>.Success(new CashTransactionDto(
            tx.CashTransactionID, tx.CashAccountID, cashAccount.AccountName, tx.PaymentID, tx.TransactionDate,
            tx.TransactionType, tx.Amount, tx.ReferenceNumber, tx.Status));
    }

    private sealed class PostingRejectedException : Exception
    {
        public string Code { get; }
        public PostingRejectedException(string code, string message) : base(message) => Code = code;
    }

    private static GenericResult<CashTransactionDto> Fail(string code, string message)
        => GenericResult<CashTransactionDto>.Failure(code, message);
}
