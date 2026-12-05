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
        DateTime? CreateDate,
        decimal OpeningCash = 0m);

    public record BudgetAllocationDto(
        int AllocationId,
        int BudgetId,
        int? DepartmentId,
        int? CostCenterId,
        int? CategoryId,
        decimal AllocatedAmount,
        decimal CommittedAmount,
        decimal SpentAmount,
        decimal AvailableAmount);

    public record BudgetDetailDto(
        BudgetDtos Budget,
        IReadOnlyList<BudgetAllocationDto> Allocations,
        decimal TotalAllocated);

    public record CreatedBudgetDto(
        [property: System.Text.Json.Serialization.JsonIgnore] int CompanyID,
        int FinancialPeriodID,
        string BudgetName,
        decimal TotalAmount,
        string CurrencyCode,
        [property: System.Text.Json.Serialization.JsonIgnore] int CreatedBy,
        decimal OpeningCash = 0m);

    public record UpdateBudgetDto(string BudgetName, decimal TotalAmount, string CurrencyCode, decimal? OpeningCash = null);

    public record AllocationItemDto(int? AllocationId, int? DepartmentId, int? CostCenterId, int? CategoryId, decimal AllocatedAmount);

    public record UpsertAllocationsDto(IReadOnlyList<AllocationItemDto> Allocations);

    public record ApproveBudgetDto([property: System.Text.Json.Serialization.JsonIgnore] int UserId);

    public record RejectBudgetDto([property: System.Text.Json.Serialization.JsonIgnore] int UserId, string Reson);

    public record FinancialPeriodDto(int FinancialPeriodID, string PeriodName, DateOnly StartDate, DateOnly EndDate, string Status);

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
