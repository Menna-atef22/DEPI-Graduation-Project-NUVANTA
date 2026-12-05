using System.Net;
using System.Text.Json;
using Nuvanta.Domain.Entities;

namespace Nuvanta.IntegrationTests;

public class ReportsTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;
    public ReportsTests(ApiFactory factory)
    {
        _factory = factory;
        _factory.Seed(db =>
        {
            if (db.Suppliers.Any()) return;
            db.Companies.AddRange(new Company { CompanyID = 1, CompanyName = "A", CurrencyCode = "EGP", IsActive = true }, new Company { CompanyID = 2, CompanyName = "B", CurrencyCode = "EGP", IsActive = true });
            db.Users.Add(new User { UserID = 7, CompanyID = 1, FirstName = "U", LastName = "U", Email = "u@x.com", IsActive = true });
            db.Suppliers.AddRange(new Supplier { SupplierID = 1, CompanyID = 1, SupplierName = "Mine", Status = "Active" }, new Supplier { SupplierID = 2, CompanyID = 2, SupplierName = "Theirs", Status = "Active" });
            db.SupplierInvoices.AddRange(
                new SupplierInvoice { SupplierInvoiceID = 1, CompanyID = 1, SupplierID = 1, InvoiceNumber = "A1", InvoiceDate = new DateOnly(2026, 1, 1), TotalAmount = 100m, Status = "Matched", CurrencyCode = "EGP", CreatedBy = 7 },
                new SupplierInvoice { SupplierInvoiceID = 2, CompanyID = 2, SupplierID = 2, InvoiceNumber = "B1", InvoiceDate = new DateOnly(2026, 1, 1), TotalAmount = 999m, Status = "Matched", CurrencyCode = "EGP", CreatedBy = 7 });
        });
    }

    [Fact]
    public async Task Reports_need_a_token_and_the_view_permission()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await _factory.CreateClient().GetAsync("/api/v1/reports")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _factory.ClientFor(7, 1, "Budget.View").GetAsync("/api/v1/reports")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _factory.ClientFor(7, 1, "Budget.View").GetAsync("/api/v1/reports/payables-aging")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _factory.ClientFor(7, 1, "Report.View").GetAsync("/api/v1/reports")).StatusCode);
    }

    [Fact]
    public async Task A_report_is_json_by_default_and_only_shows_the_callers_company()
    {
        var response = await _factory.ClientFor(7, 1, "Report.View").GetAsync("/api/v1/reports/payables-aging?asOf=2026-06-30");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        var suppliers = body.GetProperty("rows").EnumerateArray().Select(r => r.GetProperty("supplier").GetString()).ToList();
        Assert.Equal(new[] { "Mine" }, suppliers);
        Assert.Equal(100m, body.GetProperty("totals").GetProperty("total").GetDecimal());
    }

    [Fact]
    public async Task Exporting_needs_its_own_permission_and_returns_a_csv_file()
    {
        var viewer = _factory.ClientFor(7, 1, "Report.View");
        var denied = await viewer.GetAsync("/api/v1/reports/payables-aging?format=csv");
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);

        var exporter = _factory.ClientFor(7, 1, "Report.View", "Report.Export");
        var csv = await exporter.GetAsync("/api/v1/reports/payables-aging?asOf=2026-06-30&format=csv");
        Assert.Equal(HttpStatusCode.OK, csv.StatusCode);
        Assert.Equal("text/csv", csv.Content.Headers.ContentType?.MediaType);
        Assert.EndsWith(".csv", csv.Content.Headers.ContentDisposition?.FileName ?? "");

        var text = (await csv.Content.ReadAsStringAsync()).TrimStart('﻿');
        Assert.StartsWith("Supplier,Not yet due", text);
        Assert.Contains("Mine", text);
        Assert.DoesNotContain("Theirs", text);
    }

    [Fact]
    public async Task Every_export_is_written_to_the_audit_log()
    {
        await _factory.ClientFor(7, 1, "Report.View", "Report.Export").GetAsync("/api/v1/reports/supplier-spend?format=csv");

        var logs = await _factory.ClientFor(8, 1, "Audit.View").GetAsync("/api/v1/audit-logs?actionType=Reports.Export");
        var body = JsonDocument.Parse(await logs.Content.ReadAsStringAsync()).RootElement;
        Assert.True(body.GetProperty("totalCount").GetInt32() >= 1);
        Assert.Equal(7, body.GetProperty("items")[0].GetProperty("userID").GetInt32());
    }

    [Fact]
    public async Task Bad_requests_get_clear_errors()
    {
        var client = _factory.ClientFor(7, 1, "Report.View", "Report.Export");
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/v1/reports/nope")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/v1/reports/trial-balance?fromDate=2026-05-01&toDate=2026-04-01")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/v1/reports/trial-balance?format=pdf")).StatusCode);
    }
}
