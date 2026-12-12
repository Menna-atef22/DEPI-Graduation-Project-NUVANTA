#pragma warning disable CS1591 // property names are self-describing; the type itself is documented
namespace Nuvanta.Domain.Entities;

/// <summary>An invoice received from a supplier. It is matched against the purchase order and goods receipt (three-way matching) and is paid through payment allocations.</summary>
public class SupplierInvoice
{
    public int SupplierInvoiceID { get; set; }
    public int CompanyID { get; set; }
    public int SupplierID { get; set; }
    public int? PurchaseOrderID { get; set; }
    public string InvoiceNumber { get; set; } = string.Empty;
    public DateOnly InvoiceDate { get; set; }
    public DateOnly? DueDate { get; set; }
    public string CurrencyCode { get; set; } = string.Empty;
    public decimal TotalAmount { get; set; }
    public string Status { get; set; } = string.Empty;
    public DateTime? CreatedAt { get; set; }
    public int CreatedBy { get; set; }
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();

    public Company Company { get; set; } = null!;
    public Supplier Supplier { get; set; } = null!;
    public PurchaseOrder? PurchaseOrder { get; set; }
    public User CreatedByUser { get; set; } = null!;

    public ICollection<SupplierInvoiceItem> SupplierInvoiceItems { get; set; } = new List<SupplierInvoiceItem>();
    public ICollection<PaymentAllocation> PaymentAllocations { get; set; } = new List<PaymentAllocation>();
}
