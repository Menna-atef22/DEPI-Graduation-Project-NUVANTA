using Microsoft.AspNetCore.Mvc;
using Nuvanta.API.Authorization;
using Nuvanta.Application.Insights;

namespace Nuvanta.API.Controllers;

/// <summary>Rule-based insights: anomaly alerts (and their review), budget risk and a cash-flow forecast.</summary>
[Route("api/v1/insights")]
public class InsightsController : ApiControllerBase
{
    private readonly IInsightsService _insights;
    /// <summary>Creates the controller with the services it uses.</summary>
    public InsightsController(IInsightsService insights) => _insights = insights;

    /// <summary>Alerts raised by the rules. <c>status</c>: Open (default), Confirmed, Dismissed or All.</summary>
    [HasPermission("AI.View")]
    [HttpGet("anomalies")]
    public async Task<IActionResult> Anomalies([FromQuery] string? status, CancellationToken ct)
    {
        var result = await _insights.GetAnomaliesAsync(status, ct);
        return result.IsSuccess ? Ok(result.Value) : ToError(result.ErrorCode!, result.Error!);
    }

    /// <summary>Confirm or dismiss an alert. Nobody can review an alert about a transaction they made themselves.</summary>
    [HasPermission("AI.Review")]
    [HttpPost("anomalies/review")]
    public async Task<IActionResult> Review([FromBody] ReviewAnomalyRequest request, CancellationToken ct)
    {
        var result = await _insights.ReviewAsync(request, ct);
        return result.IsSuccess ? Ok(result.Value) : ToError(result.ErrorCode!, result.Error!);
    }

    /// <summary>Departments ranked by how likely they are to run out of budget.</summary>
    [HasPermission("AI.View")]
    [HttpGet("budget-risk")]
    public async Task<IActionResult> BudgetRisk([FromQuery] int? financialPeriodId, CancellationToken ct)
        => Ok(await _insights.GetBudgetRiskAsync(financialPeriodId, ct));

    /// <summary>Cash trend per currency over the next <c>horizonDays</c> (7–90).</summary>
    [HasPermission("AI.View")]
    [HttpGet("cash-forecast")]
    public async Task<IActionResult> CashForecast([FromQuery] int horizonDays = 30, CancellationToken ct = default)
    {
        var result = await _insights.GetCashForecastAsync(horizonDays, ct);
        return result.IsSuccess ? Ok(result.Value) : ToError(result.ErrorCode!, result.Error!);
    }
}
