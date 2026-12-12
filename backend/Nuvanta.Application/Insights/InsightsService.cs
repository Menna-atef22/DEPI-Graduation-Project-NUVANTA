#pragma warning disable CS1591 // property names are self-describing; the types are documented
using Microsoft.Extensions.Options;
using Nuvanta.Application.Interfaces;
using Nuvanta.Application.Services;
using Nuvanta.Domain.Entities;
using Nuvanta.Domain.Interfaces;

namespace Nuvanta.Application.Insights;

/// <summary>
/// Rule-based insights (no machine learning, no external AI service): anomaly alerts, budget risk and a cash-flow
/// forecast. Every result is limited to the caller's company and says which rule produced it, so a person can
/// always check the reasoning. All thresholds live in <see cref="InsightSettings"/>.
/// </summary>
public sealed class InsightsService : IInsightsService
{
    public const string Method = "Rule-based statistics over the company's own records; no external AI service is used.";

    private readonly IUnitOfWork _uow;
    private readonly ICurrentUserService _currentUser;
    private readonly IDashboardService _dashboard;
    private readonly InsightSettings _settings;

    /// <summary>Creates the service with the dependencies it needs.</summary>
    public InsightsService(IUnitOfWork uow, ICurrentUserService currentUser, IDashboardService dashboard, IOptions<InsightSettings> settings)
    {
        _uow = uow;
        _currentUser = currentUser;
        _dashboard = dashboard;
        _settings = settings.Value;
    }

    private int CompanyId => _currentUser.CompanyId ?? throw new InvalidOperationException("No company in token.");
    private int UserId => _currentUser.UserId ?? throw new InvalidOperationException("No user in token.");

    // =====================================================================
    // anomaly alerts
    // =====================================================================
    /// <inheritdoc />
    public async Task<GenericResult<AnomalyList>> GetAnomaliesAsync(string? status, CancellationToken ct = default)
    {
        var wanted = string.IsNullOrWhiteSpace(status) ? AnomalyStatuses.Open : status.Trim();
        if (!wanted.Equals("All", StringComparison.OrdinalIgnoreCase)
            && !new[] { AnomalyStatuses.Open, AnomalyStatuses.Confirmed, AnomalyStatuses.Dismissed }.Contains(wanted, StringComparer.OrdinalIgnoreCase))
            return GenericResult<AnomalyList>.Failure("VALIDATION", "status must be Open, Confirmed, Dismissed or All.");

        var all = await BuildAlertsAsync(ct);
        var items = wanted.Equals("All", StringComparison.OrdinalIgnoreCase)
            ? all : all.Where(a => a.Status.Equals(wanted, StringComparison.OrdinalIgnoreCase)).ToList();

        return GenericResult<AnomalyList>.Success(new AnomalyList(
            all.Count(a => a.Status == AnomalyStatuses.Open), all.Count(a => a.Status == AnomalyStatuses.Confirmed),
            all.Count(a => a.Status == AnomalyStatuses.Dismissed),
            items.OrderBy(a => SeverityRank(a.Severity)).ThenByDescending(a => a.OccurredAt).ToList(), AnomalyRules.All));
    }

    /// <inheritdoc />
    public async Task<GenericResult<AnomalyAlert>> ReviewAsync(ReviewAnomalyRequest request, CancellationToken ct = default)
    {
        var rule = AnomalyRules.Find(request.RuleCode ?? "");
        if (rule is null) return GenericResult<AnomalyAlert>.Failure("VALIDATION", "Unknown rule code.");

        var decision = request.Decision?.Trim() ?? "";
        if (!decision.Equals(AnomalyStatuses.Confirmed, StringComparison.OrdinalIgnoreCase)
            && !decision.Equals(AnomalyStatuses.Dismissed, StringComparison.OrdinalIgnoreCase))
            return GenericResult<AnomalyAlert>.Failure("VALIDATION", "Decision must be Confirmed or Dismissed.");
        decision = decision.Equals(AnomalyStatuses.Confirmed, StringComparison.OrdinalIgnoreCase) ? AnomalyStatuses.Confirmed : AnomalyStatuses.Dismissed;

        var note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();
        if (note is { Length: > 500 }) return GenericResult<AnomalyAlert>.Failure("VALIDATION", "The note can be at most 500 characters.");
        if (decision == AnomalyStatuses.Dismissed && note is null)
            return GenericResult<AnomalyAlert>.Failure("VALIDATION", "A reason is required to dismiss an alert.");

        // the alert must exist right now for this company: nobody can "review" an arbitrary record
        var alert = (await BuildAlertsAsync(ct)).FirstOrDefault(a => a.RuleCode == rule.Code
            && a.SourceType.Equals(request.SourceType, StringComparison.OrdinalIgnoreCase) && a.SourceId == request.SourceId);
        if (alert is null) return GenericResult<AnomalyAlert>.Failure("NOT_FOUND", "Alert not found.");

        // independence: nobody reviews an alert about a transaction they made themselves
        if (alert.ActorId == UserId)
            return GenericResult<AnomalyAlert>.Failure("FORBIDDEN", "You cannot review an alert about a transaction you made yourself.");

        var companyId = CompanyId;
        var existing = await _uow.Repository<AnomalyReview>().FirstOrDefaultAsync(r => r.CompanyID == companyId
            && r.RuleCode == rule.Code && r.SourceType == alert.SourceType && r.SourceID == alert.SourceId, ct);
        var now = DateTime.UtcNow;
        if (existing is null)
        {
            await _uow.Repository<AnomalyReview>().AddAsync(new AnomalyReview
            {
                CompanyID = companyId, RuleCode = rule.Code, SourceType = alert.SourceType, SourceID = alert.SourceId,
                Decision = decision, Note = note, ReviewedBy = UserId, ReviewedAt = now
            }, ct);
        }
        else
        {
            var tracked = (await _uow.Repository<AnomalyReview>().GetByIdAsync(existing.AnomalyReviewID, ct))!;
            tracked.Decision = decision; tracked.Note = note; tracked.ReviewedBy = UserId; tracked.ReviewedAt = now;
        }
        await _uow.SaveChangesAsync(ct);

        return GenericResult<AnomalyAlert>.Success(alert with { Status = decision, ReviewNote = note, ReviewedBy = UserId, ReviewedAt = now });
    }

    private async Task<List<AnomalyAlert>> BuildAlertsAsync(CancellationToken ct)
    {
        var companyId = CompanyId;
        var raw = new List<RawAlert>();
        raw.AddRange(await LargePaymentsAsync(companyId, ct));
        raw.AddRange(await DuplicateInvoicesAsync(companyId, ct));
        raw.AddRange(await ApprovalLimitAlertsAsync(companyId, ct));

        var reviews = (await _uow.Repository<AnomalyReview>().FindAsync(r => r.CompanyID == companyId, ct))
            .ToDictionary(r => (r.RuleCode, r.SourceType, r.SourceID));
        var actorIds = raw.Select(a => a.ActorId).Distinct().ToList();
        var names = (await _uow.Repository<User>().FindAsync(u => actorIds.Contains(u.UserID), ct))
            .ToDictionary(u => u.UserID, u => $"{u.FirstName} {u.LastName}".Trim());

        return raw.Select(a =>
        {
            reviews.TryGetValue((a.RuleCode, a.SourceType, a.SourceId), out var review);
            return new AnomalyAlert(a.RuleCode, a.Severity, AnomalyRules.Find(a.RuleCode)!.Title, a.Detail, a.SourceType, a.SourceId, a.Amount,
                a.OccurredAt, a.ActorId, names.GetValueOrDefault(a.ActorId), review?.Decision ?? AnomalyStatuses.Open,
                review?.Note, review?.ReviewedBy, review?.ReviewedAt);
        }).ToList();
    }

    private sealed record RawAlert(string RuleCode, string Severity, string Detail, string SourceType, int SourceId, decimal Amount, DateTime OccurredAt, int ActorId);

    // LARGE_PAYMENT ------------------------------------------------------
    private async Task<IEnumerable<RawAlert>> LargePaymentsAsync(int companyId, CancellationToken ct)
    {
        var payments = (await _uow.Repository<Payment>().FindAsync(p => p.CompanyID == companyId && p.SupplierID != null
            && p.Status != PaymentStatuses.Failed && p.Status != PaymentStatuses.Refunded, ct)).OrderBy(p => p.PaymentDate).ThenBy(p => p.PaymentID).ToList();

        var alerts = new List<RawAlert>();
        foreach (var p in payments)
        {
            var earlier = payments.Where(o => o.SupplierID == p.SupplierID && o.PaymentID != p.PaymentID
                && (o.PaymentDate < p.PaymentDate || (o.PaymentDate == p.PaymentDate && o.PaymentID < p.PaymentID))).ToList();
            if (earlier.Count < _settings.LargePaymentMinHistory) continue;

            var average = earlier.Average(o => o.Amount);
            if (average <= 0 || p.Amount <= average * _settings.LargePaymentMultiplier) continue;

            var ratio = Math.Round(p.Amount / average, 1);
            alerts.Add(new RawAlert(AnomalyRules.LargePayment, ratio >= _settings.LargePaymentMultiplier * 1.7m ? "High" : "Medium",
                $"Payment {p.PaymentReference ?? "#" + p.PaymentID} of {p.Amount:N2} is {ratio}× this supplier's average of {average:N2} over {earlier.Count} earlier payments (rule: more than {_settings.LargePaymentMultiplier}×).",
                "Payment", p.PaymentID, p.Amount, p.PaymentDate, p.RecordedBy));
        }
        return alerts;
    }

    // DUPLICATE_INVOICE --------------------------------------------------
    private async Task<IEnumerable<RawAlert>> DuplicateInvoicesAsync(int companyId, CancellationToken ct)
    {
        var invoices = (await _uow.Repository<SupplierInvoice>().FindAsync(i => i.CompanyID == companyId
            && i.Status != InvoiceStatuses.Cancelled && i.TotalAmount > 0, ct)).OrderBy(i => i.InvoiceDate).ThenBy(i => i.SupplierInvoiceID).ToList();

        var alerts = new List<RawAlert>();
        foreach (var inv in invoices)
        {
            var twin = invoices.FirstOrDefault(o => o.SupplierInvoiceID != inv.SupplierInvoiceID && o.SupplierID == inv.SupplierID
                && o.TotalAmount == inv.TotalAmount && Math.Abs(o.InvoiceDate.DayNumber - inv.InvoiceDate.DayNumber) <= _settings.DuplicateInvoiceWindowDays
                && (o.InvoiceDate < inv.InvoiceDate || (o.InvoiceDate == inv.InvoiceDate && o.SupplierInvoiceID < inv.SupplierInvoiceID)));
            if (twin is null) continue;   // only the later invoice is flagged

            alerts.Add(new RawAlert(AnomalyRules.DuplicateInvoice, "High",
                $"Invoice {inv.InvoiceNumber} has the same supplier and the same total ({inv.TotalAmount:N2}) as invoice {twin.InvoiceNumber}, {Math.Abs(inv.InvoiceDate.DayNumber - twin.InvoiceDate.DayNumber)} day(s) apart (rule: within {_settings.DuplicateInvoiceWindowDays} days).",
                "SupplierInvoice", inv.SupplierInvoiceID, inv.TotalAmount, inv.InvoiceDate.ToDateTime(TimeOnly.MinValue), inv.CreatedBy));
        }
        return alerts;
    }

    // NEAR_APPROVAL_LIMIT and SPLIT_REQUESTS -------------------------------
    private async Task<IEnumerable<RawAlert>> ApprovalLimitAlertsAsync(int companyId, CancellationToken ct)
    {
        var limits = (await _uow.Repository<ApprovalRule>().FindAsync(r => r.CompanyID == companyId && r.IsActive
                && r.EntityType == "PurchaseRequest" && r.MaxAmount != null, ct))
            .Select(r => r.MaxAmount!.Value).Where(l => l > 0).Distinct().OrderBy(l => l).ToList();
        if (limits.Count == 0) return Array.Empty<RawAlert>();

        var requests = (await _uow.Repository<PurchaseRequest>().FindAsync(r => r.CompanyID == companyId
                && r.Status != "Draft" && r.Status != "Cancelled", ct))
            .Select(r => (Request: r, At: r.SubmittedAt ?? r.RequestDate)).OrderBy(x => x.At).ThenBy(x => x.Request.PurchaseRequestID).ToList();

        var alerts = new List<RawAlert>();

        foreach (var (r, at) in requests)
        {
            var limit = limits.FirstOrDefault(l => r.ExpectedTotalAmount < l && r.ExpectedTotalAmount >= l * (1 - _settings.NearLimitPercent / 100m));
            if (limit == 0) continue;
            alerts.Add(new RawAlert(AnomalyRules.NearApprovalLimit, "Medium",
                $"Request #{r.PurchaseRequestID} of {r.ExpectedTotalAmount:N2} is within {_settings.NearLimitPercent}% below the approval limit of {limit:N2}, which avoids the next approval level.",
                "PurchaseRequest", r.PurchaseRequestID, r.ExpectedTotalAmount, at, r.RequestedBy));
        }

        // split: several small requests by one person for one department that together pass the FIRST limit
        var first = limits[0];
        foreach (var group in requests.Where(x => x.Request.ExpectedTotalAmount < first).GroupBy(x => (x.Request.RequestedBy, x.Request.DepartmentID)))
        {
            var list = group.ToList();
            foreach (var (r, at) in list)
            {
                var window = list.Where(o => o.At <= at && o.At > at.AddDays(-_settings.SplitWindowDays)
                    && (o.At < at || o.Request.PurchaseRequestID <= r.PurchaseRequestID)).ToList();
                var total = window.Sum(o => o.Request.ExpectedTotalAmount);
                // flag only the request that tips the total over the limit
                if (window.Count < 2 || total < first || total - r.ExpectedTotalAmount >= first) continue;
                alerts.Add(new RawAlert(AnomalyRules.SplitRequests, "High",
                    $"{window.Count} requests by the same person for the same department within {_settings.SplitWindowDays} days total {total:N2}, over the first approval limit of {first:N2}, although each one is below it.",
                    "PurchaseRequest", r.PurchaseRequestID, total, at, r.RequestedBy));
            }
        }
        return alerts;
    }

    private static int SeverityRank(string s) => s == "High" ? 0 : s == "Medium" ? 1 : 2;

    // =====================================================================
    // budget risk
    // =====================================================================
    /// <inheritdoc />
    public async Task<BudgetRiskResult> GetBudgetRiskAsync(int? financialPeriodId, CancellationToken ct = default)
    {
        var companyId = CompanyId;
        var periods = await _uow.Repository<FinancialPeriod>().FindAsync(p => p.CompanyID == companyId, ct);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        FinancialPeriod? period = financialPeriodId is not null
            ? periods.FirstOrDefault(p => p.FinancialPeriodID == financialPeriodId)
            : periods.FirstOrDefault(p => p.StartDate <= today && today <= p.EndDate) ?? periods.OrderByDescending(p => p.EndDate).FirstOrDefault();

        decimal? elapsed = null;
        if (period is not null)
        {
            var length = Math.Max(1, period.EndDate.DayNumber - period.StartDate.DayNumber + 1);
            elapsed = Math.Round(Math.Clamp((decimal)(today.DayNumber - period.StartDate.DayNumber + 1) / length * 100m, 0m, 100m), 1);
        }

        var data = await _dashboard.GetBudgetAsync(companyId, period?.FinancialPeriodID, ct);
        var items = new List<BudgetRiskItem>();
        foreach (var d in data?.Departments ?? Array.Empty<Nuvanta.Application.DTOs.DepartmentBudgetSummaryDto>())
        {
            if (d.ApproverdAmount <= 0) continue;
            var used = Math.Round((d.CommitedAmount + d.SpentAmount) / d.ApproverdAmount * 100m, 1);
            // projection: at the current pace, how much of the budget is used when the period ends (needs 10% of the period behind us)
            decimal? projected = elapsed is >= 10m ? Math.Round(used / elapsed.Value * 100m, 1) : null;

            string level, message;
            if (used >= 100m)
            { level = "High"; message = "The whole allocation is already committed or spent."; }
            else if (used >= _settings.BudgetHighPercent || projected > 100m)
            { level = "High"; message = projected > 100m && used < _settings.BudgetHighPercent
                ? $"At the current pace this department will use {projected}% of its budget by the end of the period."
                : $"{used}% of the allocation is already used."; }
            else if (used >= _settings.BudgetMediumPercent || projected > _settings.BudgetHighPercent)
            { level = "Medium"; message = projected > _settings.BudgetHighPercent
                ? $"Projected to use {projected}% of the budget by the end of the period."
                : $"{used}% of the allocation is already used."; }
            else
            { level = "Low"; message = "Spending is within a comfortable range."; }

            items.Add(new BudgetRiskItem(d.DepartmentId, d.DepartmentName, d.ApproverdAmount, d.CommitedAmount, d.SpentAmount,
                d.AvailableAmount, used, projected, level, message));
        }

        return new BudgetRiskResult(data?.CurrencyCode ?? "", period?.FinancialPeriodID, period?.PeriodName, elapsed,
            items.OrderBy(i => SeverityRank(i.Level)).ThenByDescending(i => i.UsedPercent).ToList(),
            $"Used % = (committed + spent) / allocated. Projected % = used % / share of the period already elapsed (shown only after 10% of the period). High at {_settings.BudgetHighPercent}% used or a projection above 100%, Medium at {_settings.BudgetMediumPercent}%.");
    }

    // =====================================================================
    // cash forecast
    // =====================================================================
    /// <inheritdoc />
    public async Task<GenericResult<CashForecastResult>> GetCashForecastAsync(int horizonDays, CancellationToken ct = default)
    {
        if (horizonDays < 7 || horizonDays > 90)
            return GenericResult<CashForecastResult>.Failure("VALIDATION", "horizonDays must be between 7 and 90.");

        var companyId = CompanyId;
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var lookback = Math.Max(7, _settings.ForecastLookbackDays);
        var windowStart = today.AddDays(-lookback).ToDateTime(TimeOnly.MinValue);

        var accounts = await _uow.Repository<CashAccount>().FindAsync(a => a.CompanyID == companyId && a.IsActive, ct);
        var accountIds = accounts.Select(a => a.CashAccountID).ToList();
        var transactions = await _uow.Repository<CashTransaction>().FindAsync(t => accountIds.Contains(t.CashAccountID) && t.Status == "Completed", ct);

        var invoices = await _uow.Repository<SupplierInvoice>().FindAsync(i => i.CompanyID == companyId
            && i.Status != InvoiceStatuses.Cancelled && i.Status != InvoiceStatuses.Paid, ct);
        var paid = await InvoiceBalances.AllocatedAsync(_uow, invoices.Select(i => i.SupplierInvoiceID).ToList(), false, null, ct);
        var horizonEnd = today.AddDays(horizonDays);

        var currencies = new List<CashForecastCurrency>();
        foreach (var group in accounts.GroupBy(a => a.CurrencyCode))
        {
            var ids = group.Select(a => a.CashAccountID).ToHashSet();
            var mine = transactions.Where(t => ids.Contains(t.CashAccountID)).ToList();
            var balance = group.Sum(a => a.OpeningBalance)
                + mine.Where(t => IsIn(t.TransactionType)).Sum(t => t.Amount) - mine.Where(t => IsOut(t.TransactionType)).Sum(t => t.Amount);

            // daily averages over the history we actually have (at least 7 days, at most the lookback) so a young system is not diluted
            var recent = mine.Where(t => t.TransactionDate >= windowStart).ToList();
            var days = recent.Count == 0 ? lookback
                : Math.Clamp(today.DayNumber - DateOnly.FromDateTime(recent.Min(t => t.TransactionDate)).DayNumber + 1, 7, lookback);
            var avgIn = Math.Round(recent.Where(t => IsIn(t.TransactionType)).Sum(t => t.Amount) / days, 2);
            var avgOut = Math.Round(recent.Where(t => IsOut(t.TransactionType)).Sum(t => t.Amount) / days, 2);

            // known obligations: unpaid balance of every invoice due inside the horizon (or already overdue)
            var due = invoices.Where(i => i.CurrencyCode == group.Key && (i.DueDate ?? i.InvoiceDate) <= horizonEnd)
                .Sum(i => Math.Max(0m, i.TotalAmount - paid[i.SupplierInvoiceID]));

            var expected = Math.Round(balance + (avgIn - avgOut) * horizonDays, 2);
            var afterDue = balance - due;
            var points = new List<CashForecastPoint>();
            for (var day = 7; day <= horizonDays; day += 7)
                points.Add(new CashForecastPoint(day, today.AddDays(day), Math.Round(balance + (avgIn - avgOut) * day, 2)));
            if (points.Count == 0 || points[^1].Day != horizonDays)
                points.Add(new CashForecastPoint(horizonDays, horizonEnd, expected));

            string level, message;
            if (afterDue < 0)
            { level = "High"; message = $"Invoices due within {horizonDays} days ({due:N2}) are more than the cash on hand ({balance:N2})."; }
            else if (expected < 0)
            { level = "High"; message = $"At the recent pace the balance turns negative within {horizonDays} days."; }
            else if (balance > 0 && expected < balance * 0.25m)
            { level = "Medium"; message = $"At the recent pace the balance falls below a quarter of today's within {horizonDays} days."; }
            else
            { level = "Low"; message = "Cash covers the payments due and the recent pace."; }

            currencies.Add(new CashForecastCurrency(group.Key, Math.Round(balance, 2), avgIn, avgOut, Math.Round(due, 2), expected,
                Math.Round(afterDue, 2), level, message, points));
        }

        return GenericResult<CashForecastResult>.Success(new CashForecastResult(horizonDays, lookback, currencies,
            "Expected balance = balance today + (average daily money in − average daily money out over recent history) × days. 'After due payments' = balance today − unpaid invoices due inside the horizon, assuming no money comes in. A trend, not a promise."));
    }

    private static bool IsIn(string t) => t.Equals("Incoming", StringComparison.OrdinalIgnoreCase) || t.Equals("Inflow", StringComparison.OrdinalIgnoreCase);
    private static bool IsOut(string t) => t.Equals("Outgoing", StringComparison.OrdinalIgnoreCase) || t.Equals("Outflow", StringComparison.OrdinalIgnoreCase);
}
