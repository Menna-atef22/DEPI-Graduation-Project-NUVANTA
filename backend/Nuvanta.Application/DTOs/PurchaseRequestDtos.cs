using System;
using System.Collections.Generic;
using System.Text;

namespace Nuvanta.Application.DTOs
{
    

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
    [property: System.Text.Json.Serialization.JsonIgnore] int CompanyID,
    [property: System.Text.Json.Serialization.JsonIgnore] int RequestedBy,
    int DepartmentID,
    int BudgetID,
    int? CostCenterID,
    string Justification,
    IReadOnlyList<PurchaseRequestItemInputDto> Items);

    public record UpdatePurchaseRequestDto(
    [property: System.Text.Json.Serialization.JsonIgnore] int UserID,
    int DepartmentID,
    int BudgetID,
    int? CostCenterID,
    string Justification,
    IReadOnlyList<PurchaseRequestItemInputDto> Items);

    public record SubmitPurchaseRequestDto([property: System.Text.Json.Serialization.JsonIgnore] int UserID);

    public record CancelPurchaseRequestDto([property: System.Text.Json.Serialization.JsonIgnore] int UserID);

    public record ApprovePurchaseRequestDto([property: System.Text.Json.Serialization.JsonIgnore] int UserID, string? Comments);

    public record RejectPurchaseRequestDto([property: System.Text.Json.Serialization.JsonIgnore] int UserID, string Reason);

    public record ReturnPurchaseRequestDto([property: System.Text.Json.Serialization.JsonIgnore] int UserID, string Reason);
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

