using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Nuvanta.API.Authorization;
using Nuvanta.Application.DTOs;
using Nuvanta.Application.Interfaces;

namespace Nuvanta.API.Controllers
{
    [Route("api/v1/dashboard")]
    public class DashboardController : ApiControllerBase
    {
        private readonly IDashboardService _dashboard;

        public DashboardController(IDashboardService dashboard)=> _dashboard = dashboard;

        [HttpGet("overview")]
        public async Task<ActionResult<DashboardOverviewDto>> GetOverview(
            CancellationToken ct)
        {
            var overview = await _dashboard.GetOverViewAsync(CurrentCompanyId, CurrentUserId, ct);
            return overview is null ? NotFound() : Ok(overview);
        }

        [HasPermission("Budget.View")]
        [HttpGet("budget")]
        public async Task<ActionResult<DashboardBudgetDto>> GetBudget(
            [FromQuery] int? financialPeriodId, CancellationToken ct)
        {
            var budget = await _dashboard.GetBudgetAsync(CurrentCompanyId, financialPeriodId, ct);
            return budget is null ? NotFound() : Ok(budget);
        }

        [HasPermission("Cash.View")]
        [HttpGet("cash-flow")]
        public async Task<ActionResult<DashboardCashFlowDto>> GetCashFlow(
            [FromQuery] DateTime? fromDate, [FromQuery] DateTime? toDate, CancellationToken ct)
        {
            var to = toDate ?? DateTime.UtcNow.Date;
            var from = fromDate ?? to.AddDays(-30);

            if (from > to)
                return BadRequest("fromDate must be before or equal to toDate.");

            var cashFlow = await _dashboard.GetCashFollowAsync(CurrentCompanyId, from, to, ct);
            return cashFlow is null ? NotFound() : Ok(cashFlow);
        }
    }
}
