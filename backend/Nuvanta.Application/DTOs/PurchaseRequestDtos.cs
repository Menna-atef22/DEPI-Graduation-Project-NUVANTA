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

    public record PurchaseRequestDtos(
    int PurchaseRequestID,
    int CompanyID,
    int RequestedBy,
    int DepartmentID,
    int BudgetID,
    int? CostCenterID,
    DateTime RequestDate,
    DateTime? SubmittedAt,
    DateTime? ApprovedAt,
    string Status,
    string Justification,
    decimal ExpectedTotalAmount);

    public record PurchaseRequestItemDto(
    int RequestItemID,
    int? ItemID,
    string ItemDescription,
    decimal Quantity,
    decimal EstimatedUnitPrice,
    decimal LineTotal);

    public record ApprovalStepDto(
    int ApprovalStepID,
    int StepNumber,
    int? AssignedTo,
    int? RequiredRoleID,
    bool IsRequired,
    string Status,
    DateTime? DecisionDate);

    public record ApprovalActionDto(
    int ApprovalActionID,
    int ApprovalStepID,
    int ActionBy,
    string ActionType,
    DateTime? ActionDate,
    string? Comments);

    public record PurchaseRequestDetailDto(
    PurchaseRequestDtos Request,
    IReadOnlyList<PurchaseRequestItemDto> Items,
    IReadOnlyList<ApprovalStepDto> Steps,
    IReadOnlyList<ApprovalActionDto> History);

    public record PurchaseRequestItemInputDto(
    int? ItemID,
    string ItemDescription,
    decimal Quantity,
    decimal EstimatedUnitPrice);

    public record CreatePurchaseRequestDto(
    int CompanyID,
    int RequestedBy,
    int DepartmentID,
    int BudgetID,
    int? CostCenterID,
    string Justification,
    IReadOnlyList<PurchaseRequestItemInputDto> Items);

    public record UpdatePurchaseRequestDto(
    int UserID,
    int DepartmentID,
    int BudgetID,
    int? CostCenterID,
    string Justification,
    IReadOnlyList<PurchaseRequestItemInputDto> Items);

    public record SubmitPurchaseRequestDto(int UserID);

    public record ApprovePurchaseRequestDto(int UserID, string? Comments);

    public record RejectPurchaseRequestDto(int UserID, string Reason);

    public record ReturnPurchaseRequestDto(int UserID, string Reason);
    public record ApprovalInboxItemDto(
    int ApprovalStepID,
    int ApprovalRequestID,
    int PurchaseRequestID,
    int StepNumber,
    int RequestedBy,
    int DepartmentID,
    string Justification,
    decimal TotalAmount,
    DateTime? SubmittedAt);
}

