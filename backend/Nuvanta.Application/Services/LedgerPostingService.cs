using Microsoft.Extensions.Options;
using Nuvanta.Application.Common;
using Nuvanta.Application.Interfaces;
using Nuvanta.Domain.Entities;
using Nuvanta.Domain.Interfaces;

namespace Nuvanta.Application.Services;

/// <summary>Posts balanced journal entries. It refuses an entry whose debits and credits differ, and a closed period.</summary>
public sealed class LedgerPostingService : ILedgerPostingService
{
    private readonly IUnitOfWork _uow;

    /// <summary>Creates the service with the dependencies it needs.</summary>
    public LedgerPostingService(IUnitOfWork uow) => _uow = uow;

    /// <inheritdoc />
    public async Task<int?> ResolveAccountIdAsync(int companyId, string accountCode, CancellationToken ct = default)
    {
        var account = await _uow.Repository<Account>()
            .FirstOrDefaultAsync(a => a.CompanyID == companyId && a.AccountCode == accountCode && a.IsActive, ct);
        return account?.AccountID;
    }

    /// <inheritdoc />
    public async Task<GenericResult<int>> PostAsync(
        int companyId, DateOnly entryDate, string description, string sourceType, int sourceId,
        string currencyCode, int createdBy, IReadOnlyList<PostingLine> lines, CancellationToken ct = default)
    {
        var existing = await _uow.Repository<LedgerEntry>().FirstOrDefaultAsync(
            e => e.CompanyID == companyId && e.SourceType == sourceType && e.SourceID == sourceId, ct);
        if (existing is not null)
            return GenericResult<int>.Success(existing.LedgerEntryID);

        if (lines.Count < 2 || lines.Any(l => l.Debit < 0 || l.Credit < 0 || (l.Debit > 0 && l.Credit > 0) || (l.Debit == 0 && l.Credit == 0)))
            return GenericResult<int>.Failure("VALIDATION", "A journal entry needs at least two lines, each with exactly one positive side.");

        if (lines.Sum(l => l.Debit) != lines.Sum(l => l.Credit))
            return GenericResult<int>.Failure("UNBALANCED_ENTRY", "Total debits must equal total credits.");

        var accountIds = lines.Select(l => l.AccountID).Distinct().ToList();
        var accounts = await _uow.Repository<Account>().FindAsync(a => accountIds.Contains(a.AccountID) && a.CompanyID == companyId && a.IsActive, ct);
        if (accounts.Count != accountIds.Count)
            return GenericResult<int>.Failure("VALIDATION", "One or more accounts do not exist, are inactive or belong to another company.");

        var period = await _uow.Repository<FinancialPeriod>().FirstOrDefaultAsync(
            p => p.CompanyID == companyId && p.Status == "Open" && p.StartDate <= entryDate && p.EndDate >= entryDate, ct);
        if (period is null)
            return GenericResult<int>.Failure("NO_OPEN_PERIOD", "There is no open financial period for the entry date.");

        var entry = new LedgerEntry
        {
            CompanyID = companyId,
            FinancialPeriodID = period.FinancialPeriodID,
            EntryDate = entryDate,
            Description = description,
            SourceType = sourceType,
            SourceID = sourceId,
            Status = "Posted",
            CreatedBy = createdBy,
            PostedAt = DateTime.UtcNow,
            CurrencyCode = currencyCode
        };
        await _uow.Repository<LedgerEntry>().AddAsync(entry, ct);
        await _uow.SaveChangesAsync(ct);

        foreach (var line in lines)
        {
            await _uow.Repository<LedgerEntryLine>().AddAsync(new LedgerEntryLine
            {
                LedgerEntryID = entry.LedgerEntryID,
                AccountID = line.AccountID,
                DebitAmount = line.Debit,
                CreditAmount = line.Credit,
                Description = line.Description
            }, ct);
        }
        await _uow.SaveChangesAsync(ct);
        return GenericResult<int>.Success(entry.LedgerEntryID);
    }
}
