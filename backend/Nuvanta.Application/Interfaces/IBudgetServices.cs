using Nuvanta.Application.DTOs;
using Nuvanta.Application.Services;
using System;
using System.Collections.Generic;
using System.Text;

namespace Nuvanta.Application.Interfaces
{
    public interface IBudgetServices
    {
        Task<PagedResult<BudgetDtos>> GetBudgetsByCompanyAsync(int companyId, int? financialPeriodId , string? status, int? departmentId , int page, int pageSize, CancellationToken ct = default);
        Task<BudgetDetailDto?> GetBudgetDetailsAsync(int budgetId, CancellationToken ct = default);
        Task<IReadOnlyList<FinancialPeriodDto>> GetPeriodsAsync(CancellationToken ct = default);
        Task<bool> PeriodExistsAsync(int companyId, int financialPeriodId, CancellationToken ct = default);
        Task<BudgetDtos> CreateAsync(CreatedBudgetDto dto, CancellationToken ct = default);
        Task<GenericResult<BudgetDtos>> UpdateAsync(int id, UpdateBudgetDto dto, CancellationToken ct = default);
        Task<GenericResult<BudgetDetailDto>> UpsertAllocationsAsync(int id, UpsertAllocationsDto dto, CancellationToken ct = default);
        Task<GenericResult<BudgetDtos>> SubmitAsync(int id, CancellationToken ct);
        Task<GenericResult<BudgetDtos>> ApproveAsync(int id, ApproveBudgetDto dto, CancellationToken ct = default);
        Task<GenericResult<BudgetDtos>> RejectAsync(int id, RejectBudgetDto dto, CancellationToken ct = default);
        Task<GenericResult<BudgetDtos>> CancelAsync(int id, CancellationToken ct = default);
        Task<BudgetSummaryDto?> GetSummaryAsync(int id, CancellationToken ct = default);
        Task<DepartmentBudgetSummaryDto?> GetDepartmentSummaryAsync(int departmentId, CancellationToken ct = default);
    }
}
