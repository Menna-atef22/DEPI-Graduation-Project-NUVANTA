#pragma warning disable CS1591 // property names are self-describing; the type itself is documented
namespace Nuvanta.Domain.Entities;

/// <summary>The part of a <see cref="Payment"/> that is applied to one <see cref="SupplierInvoice"/>.</summary>
public class PaymentAllocation
{
    public int PaymentAllocationID { get; set; }
    public int PaymentID { get; set; }
    public int SupplierInvoiceID { get; set; }
    public decimal AllocatedAmount { get; set; }

    public Payment Payment { get; set; } = null!;
    public SupplierInvoice SupplierInvoice { get; set; } = null!;
}
