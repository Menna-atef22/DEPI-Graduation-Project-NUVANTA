using Nuvanta.Application.Services;

namespace Nuvanta.Application.Insights;

public interface IInsightsService
{
    /// <param name="status">Open (default), Confirmed, Dismissed or All.</param>
    Task<GenericResult<AnomalyList>> GetAnomaliesAsync(string? status, CancellationToken ct = default);
    Task<GenericResult<AnomalyAlert>> ReviewAsync(ReviewAnomalyRequest request, CancellationToken ct = default);
    Task<BudgetRiskResult> GetBudgetRiskAsync(int? financialPeriodId, CancellationToken ct = default);
    Task<GenericResult<CashForecastResult>> GetCashForecastAsync(int horizonDays, CancellationToken ct = default);
}
