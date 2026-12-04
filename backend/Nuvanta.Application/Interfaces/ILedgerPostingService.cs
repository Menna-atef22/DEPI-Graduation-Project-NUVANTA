using Nuvanta.Application.Services;

namespace Nuvanta.Application.Interfaces;

public sealed record PostingLine(int AccountID, decimal Debit, decimal Credit, string? Description = null);

/// <summary>Posts balanced, immutable journal entries. Posting twice for the same source is a no-op.</summary>
public interface ILedgerPostingService
{
    /// <summary>
    /// Creates and posts one entry. Returns the existing entry id if this source was already posted
    /// (idempotent). Fails when debits != credits, the period is not open or an account is unknown.
    /// Must run inside the caller's transaction.
    /// </summary>
    Task<GenericResult<int>> PostAsync(
        int companyId, DateOnly entryDate, string description, string sourceType, int sourceId,
        string currencyCode, int createdBy, IReadOnlyList<PostingLine> lines, CancellationToken ct = default);

    Task<int?> ResolveAccountIdAsync(int companyId, string accountCode, CancellationToken ct = default);
}
