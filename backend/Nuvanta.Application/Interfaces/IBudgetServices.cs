using Nuvanta.Application.DTOs;
using Nuvanta.Application.Services;
using System;
using System.Collections.Generic;
using System.Text;

namespace Nuvanta.Application.Interfaces
{
    /// <summary>Budgets and their allocations: creation, the approval workflow and summaries. Allocations never exceed their budget.</summary>
    public interface IBudgetServices
    {
        /// <summary>
        /// Lists the budgets the current user may see, with optional period, status and department filters.
        /// </summary>
        /// <returns>One page of budgets.</returns>
        Task<PagedResult<BudgetDtos>> GetBudgetsByCompanyAsync(int companyId, int? financialPeriodId , string? status, int? departmentId , int page, int pageSize, CancellationToken ct = default);
        /// <summary>
        /// Gets a budget with its allocations.
        /// </summary>
        /// <returns>The budget, or <c>null</c> if it is not visible.</returns>
        Task<BudgetDetailDto?> GetBudgetDetailsAsync(int budgetId, CancellationToken ct = default);
        /// <summary>
        /// Lists the financial periods of the company.
        /// </summary>
        /// <returns>The periods.</returns>
        Task<IReadOnlyList<FinancialPeriodDto>> GetPeriodsAsync(CancellationToken ct = default);
        /// <summary>
        /// Checks that a financial period exists in the company.
        /// </summary>
        /// <returns><c>true</c> when it exists.</returns>
        Task<bool> PeriodExistsAsync(int companyId, int financialPeriodId, CancellationToken ct = default);
        /// <summary>
        /// Creates a budget in draft status.
        /// </summary>
        /// <returns>The created budget.</returns>
        Task<BudgetDtos> CreateAsync(CreatedBudgetDto dto, CancellationToken ct = default);
        /// <summary>
        /// Changes the header of a draft budget.
        /// </summary>
        /// <returns>The updated budget or a failure.</returns>
        Task<GenericResult<BudgetDtos>> UpdateAsync(int id, UpdateBudgetDto dto, CancellationToken ct = default);
        /// <summary>
        /// Replaces the allocations of a draft budget. The total must not exceed the budget amount.
        /// </summary>
        /// <returns>The budget with its allocations or a failure.</returns>
        Task<GenericResult<BudgetDetailDto>> UpsertAllocationsAsync(int id, UpsertAllocationsDto dto, CancellationToken ct = default);
        /// <summary>
        /// Sends a draft budget for approval.
        /// </summary>
        /// <returns>The updated budget or a failure.</returns>
        Task<GenericResult<BudgetDtos>> SubmitAsync(int id, CancellationToken ct);
        /// <summary>
        /// Approves a submitted budget. The creator can never approve their own budget (<c>MAKER_CANNOT_APPROVE</c>).
        /// </summary>
        /// <returns>The updated budget or a failure.</returns>
        Task<GenericResult<BudgetDtos>> ApproveAsync(int id, ApproveBudgetDto dto, CancellationToken ct = default);
        /// <summary>
        /// Rejects a submitted budget with a reason.
        /// </summary>
        /// <returns>The updated budget or a failure.</returns>
        Task<GenericResult<BudgetDtos>> RejectAsync(int id, RejectBudgetDto dto, CancellationToken ct = default);
        /// <summary>
        /// Cancels a budget that is not yet approved.
        /// </summary>
        /// <returns>The updated budget or a failure.</returns>
        Task<GenericResult<BudgetDtos>> CancelAsync(int id, CancellationToken ct = default);
        /// <summary>
        /// Gets allocated, committed, spent and available amounts of a budget.
        /// </summary>
        /// <returns>The summary, or <c>null</c> if it is not visible.</returns>
        Task<BudgetSummaryDto?> GetSummaryAsync(int id, CancellationToken ct = default);
        /// <summary>
        /// Gets the budget position of one department.
        /// </summary>
        /// <returns>The summary, or <c>null</c>.</returns>
        Task<DepartmentBudgetSummaryDto?> GetDepartmentSummaryAsync(int departmentId, CancellationToken ct = default);
    }
}
