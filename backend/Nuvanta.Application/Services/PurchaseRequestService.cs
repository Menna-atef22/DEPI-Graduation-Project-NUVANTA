using Nuvanta.Application.DTOs;
using Nuvanta.Application.Interfaces;
using Nuvanta.Domain.Entities;
using Nuvanta.Domain.Interfaces;
using System;
using System.Collections.Generic;
using System.Text;

namespace Nuvanta.Application.Services
{
    /// <summary>Purchase requests, the approval chain and the budget commitment.</summary>
    public class PurchaseRequestService : IPurchaseRequestService
    {
        private const string Draft = "Draft";
        private const string Returned = "Returned";
        private const string BudgetApproved = "Approved";
        private const string EntityType = "PurchaseRequest";
        private const string PendingApproval = "PendingApproval";
        private const string Approved = "Approved";
        private const string PendingStep = "Pending";

        private record Issue(string Code, string Message);
        private readonly IUnitOfWork _uow;
        private readonly Nuvanta.Application.Interfaces.ICurrentUserService _currentUser;
        private readonly Nuvanta.Application.Interfaces.INotificationService _notifications;

        private readonly Nuvanta.Application.Common.Security.IDataScopeService _scope;

        /// <summary>Creates the service with the dependencies it needs.</summary>
        public PurchaseRequestService(IUnitOfWork uow, Nuvanta.Application.Interfaces.ICurrentUserService currentUser, Nuvanta.Application.Interfaces.INotificationService notifications, Nuvanta.Application.Common.Security.IDataScopeService scope) { _uow = uow; _currentUser = currentUser; _notifications = notifications; _scope = scope; }

        /// <inheritdoc />
        public async Task<GenericResult<PurchaseRequestDetailDto>> CreateAsync(CreatePurchaseRequestDto dto, CancellationToken ct = default)
        {
            if (!await IsValidUserAsync(dto.RequestedBy, dto.CompanyID, ct))
                return GenericResult<PurchaseRequestDetailDto>.Failure("VALIDATION", "The requesting user is not valid for this company.");
            var problem = await ValidateAsync(dto.CompanyID, dto.DepartmentID, dto.BudgetID, dto.CostCenterID, dto.Justification, dto.Items, ct);
            if (problem is not null)
                return GenericResult<PurchaseRequestDetailDto>.Failure("VALIDATION", problem);

            var request = new PurchaseRequest
            {
                CompanyID = dto.CompanyID,
                RequestedBy = dto.RequestedBy,
                DepartmentID = dto.DepartmentID,
                BudgetID = dto.BudgetID,
                CostCenterID = dto.CostCenterID,
                RequestDate = DateTime.UtcNow,
                Status = Draft,
                Justification = dto.Justification.Trim()
            };

            await _uow.ExecuteInTransactionAsync(async () =>
            {
                await _uow.Repository<PurchaseRequest>().AddAsync(request, ct);
                await _uow.SaveChangesAsync(ct);

                foreach (var item in dto.Items)
                    await _uow.Repository<PurchaseRequestItem>().AddAsync(ToItemEntity(request.PurchaseRequestID, item), ct);

                await _uow.SaveChangesAsync(ct);
                return true;

            }, ct);
            var detail = await GetDetailAsync(request.PurchaseRequestID, ct);
            return GenericResult<PurchaseRequestDetailDto>.Success(detail!);
        }
            

        /// <inheritdoc />
        public async Task<PurchaseRequestDetailDto?> GetDetailAsync(int id, CancellationToken ct = default)
        {
            var request = await _uow.Repository<PurchaseRequest>().FirstOrDefaultAsync(r => r.PurchaseRequestID == id, ct);
            if (request is null)
                return null;
            if (!Nuvanta.Application.Common.Security.CurrentUserExtensions.IsInCompany(_currentUser, request.CompanyID)) return null;
            if (!await IsVisibleAsync(request, ct)) return null;   // outside the caller's data scope looks like a missing record

            var items = await _uow.Repository<PurchaseRequestItem>().FindAsync(i => i.PurchaseRequestID == id, ct);
            var itemDtos = items.Select(ToItemDto).ToList();

            var approvalRequests = await _uow.Repository<ApprovalRequest>()
                .FindAsync(a => a.EntityType == EntityType && a.EntityID == id, ct);
            var approvalRequestIds = approvalRequests.Select(a => a.ApprovalRequestID).ToList();


            var steps = await _uow.Repository<ApprovalStep>()
                .FindAsync(s => approvalRequestIds.Contains(s.ApprovalRequestID), ct);
            var stepIds = steps.Select(s => s.ApprovalStepID).ToList();

            var actions = await _uow.Repository<ApprovalAction>()
            .FindAsync(a => stepIds.Contains(a.ApprovalStepID), ct);

            var stepDtos = steps
                .OrderBy(s => s.StepNumber)
                .Select(s => new ApprovalStepDto(s.ApprovalStepID, s.StepNumber, s.AssignedTo, s.RequiredRoleID, s.IsRequired, s.Status, s.DecisionDate))
                .ToList();

            var actionDtos = actions
                .OrderBy(a => a.ActionDate)
                .Select(a => new ApprovalActionDto(a.ApprovalActionID, a.ApprovalStepID, a.ActionBy, a.ActionType, a.ActionDate, a.Comments))
                .ToList();

            return new PurchaseRequestDetailDto(ToDto(request, itemDtos.Sum(i => i.LineTotal)), itemDtos, stepDtos, actionDtos);
        }

        /// <inheritdoc />
        public async Task<PagedResult<PurchaseRequestDtos>> GetPagedAsync(int companyId, string? status, int? requestedBy, int? departmentId, DateTime? fromDate, DateTime? toDate, int page, int pageSize, CancellationToken ct = default)
        {
            var toExclusive = toDate?.AddDays(1);

            var requests = await _uow.Repository<PurchaseRequest>().FindAsync(
                r => r.CompanyID == companyId
                && (status == null || r.Status == status)
                && (requestedBy == null || r.RequestedBy == requestedBy)
                && (departmentId == null || r.DepartmentID == departmentId)
                && (fromDate == null || r.RequestDate >= fromDate)
                && (toExclusive == null || r.RequestDate < toExclusive), ct
                );
            requests = await ApplyScopeAsync(requests, ct);
            var pagedRequests = requests
                .OrderByDescending(r => r.RequestDate)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToList();

            var totals = await GetTotalsAsync(pagedRequests.Select(r => r.PurchaseRequestID).ToList(), ct);

            var items = pagedRequests.Select(r => ToDto(r, totals.GetValueOrDefault(r.PurchaseRequestID)))
                .ToList();
            return new PagedResult<PurchaseRequestDtos>(page, pageSize, requests.Count, items);
        }

        /// <inheritdoc />
        public async Task<GenericResult<PurchaseRequestDetailDto>> UpdateAsync(int id, UpdatePurchaseRequestDto dto, CancellationToken ct = default)
        {
            var request = await _uow.Repository<PurchaseRequest>().GetByIdAsync(id, ct);
            if (request is null)
                return GenericResult<PurchaseRequestDetailDto>.Failure("NOT_FOUND", "Purchase request not found.");
            if (!Nuvanta.Application.Common.Security.CurrentUserExtensions.IsInCompany(_currentUser, request.CompanyID)) return GenericResult<PurchaseRequestDetailDto>.Failure("NOT_FOUND", "Purchase request not found.");

            if (request.RequestedBy != dto.UserID)
                return GenericResult<PurchaseRequestDetailDto>.Failure("FORBIDDEN", "Only the requester can edit this request.");

            if (request.Status != Draft && request.Status != Returned)
                return GenericResult<PurchaseRequestDetailDto>.Failure("INVALID_STATE", "Only a Draft or Returned request can be edited.");

            var problem = await ValidateAsync(request.CompanyID, dto.DepartmentID, dto.BudgetID, dto.CostCenterID, dto.Justification, dto.Items, ct);
            if (problem is not null)
                return GenericResult<PurchaseRequestDetailDto>.Failure("VALIDATION", problem);

            request.DepartmentID = dto.DepartmentID;
            request.BudgetID = dto.BudgetID;
            request.CostCenterID = dto.CostCenterID;
            request.Justification = dto.Justification.Trim();

            // replace the items: remove the old ones, add the new ones
            var oldItems = await _uow.Repository<PurchaseRequestItem>().FindAsync(i => i.PurchaseRequestID == id, ct);
            foreach (var old in oldItems)
                _uow.Repository<PurchaseRequestItem>().Remove(old);

            foreach (var item in dto.Items)
                await _uow.Repository<PurchaseRequestItem>().AddAsync(ToItemEntity(id, item), ct);

            await _uow.SaveChangesAsync(ct);

            var detail = await GetDetailAsync(id, ct);
            return GenericResult<PurchaseRequestDetailDto>.Success(detail!);
        }

        /// <inheritdoc />
        public async Task<GenericResult<PurchaseRequestDetailDto>> SubmitAsync(int id, SubmitPurchaseRequestDto dto, CancellationToken ct = default)
        {
            var request = await _uow.Repository<PurchaseRequest>().GetByIdAsync(id, ct);
            if (request is null)
                return GenericResult<PurchaseRequestDetailDto>.Failure("NOT_FOUND", "Purchase request not found.");
            if (!Nuvanta.Application.Common.Security.CurrentUserExtensions.IsInCompany(_currentUser, request.CompanyID)) return GenericResult<PurchaseRequestDetailDto>.Failure("NOT_FOUND", "Purchase request not found.");

            if (request.RequestedBy != dto.UserID)
                return GenericResult<PurchaseRequestDetailDto>.Failure("FORBIDDEN", "Only the requester can submit this request.");

            if (request.Status != Draft && request.Status != Returned)
                return GenericResult<PurchaseRequestDetailDto>.Failure("INVALID_STATE", "Only a Draft or Returned request can be submitted.");

            var items = await _uow.Repository<PurchaseRequestItem>().FindAsync(i => i.PurchaseRequestID == id, ct);
            var total = items.Sum(i => i.Quantity * i.EstimatedUnitPrice);
            if (items.Count == 0 || total <= 0)
                return GenericResult<PurchaseRequestDetailDto>.Failure("VALIDATION", "The request needs at least one item and a total above zero.");

            var budgetIssue = await CheckBudgetAsync(request, total, ct);
            if (budgetIssue is not null)
                return GenericResult<PurchaseRequestDetailDto>.Failure(budgetIssue.Code, budgetIssue.Message);

            var rule = (await _uow.Repository<ApprovalRule>().FindAsync(
                    r => r.CompanyID == request.CompanyID
                         && r.EntityType == EntityType
                         && r.IsActive
                         && r.MinAmount <= total
                         && (r.MaxAmount == null || total <= r.MaxAmount), ct))
                .OrderBy(r => r.Priority)
                .FirstOrDefault();
            if (rule is null)
                return GenericResult<PurchaseRequestDetailDto>.Failure("VALIDATION", "No approval rule matches this request amount.");

            var chain = await BuildApprovalChainAsync(request, rule, ct);
            if (chain.Count == 0)
                return GenericResult<PurchaseRequestDetailDto>.Failure("VALIDATION",
                    "No approver could be determined for this request (the rule has no steps, or the requester has no manager).");

            var approvalRequest = new ApprovalRequest
            {
                ApprovalRuleID = rule.ApprovalRuleID,
                RequestedBy = request.RequestedBy,
                EntityType = EntityType,
                EntityID = id,
                Status = PendingStep
            };

            await _uow.ExecuteInTransactionAsync(async () =>
            {
                await _uow.Repository<ApprovalRequest>().AddAsync(approvalRequest, ct);
                await _uow.SaveChangesAsync(ct);   // now approvalRequest.ApprovalRequestID has its real value

                // every level of the chain is created up front; the lowest pending step is the current one
                foreach (var planned in chain)
                    await _uow.Repository<ApprovalStep>().AddAsync(new ApprovalStep
                    {
                        ApprovalRequestID = approvalRequest.ApprovalRequestID,
                        StepNumber = planned.StepNumber,
                        AssignedTo = planned.AssignedTo,
                        RequiredRoleID = planned.RequiredRoleId,
                        IsRequired = planned.IsRequired,
                        Status = PendingStep
                    }, ct);

                request.Status = PendingApproval;
                request.SubmittedAt = DateTime.UtcNow;
                await _uow.SaveChangesAsync(ct);
                return true;
            }, ct);

            await NotifyApproversAsync(request, chain[0].AssignedTo, chain[0].RequiredRoleId, ct);

            var detail = await GetDetailAsync(id, ct);
            return GenericResult<PurchaseRequestDetailDto>.Success(detail!);
        }

        /// <summary>
        /// The requester withdraws a request that is not finished: a Draft, Returned or PendingApproval one, or an Approved one
        /// that has no active purchase order. The budget commitment of an approved request is released exactly once, in the same
        /// save that marks the request Cancelled; an open approval is closed so nobody is asked to decide a withdrawn request.
        /// </summary>
        public async Task<GenericResult<PurchaseRequestDetailDto>> CancelAsync(int id, CancelPurchaseRequestDto dto, CancellationToken ct = default)
        {
            var request = await _uow.Repository<PurchaseRequest>().GetByIdAsync(id, ct);
            if (request is null || !Nuvanta.Application.Common.Security.CurrentUserExtensions.IsInCompany(_currentUser, request.CompanyID))
                return GenericResult<PurchaseRequestDetailDto>.Failure("NOT_FOUND", "Purchase request not found.");
            if (request.RequestedBy != dto.UserID)
                return GenericResult<PurchaseRequestDetailDto>.Failure("FORBIDDEN", "Only the requester can cancel this request.");
            if (request.Status == "Cancelled")
                return GenericResult<PurchaseRequestDetailDto>.Success((await GetDetailAsync(id, ct))!);   // idempotent
            if (request.Status is not (Draft or Returned or PendingApproval or Approved))
                return GenericResult<PurchaseRequestDetailDto>.Failure("INVALID_STATE", $"A {request.Status} request cannot be cancelled.");
            if (await _uow.Repository<PurchaseOrder>().AnyAsync(o => o.PurchaseRequestID == id && o.Status != "Cancelled", ct))
                return GenericResult<PurchaseRequestDetailDto>.Failure("INVALID_STATE", "Cancel the purchase order of this request first.");

            var now = DateTime.UtcNow;
            // tracked copies of everything this save changes
            var open = await _uow.Repository<ApprovalRequest>().FindAsync(a => a.EntityType == EntityType && a.EntityID == id && a.Status == PendingStep, ct);
            var openSteps = new List<ApprovalStep>();
            foreach (var approval in open)
            {
                var tracked = (await _uow.Repository<ApprovalRequest>().GetByIdAsync(approval.ApprovalRequestID, ct))!;
                tracked.Status = "Cancelled";
                foreach (var step in await _uow.Repository<ApprovalStep>().FindAsync(s => s.ApprovalRequestID == approval.ApprovalRequestID && s.Status == PendingStep, ct))
                {
                    var trackedStep = (await _uow.Repository<ApprovalStep>().GetByIdAsync(step.ApprovalStepID, ct))!;
                    trackedStep.Status = "Cancelled";
                    openSteps.Add(trackedStep);
                }
            }

            foreach (var reservation in await _uow.Repository<BudgetReservation>().FindAsync(r => r.PurchaseRequestID == id && r.Status == "Reserved", ct))
            {
                var tracked = (await _uow.Repository<BudgetReservation>().GetByIdAsync(reservation.ReservationID, ct))!;
                tracked.Status = "Released";
                tracked.ReleasedAt = now;
                // touching the allocation makes this save depend on its RowVersion, like reserving does
                var allocation = await _uow.Repository<BudgetAllocation>().GetByIdAsync(reservation.AllocationID, ct);
                if (allocation is not null) allocation.LastCommitmentAt = now;
            }

            request.Status = "Cancelled";
            request.UpdatedAt = now;
            await _uow.SaveChangesAsync(ct);

            return GenericResult<PurchaseRequestDetailDto>.Success((await GetDetailAsync(id, ct))!);
        }

        /// <inheritdoc />
        public Task<GenericResult<PurchaseRequestDetailDto>> ApproveAsync(int id, ApprovePurchaseRequestDto dto, CancellationToken ct = default)
                   => DecideAsync(id, dto.UserID, "Approve", dto.Comments, ct);

        /// <inheritdoc />
        public async Task<GenericResult<PurchaseRequestDetailDto>> RejectAsync(int id, RejectPurchaseRequestDto dto, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(dto.Reason))
                return GenericResult<PurchaseRequestDetailDto>.Failure("VALIDATION", "A rejection reason is required.");
            return await DecideAsync(id, dto.UserID, "Reject", dto.Reason.Trim(), ct);
        }

        /// <inheritdoc />
        public async Task<GenericResult<PurchaseRequestDetailDto>> ReturnAsync(int id, ReturnPurchaseRequestDto dto, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(dto.Reason))
                return GenericResult<PurchaseRequestDetailDto>.Failure("VALIDATION", "A reason is required when returning a request.");
            return await DecideAsync(id, dto.UserID, "Return", dto.Reason.Trim(), ct);
        }

        /// <inheritdoc />
        public async Task<PagedResult<ApprovalInboxItemDto>> GetInboxAsync(int userId, int page, int pageSize, CancellationToken ct = default)
        {
            var roleIds = (await _uow.Repository<UserRole>().FindAsync(ur => ur.UserID == userId, ct))
                .Select(ur => ur.RoleID)
                .ToList();

            var steps = await _uow.Repository<ApprovalStep>().FindAsync(
                s => s.Status == PendingStep
                     && (s.AssignedTo == userId
                         || (s.AssignedTo == null && s.RequiredRoleID != null && roleIds.Contains(s.RequiredRoleID.Value))), ct);

            var approvalRequestIds = steps.Select(s => s.ApprovalRequestID).Distinct().ToList();
            var approvalRequests = await _uow.Repository<ApprovalRequest>().FindAsync(
                a => approvalRequestIds.Contains(a.ApprovalRequestID)
                     && a.EntityType == EntityType
                     && a.Status == PendingStep
                     && a.RequestedBy != userId, ct);
            var approvalById = approvalRequests.ToDictionary(a => a.ApprovalRequestID);

            var requestIds = approvalRequests.Select(a => a.EntityID).Distinct().ToList();
            var requests = await _uow.Repository<PurchaseRequest>().FindAsync(
                r => requestIds.Contains(r.PurchaseRequestID) && r.Status == PendingApproval && r.CompanyID == _currentUser.CompanyId, ct);
            var requestById = requests.ToDictionary(r => r.PurchaseRequestID);
            var totals = await GetTotalsAsync(requestIds, ct);

            var tasks = steps
                .Where(s => approvalById.ContainsKey(s.ApprovalRequestID)
                            && requestById.ContainsKey(approvalById[s.ApprovalRequestID].EntityID))
                .Select(s =>
                {
                    var approval = approvalById[s.ApprovalRequestID];
                    var request = requestById[approval.EntityID];
                    return new ApprovalInboxItemDto(
                        s.ApprovalStepID, s.ApprovalRequestID, request.PurchaseRequestID, s.StepNumber,
                        request.RequestedBy, request.DepartmentID, request.Justification,
                        totals.GetValueOrDefault(request.PurchaseRequestID), request.SubmittedAt);
                })
                .OrderBy(t => t.SubmittedAt)
                .ToList();

            var page_items = tasks.Skip((page - 1) * pageSize).Take(pageSize).ToList();
            return new PagedResult<ApprovalInboxItemDto>(page, pageSize, tasks.Count, page_items);
        }



        //HELPER

        // ---- data scope: who may see which request ----
        // Own: my requests. Department: my department(s) too. Company / All: everything of the company.
        // Whatever the scope, a person always sees the requests they must approve or have approved, and procurement
        // (PO.Manage) sees the Approved requests of every department because those are what it turns into orders.
        private async Task<HashSet<int>> ApproverRequestIdsAsync(int userId, CancellationToken ct)
        {
            var roleIds = (await _uow.Repository<UserRole>().FindAsync(ur => ur.UserID == userId, ct)).Select(ur => ur.RoleID).ToList();
            var steps = await _uow.Repository<ApprovalStep>().FindAsync(
                s => s.AssignedTo == userId || (s.AssignedTo == null && s.RequiredRoleID != null && roleIds.Contains(s.RequiredRoleID.Value)), ct);
            var approvalIds = steps.Select(s => s.ApprovalRequestID).Distinct().ToList();
            var approvals = await _uow.Repository<ApprovalRequest>().FindAsync(a => approvalIds.Contains(a.ApprovalRequestID) && a.EntityType == EntityType, ct);
            return approvals.Select(a => a.EntityID).ToHashSet();
        }

        private static bool ProcurementSees(Nuvanta.Application.Common.Security.DataScope scope, PurchaseRequest r)
            => r.Status == "Approved" && scope.HasAnyPermission("PO.Manage");

        private async Task<bool> IsVisibleAsync(PurchaseRequest request, CancellationToken ct)
        {
            var scope = await _scope.GetAsync(ct);
            if (scope.Allows(request.RequestedBy, request.DepartmentID) || ProcurementSees(scope, request)) return true;
            return (await ApproverRequestIdsAsync(scope.UserId, ct)).Contains(request.PurchaseRequestID);
        }

        private async Task<IReadOnlyList<PurchaseRequest>> ApplyScopeAsync(IReadOnlyList<PurchaseRequest> requests, CancellationToken ct)
        {
            var scope = await _scope.GetAsync(ct);
            if (scope.SeesWholeCompany) return requests;
            var approverOf = await ApproverRequestIdsAsync(scope.UserId, ct);
            return requests.Where(r => scope.Allows(r.RequestedBy, r.DepartmentID) || ProcurementSees(scope, r) || approverOf.Contains(r.PurchaseRequestID)).ToList();
        }

        private async Task<string?> ValidateAsync(
           int companyId, int departmentId, int budgetId, int? costCenterId, string justification,
           IReadOnlyList<PurchaseRequestItemInputDto>? items, CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(justification))
                return "Justification is required.";

            if (items is null || items.Count == 0)
                return "At least one item is required.";

            foreach (var item in items)
            {
                if (string.IsNullOrWhiteSpace(item.ItemDescription))
                    return "Each item needs a description.";
                if (item.Quantity <= 0)
                    return "Each item quantity must be greater than zero.";
                if (item.EstimatedUnitPrice < 0)
                    return "Estimated unit price cannot be negative.";
                if (item.ItemID is not null &&
                    !await _uow.Repository<InventoryItem>().AnyAsync(i => i.ItemID == item.ItemID && i.CompanyID == companyId, ct))
                    return $"Item {item.ItemID} was not found in this company.";
            }

            if (!await _uow.Repository<Department>().AnyAsync(d => d.DepartmentID == departmentId && d.CompanyID == companyId, ct))
                return "Department was not found in this company.";

            var budget = await _uow.Repository<Budget>().FirstOrDefaultAsync(b => b.BudgetID == budgetId && b.CompanyID == companyId, ct);
            if (budget is null)
                return "Budget was not found in this company.";
            if (budget.Status != BudgetApproved)
                return "A purchase request can only be raised against an Approved budget.";

            if (costCenterId is not null &&
                !await _uow.Repository<CostCenter>().AnyAsync(c => c.CostCenterID == costCenterId && c.CompanyID == companyId, ct))
                return "Cost center was not found in this company.";

            return null;
        }
        private Task<bool> IsValidUserAsync(int userId, int companyId, CancellationToken ct)
        => _uow.Repository<User>().AnyAsync(u => u.UserID == userId && u.IsActive && u.CompanyID == companyId, ct);

        // total of each request = sum of (quantity x estimated price) of its items
        private async Task<Dictionary<int, decimal>> GetTotalsAsync(List<int> requestIds, CancellationToken ct)
        {
            if (requestIds.Count == 0) return new Dictionary<int, decimal>();

            var items = await _uow.Repository<PurchaseRequestItem>().FindAsync(i => requestIds.Contains(i.PurchaseRequestID), ct);
            return items
                .GroupBy(i => i.PurchaseRequestID)
                .ToDictionary(g => g.Key, g => g.Sum(i => i.Quantity * i.EstimatedUnitPrice));
        }

        private static PurchaseRequestItem ToItemEntity(int requestId, PurchaseRequestItemInputDto input) => new()
        {
            PurchaseRequestID = requestId,
            ItemID = input.ItemID,
            ItemDescription = input.ItemDescription.Trim(),
            Quantity = input.Quantity,
            EstimatedUnitPrice = input.EstimatedUnitPrice
        };

        private static PurchaseRequestItemDto ToItemDto(PurchaseRequestItem i) => new(
        i.RequestItemID, i.ItemID, i.ItemDescription, i.Quantity, i.EstimatedUnitPrice, i.Quantity * i.EstimatedUnitPrice);

        private static PurchaseRequestDtos ToDto(PurchaseRequest r, decimal total) => new(
       r.PurchaseRequestID, r.CompanyID, r.RequestedBy, r.DepartmentID, r.BudgetID, r.CostCenterID,
       r.RequestDate, r.SubmittedAt, r.ApprovedAt, r.Status, r.Justification, total);

        private async Task<GenericResult<PurchaseRequestDetailDto>> DecideAsync(
    int id, int userId, string actionType, string? comments, CancellationToken ct)
        {
            var request = await _uow.Repository<PurchaseRequest>().GetByIdAsync(id, ct);
            if (request is null)
                return GenericResult<PurchaseRequestDetailDto>.Failure("NOT_FOUND", "Purchase request not found.");
            if (!Nuvanta.Application.Common.Security.CurrentUserExtensions.IsInCompany(_currentUser, request.CompanyID)) return GenericResult<PurchaseRequestDetailDto>.Failure("NOT_FOUND", "Purchase request not found.");

            if (request.Status != PendingApproval)
                return GenericResult<PurchaseRequestDetailDto>.Failure("INVALID_STATE", "The request is not waiting for approval.");

            var openApproval = (await _uow.Repository<ApprovalRequest>().FindAsync(
                    a => a.EntityType == EntityType && a.EntityID == id && a.Status == PendingStep, ct))
                .OrderByDescending(a => a.ApprovalRequestID)
                .FirstOrDefault();
            if (openApproval is null)
                return GenericResult<PurchaseRequestDetailDto>.Failure("INVALID_STATE", "No open approval was found for this request.");

            var pendingSteps = await _uow.Repository<ApprovalStep>().FindAsync(
                s => s.ApprovalRequestID == openApproval.ApprovalRequestID && s.Status == PendingStep, ct);
            var currentStep = pendingSteps.OrderBy(s => s.StepNumber).FirstOrDefault();
            if (currentStep is null)
                return GenericResult<PurchaseRequestDetailDto>.Failure("INVALID_STATE", "This approval step is already completed.");

            // Maker-Checker: the creator can never decide on their own request
            if (userId == request.RequestedBy || userId == openApproval.RequestedBy)
                return GenericResult<PurchaseRequestDetailDto>.Failure("MAKER_CANNOT_APPROVE", "The creator of a request cannot decide on it.");

            if (!await IsValidUserAsync(userId, request.CompanyID, ct))
                return GenericResult<PurchaseRequestDetailDto>.Failure("VALIDATION", "The acting user is not valid for this company.");

            if (currentStep.AssignedTo is not null && currentStep.AssignedTo != userId)
                return GenericResult<PurchaseRequestDetailDto>.Failure("FORBIDDEN", "This step is assigned to another user.");

            if (currentStep.RequiredRoleID is not null &&
                !await _uow.Repository<UserRole>().AnyAsync(ur => ur.UserID == userId && ur.RoleID == currentStep.RequiredRoleID, ct))
                return GenericResult<PurchaseRequestDetailDto>.Failure("FORBIDDEN", "You do not hold the role required for this approval step.");

            // separation of duties across the chain: one person cannot satisfy two levels of the same approval
            var stepIds = (await _uow.Repository<ApprovalStep>().FindAsync(s => s.ApprovalRequestID == openApproval.ApprovalRequestID, ct))
                .Select(s => s.ApprovalStepID).ToList();
            if (await _uow.Repository<ApprovalAction>().AnyAsync(a => stepIds.Contains(a.ApprovalStepID) && a.ActionBy == userId && a.ActionType == "Approve", ct))
                return GenericResult<PurchaseRequestDetailDto>.Failure("FORBIDDEN", "You already approved an earlier level of this request.");

            var isApprove = actionType == "Approve";
            var hasMoreSteps = pendingSteps.Any(s => s.StepNumber > currentStep.StepNumber && s.IsRequired);
            var isFinalApproval = isApprove && !hasMoreSteps;

            // On the final approval we must be able to reserve the money
            BudgetAllocation? allocation = null;
            decimal total = 0;
            if (isFinalApproval)
            {
                // Load the allocation tracked BEFORE checking what is left: its RowVersion is what we read. If another approval
                // reserves from the same allocation before our save, our UPDATE finds a different version and we get a 409
                // instead of both approvals passing the check and overspending.
                var matched = await FindAllocationAsync(request, ct);
                if (matched is not null)
                    allocation = await _uow.Repository<BudgetAllocation>().GetByIdAsync(matched.AllocationID, ct);

                var items = await _uow.Repository<PurchaseRequestItem>().FindAsync(i => i.PurchaseRequestID == id, ct);
                total = items.Sum(i => i.Quantity * i.EstimatedUnitPrice);

                var budgetIssue = await CheckBudgetAsync(request, total, ct);
                if (budgetIssue is not null)
                    return GenericResult<PurchaseRequestDetailDto>.Failure(budgetIssue.Code, budgetIssue.Message);

            }

            var outcome = actionType switch
            {
                "Approve" => "Approved",
                "Reject" => "Rejected",
                _ => "Returned"
            };

            // tracked copies, so SaveChanges writes our changes
            var step = await _uow.Repository<ApprovalStep>().GetByIdAsync(currentStep.ApprovalStepID, ct);
            var approvalRow = await _uow.Repository<ApprovalRequest>().GetByIdAsync(openApproval.ApprovalRequestID, ct);

            step!.Status = outcome;
            step.DecisionDate = DateTime.UtcNow;

            await _uow.Repository<ApprovalAction>().AddAsync(new ApprovalAction
            {
                ApprovalStepID = step.ApprovalStepID,
                ActionBy = userId,
                ActionType = actionType,
                ActionDate = DateTime.UtcNow,
                Comments = comments
            }, ct);

            if (!(isApprove && hasMoreSteps))
            {
                approvalRow!.Status = outcome;
                request.Status = outcome;
                if (isApprove) request.ApprovedAt = DateTime.UtcNow;
            }

            if (isFinalApproval)
            {
                await _uow.Repository<BudgetReservation>().AddAsync(new BudgetReservation
                {
                    AllocationID = allocation!.AllocationID,
                    PurchaseRequestID = id,
                    ReservedAmount = total,
                    Status = "Reserved"
                }, ct);
                allocation.LastCommitmentAt = DateTime.UtcNow;   // makes this save depend on the allocation's RowVersion
            }

            await _uow.SaveChangesAsync(ct);   // ONE save: everything is written together, or nothing

            if (isApprove && hasMoreSteps)
            {
                var next = pendingSteps.Where(s => s.StepNumber > currentStep.StepNumber).OrderBy(s => s.StepNumber).First();
                await NotifyApproversAsync(request, next.AssignedTo, next.RequiredRoleID, ct);
            }
            else
                await _notifications.NotifyAsync(request.CompanyID, new[] { request.RequestedBy }, $"PurchaseRequest{outcome}",
                    $"Purchase request {outcome.ToLowerInvariant()}",
                    $"Your purchase request #{id} was {outcome.ToLowerInvariant()}." + (string.IsNullOrWhiteSpace(comments) ? "" : $" Comment: {comments}"),
                    "PurchaseRequest", id, ct);

            var detail = await GetDetailAsync(id, ct);
            return GenericResult<PurchaseRequestDetailDto>.Success(detail!);
        }

        private sealed record PlannedStep(int StepNumber, int? AssignedTo, int? RequiredRoleId, bool IsRequired);

        // Turns the matched rule into concrete steps: the requester's direct manager and/or required roles.
        private async Task<List<PlannedStep>> BuildApprovalChainAsync(PurchaseRequest request, ApprovalRule rule, CancellationToken ct)
        {
            var ruleSteps = (await _uow.Repository<ApprovalRuleStep>().FindAsync(s => s.ApprovalRuleID == rule.ApprovalRuleID, ct))
                .OrderBy(s => s.StepNumber).ToList();
            var requester = await _uow.Repository<User>().GetByIdAsync(request.RequestedBy, ct);
            var requesterRoleIds = (await _uow.Repository<UserRole>().FindAsync(ur => ur.UserID == request.RequestedBy, ct))
                .Select(ur => ur.RoleID).ToHashSet();

            var chain = new List<PlannedStep>();
            foreach (var step in ruleSteps)
            {
                if (step.StepType == "DirectManager")
                {
                    var managerId = requester?.ManagerUserID;
                    if (managerId is null || managerId == request.RequestedBy) continue;
                    if (!await IsValidUserAsync(managerId.Value, request.CompanyID, ct)) continue;
                    chain.Add(new PlannedStep(chain.Count + 1, managerId, null, step.IsRequired));
                }
                else
                {
                    // the requester can never approve their own request, so a level they hold themselves is skipped
                    if (step.RequiredRoleID is null || requesterRoleIds.Contains(step.RequiredRoleID.Value)) continue;
                    chain.Add(new PlannedStep(chain.Count + 1, null, step.RequiredRoleID, step.IsRequired));
                }
            }
            return chain;
        }

        private async Task NotifyApproversAsync(PurchaseRequest request, int? assignedTo, int? roleId, CancellationToken ct)
        {
            var approverIds = new List<int>();
            if (assignedTo is int userId) approverIds.Add(userId);
            else if (roleId is int rid)
            {
                var holders = (await _uow.Repository<UserRole>().FindAsync(ur => ur.RoleID == rid, ct)).Select(ur => ur.UserID).ToList();
                approverIds.AddRange((await _uow.Repository<User>().FindAsync(u => holders.Contains(u.UserID) && u.IsActive && u.CompanyID == request.CompanyID, ct))
                    .Select(u => u.UserID));
            }
            approverIds.Remove(request.RequestedBy);
            await _notifications.NotifyAsync(request.CompanyID, approverIds, "ApprovalRequested", "Purchase request awaiting your approval",
                $"Purchase request #{request.PurchaseRequestID} needs your decision.", "PurchaseRequest", request.PurchaseRequestID, ct);
        }

        // the allocation of the request's budget that matches its department (and cost center if given)
        private async Task<BudgetAllocation?> FindAllocationAsync(PurchaseRequest request, CancellationToken ct)
        {
            var allocations = await _uow.Repository<BudgetAllocation>()
                .FindAsync(a => a.BudgetID == request.BudgetID && a.DepartmentID == request.DepartmentID, ct);

            return allocations.FirstOrDefault(a => a.CostCenterID == request.CostCenterID)
                   ?? allocations.FirstOrDefault(a => a.CostCenterID == null)
                   ?? allocations.FirstOrDefault();
        }

        // is there enough money left in the allocation? (null = fine)
        private async Task<Issue?> CheckBudgetAsync(PurchaseRequest request, decimal total, CancellationToken ct)
        {
            var budget = await _uow.Repository<Budget>().FirstOrDefaultAsync(b => b.BudgetID == request.BudgetID, ct);
            if (budget is null || budget.Status != BudgetApproved)
                return new Issue("VALIDATION", "The budget is not Approved.");

            var allocation = await FindAllocationAsync(request, ct);
            if (allocation is null)
                return new Issue("VALIDATION", "The budget has no allocation for this department.");

            // the same figures the budget screens show: planned - committed - spent (spent above the reservation counts too)
            var figure = (await BudgetFigures.ForAllocationsAsync(_uow, new[] { allocation }, ct))[allocation.AllocationID];
            if (total > figure.Available)
                return new Issue("BUDGET_EXCEEDED",
                    $"The request amount ({total:N2}) is more than what is left in the budget allocation ({Math.Max(figure.Available, 0m):N2} of {figure.Planned:N2}).");

            return null;
        }
    }
}


