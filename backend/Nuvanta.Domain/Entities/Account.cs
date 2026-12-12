#pragma warning disable CS1591 // property names are self-describing; the type itself is documented
namespace Nuvanta.Domain.Entities;

/// <summary>A general-ledger account in the chart of accounts. Accounts form a tree through <see cref="ParentAccountID"/> and receive debit and credit lines from posted ledger entries.</summary>
public class Account
{
    public int AccountID { get; set; }
    public int CompanyID { get; set; }
    public int? ParentAccountID { get; set; }
    public string AccountCode { get; set; } = string.Empty;
    public string AccountName { get; set; } = string.Empty;
    public string AccountType { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;

    public Company Company { get; set; } = null!;
    public Account? ParentAccount { get; set; }

    public ICollection<Account> ChildAccounts { get; set; } = new List<Account>();
    public ICollection<LedgerEntryLine> LedgerEntryLines { get; set; } = new List<LedgerEntryLine>();
}
