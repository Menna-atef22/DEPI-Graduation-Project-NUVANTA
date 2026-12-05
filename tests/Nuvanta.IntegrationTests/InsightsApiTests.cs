using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Nuvanta.Domain.Entities;

namespace Nuvanta.IntegrationTests;

public class InsightsApiTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;
    public InsightsApiTests(ApiFactory factory)
    {
        _factory = factory;
        _factory.Seed(db =>
        {
            if (db.Suppliers.Any()) return;
            db.Companies.AddRange(new Company { CompanyID = 1, CompanyName = "A", CurrencyCode = "EGP", IsActive = true }, new Company { CompanyID = 2, CompanyName = "B", CurrencyCode = "EGP", IsActive = true });
            db.Users.AddRange(
                new User { UserID = 7, CompanyID = 1, FirstName = "Maker", LastName = "One", Email = "m@x.com", IsActive = true },
                new User { UserID = 8, CompanyID = 1, FirstName = "Reviewer", LastName = "Two", Email = "r@x.com", IsActive = true },
                new User { UserID = 9, CompanyID = 2, FirstName = "Other", LastName = "Co", Email = "o@x.com", IsActive = true });
            db.Suppliers.AddRange(new Supplier { SupplierID = 1, CompanyID = 1, SupplierName = "Mine", Status = "Active" }, new Supplier { SupplierID = 2, CompanyID = 2, SupplierName = "Theirs", Status = "Active" });
            // company 1: a duplicate pair created by user 7; company 2: another pair that must stay invisible
            db.SupplierInvoices.AddRange(
                Invoice(1, 1, 1, 7), Invoice(2, 1, 1, 7, daysLater: 3),
                Invoice(3, 2, 2, 9), Invoice(4, 2, 2, 9, daysLater: 3));
        });
    }

    private static SupplierInvoice Invoice(int id, int company, int supplier, int createdBy, int daysLater = 0) => new()
    {
        SupplierInvoiceID = id, CompanyID = company, SupplierID = supplier, InvoiceNumber = "INV-" + id, InvoiceDate = new DateOnly(2026, 3, 1).AddDays(daysLater),
        TotalAmount = 4500m, Status = "Matched", CurrencyCode = "EGP", CreatedBy = createdBy
    };

    [Fact]
    public async Task Insights_need_a_token_and_the_AI_permissions()
    {
        foreach (var path in new[] { "anomalies", "budget-risk", "cash-forecast" })
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await _factory.CreateClient().GetAsync($"/api/v1/insights/{path}")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await _factory.ClientFor(8, 1, "Report.View").GetAsync($"/api/v1/insights/{path}")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await _factory.ClientFor(8, 1, "AI.View").GetAsync($"/api/v1/insights/{path}")).StatusCode);
        }
    }

    [Fact]
    public async Task Anomalies_show_only_the_callers_company_and_reviewing_needs_AI_Review()
    {
        var viewer = _factory.ClientFor(8, 1, "AI.View");
        var body = JsonDocument.Parse(await viewer.GetStringAsync("/api/v1/insights/anomalies?status=All")).RootElement;
        var items = body.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(new[] { 2 }, items.Select(i => i.GetProperty("sourceId").GetInt32()));   // the later invoice of company 1 only
        Assert.Equal("DUPLICATE_INVOICE", items[0].GetProperty("ruleCode").GetString());

        var review = new { ruleCode = "DUPLICATE_INVOICE", sourceType = "SupplierInvoice", sourceId = 2, decision = "Dismissed", note = "Two real deliveries" };
        Assert.Equal(HttpStatusCode.Forbidden, (await viewer.PostAsJsonAsync("/api/v1/insights/anomalies/review", review)).StatusCode);   // AI.View alone cannot review
    }

    [Fact]
    public async Task A_review_by_someone_else_is_saved_but_the_maker_cannot_review_their_own_transaction()
    {
        var maker = _factory.ClientFor(7, 1, "AI.View", "AI.Review");
        var own = await maker.PostAsJsonAsync("/api/v1/insights/anomalies/review",
            new { ruleCode = "DUPLICATE_INVOICE", sourceType = "SupplierInvoice", sourceId = 2, decision = "Confirmed", note = "mine" });
        Assert.Equal(HttpStatusCode.Forbidden, own.StatusCode);
        Assert.Equal("FORBIDDEN", JsonDocument.Parse(await own.Content.ReadAsStringAsync()).RootElement.GetProperty("code").GetString());

        var reviewer = _factory.ClientFor(8, 1, "AI.View", "AI.Review");
        var ok = await reviewer.PostAsJsonAsync("/api/v1/insights/anomalies/review",
            new { ruleCode = "DUPLICATE_INVOICE", sourceType = "SupplierInvoice", sourceId = 2, decision = "Confirmed", note = "Checked with the supplier" });
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);

        var after = JsonDocument.Parse(await reviewer.GetStringAsync("/api/v1/insights/anomalies")).RootElement;
        Assert.Equal(0, after.GetProperty("openCount").GetInt32());
        Assert.Equal(1, after.GetProperty("confirmedCount").GetInt32());

        // another company's alert does not exist for this user
        var foreign = await reviewer.PostAsJsonAsync("/api/v1/insights/anomalies/review",
            new { ruleCode = "DUPLICATE_INVOICE", sourceType = "SupplierInvoice", sourceId = 4, decision = "Confirmed", note = "x" });
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
    }

    [Fact]
    public async Task Bad_input_returns_400()
    {
        var client = _factory.ClientFor(8, 1, "AI.View", "AI.Review");
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/v1/insights/anomalies?status=Nope")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/v1/insights/cash-forecast?horizonDays=3")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/v1/insights/anomalies/review",
            new { ruleCode = "DUPLICATE_INVOICE", sourceType = "SupplierInvoice", sourceId = 2, decision = "Dismissed", note = "" })).StatusCode);
    }
}
