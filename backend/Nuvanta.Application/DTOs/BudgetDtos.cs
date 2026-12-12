using System;
using System.Collections.Generic;
using System.Text;

namespace Nuvanta.Application.DTOs
{
    /// <summary>One page of a list, with the total number of rows so a client can build a pager.</summary>
    public record PagedResult<T>(
        int Page,
        int PageSize,
        int TotalCount,
        IReadOnlyList<T> Items);

    /// <summary>A budget as shown in lists.</summary>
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

    /// <summary>One allocation of a budget to a department, cost center and category, with its committed and spent amounts.</summary>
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

    /// <summary>A budget together with its allocations.</summary>
    public record BudgetDetailDto(
        BudgetDtos Budget,
        IReadOnlyList<BudgetAllocationDto> Allocations,
        decimal TotalAllocated);

    /// <summary>The data needed to create a budget.</summary>
    public record CreatedBudgetDto(
        [property: System.Text.Json.Serialization.JsonIgnore] int CompanyID,
        int FinancialPeriodID,
        string BudgetName,
        decimal TotalAmount,
        string CurrencyCode,
        [property: System.Text.Json.Serialization.JsonIgnore] int CreatedBy,
        decimal OpeningCash = 0m);

    /// <summary>The data that can be changed on a draft budget.</summary>
    public record UpdateBudgetDto(string BudgetName, decimal TotalAmount, string CurrencyCode, decimal? OpeningCash = null);

    /// <summary>One allocation line in a request to replace the allocations of a budget.</summary>
    public record AllocationItemDto(int? AllocationId, int? DepartmentId, int? CostCenterId, int? CategoryId, decimal AllocatedAmount);

    /// <summary>A request to replace the allocations of a draft budget.</summary>
    public record UpsertAllocationsDto(IReadOnlyList<AllocationItemDto> Allocations);

    /// <summary>An approval of a budget. The user id is filled from the token, never from the request body.</summary>
    public record ApproveBudgetDto([property: System.Text.Json.Serialization.JsonIgnore] int UserId);

    /// <summary>A rejection of a budget with its reason. The user id is filled from the token.</summary>
    public record RejectBudgetDto([property: System.Text.Json.Serialization.JsonIgnore] int UserId, string Reson);

    /// <summary>A financial period of the company.</summary>
    public record FinancialPeriodDto(int FinancialPeriodID, string PeriodName, DateOnly StartDate, DateOnly EndDate, string Status);

    /// <summary>The totals of a budget: allocated, committed, spent and available.</summary>
    public record BudgetSummaryDto(
        int BudgetId,
        string Currency,
        decimal ApprovedAmount,
        decimal PlannedAmount,
        decimal CommittedAmount,
        decimal SpentAmount,
        decimal AvailableAmount
        );

    /// <summary>The budget position of one department.</summary>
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
