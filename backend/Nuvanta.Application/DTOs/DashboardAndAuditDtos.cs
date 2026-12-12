using System;
using System.Collections.Generic;
using System.Text;

namespace Nuvanta.Application.DTOs
{
    /// <summary>A status and how many records have it.</summary>
    public record StatusCountDto(string Status, int Count);
    /// <summary>The overview cards of the dashboard.</summary>
    public record DashboardOverviewDto(
    int CompanyId,
    IReadOnlyList<StatusCountDto> PurchaseRequests,
    IReadOnlyList<StatusCountDto> PurchaseOrders,
    int UnpaidInvoicesCount,
    decimal UnpaidInvoicesAmount,
    decimal PaymentsCompletedAmount,
    int LowStockItems,
    int? MyPendingApprovals);

    /// <summary>The budget figures of the dashboard for one period.</summary>
    public record DashboardBudgetDto(
    int CompanyId,
    string CurrencyCode,
    int BudgetsCount,
    decimal ApprovedAmount,
    decimal PlannedAmount,
    decimal CommittedAmount,
    decimal SpentAmount,
    decimal AvailableAmount,
    IReadOnlyList<DepartmentBudgetSummaryDto> Departments);
    /// <summary>The cash inflow and outflow of one cash account.</summary>
    public record CashAccountFlowDto(
    int CashAccountID,
    string AccountName,
    string CurrencyCode,
    decimal OpeningBalance,
    decimal Inflow,
    decimal Outflow,
    decimal CurrentBalance);
    /// <summary>The cash-flow figures of the dashboard between two dates.</summary>
    public record DashboardCashFlowDto(
    int CompanyId,
    DateTime FromDate,
    DateTime ToDate,
    decimal TotalInflow,
    decimal TotalOutflow,
    decimal NetCashFlow,
    decimal TotalBalance,
    IReadOnlyList<CashAccountFlowDto> Accounts);
    /// <summary>One audit log entry as shown to an auditor.</summary>
    public record AuditLogDto(
    int AuditLogID,
    int CompanyID,
    int? UserID,
    string ActionType,
    string EntityType,
    int? EntityID,
    string? OldValues,
    string? NewValues,
    string? IPAddress,
    string? CorrelationID,
    DateTime? CreatedAt);
}
