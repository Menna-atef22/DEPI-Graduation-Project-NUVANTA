#pragma warning disable CS1591 // property names are self-describing; the types are documented
namespace Nuvanta.Application.Common;

/// <summary>
/// Posting rules, bound from the "Finance" configuration section. The defaults are the accounts seeded in
/// GROUP7 (1100 Cash and Bank, 2100 Accounts Payable, 5100 Equipment and Hardware Expenses).
/// The chart of accounts and posting rules are still to be approved by the team (see STATUS.md).
/// </summary>
public sealed class FinanceSettings
{
    public const string SectionName = "Finance";

    public string CashAccountCode { get; set; } = "1100";
    public string PayablesAccountCode { get; set; } = "2100";
    public string DefaultExpenseAccountCode { get; set; } = "5100";

    /// <summary>Allowed difference between invoice unit price and PO unit price, in percent.</summary>
    public decimal PriceTolerancePercent { get; set; } = 0m;
}
