using Nuvanta.Application.DTOs;
using System;
using System.Collections.Generic;
using System.Text;

namespace Nuvanta.Application.Interfaces
{
    public interface IDashboardService
    {
        Task<DashboardOverviewDto?> GetOverViewAsync(int companyId, int? userId, CancellationToken ct = default);
        Task<DashboardBudgetDto?> GetBudgetAsync(int companyId, int? financialPeriodId, CancellationToken ct = default);
        Task<DashboardCashFlowDto?> GetCashFollowAsync(int companyId, DateTime fromDate, DateTime toDate, CancellationToken ct = default);
    }
}
