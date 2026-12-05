using Nuvanta.Application.DTOs;
using Nuvanta.Application.Insights;
using Nuvanta.Application.Interfaces;
using Nuvanta.Domain.Entities;
using Nuvanta.UnitTests.TestSupport;

namespace Nuvanta.UnitTests;

public class InsightsTests
{
    private static readonly DateTime Now = DateTime.UtcNow;

    private static (InsightsService Service, InMemoryUnitOfWork Uow, FakeUser User) Setup(IDashboardService? dashboard = null, int userId = 20)
    {
        var uow = new InMemoryUnitOfWork();
        var user = new FakeUser { UserId = userId, CompanyId = 1 };
        return (new InsightsService(uow, user, dashboard ?? new StubDashboard(null), Opts.Of(new InsightSettings())), uow, user);
    }

    private static Payment Pay(int id, decimal amount, int daysAgo, int supplier = 1, string status = "Completed", int company = 1) => new()
    {
        PaymentID = id, CompanyID = company, SupplierID = supplier, Amount = amount, PaymentDate = Now.AddDays(-daysAgo), Status = status,
        PaymentReference = "PAY-" + id, RecordedBy = 10, PaymentMethod = "Sandbox"
    };

    private static SupplierInvoice Inv(int id, decimal total, int daysAgo, int supplier = 1, string status = "Matched", int company = 1) => new()
    {
        SupplierInvoiceID = id, CompanyID = company, SupplierID = supplier, InvoiceNumber = "INV-" + id, TotalAmount = total,
        InvoiceDate = DateOnly.FromDateTime(Now.AddDays(-daysAgo)), Status = status, CreatedBy = 10, CurrencyCode = "SAR"
    };

    private static PurchaseRequest Req(int id, decimal amount, int daysAgo, int requester = 10, int dept = 1, string status = "Submitted") => new()
    {
        PurchaseRequestID = id, CompanyID = 1, RequestedBy = requester, DepartmentID = dept, ExpectedTotalAmount = amount,
        RequestDate = Now.AddDays(-daysAgo), Status = status
    };

    private static async Task<List<AnomalyAlert>> Alerts(InsightsService s, string status = "All")
        => (await s.GetAnomaliesAsync(status)).Value!.Items.ToList();

    // ---------- LARGE_PAYMENT ----------
    [Fact]
    public async Task A_payment_far_above_the_supplier_average_is_flagged_but_normal_ones_and_young_history_are_not()
    {
        var (s, uow, _) = Setup();
        uow.Set<Payment>().AddRange(new[] { Pay(1, 1000, 50), Pay(2, 1000, 40), Pay(3, 1000, 30), Pay(4, 6000, 5) });
        // supplier 2 has only two earlier payments, so no average is trusted yet
        uow.Set<Payment>().AddRange(new[] { Pay(5, 100, 20, 2), Pay(6, 100, 15, 2), Pay(7, 9000, 2, 2) });
        // a failed payment is not an anomaly and must not count as history; another company is invisible
        uow.Set<Payment>().AddRange(new[] { Pay(8, 99999, 1, 1, "Failed"), Pay(9, 1, 10, 3, company: 2), Pay(10, 1, 9, 3, company: 2), Pay(11, 1, 8, 3, company: 2), Pay(12, 500, 1, 3, company: 2) });

        var alerts = (await Alerts(s)).Where(a => a.RuleCode == AnomalyRules.LargePayment).ToList();

        var alert = Assert.Single(alerts);
        Assert.Equal(4, alert.SourceId);
        Assert.Equal("High", alert.Severity);   // 6x the average of 1000
        Assert.Contains("6", alert.Detail);
    }

    // ---------- DUPLICATE_INVOICE ----------
    [Fact]
    public async Task The_later_of_two_invoices_with_the_same_supplier_and_total_in_the_window_is_flagged()
    {
        var (s, uow, _) = Setup();
        uow.Set<SupplierInvoice>().AddRange(new[]
        {
            Inv(1, 4500, 12), Inv(2, 4500, 2),                 // twins 10 days apart -> flag #2
            Inv(3, 4500, 2, supplier: 2),                       // other supplier -> fine
            Inv(4, 7000, 100), Inv(5, 7000, 2),                 // 98 days apart -> fine
            Inv(6, 800, 10, status: "Cancelled"), Inv(7, 800, 3),   // the twin is cancelled -> fine
        });

        var alerts = (await Alerts(s)).Where(a => a.RuleCode == AnomalyRules.DuplicateInvoice).ToList();

        var alert = Assert.Single(alerts);
        Assert.Equal(2, alert.SourceId);
        Assert.Contains("INV-1", alert.Detail);
    }

    // ---------- NEAR_APPROVAL_LIMIT / SPLIT_REQUESTS ----------
    private static void Rules(InMemoryUnitOfWork uow)
        => uow.Set<ApprovalRule>().AddRange(new[]
        {
            new ApprovalRule { ApprovalRuleID = 1, CompanyID = 1, EntityType = "PurchaseRequest", MinAmount = 0, MaxAmount = 50000, IsActive = true },
            new ApprovalRule { ApprovalRuleID = 2, CompanyID = 1, EntityType = "PurchaseRequest", MinAmount = 50000, MaxAmount = 250000, IsActive = true },
            new ApprovalRule { ApprovalRuleID = 3, CompanyID = 1, EntityType = "PurchaseRequest", MinAmount = 250000, MaxAmount = null, IsActive = true },
        });

    [Fact]
    public async Task A_request_priced_just_under_an_approval_limit_is_flagged()
    {
        var (s, uow, _) = Setup();
        Rules(uow);
        uow.Set<PurchaseRequest>().AddRange(new[]
        {
            Req(1, 48000, 3, requester: 11),   // within 5% below 50,000 -> flag
            Req(2, 40000, 3, requester: 12),   // comfortably below -> fine
            Req(3, 50000, 3, requester: 13),   // exactly at the limit needs the next level anyway -> fine
            Req(4, 240000, 3, requester: 14),  // within 5% below 250,000 -> flag
            Req(5, 49000, 3, requester: 15, status: "Draft"),   // not submitted yet -> fine
        });

        var alerts = (await Alerts(s)).Where(a => a.RuleCode == AnomalyRules.NearApprovalLimit).OrderBy(a => a.SourceId).ToList();

        Assert.Equal(new[] { 1, 4 }, alerts.Select(a => a.SourceId));
    }

    [Fact]
    public async Task Several_small_requests_by_one_person_that_pass_the_first_limit_together_are_flagged_once()
    {
        var (s, uow, _) = Setup();
        Rules(uow);
        uow.Set<PurchaseRequest>().AddRange(new[]
        {
            Req(1, 20000, 5), Req(2, 20000, 3), Req(3, 20000, 1),          // 20k, 40k, 60k -> the third tips it
            Req(4, 20000, 3, requester: 11), Req(5, 20000, 1, requester: 12),   // different people never add up
            Req(6, 20000, 60, requester: 13, dept: 2), Req(7, 20000, 1, requester: 13, dept: 2),   // 59 days apart -> outside the window
        });

        var alerts = (await Alerts(s)).Where(a => a.RuleCode == AnomalyRules.SplitRequests).ToList();

        var alert = Assert.Single(alerts);
        Assert.Equal(3, alert.SourceId);
        Assert.Equal(60000m, alert.Amount);
        Assert.Equal("High", alert.Severity);
    }

    // ---------- review ----------
    [Fact]
    public async Task Confirming_an_alert_stores_the_decision_and_moves_it_out_of_the_open_list()
    {
        var (s, uow, _) = Setup(userId: 20);
        uow.Set<SupplierInvoice>().AddRange(new[] { Inv(1, 4500, 12), Inv(2, 4500, 2) });

        var reviewed = await s.ReviewAsync(new ReviewAnomalyRequest(AnomalyRules.DuplicateInvoice, "SupplierInvoice", 2, "confirmed", "Same PDF uploaded twice"));

        Assert.True(reviewed.IsSuccess);
        Assert.Equal(AnomalyStatuses.Confirmed, reviewed.Value!.Status);
        var open = (await s.GetAnomaliesAsync(null)).Value!;
        Assert.Equal(0, open.OpenCount);
        Assert.Empty(open.Items);
        Assert.Equal(1, open.ConfirmedCount);

        var all = (await s.GetAnomaliesAsync("Confirmed")).Value!.Items.Single();
        Assert.Equal(20, all.ReviewedBy);
        Assert.Equal("Same PDF uploaded twice", all.ReviewNote);

        // a second review replaces the first (one decision per alert)
        var changed = await s.ReviewAsync(new ReviewAnomalyRequest(AnomalyRules.DuplicateInvoice, "SupplierInvoice", 2, "Dismissed", "Supplier confirmed two separate deliveries"));
        Assert.True(changed.IsSuccess);
        Assert.Single(uow.Set<AnomalyReview>());
        Assert.Equal(1, (await s.GetAnomaliesAsync("All")).Value!.DismissedCount);
    }

    [Fact]
    public async Task Nobody_can_review_an_alert_about_their_own_transaction()
    {
        var (s, uow, _) = Setup(userId: 10);   // user 10 created the invoices
        uow.Set<SupplierInvoice>().AddRange(new[] { Inv(1, 4500, 12), Inv(2, 4500, 2) });

        var result = await s.ReviewAsync(new ReviewAnomalyRequest(AnomalyRules.DuplicateInvoice, "SupplierInvoice", 2, "Dismissed", "mine"));

        Assert.False(result.IsSuccess);
        Assert.Equal("FORBIDDEN", result.ErrorCode);
        Assert.Empty(uow.Set<AnomalyReview>());
    }

    [Theory]
    [InlineData("NOPE", "SupplierInvoice", 2, "Confirmed", "x", "VALIDATION")]
    [InlineData(AnomalyRules.DuplicateInvoice, "SupplierInvoice", 2, "Maybe", "x", "VALIDATION")]
    [InlineData(AnomalyRules.DuplicateInvoice, "SupplierInvoice", 2, "Dismissed", "  ", "VALIDATION")]   // a reason is needed to dismiss
    [InlineData(AnomalyRules.DuplicateInvoice, "SupplierInvoice", 999, "Confirmed", "x", "NOT_FOUND")]   // not an alert
    public async Task Invalid_reviews_are_refused(string rule, string type, int id, string decision, string note, string code)
    {
        var (s, uow, _) = Setup(userId: 20);
        uow.Set<SupplierInvoice>().AddRange(new[] { Inv(1, 4500, 12), Inv(2, 4500, 2) });

        var result = await s.ReviewAsync(new ReviewAnomalyRequest(rule, type, id, decision, note));

        Assert.Equal(code, result.ErrorCode);
        Assert.Empty(uow.Set<AnomalyReview>());
    }

    [Fact]
    public async Task Alerts_and_reviews_stay_inside_the_callers_company()
    {
        var (s, uow, _) = Setup(userId: 20);
        uow.Set<SupplierInvoice>().AddRange(new[] { Inv(1, 4500, 12, company: 2), Inv(2, 4500, 2, company: 2) });

        Assert.Empty(await Alerts(s));
        var result = await s.ReviewAsync(new ReviewAnomalyRequest(AnomalyRules.DuplicateInvoice, "SupplierInvoice", 2, "Confirmed", "x"));
        Assert.Equal("NOT_FOUND", result.ErrorCode);
    }

    [Fact]
    public async Task An_unknown_status_filter_is_refused()
        => Assert.Equal("VALIDATION", (await Setup().Service.GetAnomaliesAsync("Whatever")).ErrorCode);

    // ---------- budget risk ----------
    [Fact]
    public async Task Budget_risk_ranks_departments_by_use_and_by_the_projection_to_the_end_of_the_period()
    {
        var departments = new[]
        {
            new DepartmentBudgetSummaryDto(1, "Fast burner", 100000, 0, 30000, 30000, 40000),     // 60% used, ~51% of the period gone -> ~118% projected
            new DepartmentBudgetSummaryDto(2, "Calm", 100000, 0, 5000, 5000, 90000),               // 10% used -> low
            new DepartmentBudgetSummaryDto(3, "Nearly out", 100000, 0, 80000, 15000, 5000),        // 95% used
            new DepartmentBudgetSummaryDto(4, "Nothing allocated", 0, 0, 0, 0, 0),                 // skipped
        };
        var (s, uow, _) = Setup(new StubDashboard(new DashboardBudgetDto(1, "SAR", 1, 400000, 0, 0, 0, 0, departments.ToList())));
        var today = DateOnly.FromDateTime(Now);
        uow.Set<FinancialPeriod>().Add(new FinancialPeriod { FinancialPeriodID = 1, CompanyID = 1, PeriodName = "FY", StartDate = today.AddDays(-30), EndDate = today.AddDays(30), Status = "Open" });

        var result = await s.GetBudgetRiskAsync(null);

        Assert.Equal(new[] { "Nearly out", "Fast burner", "Calm" }, result.Items.Select(i => i.DepartmentName));
        Assert.Equal(new[] { "High", "High", "Low" }, result.Items.Select(i => i.Level));
        var fast = result.Items.Single(i => i.DepartmentName == "Fast burner");
        Assert.InRange(fast.ProjectedPercent!.Value, 115m, 121m);
        Assert.Contains("end of the period", fast.Message);
        Assert.DoesNotContain(result.Items, i => i.DepartmentName == "Nothing allocated");
    }

    // ---------- cash forecast ----------
    private static void Cash(InMemoryUnitOfWork uow, decimal opening, decimal outgoing, decimal incoming)
    {
        uow.Set<CashAccount>().Add(new CashAccount { CashAccountID = 1, CompanyID = 1, AccountName = "Main", CurrencyCode = "SAR", OpeningBalance = opening, IsActive = true });
        uow.Set<CashTransaction>().AddRange(new[]
        {
            new CashTransaction { CashTransactionID = 1, CashAccountID = 1, TransactionType = "Outgoing", Amount = outgoing, Status = "Completed", TransactionDate = Now.AddDays(-10) },
            new CashTransaction { CashTransactionID = 2, CashAccountID = 1, TransactionType = "Incoming", Amount = incoming, Status = "Completed", TransactionDate = Now.AddDays(-10) },
            new CashTransaction { CashTransactionID = 3, CashAccountID = 1, TransactionType = "Outgoing", Amount = 99999, Status = "Pending", TransactionDate = Now.AddDays(-1) },   // not completed: ignored
        });
    }

    [Fact]
    public async Task Cash_forecast_is_high_risk_when_the_invoices_due_exceed_the_cash_on_hand()
    {
        var (s, uow, _) = Setup();
        Cash(uow, opening: 10000, outgoing: 2800, incoming: 700);   // balance 7,900
        var due = Inv(1, 9000, 40); due.DueDate = DateOnly.FromDateTime(Now.AddDays(5));
        uow.Set<SupplierInvoice>().Add(due);

        var result = (await s.GetCashForecastAsync(30)).Value!;

        var sar = Assert.Single(result.Currencies);
        Assert.Equal(7900m, sar.CurrentBalance);
        Assert.Equal(9000m, sar.PayablesDue);
        Assert.Equal(-1100m, sar.BalanceAfterDuePayables);
        Assert.Equal("High", sar.Level);
        Assert.Equal(5, sar.Points.Count);                     // day 7, 14, 21, 28 plus the horizon (30)
        Assert.Equal(30, sar.Points[^1].Day);
        Assert.Equal(sar.ExpectedBalance, sar.Points[^1].ExpectedBalance);
    }

    [Fact]
    public async Task Cash_forecast_projects_the_recent_pace_and_counts_only_completed_transactions()
    {
        var (s, uow, _) = Setup();
        Cash(uow, opening: 1000, outgoing: 900, incoming: 100);   // balance 200, burning 800 in 11 days

        var sar = (await s.GetCashForecastAsync(30)).Value!.Currencies.Single();

        Assert.Equal(200m, sar.CurrentBalance);
        Assert.True(sar.AvgDailyOutflow > sar.AvgDailyInflow);
        Assert.True(sar.ExpectedBalance < 0);
        Assert.Equal("High", sar.Level);
    }

    [Theory]
    [InlineData(3)]
    [InlineData(200)]
    public async Task Cash_forecast_horizon_must_be_between_7_and_90_days(int days)
        => Assert.Equal("VALIDATION", (await Setup().Service.GetCashForecastAsync(days)).ErrorCode);

    private sealed class StubDashboard : IDashboardService
    {
        private readonly DashboardBudgetDto? _budget;
        public StubDashboard(DashboardBudgetDto? budget) => _budget = budget;
        public Task<DashboardOverviewDto?> GetOverViewAsync(int companyId, int? userId, CancellationToken ct = default) => Task.FromResult<DashboardOverviewDto?>(null);
        public Task<DashboardBudgetDto?> GetBudgetAsync(int companyId, int? financialPeriodId, CancellationToken ct = default) => Task.FromResult(_budget);
        public Task<DashboardCashFlowDto?> GetCashFollowAsync(int companyId, DateTime fromDate, DateTime toDate, CancellationToken ct = default) => Task.FromResult<DashboardCashFlowDto?>(null);
    }
}
