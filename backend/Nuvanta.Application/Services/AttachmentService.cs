#pragma warning disable CS1591 // property names are self-describing; the types are documented
using System.Security.Cryptography;
using Nuvanta.Application.Common.Security;
using Nuvanta.Application.DTOs;
using Nuvanta.Application.Interfaces;
using Nuvanta.Domain.Entities;
using Nuvanta.Domain.Interfaces;

namespace Nuvanta.Application.Services;

/// <summary>
/// Documents on purchase requests, supplier invoices, goods receipts and payments. A document is only reachable by someone who can
/// reach the record it belongs to (company, and data scope for requests), the type is decided by the extension AND checked against the
/// first bytes of the file (the type the browser claims is ignored), and downloads are always sent as an attachment.
/// </summary>
public sealed class AttachmentService : IAttachmentService
{
    public const int MaxBytes = 5 * 1024 * 1024;
    public const int MaxPerRecord = 20;
    public static readonly string[] EntityTypes = { "PurchaseRequest", "SupplierInvoice", "GoodsReceipt", "Payment" };

    // extension -> the content type we serve it as
    private static readonly Dictionary<string, string> Types = new(StringComparer.OrdinalIgnoreCase)
    {
        [".pdf"] = "application/pdf", [".png"] = "image/png", [".jpg"] = "image/jpeg", [".jpeg"] = "image/jpeg",
        [".docx"] = "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
        [".xlsx"] = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
        [".txt"] = "text/plain", [".csv"] = "text/csv",
    };

    private readonly IUnitOfWork _uow;
    private readonly ICurrentUserService _currentUser;
    private readonly IPurchaseRequestService _requests;

    /// <summary>Creates the service with the dependencies it needs.</summary>
    public AttachmentService(IUnitOfWork uow, ICurrentUserService currentUser, IPurchaseRequestService requests)
    {
        _uow = uow;
        _currentUser = currentUser;
        _requests = requests;
    }

    private int CompanyId => _currentUser.CompanyId ?? throw new InvalidOperationException("No company in token.");
    private int UserId => _currentUser.UserId ?? throw new InvalidOperationException("No user in token.");

    // what the parent record allows: can it be seen, may documents still be added, may they still be removed
    private sealed record Parent(bool Visible, bool CanAdd, bool CanRemove);

    private async Task<Parent> ParentAsync(string entityType, int entityId, CancellationToken ct)
    {
        var companyId = CompanyId;
        switch (entityType)
        {
            case "PurchaseRequest":
            {
                var detail = await _requests.GetDetailAsync(entityId, ct);   // applies company and data scope: outside it looks missing
                if (detail is null) return new Parent(false, false, false);
                var mine = detail.Request.RequestedBy == UserId;
                var open = detail.Request.Status is "Draft" or "Returned";   // only the requester, and only while the request is still theirs to edit
                return new Parent(true, mine && open, mine && open);
            }
            case "SupplierInvoice":
            {
                var invoice = await _uow.Repository<SupplierInvoice>().GetByIdAsync(entityId, ct);
                if (invoice is null || invoice.CompanyID != companyId) return new Parent(false, false, false);
                var open = invoice.Status is InvoiceStatuses.Unpaid or InvoiceStatuses.Mismatch;
                return new Parent(true, invoice.Status != InvoiceStatuses.Cancelled, open);
            }
            case "GoodsReceipt":
            {
                var receipt = await _uow.Repository<GoodsReceipt>().GetByIdAsync(entityId, ct);
                var order = receipt is null ? null : await _uow.Repository<PurchaseOrder>().GetByIdAsync(receipt.PurchaseOrderID, ct);
                if (order is null || order.CompanyID != companyId) return new Parent(false, false, false);
                return new Parent(true, true, false);   // a receipt is complete when it is recorded: documents can be added, not removed
            }
            case "Payment":
            {
                var payment = await _uow.Repository<Payment>().GetByIdAsync(entityId, ct);
                if (payment is null || payment.CompanyID != companyId) return new Parent(false, false, false);
                var open = payment.Status is PaymentStatuses.Pending or PaymentStatuses.Processing;
                // transfer receipts arrive after the payment is made, so evidence can be added until it fails or is refunded
                return new Parent(true, payment.Status is PaymentStatuses.Pending or PaymentStatuses.Processing or PaymentStatuses.Paid, open);
            }
            default:
                return new Parent(false, false, false);
        }
    }

    /// <inheritdoc />
    public async Task<GenericResult<IReadOnlyList<AttachmentDto>>> ListAsync(string entityType, int entityId, CancellationToken ct = default)
    {
        if (!EntityTypes.Contains(entityType)) return GenericResult<IReadOnlyList<AttachmentDto>>.Failure("VALIDATION", $"entityType must be one of: {string.Join(", ", EntityTypes)}.");
        if (!(await ParentAsync(entityType, entityId, ct)).Visible) return GenericResult<IReadOnlyList<AttachmentDto>>.Failure("NOT_FOUND", "Record not found.");

        var companyId = CompanyId;
        var rows = await _uow.Repository<Attachment>().FindAsync(a => a.CompanyID == companyId && a.EntityType == entityType && a.EntityID == entityId, ct);
        var names = await UserNamesAsync(rows.Select(a => a.UploadedBy).Distinct().ToList(), ct);
        return GenericResult<IReadOnlyList<AttachmentDto>>.Success(rows.OrderBy(a => a.UploadedAt).ThenBy(a => a.AttachmentID).Select(a => ToDto(a, names)).ToList());
    }

    /// <inheritdoc />
    public async Task<GenericResult<AttachmentDto>> UploadAsync(string entityType, int entityId, string fileName, byte[] content, CancellationToken ct = default)
    {
        if (!EntityTypes.Contains(entityType)) return GenericResult<AttachmentDto>.Failure("VALIDATION", $"entityType must be one of: {string.Join(", ", EntityTypes)}.");
        var parent = await ParentAsync(entityType, entityId, ct);
        if (!parent.Visible) return GenericResult<AttachmentDto>.Failure("NOT_FOUND", "Record not found.");
        if (!parent.CanAdd) return GenericResult<AttachmentDto>.Failure("INVALID_STATE", "Documents can no longer be added to this record, or only its owner can add them.");

        var check = Validate(fileName, content);
        if (check is not null) return GenericResult<AttachmentDto>.Failure("VALIDATION", check.Value.Message);
        var name = SafeName(fileName);
        var contentType = Types[Path.GetExtension(fileName)];

        var companyId = CompanyId;
        if (await _uow.Repository<Attachment>().CountAsync(a => a.CompanyID == companyId && a.EntityType == entityType && a.EntityID == entityId, ct) >= MaxPerRecord)
            return GenericResult<AttachmentDto>.Failure("VALIDATION", $"A record can have at most {MaxPerRecord} documents.");

        var attachment = new Attachment
        {
            CompanyID = companyId, EntityType = entityType, EntityID = entityId, FileName = name, ContentType = contentType,
            SizeBytes = content.Length, Sha256 = Convert.ToHexString(SHA256.HashData(content)).ToLowerInvariant(),
            UploadedBy = UserId, UploadedAt = DateTime.UtcNow,
        };
        await _uow.ExecuteInTransactionAsync(async () =>
        {
            await _uow.Repository<Attachment>().AddAsync(attachment, ct);
            await _uow.SaveChangesAsync(ct);   // identity
            await _uow.Repository<AttachmentContent>().AddAsync(new AttachmentContent { AttachmentID = attachment.AttachmentID, Content = content }, ct);
            await _uow.SaveChangesAsync(ct);
            return true;
        }, ct);

        var names = await UserNamesAsync(new List<int> { attachment.UploadedBy }, ct);
        return GenericResult<AttachmentDto>.Success(ToDto(attachment, names));
    }

    /// <inheritdoc />
    public async Task<GenericResult<AttachmentFile>> DownloadAsync(int id, CancellationToken ct = default)
    {
        var attachment = await _uow.Repository<Attachment>().GetByIdAsync(id, ct);
        if (attachment is null || attachment.CompanyID != CompanyId || !(await ParentAsync(attachment.EntityType, attachment.EntityID, ct)).Visible)
            return GenericResult<AttachmentFile>.Failure("NOT_FOUND", "Document not found.");

        var content = await _uow.Repository<AttachmentContent>().GetByIdAsync(id, ct);
        if (content is null) return GenericResult<AttachmentFile>.Failure("NOT_FOUND", "Document not found.");
        return GenericResult<AttachmentFile>.Success(new AttachmentFile(attachment.FileName, attachment.ContentType, content.Content));
    }

    /// <inheritdoc />
    public async Task<Result> DeleteAsync(int id, CancellationToken ct = default)
    {
        var attachment = await _uow.Repository<Attachment>().GetByIdAsync(id, ct);
        if (attachment is null || attachment.CompanyID != CompanyId) return new Result(false, "Document not found.", "NOT_FOUND");
        var parent = await ParentAsync(attachment.EntityType, attachment.EntityID, ct);
        if (!parent.Visible) return new Result(false, "Document not found.", "NOT_FOUND");
        if (attachment.UploadedBy != UserId) return new Result(false, "Only the person who uploaded a document can remove it.", "FORBIDDEN");
        if (!parent.CanRemove) return new Result(false, "Documents of this record can no longer be removed.", "INVALID_STATE");

        _uow.Repository<Attachment>().Remove(attachment);   // the content row goes with it (cascade)
        await _uow.SaveChangesAsync(ct);
        return new Result(true, null, null);
    }

    // ---------- the file itself ----------
    private static (string Code, string Message)? Validate(string fileName, byte[] content)
    {
        if (content is null || content.Length == 0) return ("VALIDATION", "The file is empty.");
        if (content.Length > MaxBytes) return ("VALIDATION", $"The file is larger than {MaxBytes / (1024 * 1024)} MB.");
        var extension = Path.GetExtension(fileName ?? "");
        if (string.IsNullOrEmpty(extension) || !Types.ContainsKey(extension))
            return ("VALIDATION", $"This type of file is not accepted. Allowed: {string.Join(", ", Types.Keys.OrderBy(k => k))}.");
        if (!MatchesType(extension.ToLowerInvariant(), content)) return ("VALIDATION", "The content of the file does not match its extension.");
        return null;
    }

    // the first bytes must be what the extension promises; text files must really be text
    private static bool MatchesType(string extension, byte[] b) => extension switch
    {
        ".pdf" => Starts(b, 0x25, 0x50, 0x44, 0x46, 0x2D),                       // %PDF-
        ".png" => Starts(b, 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A),
        ".jpg" or ".jpeg" => Starts(b, 0xFF, 0xD8, 0xFF),
        ".docx" or ".xlsx" => Starts(b, 0x50, 0x4B, 0x03, 0x04),                 // a zip container
        ".txt" or ".csv" => !b.Take(8192).Contains((byte)0),
        _ => false,
    };

    private static bool Starts(byte[] b, params byte[] signature) => b.Length >= signature.Length && b.AsSpan(0, signature.Length).SequenceEqual(signature);

    /// <summary>The name without any folder, control characters or characters a header or a file system would choke on.</summary>
    internal static string SafeName(string fileName)
    {
        var name = Path.GetFileName(fileName.Replace('\\', '/'));
        var clean = new string(name.Where(c => !char.IsControl(c) && c is not ('"' or '<' or '>' or '|' or ':' or '*' or '?')).ToArray()).Trim().Trim('.');
        if (clean.Length == 0) clean = "document";
        return clean.Length <= 255 ? clean : clean[^255..];
    }

    private async Task<Dictionary<int, string>> UserNamesAsync(List<int> ids, CancellationToken ct)
        => (await _uow.Repository<User>().FindAsync(u => ids.Contains(u.UserID), ct)).ToDictionary(u => u.UserID, u => $"{u.FirstName} {u.LastName}".Trim());

    private static AttachmentDto ToDto(Attachment a, Dictionary<int, string> names) => new(
        a.AttachmentID, a.EntityType, a.EntityID, a.FileName, a.ContentType, a.SizeBytes, a.UploadedBy, names.GetValueOrDefault(a.UploadedBy), a.UploadedAt);
}
