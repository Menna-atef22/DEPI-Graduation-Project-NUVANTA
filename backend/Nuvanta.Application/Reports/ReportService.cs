#pragma warning disable CS1591 // property names are self-describing; the types are documented
using System.Globalization;
using Nuvanta.Application.Interfaces;
using Nuvanta.Application.Services;
using Nuvanta.Domain.Entities;
using Nuvanta.Domain.Interfaces;

namespace Nuvanta.Application.Reports;

/// <summary>
/// Read-only financial reports. Every report is limited to the caller's company (taken from the token) and is built
/// from the same tables the screens use, so the numbers always agree with the dashboard and the ledger.
/// </summary>
public sealed class ReportService : IReportService
{
    private static readonly ReportParameter From = new("fromDate", "From", "date");
    private static readonly ReportParameter To = new("toDate", "To", "date");
    private static readonly ReportParameter AsOfParam = new("asOf", "As of", "date");
    private static readonly ReportParameter Period = new("financialPeriodId", "Financial period", "period");

    public IReadOnlyList<ReportInfo> Catalogue { get; } = new[]
    {
        new ReportInfo("budget-vs-actual", "Budget vs actual", "Approved, committed, spent and available amount per department.", new[] { Period }),
        new ReportInfo("supplier-spend", "Spend by supplier", "What each supplier ordered, invoiced, was paid and is still owed.", new[] { From, To }),
        new ReportInfo("payables-aging", "Payables aging", "Unpaid supplier invoices grouped by how overdue they are.", new[] { AsOfParam }),
        new ReportInfo("cash-flow", "Cash flow", "Opening balance, money in, money out and closing balance per cash account.", new[] { From, To }),
        new ReportInfo("trial-balance", "Trial balance", "Debits, credits and balance per ledger account from posted entries.", new[] { From, To }),
    };

    private readonly IUnitOfWork _uow;
    private readonly ICurrentUserService _currentUser;
    private readonly IDashboardService _dashboard;

    /// <summary>Creates the service.</summary>
    public ReportService(IUnitOfWork uow, ICurrentUserService currentUser, IDashboardService dashboard)
    {
        _uow = uow;
        _currentUser = currentUser;
        _dashboard = dashboard;
    }

    private int CompanyId => _currentUser.CompanyId ?? throw new InvalidOperationException("No company in token.");

    /// <inheritdoc />
    public async Task<GenericResult<ReportResult>> RunAsync(string id, ReportQuery q, CancellationToken ct = default)
    {
        if (q.FromDate is not null && q.ToDate is not null && q.FromDate > q.ToDate)
            return GenericResult<ReportResult>.Failure("VALIDATION", "'From' must be on or before 'To'.");

        ReportResult result = id switch
        {
            "budget-vs-actual" => await BudgetVsActualAsync(q, ct),
            "supplier-spend" => await SupplierSpendAsync(q, ct),
            "payables-aging" => await PayablesAgingAsync(q, ct),
            "cash-flow" => await CashFlowAsync(q, ct),
            "trial-balance" => await TrialBalanceAsync(q, ct),
            _ => null!,
        };
        return result is null
            ? GenericResult<ReportResult>.Failure("NOT_FOUND", "Report not found.")
            : GenericResult<ReportResult>.Success(result);
    }

    // ---------- budget vs actual ----------
    private async Task<ReportResult> BudgetVsActualAsync(ReportQuery q, CancellationToken ct)
    {
        var data = await _dashboard.GetBudgetAsync(CompanyId, q.FinancialPeriodId, ct);
        var rows = (data?.Departments ?? Array.Empty<Nuvanta.Application.DTOs.DepartmentBudgetSummaryDto>()).Select(d => Row(
            ("department", d.DepartmentName), ("approved", d.ApproverdAmount), ("planned", d.PlannedAmount),
            ("committed", d.CommitedAmount), ("spent", d.SpentAmount), ("available", d.AvailableAmount),
            ("usedPercent", d.ApproverdAmount > 0 ? Math.Round((d.CommitedAmount + d.SpentAmount) / d.ApproverdAmount * 100, 1) : 0m))).ToList();

        return Build("budget-vs-actual", "Budget vs actual", q.FinancialPeriodId is null ? "All periods" : $"Period {q.FinancialPeriodId}",
            new[]
            {
                new ReportColumn("department", "Department"), new ReportColumn("approved", "Approved", "money"), new ReportColumn("planned", "Planned", "money"),
                new ReportColumn("committed", "Committed", "money"), new ReportColumn("spent", "Spent", "money"),
                new ReportColumn("available", "Available", "money"), new ReportColumn("usedPercent", "Used %", "number"),
            },
            rows, Sum(rows, "approved", "planned", "committed", "spent", "available"),
            $"Currency: {data?.CurrencyCode ?? "—"}. Approved is the amount allocated to each department from approved budgets, so its total can be lower than the dashboard's approved total, which counts the full amount of every approved budget including what is not allocated yet.");
    }

    // ---------- supplier spend ----------
    private async Task<ReportResult> SupplierSpendAsync(ReportQuery q, CancellationToken ct)
    {
        var companyId = CompanyId;
        var suppliers = await _uow.Repository<Supplier>().FindAsync(s => s.CompanyID == companyId, ct);
        var orders = await _uow.Repository<PurchaseOrder>().FindAsync(o => o.CompanyID == companyId && o.Status != "Cancelled"
            && (q.FromDate == null || o.OrderDate >= q.FromDate) && (q.ToDate == null || o.OrderDate <= q.ToDate), ct);
        var invoices = await _uow.Repository<SupplierInvoice>().FindAsync(i => i.CompanyID == companyId && i.Status != InvoiceStatuses.Cancelled
            && (q.FromDate == null || i.InvoiceDate >= q.FromDate) && (q.ToDate == null || i.InvoiceDate <= q.ToDate), ct);
        var paid = await InvoiceBalances.AllocatedAsync(_uow, invoices.Select(i => i.SupplierInvoiceID).ToList(), false, null, ct);

        var rows = suppliers.Select(s =>
        {
            var inv = invoices.Where(i => i.SupplierID == s.SupplierID).ToList();
            var invoiced = inv.Sum(i => i.TotalAmount);
            var paidAmount = inv.Sum(i => paid[i.SupplierInvoiceID]);
            return Row(("supplier", s.SupplierName), ("orders", orders.Count(o => o.SupplierID == s.SupplierID)),
                ("ordered", orders.Where(o => o.SupplierID == s.SupplierID).Sum(o => o.TotalAmount)),
                ("invoiced", invoiced), ("paid", paidAmount), ("outstanding", invoiced - paidAmount));
        }).Where(r => (int)r["orders"]! > 0 || (decimal)r["invoiced"]! > 0).OrderByDescending(r => (decimal)r["invoiced"]!).ToList();

        return Build("supplier-spend", "Spend by supplier", Range(q),
            new[]
            {
                new ReportColumn("supplier", "Supplier"), new ReportColumn("orders", "Orders", "number"), new ReportColumn("ordered", "Ordered", "money"),
                new ReportColumn("invoiced", "Invoiced", "money"), new ReportColumn("paid", "Paid", "money"), new ReportColumn("outstanding", "Outstanding", "money"),
            },
            rows, Sum(rows, "orders", "ordered", "invoiced", "paid", "outstanding"), "Orders by order date, invoices by invoice date. Cancelled orders and invoices are excluded.");
    }

    // ---------- payables aging ----------
    private async Task<ReportResult> PayablesAgingAsync(ReportQuery q, CancellationToken ct)
    {
        var companyId = CompanyId;
        var asOf = q.AsOf ?? DateOnly.FromDateTime(DateTime.UtcNow);
        var suppliers = (await _uow.Repository<Supplier>().FindAsync(s => s.CompanyID == companyId, ct)).ToDictionary(s => s.SupplierID, s => s.SupplierName);
        var open = await _uow.Repository<SupplierInvoice>().FindAsync(i => i.CompanyID == companyId
            && i.Status != InvoiceStatuses.Cancelled && i.Status != InvoiceStatuses.Paid && i.InvoiceDate <= asOf, ct);
        var paid = await InvoiceBalances.AllocatedAsync(_uow, open.Select(i => i.SupplierInvoiceID).ToList(), false, null, ct);

        var buckets = new Dictionary<int, decimal[]>();   // supplier -> [not due, 1-30, 31-60, 61-90, 90+]
        foreach (var inv in open)
        {
            var outstanding = inv.TotalAmount - paid[inv.SupplierInvoiceID];
            if (outstanding <= 0) continue;
            var due = inv.DueDate ?? inv.InvoiceDate;
            var daysLate = asOf.DayNumber - due.DayNumber;
            var b = daysLate <= 0 ? 0 : daysLate <= 30 ? 1 : daysLate <= 60 ? 2 : daysLate <= 90 ? 3 : 4;
            if (!buckets.TryGetValue(inv.SupplierID, out var arr)) buckets[inv.SupplierID] = arr = new decimal[5];
            arr[b] += outstanding;
        }

        var rows = buckets.Select(kv => Row(("supplier", suppliers.GetValueOrDefault(kv.Key, $"Supplier {kv.Key}")),
            ("notDue", kv.Value[0]), ("d1to30", kv.Value[1]), ("d31to60", kv.Value[2]), ("d61to90", kv.Value[3]), ("over90", kv.Value[4]), ("total", kv.Value.Sum())))
            .OrderByDescending(r => (decimal)r["total"]!).ToList();

        return Build("payables-aging", "Payables aging", $"As of {asOf:yyyy-MM-dd}",
            new[]
            {
                new ReportColumn("supplier", "Supplier"), new ReportColumn("notDue", "Not yet due", "money"), new ReportColumn("d1to30", "1–30 days", "money"),
                new ReportColumn("d31to60", "31–60 days", "money"), new ReportColumn("d61to90", "61–90 days", "money"), new ReportColumn("over90", "Over 90", "money"),
                new ReportColumn("total", "Total owed", "money"),
            },
            rows, Sum(rows, "notDue", "d1to30", "d31to60", "d61to90", "over90", "total"),
            "Counts the unpaid balance of every invoice that is not cancelled; an invoice without a due date is aged from its invoice date.");
    }

    // ---------- cash flow ----------
    private async Task<ReportResult> CashFlowAsync(ReportQuery q, CancellationToken ct)
    {
        var to = q.ToDate ?? DateOnly.FromDateTime(DateTime.UtcNow);
        var from = q.FromDate ?? to.AddDays(-30);
        var data = await _dashboard.GetCashFollowAsync(CompanyId, from.ToDateTime(TimeOnly.MinValue), to.ToDateTime(TimeOnly.MinValue), ct);

        var rows = (data?.Accounts ?? Array.Empty<Nuvanta.Application.DTOs.CashAccountFlowDto>()).Select(a => Row(
            ("account", a.AccountName), ("currency", a.CurrencyCode), ("opening", a.OpeningBalance), ("inflow", a.Inflow),
            ("outflow", a.Outflow), ("net", a.Inflow - a.Outflow), ("closing", a.CurrentBalance))).ToList();

        return Build("cash-flow", "Cash flow", $"{from:yyyy-MM-dd} to {to:yyyy-MM-dd}",
            new[]
            {
                new ReportColumn("account", "Cash account"), new ReportColumn("currency", "Currency"), new ReportColumn("opening", "Opening", "money"),
                new ReportColumn("inflow", "Money in", "money"), new ReportColumn("outflow", "Money out", "money"), new ReportColumn("net", "Net", "money"),
                new ReportColumn("closing", "Closing", "money"),
            },
            rows, Sum(rows, "opening", "inflow", "outflow", "net", "closing"),
            "Closing balance is the current balance of the account after all completed transactions.");
    }

    // ---------- trial balance ----------
    private async Task<ReportResult> TrialBalanceAsync(ReportQuery q, CancellationToken ct)
    {
        var companyId = CompanyId;
        var accounts = await _uow.Repository<Account>().FindAsync(a => a.CompanyID == companyId, ct);
        var entries = (await _uow.Repository<LedgerEntry>().FindAsync(e => e.CompanyID == companyId && e.Status == "Posted"
            && (q.FromDate == null || e.EntryDate >= q.FromDate) && (q.ToDate == null || e.EntryDate <= q.ToDate), ct)).Select(e => e.LedgerEntryID).ToHashSet();
        var entryIds = entries.ToList();
        var lines = await _uow.Repository<LedgerEntryLine>().FindAsync(l => entryIds.Contains(l.LedgerEntryID), ct);
        var byAccount = lines.GroupBy(l => l.AccountID).ToDictionary(g => g.Key, g => (Debit: g.Sum(l => l.DebitAmount), Credit: g.Sum(l => l.CreditAmount)));

        var rows = accounts.OrderBy(a => a.AccountCode).Where(a => byAccount.ContainsKey(a.AccountID)).Select(a =>
        {
            var (d, c) = byAccount[a.AccountID];
            return Row(("code", a.AccountCode), ("account", a.AccountName), ("type", a.AccountType), ("debit", d), ("credit", c), ("balance", d - c));
        }).ToList();

        var totals = Sum(rows, "debit", "credit");
        var balanced = (decimal)totals["debit"]! == (decimal)totals["credit"]!;
        return Build("trial-balance", "Trial balance", Range(q),
            new[]
            {
                new ReportColumn("code", "Code"), new ReportColumn("account", "Account"), new ReportColumn("type", "Type"),
                new ReportColumn("debit", "Debit", "money"), new ReportColumn("credit", "Credit", "money"), new ReportColumn("balance", "Balance (Dr − Cr)", "money"),
            },
            rows, totals, balanced ? "Debits equal credits." : "WARNING: debits and credits differ: the ledger needs investigation.");
    }

    // ---------- helpers ----------
    private static IReadOnlyDictionary<string, object?> Row(params (string Key, object? Value)[] cells)
        => cells.ToDictionary(c => c.Key, c => c.Value);

    private static Dictionary<string, object?> Sum(IReadOnlyList<IReadOnlyDictionary<string, object?>> rows, params string[] keys)
        => keys.ToDictionary(k => k, k => (object?)(rows.Count == 0 ? 0m : rows.Sum(r => Convert.ToDecimal(r[k], CultureInfo.InvariantCulture))));

    private static string Range(ReportQuery q) => q.FromDate is null && q.ToDate is null ? "All dates"
        : $"{q.FromDate?.ToString("yyyy-MM-dd") ?? "start"} to {q.ToDate?.ToString("yyyy-MM-dd") ?? "today"}";

    private static ReportResult Build(string id, string title, string parameters, IReadOnlyList<ReportColumn> columns,
        IReadOnlyList<IReadOnlyDictionary<string, object?>> rows, IReadOnlyDictionary<string, object?> totals, string? note)
        => new(id, title, DateTime.UtcNow, parameters, columns, rows, totals, note);
}
