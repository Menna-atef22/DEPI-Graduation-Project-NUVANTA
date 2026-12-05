using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Nuvanta.Domain.Entities;

namespace Nuvanta.IntegrationTests;

/// <summary>Documents over HTTP: multipart upload, listing, download as an attachment, scope and validation.</summary>
public class AttachmentsApiTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;
    public AttachmentsApiTests(ApiFactory factory)
    {
        _factory = factory;
        _factory.Seed(db =>
        {
            if (db.Companies.Any()) return;
            db.Companies.Add(new Company { CompanyID = 1, CompanyName = "A", CurrencyCode = "EGP", IsActive = true });
            db.Users.AddRange(new User { UserID = 7, CompanyID = 1, FirstName = "Mona", LastName = "A", Email = "m@x.com", IsActive = true },
                              new User { UserID = 8, CompanyID = 1, FirstName = "Omar", LastName = "B", Email = "o@x.com", IsActive = true });
            db.PurchaseRequests.Add(new PurchaseRequest { PurchaseRequestID = 1, CompanyID = 1, RequestedBy = 7, DepartmentID = 10, BudgetID = 1, Status = "Draft", Justification = "x", RequestDate = DateTime.UtcNow });
        });
    }

    private static MultipartFormDataContent Form(string entityType, int entityId, string fileName, byte[] bytes)
    {
        var file = new ByteArrayContent(bytes);
        file.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");   // what the browser says is ignored
        return new MultipartFormDataContent { { new StringContent(entityType), "entityType" }, { new StringContent(entityId.ToString()), "entityId" }, { file, "file", fileName } };
    }

    private static readonly byte[] Pdf = Encoding.ASCII.GetBytes("%PDF-1.4\n1 0 obj\n<<>>\nendobj\n");

    [Fact]
    public async Task An_employee_uploads_lists_and_downloads_a_document_on_their_own_request()
    {
        var client = _factory.ClientFor(7, 1, "Attachment.View", "Attachment.Add", "Request.View");

        var upload = await client.PostAsync("/api/v1/attachments", Form("PurchaseRequest", 1, "quote.pdf", Pdf));
        Assert.Equal(HttpStatusCode.Created, upload.StatusCode);
        var id = JsonDocument.Parse(await upload.Content.ReadAsStringAsync()).RootElement.GetProperty("attachmentID").GetInt32();

        var list = JsonDocument.Parse(await client.GetStringAsync("/api/v1/attachments?entityType=PurchaseRequest&entityId=1")).RootElement;
        Assert.Equal("quote.pdf", Assert.Single(list.EnumerateArray()).GetProperty("fileName").GetString());

        var download = await client.GetAsync($"/api/v1/attachments/{id}/download");
        Assert.Equal(HttpStatusCode.OK, download.StatusCode);
        Assert.Equal("application/pdf", download.Content.Headers.ContentType?.MediaType);
        Assert.Equal("attachment", download.Content.Headers.ContentDisposition?.DispositionType);   // never shown inline
        Assert.Equal("nosniff", download.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal(Pdf, await download.Content.ReadAsByteArrayAsync());
    }

    [Fact]
    public async Task A_file_that_is_not_what_it_claims_is_refused_with_400()
    {
        var client = _factory.ClientFor(7, 1, "Attachment.View", "Attachment.Add", "Request.View");
        var response = await client.PostAsync("/api/v1/attachments", Form("PurchaseRequest", 1, "report.pdf", Encoding.ASCII.GetBytes("MZ this is a program")));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Someone_who_cannot_see_the_request_gets_404_and_without_the_permission_403()
    {
        var colleague = _factory.ClientFor(8, 1, "Attachment.View", "Attachment.Add", "Request.View");
        Assert.Equal(HttpStatusCode.NotFound, (await colleague.PostAsync("/api/v1/attachments", Form("PurchaseRequest", 1, "x.pdf", Pdf))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await colleague.GetAsync("/api/v1/attachments?entityType=PurchaseRequest&entityId=1")).StatusCode);

        var viewerOnly = _factory.ClientFor(7, 1, "Attachment.View", "Request.View");
        Assert.Equal(HttpStatusCode.Forbidden, (await viewerOnly.PostAsync("/api/v1/attachments", Form("PurchaseRequest", 1, "x.pdf", Pdf))).StatusCode);
    }
}
