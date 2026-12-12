using Nuvanta.Application.Services;

namespace Nuvanta.Application.Insights;

/// <summary>Rule-based insights over the company data: anomaly alerts, budget-overrun risk and a cash forecast. No external AI service is called; every result states the rule that produced it.</summary>
public interface IInsightsService
{
    /// <summary>Lists the anomaly alerts, optionally filtered by review status.</summary>
    /// <param name="status">Open (default), Confirmed, Dismissed or All.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The alerts with counts per status.</returns>
    Task<GenericResult<AnomalyList>> GetAnomaliesAsync(string? status, CancellationToken ct = default);
    /// <summary>
    /// Records a reviewer decision (confirm or dismiss) on an alert so it is not raised again.
    /// </summary>
    /// <returns>The updated alert.</returns>
    Task<GenericResult<AnomalyAlert>> ReviewAsync(ReviewAnomalyRequest request, CancellationToken ct = default);
    /// <summary>
    /// Compares how much of each budget was spent with how much of the period has passed and flags budgets likely to run out early.
    /// </summary>
    /// <returns>The risk per budget.</returns>
    Task<BudgetRiskResult> GetBudgetRiskAsync(int? financialPeriodId, CancellationToken ct = default);
    /// <summary>
    /// Projects the cash balance for the coming days from the recent average daily movement (a simple linear baseline).
    /// </summary>
    /// <returns>The forecast per currency.</returns>
    Task<GenericResult<CashForecastResult>> GetCashForecastAsync(int horizonDays, CancellationToken ct = default);
}
