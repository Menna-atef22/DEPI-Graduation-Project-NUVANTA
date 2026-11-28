using System;
using System.Collections.Generic;
using System.Text;

namespace Nuvanta.Application.DTOs
{
    public record StatusCountDto(string Status, int Count);
    public record DashboardOverviewDto(
    int CompanyId,
    IReadOnlyList<StatusCountDto> PurchaseRequests,
    IReadOnlyList<StatusCountDto> PurchaseOrders,
    int UnpaidInvoicesCount,
    decimal UnpaidInvoicesAmount,
    decimal PaymentsCompletedAmount,
    int LowStockItems,
    int? MyPendingApprovals);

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
    public record CashAccountFlowDto(
    int CashAccountID,
    string AccountName,
    string CurrencyCode,
    decimal OpeningBalance,
    decimal Inflow,
    decimal Outflow,
    decimal CurrentBalance);
    public record DashboardCashFlowDto(
    int CompanyId,
    DateTime FromDate,
    DateTime ToDate,
    decimal TotalInflow,
    decimal TotalOutflow,
    decimal NetCashFlow,
    decimal TotalBalance,
    IReadOnlyList<CashAccountFlowDto> Accounts);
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
