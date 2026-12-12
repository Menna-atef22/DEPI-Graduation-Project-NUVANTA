#pragma warning disable CS1591 // property names are self-describing; the type itself is documented
namespace Nuvanta.Domain.Entities;

/// <summary>One debit or credit line of a <see cref="LedgerEntry"/> against an <see cref="Account"/>.</summary>
public class LedgerEntryLine
{
    public int LedgerEntryLineID { get; set; }
    public int LedgerEntryID { get; set; }
    public int AccountID { get; set; }
    public decimal DebitAmount { get; set; }
    public decimal CreditAmount { get; set; }
    public string? Description { get; set; }

    public LedgerEntry LedgerEntry { get; set; } = null!;
    public Account Account { get; set; } = null!;
}
