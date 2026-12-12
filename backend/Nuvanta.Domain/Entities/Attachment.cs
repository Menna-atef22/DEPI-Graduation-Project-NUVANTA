#pragma warning disable CS1591 // property names are self-describing; the types are documented
namespace Nuvanta.Domain.Entities;

/// <summary>A document attached to a purchase request, supplier invoice, goods receipt or payment (the details; the bytes are in <see cref="AttachmentContent"/>).</summary>
public class Attachment
{
    public int AttachmentID { get; set; }
    public int CompanyID { get; set; }
    public string EntityType { get; set; } = string.Empty;   // PurchaseRequest | SupplierInvoice | GoodsReceipt | Payment
    public int EntityID { get; set; }
    public string FileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public int SizeBytes { get; set; }
    public string Sha256 { get; set; } = string.Empty;
    public int UploadedBy { get; set; }
    public DateTime UploadedAt { get; set; }

    public Company Company { get; set; } = null!;
    public User UploadedByUser { get; set; } = null!;
    public AttachmentContent? Content { get; set; }
}

/// <summary>The file itself, kept apart so that listing attachments never reads the bytes.</summary>
public class AttachmentContent
{
    public int AttachmentID { get; set; }
    public byte[] Content { get; set; } = Array.Empty<byte>();

    public Attachment Attachment { get; set; } = null!;
}
