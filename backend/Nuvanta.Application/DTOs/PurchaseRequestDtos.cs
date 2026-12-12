using System;
using System.Collections.Generic;
using System.Text;

namespace Nuvanta.Application.DTOs
{
    

    /// <summary>A purchase request as shown in lists.</summary>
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

    /// <summary>One requested line of a purchase request.</summary>
    public record PurchaseRequestItemDto(
    int RequestItemID,
    int? ItemID,
    string ItemDescription,
    decimal Quantity,
    decimal EstimatedUnitPrice,
    decimal LineTotal);

    /// <summary>One step of the approval chain of a request, with its decision.</summary>
    public record ApprovalStepDto(
    int ApprovalStepID,
    int StepNumber,
    int? AssignedTo,
    int? RequiredRoleID,
    bool IsRequired,
    string Status,
    DateTime? DecisionDate);

    /// <summary>One decision recorded on an approval step.</summary>
    public record ApprovalActionDto(
    int ApprovalActionID,
    int ApprovalStepID,
    int ActionBy,
    string ActionType,
    DateTime? ActionDate,
    string? Comments);

    /// <summary>A purchase request with its lines and approval steps.</summary>
    public record PurchaseRequestDetailDto(
    PurchaseRequestDtos Request,
    IReadOnlyList<PurchaseRequestItemDto> Items,
    IReadOnlyList<ApprovalStepDto> Steps,
    IReadOnlyList<ApprovalActionDto> History);

    /// <summary>One requested line in a request to create or change a purchase request.</summary>
    public record PurchaseRequestItemInputDto(
    int? ItemID,
    string ItemDescription,
    decimal Quantity,
    decimal EstimatedUnitPrice);

    /// <summary>The data needed to create a purchase request.</summary>
    public record CreatePurchaseRequestDto(
    [property: System.Text.Json.Serialization.JsonIgnore] int CompanyID,
    [property: System.Text.Json.Serialization.JsonIgnore] int RequestedBy,
    int DepartmentID,
    int BudgetID,
    int? CostCenterID,
    string Justification,
    IReadOnlyList<PurchaseRequestItemInputDto> Items);

    /// <summary>The data that can be changed on a draft purchase request.</summary>
    public record UpdatePurchaseRequestDto(
    [property: System.Text.Json.Serialization.JsonIgnore] int UserID,
    int DepartmentID,
    int BudgetID,
    int? CostCenterID,
    string Justification,
    IReadOnlyList<PurchaseRequestItemInputDto> Items);

    /// <summary>A submission of a purchase request. The user id is filled from the token.</summary>
    public record SubmitPurchaseRequestDto([property: System.Text.Json.Serialization.JsonIgnore] int UserID);

    /// <summary>A cancellation of a purchase request. The user id is filled from the token.</summary>
    public record CancelPurchaseRequestDto([property: System.Text.Json.Serialization.JsonIgnore] int UserID);

    /// <summary>An approval of the current step. The user id is filled from the token.</summary>
    public record ApprovePurchaseRequestDto([property: System.Text.Json.Serialization.JsonIgnore] int UserID, string? Comments);

    /// <summary>A rejection of a request with its reason. The user id is filled from the token.</summary>
    public record RejectPurchaseRequestDto([property: System.Text.Json.Serialization.JsonIgnore] int UserID, string Reason);

    /// <summary>A return of a request to its requester with the reason. The user id is filled from the token.</summary>
    public record ReturnPurchaseRequestDto([property: System.Text.Json.Serialization.JsonIgnore] int UserID, string Reason);
    /// <summary>A request that waits for the current user to decide.</summary>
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

