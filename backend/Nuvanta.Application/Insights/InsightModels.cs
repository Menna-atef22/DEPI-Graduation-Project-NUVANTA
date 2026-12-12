#pragma warning disable CS1591 // property names are self-describing; the types are documented
namespace Nuvanta.Application.Insights;

/// <summary>
/// Thresholds of the rule-based insights, bound from the "Insights" configuration section.
/// These are plain statistical rules, not a machine-learning model: every alert says which rule fired and why.
/// </summary>
public sealed class InsightSettings
{
    public const string SectionName = "Insights";

    /// <summary>LARGE_PAYMENT: a payment more than this many times the supplier's average earlier payment.</summary>
    public decimal LargePaymentMultiplier { get; set; } = 3m;
    /// <summary>LARGE_PAYMENT: earlier payments needed before an average means anything.</summary>
    public int LargePaymentMinHistory { get; set; } = 3;
    /// <summary>DUPLICATE_INVOICE: same supplier and same total within this many days.</summary>
    public int DuplicateInvoiceWindowDays { get; set; } = 30;
    /// <summary>NEAR_APPROVAL_LIMIT: amount within this percent below an approval limit.</summary>
    public decimal NearLimitPercent { get; set; } = 5m;
    /// <summary>SPLIT_REQUESTS: requests by one person for one department inside this many days.</summary>
    public int SplitWindowDays { get; set; } = 7;
    /// <summary>Budget risk: used percent that is High / Medium.</summary>
    public decimal BudgetHighPercent { get; set; } = 90m;
    public decimal BudgetMediumPercent { get; set; } = 75m;
    /// <summary>Cash forecast: days of cash history the daily averages are based on.</summary>
    public int ForecastLookbackDays { get; set; } = 90;
}

/// <summary>The catalogue of anomaly rules the system can raise.</summary>
public static class AnomalyRules
{
    public const string LargePayment = "LARGE_PAYMENT";
    public const string DuplicateInvoice = "DUPLICATE_INVOICE";
    public const string NearApprovalLimit = "NEAR_APPROVAL_LIMIT";
    public const string SplitRequests = "SPLIT_REQUESTS";

    public static readonly IReadOnlyList<AnomalyRuleInfo> All = new[]
    {
        new AnomalyRuleInfo(LargePayment, "Unusually large payment", "A payment far above the supplier's average earlier payment.", "Payment"),
        new AnomalyRuleInfo(DuplicateInvoice, "Possible duplicate invoice", "Same supplier and same total as another invoice within a short time.", "SupplierInvoice"),
        new AnomalyRuleInfo(NearApprovalLimit, "Just below an approval limit", "A purchase request priced just under an approval limit, which skips the next approval level.", "PurchaseRequest"),
        new AnomalyRuleInfo(SplitRequests, "Possible split request", "Several requests by one person for one department in a short time that together pass the first approval limit.", "PurchaseRequest"),
    };

    /// <summary>
    /// Finds a rule by its code, ignoring case.
    /// </summary>
    /// <param name="code">The rule code.</param>
    /// <returns>The rule, or <c>null</c>.</returns>
    public static AnomalyRuleInfo? Find(string code) => All.FirstOrDefault(r => r.Code.Equals(code, StringComparison.OrdinalIgnoreCase));
}

/// <summary>Describes one anomaly rule.</summary>
public sealed record AnomalyRuleInfo(string Code, string Title, string Description, string SourceType);

/// <summary>The review statuses of an anomaly alert.</summary>
public static class AnomalyStatuses
{
    public const string Open = "Open";
    public const string Confirmed = "Confirmed";
    public const string Dismissed = "Dismissed";
}

/// <summary>One raised alert: the rule, the record it is about and its review state.</summary>
public sealed record AnomalyAlert(
    string RuleCode, string Severity, string Title, string Detail, string SourceType, int SourceId, decimal Amount,
    DateTime OccurredAt, int ActorId, string? ActorName, string Status, string? ReviewNote, int? ReviewedBy, DateTime? ReviewedAt);

/// <summary>The alerts that match a request, with the count per review status and the rules that exist.</summary>
public sealed record AnomalyList(int OpenCount, int ConfirmedCount, int DismissedCount, IReadOnlyList<AnomalyAlert> Items, IReadOnlyList<AnomalyRuleInfo> Rules);

/// <summary>A reviewer decision on one alert.</summary>
public sealed record ReviewAnomalyRequest(string RuleCode, string SourceType, int SourceId, string Decision, string? Note);

/// <summary>The overrun risk of one budget.</summary>
public sealed record BudgetRiskItem(
    int DepartmentId, string DepartmentName, decimal Approved, decimal Committed, decimal Spent, decimal Available,
    decimal UsedPercent, decimal? ProjectedPercent, string Level, string Message);

/// <summary>The budget-overrun risk for a period.</summary>
public sealed record BudgetRiskResult(string CurrencyCode, int? FinancialPeriodId, string? PeriodName, decimal? ElapsedPercent, IReadOnlyList<BudgetRiskItem> Items, string Method);

/// <summary>The expected cash balance on one future day.</summary>
public sealed record CashForecastPoint(int Day, DateOnly Date, decimal ExpectedBalance);

/// <summary>The cash forecast of one currency.</summary>
public sealed record CashForecastCurrency(
    string CurrencyCode, decimal CurrentBalance, decimal AvgDailyInflow, decimal AvgDailyOutflow, decimal PayablesDue,
    decimal ExpectedBalance, decimal BalanceAfterDuePayables, string Level, string Message, IReadOnlyList<CashForecastPoint> Points);

/// <summary>The cash forecast for all currencies, with the method used and the horizon.</summary>
public sealed record CashForecastResult(int HorizonDays, int LookbackDays, IReadOnlyList<CashForecastCurrency> Currencies, string Method);
