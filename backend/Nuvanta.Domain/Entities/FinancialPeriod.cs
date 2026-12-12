#pragma warning disable CS1591 // property names are self-describing; the type itself is documented
namespace Nuvanta.Domain.Entities;

/// <summary>An accounting period (for example a month or a year). Budgets and ledger entries belong to one, and a closed period accepts no new postings.</summary>
public class FinancialPeriod
{
    public int FinancialPeriodID { get; set; }
    public int CompanyID { get; set; }
    public string PeriodName { get; set; } = string.Empty;
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public string Status { get; set; } = string.Empty;

    public Company Company { get; set; } = null!;

    public ICollection<Budget> Budgets { get; set; } = new List<Budget>();
    public ICollection<LedgerEntry> LedgerEntries { get; set; } = new List<LedgerEntry>();
}
