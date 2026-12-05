using System.Text;
using Nuvanta.Application.DTOs;
using Nuvanta.Application.Interfaces;
using Nuvanta.Application.Reports;
using Nuvanta.Application.Services;
using Nuvanta.Domain.Entities;
using Nuvanta.UnitTests.TestSupport;

namespace Nuvanta.UnitTests;

public class ReportTests
{
    private static readonly DateOnly Today = new(2026, 6, 30);

    private static (ReportService Service, InMemoryUnitOfWork Uow) Setup(int companyId = 1)
    {
        var uow = new InMemoryUnitOfWork();
        uow.Set<Supplier>().AddRange(new[]
        {
            new Supplier { SupplierID = 1, CompanyID = 1, SupplierName = "ACME", Status = "Active" },
            new Supplier { SupplierID = 2, CompanyID = 1, SupplierName = "Globex", Status = "Active" },
            new Supplier { SupplierID = 9, CompanyID = 2, SupplierName = "Other company", Status = "Active" },
        });
        uow.Set<SupplierInvoice>().AddRange(new[]
        {
            Invoice(1, 1, 1000m, due: Today.AddDays(10)),                      // not yet due
            Invoice(2, 1, 500m, due: Today.AddDays(-20)),                       // 1-30 late
            Invoice(3, 2, 800m, due: Today.AddDays(-45)),                       // 31-60 late
            Invoice(4, 2, 300m, due: Today.AddDays(-120)),                      // over 90
            Invoice(5, 1, 700m, due: Today.AddDays(-5), status: "Paid"),         // settled: not owed
            Invoice(6, 1, 999m, due: Today.AddDays(-5), status: "Cancelled"),    // cancelled: ignored
            Invoice(7, 9, 5000m, due: Today.AddDays(-5), company: 2),            // another company
        });
        uow.Set<Payment>().Add(new Payment { PaymentID = 1, CompanyID = 1, Status = "Completed", Amount = 200m });
        uow.Set<PaymentAllocation>().Add(new PaymentAllocation { PaymentAllocationID = 1, PaymentID = 1, SupplierInvoiceID = 2, AllocatedAmount = 200m });
        return (new ReportService(uow, new FakeUser { UserId = 1, CompanyId = companyId }, new NoDashboard()), uow);
    }

    private static SupplierInvoice Invoice(int id, int supplier, decimal total, DateOnly due, string status = "Matched", int company = 1) => new()
    {
        SupplierInvoiceID = id, CompanyID = company, SupplierID = supplier, InvoiceNumber = "I" + id, InvoiceDate = due.AddDays(-30), DueDate = due, TotalAmount = total, Status = status,
    };

    [Fact]
    public async Task Payables_aging_puts_each_unpaid_balance_in_the_right_bucket_and_ignores_paid_cancelled_and_foreign_invoices()
    {
        var (service, _) = Setup();
        var result = (await service.RunAsync("payables-aging", new ReportQuery(null, null, Today, null))).Value!;

        var acme = result.Rows.Single(r => (string)r["supplier"]! == "ACME");
        Assert.Equal(1000m, acme["notDue"]);
        Assert.Equal(300m, acme["d1to30"]);                 // 500 invoice minus the 200 payment
        Assert.Equal(1300m, acme["total"]);

        var globex = result.Rows.Single(r => (string)r["supplier"]! == "Globex");
        Assert.Equal(800m, globex["d31to60"]);
        Assert.Equal(300m, globex["over90"]);

        Assert.DoesNotContain(result.Rows, r => (string)r["supplier"]! == "Other company");
        Assert.Equal(2400m, result.Totals["total"]);
        Assert.Equal(2, result.Rows.Count);
    }

    [Fact]
    public async Task Supplier_spend_shows_invoiced_paid_and_outstanding_per_supplier()
    {
        var (service, uow) = Setup();
        uow.Set<PurchaseOrder>().Add(new PurchaseOrder { PurchaseOrderID = 1, CompanyID = 1, SupplierID = 1, Status = "Received", TotalAmount = 3000m, OrderDate = Today });

        var result = (await service.RunAsync("supplier-spend", new ReportQuery(null, null, null, null))).Value!;

        var acme = result.Rows.Single(r => (string)r["supplier"]! == "ACME");
        Assert.Equal(1, acme["orders"]);
        Assert.Equal(3000m, acme["ordered"]);
        Assert.Equal(2200m, acme["invoiced"]);      // 1000 + 500 + 700, the cancelled one is excluded
        Assert.Equal(200m, acme["paid"]);
        Assert.Equal(2000m, acme["outstanding"]);
        Assert.DoesNotContain(result.Rows, r => (string)r["supplier"]! == "Other company");
    }

    [Fact]
    public async Task Trial_balance_sums_posted_lines_per_account_and_flags_whether_it_balances()
    {
        var (service, uow) = Setup();
        uow.Set<Account>().AddRange(new[]
        {
            new Account { AccountID = 1, CompanyID = 1, AccountCode = "1100", AccountName = "Cash", AccountType = "Asset" },
            new Account { AccountID = 2, CompanyID = 1, AccountCode = "2100", AccountName = "Payables", AccountType = "Liability" },
        });
        uow.Set<LedgerEntry>().AddRange(new[]
        {
            new LedgerEntry { LedgerEntryID = 1, CompanyID = 1, Status = "Posted", EntryDate = Today },
            new LedgerEntry { LedgerEntryID = 2, CompanyID = 1, Status = "Draft", EntryDate = Today },     // drafts do not count
        });
        uow.Set<LedgerEntryLine>().AddRange(new[]
        {
            new LedgerEntryLine { LedgerEntryLineID = 1, LedgerEntryID = 1, AccountID = 2, DebitAmount = 400m },
            new LedgerEntryLine { LedgerEntryLineID = 2, LedgerEntryID = 1, AccountID = 1, CreditAmount = 400m },
            new LedgerEntryLine { LedgerEntryLineID = 3, LedgerEntryID = 2, AccountID = 1, DebitAmount = 77m },
        });

        var result = (await service.RunAsync("trial-balance", new ReportQuery(null, null, null, null))).Value!;

        Assert.Equal(new[] { "1100", "2100" }, result.Rows.Select(r => (string)r["code"]!).ToArray());
        Assert.Equal(-400m, result.Rows[0]["balance"]);
        Assert.Equal(400m, result.Totals["debit"]);
        Assert.Equal(400m, result.Totals["credit"]);
        Assert.Equal("Debits equal credits.", result.Note);
    }

    [Fact]
    public async Task Unknown_report_and_reversed_date_range_are_rejected()
    {
        var (service, _) = Setup();
        Assert.Equal("NOT_FOUND", (await service.RunAsync("nope", new ReportQuery(null, null, null, null))).ErrorCode);
        Assert.Equal("VALIDATION", (await service.RunAsync("trial-balance", new ReportQuery(Today, Today.AddDays(-1), null, null))).ErrorCode);
    }

    [Fact]
    public async Task Every_report_in_the_catalogue_can_be_run()
    {
        var (service, _) = Setup();
        Assert.Equal(5, service.Catalogue.Count);
        foreach (var report in service.Catalogue)
            Assert.True((await service.RunAsync(report.Id, new ReportQuery(null, null, Today, null))).IsSuccess, report.Id);
    }

    // ---------- CSV ----------
    private static ReportResult Table(params object?[] cells) => new("t", "T", DateTime.UtcNow, "p",
        new[] { new ReportColumn("a", "Name"), new ReportColumn("b", "Amount", "money") },
        new[] { (IReadOnlyDictionary<string, object?>)new Dictionary<string, object?> { ["a"] = cells[0], ["b"] = cells[1] } },
        new Dictionary<string, object?> { ["b"] = 1234.5m });

    private static string Csv(ReportResult r) => Encoding.UTF8.GetString(CsvExporter.ToCsv(r)).TrimStart('﻿');

    [Fact]
    public void Csv_has_a_bom_for_excel_a_header_the_rows_and_a_totals_line()
    {
        var bytes = CsvExporter.ToCsv(Table("ACME", 1000m));
        Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, bytes.Take(3).ToArray());
        Assert.Equal("Name,Amount\r\nACME,1000.00\r\nTotal,1234.50\r\n", Csv(Table("ACME", 1000m)));
    }

    [Fact]
    public void Csv_quotes_commas_quotes_and_line_breaks()
    {
        Assert.Contains("\"Smith, John\"", Csv(Table("Smith, John", 1m)));
        Assert.Contains("\"say \"\"hi\"\"\"", Csv(Table("say \"hi\"", 1m)));
        Assert.Contains("\"a\r\nb\"", Csv(Table("a\r\nb", 1m)));
    }

    [Theory]
    [InlineData("=HYPERLINK(\"http://evil\")")]
    [InlineData("+1+1")]
    [InlineData("@SUM(A1)")]
    [InlineData("-cmd|' /C calc'!A0")]
    public void Csv_neutralises_text_that_spreadsheets_would_run_as_a_formula(string dangerous)
    {
        var line = Csv(Table(dangerous, 1m)).Split("\r\n")[1];
        Assert.StartsWith("'", line.TrimStart('"'));
    }

    [Fact]
    public void Csv_keeps_negative_amounts_as_numbers()
    {
        Assert.Contains("ACME,-12.50", Csv(Table("ACME", -12.5m)));
    }

    private sealed class NoDashboard : IDashboardService
    {
        public Task<DashboardOverviewDto?> GetOverViewAsync(int companyId, int? userId, CancellationToken ct = default) => Task.FromResult<DashboardOverviewDto?>(null);
        public Task<DashboardBudgetDto?> GetBudgetAsync(int companyId, int? financialPeriodId, CancellationToken ct = default) => Task.FromResult<DashboardBudgetDto?>(null);
        public Task<DashboardCashFlowDto?> GetCashFollowAsync(int companyId, DateTime fromDate, DateTime toDate, CancellationToken ct = default) => Task.FromResult<DashboardCashFlowDto?>(null);
    }
}
