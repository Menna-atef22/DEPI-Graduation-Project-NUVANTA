using System.Text;
using Nuvanta.Application.Common.Security;
using Nuvanta.Application.Services;
using Nuvanta.Domain.Entities;
using Nuvanta.UnitTests.TestSupport;

namespace Nuvanta.UnitTests;

/// <summary>Documents: only reachable through a record you can reach, checked by content, size and count, removable only while the record is open.</summary>
public class AttachmentTests
{
    private static byte[] Pdf() => Encoding.ASCII.GetBytes("%PDF-1.4\n1 0 obj\n<<>>\nendobj\n");
    private static byte[] Png() => new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3 };
    private static byte[] Jpg() => new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 1, 2 };
    private static byte[] Zip() => new byte[] { 0x50, 0x4B, 0x03, 0x04, 9, 9 };

    private static (AttachmentService Service, InMemoryUnitOfWork Uow) Setup(int userId = 5)
    {
        var uow = new InMemoryUnitOfWork();
        uow.Set<User>().AddRange(new[] { new User { UserID = 5, CompanyID = 1, FirstName = "Mona", LastName = "A", Email = "m@x.com" }, new User { UserID = 6, CompanyID = 1, FirstName = "Omar", LastName = "B", Email = "o@x.com" } });
        uow.Set<PurchaseRequest>().AddRange(new[]
        {
            new PurchaseRequest { PurchaseRequestID = 1, CompanyID = 1, RequestedBy = 5, DepartmentID = 10, BudgetID = 1, Status = "Draft", Justification = "x" },
            new PurchaseRequest { PurchaseRequestID = 2, CompanyID = 1, RequestedBy = 5, DepartmentID = 10, BudgetID = 1, Status = "PendingApproval", Justification = "x" },
            new PurchaseRequest { PurchaseRequestID = 3, CompanyID = 1, RequestedBy = 6, DepartmentID = 10, BudgetID = 1, Status = "Draft", Justification = "x" },   // someone else's
            new PurchaseRequest { PurchaseRequestID = 4, CompanyID = 2, RequestedBy = 5, DepartmentID = 10, BudgetID = 1, Status = "Draft", Justification = "x" },   // another company
        });
        uow.Set<SupplierInvoice>().AddRange(new[]
        {
            new SupplierInvoice { SupplierInvoiceID = 1, CompanyID = 1, SupplierID = 1, InvoiceNumber = "A", Status = "Unpaid", CurrencyCode = "EGP" },
            new SupplierInvoice { SupplierInvoiceID = 2, CompanyID = 1, SupplierID = 1, InvoiceNumber = "B", Status = "Matched", CurrencyCode = "EGP" },
            new SupplierInvoice { SupplierInvoiceID = 3, CompanyID = 2, SupplierID = 9, InvoiceNumber = "C", Status = "Unpaid", CurrencyCode = "EGP" },
        });
        uow.Set<PurchaseOrder>().Add(new PurchaseOrder { PurchaseOrderID = 1, CompanyID = 1, SupplierID = 1, Status = "Received" });
        uow.Set<GoodsReceipt>().Add(new GoodsReceipt { GoodsReceiptID = 1, PurchaseOrderID = 1, ReceiptNumber = "GR-1", Status = "Completed" });
        uow.Set<Payment>().AddRange(new[]
        {
            new Payment { PaymentID = 1, CompanyID = 1, Status = "Pending", Amount = 1 }, new Payment { PaymentID = 2, CompanyID = 1, Status = "Paid", Amount = 1 },
            new Payment { PaymentID = 3, CompanyID = 1, Status = "Failed", Amount = 1 },
        });
        var user = new FakeUser { UserId = userId, CompanyId = 1 };
        var requests = new PurchaseRequestService(uow, user, new RecordingNotifications(), Scopes.At(DataScopeLevel.Own, userId, new[] { 10 }));
        return (new AttachmentService(uow, user, requests), uow);
    }

    [Fact]
    public async Task A_pdf_on_my_own_draft_request_is_stored_with_its_size_hash_and_the_type_the_extension_says()
    {
        var (service, uow) = Setup();
        var bytes = Pdf();

        var result = await service.UploadAsync("PurchaseRequest", 1, "Quote.PDF", bytes);

        Assert.True(result.IsSuccess);
        Assert.Equal("application/pdf", result.Value!.ContentType);
        Assert.Equal(bytes.Length, result.Value.SizeBytes);
        Assert.Equal("Mona A", result.Value.UploadedByName);
        Assert.Equal(64, uow.Set<Attachment>().Single().Sha256.Length);
        Assert.Equal(bytes, uow.Set<AttachmentContent>().Single().Content);

        var listed = (await service.ListAsync("PurchaseRequest", 1)).Value!;
        Assert.Equal("Quote.PDF", Assert.Single(listed).FileName);
        Assert.Equal(bytes, (await service.DownloadAsync(result.Value.AttachmentID)).Value!.Content);
    }

    [Theory]
    [InlineData("invoice.exe", "pdf")]      // not an accepted type
    [InlineData("notes", "pdf")]            // no extension
    [InlineData("scan.pdf", "text")]        // says pdf, is text
    [InlineData("photo.png", "pdf")]        // says png, is a pdf
    [InlineData("book.docx", "pdf")]        // says docx, is not a zip container
    [InlineData("data.csv", "binary")]      // says csv, has binary bytes
    public async Task A_file_whose_type_or_content_is_not_accepted_is_refused(string fileName, string actual)
    {
        var (service, uow) = Setup();
        var content = actual switch { "pdf" => Pdf(), "text" => Encoding.ASCII.GetBytes("just words"), _ => new byte[] { 1, 0, 2, 0, 3 } };

        var result = await service.UploadAsync("PurchaseRequest", 1, fileName, content);

        Assert.Equal("VALIDATION", result.ErrorCode);
        Assert.Empty(uow.Set<Attachment>());
    }

    [Fact]
    public async Task Every_accepted_type_is_recognised_by_its_first_bytes()
    {
        var (service, _) = Setup();
        foreach (var (name, bytes) in new[] { ("a.png", Png()), ("b.jpg", Jpg()), ("c.jpeg", Jpg()), ("d.docx", Zip()), ("e.xlsx", Zip()), ("f.txt", Encoding.UTF8.GetBytes("نص عربي and english")), ("g.csv", Encoding.ASCII.GetBytes("a,b\n1,2")) })
            Assert.True((await service.UploadAsync("PurchaseRequest", 1, name, bytes)).IsSuccess, name);
    }

    [Fact]
    public async Task Empty_oversized_and_too_many_files_are_refused()
    {
        var (service, uow) = Setup();
        Assert.Equal("VALIDATION", (await service.UploadAsync("PurchaseRequest", 1, "a.pdf", Array.Empty<byte>())).ErrorCode);

        var big = Pdf().Concat(new byte[AttachmentService.MaxBytes]).ToArray();
        Assert.Equal("VALIDATION", (await service.UploadAsync("PurchaseRequest", 1, "big.pdf", big)).ErrorCode);

        for (var i = 0; i < AttachmentService.MaxPerRecord; i++) Assert.True((await service.UploadAsync("PurchaseRequest", 1, $"f{i}.pdf", Pdf())).IsSuccess);
        Assert.Equal("VALIDATION", (await service.UploadAsync("PurchaseRequest", 1, "one-more.pdf", Pdf())).ErrorCode);
        Assert.Equal(AttachmentService.MaxPerRecord, uow.Set<Attachment>().Count());
    }

    [Theory]
    [InlineData("..\\..\\windows\\evil.pdf", "evil.pdf")]
    [InlineData("/etc/passwd.pdf", "passwd.pdf")]
    [InlineData("na\"me<1>.pdf", "name1.pdf")]
    public async Task The_stored_name_has_no_folder_and_no_characters_a_header_or_disk_would_choke_on(string given, string stored)
    {
        var (service, _) = Setup();
        Assert.Equal(stored, (await service.UploadAsync("PurchaseRequest", 1, given, Pdf())).Value!.FileName);
    }

    [Fact]
    public async Task A_request_outside_my_scope_or_company_looks_missing_for_every_operation()
    {
        var (service, _) = Setup();
        var mine = (await service.UploadAsync("PurchaseRequest", 1, "ok.pdf", Pdf())).Value!;

        foreach (var id in new[] { 3, 4, 99 })   // a colleague's request (Own scope), another company's, none at all
        {
            Assert.Equal("NOT_FOUND", (await service.ListAsync("PurchaseRequest", id)).ErrorCode);
            Assert.Equal("NOT_FOUND", (await service.UploadAsync("PurchaseRequest", id, "x.pdf", Pdf())).ErrorCode);
        }

        // and nobody else can download or delete mine
        var (other, otherUow) = Setup(userId: 6);
        otherUow.Set<Attachment>().Add(new Attachment { AttachmentID = mine.AttachmentID, CompanyID = 1, EntityType = "PurchaseRequest", EntityID = 1, FileName = "ok.pdf", ContentType = "application/pdf", SizeBytes = 1, UploadedBy = 5 });
        otherUow.Set<AttachmentContent>().Add(new AttachmentContent { AttachmentID = mine.AttachmentID, Content = Pdf() });
        Assert.Equal("NOT_FOUND", (await other.DownloadAsync(mine.AttachmentID)).ErrorCode);   // user 6 cannot see request 1
        Assert.Equal("NOT_FOUND", (await other.DeleteAsync(mine.AttachmentID)).ErrorCode);
    }

    [Fact]
    public async Task Invoices_receipts_and_payments_of_another_company_look_missing_and_unknown_types_are_refused()
    {
        var (service, _) = Setup();
        Assert.Equal("NOT_FOUND", (await service.UploadAsync("SupplierInvoice", 3, "x.pdf", Pdf())).ErrorCode);
        Assert.Equal("NOT_FOUND", (await service.ListAsync("GoodsReceipt", 99)).ErrorCode);
        Assert.Equal("VALIDATION", (await service.UploadAsync("Budget", 1, "x.pdf", Pdf())).ErrorCode);
        Assert.True((await service.UploadAsync("GoodsReceipt", 1, "delivery-note.pdf", Pdf())).IsSuccess);
    }

    [Fact]
    public async Task Documents_can_be_added_and_removed_only_while_the_record_is_open()
    {
        var (service, _) = Setup();

        // a request: its owner only, while it is a Draft or Returned
        var draft = (await service.UploadAsync("PurchaseRequest", 1, "a.pdf", Pdf())).Value!;
        Assert.Equal("INVALID_STATE", (await service.UploadAsync("PurchaseRequest", 2, "b.pdf", Pdf())).ErrorCode);   // already submitted
        Assert.True((await service.DeleteAsync(draft.AttachmentID)).IsSuccess);

        // an invoice: Unpaid yes (add and remove), Matched add yes but remove no
        var unpaid = (await service.UploadAsync("SupplierInvoice", 1, "i.pdf", Pdf())).Value!;
        Assert.True((await service.DeleteAsync(unpaid.AttachmentID)).IsSuccess);
        var matched = (await service.UploadAsync("SupplierInvoice", 2, "i2.pdf", Pdf())).Value!;
        Assert.Equal("INVALID_STATE", (await service.DeleteAsync(matched.AttachmentID)).ErrorCode);

        // a payment: receipts can be added while Pending or Paid, not once Failed; removable only while still open
        var pending = (await service.UploadAsync("Payment", 1, "r.pdf", Pdf())).Value!;
        var paid = (await service.UploadAsync("Payment", 2, "receipt.pdf", Pdf())).Value!;
        Assert.Equal("INVALID_STATE", (await service.UploadAsync("Payment", 3, "late.pdf", Pdf())).ErrorCode);
        Assert.True((await service.DeleteAsync(pending.AttachmentID)).IsSuccess);
        Assert.Equal("INVALID_STATE", (await service.DeleteAsync(paid.AttachmentID)).ErrorCode);
    }

    [Fact]
    public async Task Only_the_person_who_uploaded_a_document_can_remove_it()
    {
        var (service, uow) = Setup();
        var added = (await service.UploadAsync("SupplierInvoice", 1, "i.pdf", Pdf())).Value!;
        uow.Set<Attachment>().Single().UploadedBy = 6;   // it was uploaded by a colleague

        Assert.Equal("FORBIDDEN", (await service.DeleteAsync(added.AttachmentID)).ErrorCode);
        Assert.Single(uow.Set<Attachment>());
    }
}
