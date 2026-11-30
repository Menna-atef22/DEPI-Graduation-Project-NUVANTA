using System;
using System.Collections.Generic;
using System.Text;

namespace Nuvanta.Application.DTOs
{
    public record PagedResult<T>(
        int Page,
        int PageSize,
        int TotalCount,
        IReadOnlyList<T> Items);

    public record BudgetDtos(
        int BudgetID,
        int CompanyID,
        int FinancialPeriodID,
        string BudgetName,
        decimal TotalAmount,
        string CurrencyCode,
        string Status,
        int CreateBy,
        int? ApprovedBy,
        DateTime? ApprovedAt,
        DateTime? CreateDate);

    public record BudgetAllocationDto(
        int AllocationId,
        int BudgetId,
        int? DepartmentId,
        int? CostCenterId,
        int? CategoryId,
        decimal AllocatedAmount);

    public record BudgetDetailDto(
        BudgetDtos Budget,
        IReadOnlyList<BudgetAllocationDto> Allocations,
        decimal TotalAllocated);

    public record CreatedBudgetDto(
        int CompanyID,
        int FinancialPeriodID,
        string BudgetName,
        decimal TotalAmount,
        string CurrencyCode,
        int CreatedBy);

    public record UpdateBudgetDto(string BudgetName, decimal TotalAmount, string CurrencyCode);

    public record AllocationItemDto(int? AllocationId, int? DepartmentId, int? CostCenterId, int? CategoryId, decimal AllocatedAmount);

    public record UpsertAllocationsDto(IReadOnlyList<AllocationItemDto> Allocations);

    public record ApproveBudgetDto(int UserId);

    public record RejectBudgetDto(int UserId, string Reson);

    public record BudgetSummaryDto(
        int BudgetId,
        string Currency,
        decimal ApprovedAmount,
        decimal PlannedAmount,
        decimal CommittedAmount,
        decimal SpentAmount,
        decimal AvailableAmount
        );

    public record DepartmentBudgetSummaryDto(
        int DepartmentId,
        string DepartmentName,
        decimal ApproverdAmount,
        decimal PlannedAmount,
        decimal CommitedAmount,
        decimal SpentAmount,
        decimal AvailableAmount
        );

}
