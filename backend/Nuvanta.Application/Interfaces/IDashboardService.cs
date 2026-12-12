using Nuvanta.Application.DTOs;
using System;
using System.Collections.Generic;
using System.Text;

namespace Nuvanta.Application.Interfaces
{
    /// <summary>Figures for the role dashboards.</summary>
    public interface IDashboardService
    {
        /// <summary>
        /// Gets the overview cards: counts and totals for the company or for one user.
        /// </summary>
        /// <returns>The overview, or <c>null</c> if the company is not found.</returns>
        Task<DashboardOverviewDto?> GetOverViewAsync(int companyId, int? userId, CancellationToken ct = default);
        /// <summary>
        /// Gets the budget figures for a period.
        /// </summary>
        /// <returns>The budget dashboard data.</returns>
        Task<DashboardBudgetDto?> GetBudgetAsync(int companyId, int? financialPeriodId, CancellationToken ct = default);
        /// <summary>
        /// Gets cash inflow and outflow between two dates.
        /// </summary>
        /// <returns>The cash-flow data.</returns>
        Task<DashboardCashFlowDto?> GetCashFollowAsync(int companyId, DateTime fromDate, DateTime toDate, CancellationToken ct = default);
    }
}
