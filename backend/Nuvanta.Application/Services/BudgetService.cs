using Nuvanta.Application.DTOs;
using Nuvanta.Application.Services;
using Nuvanta.Domain.Entities;
using Nuvanta.Domain.Interfaces;
using System;
using System.Collections.Generic;
using System.Dynamic;
using System.Text;

namespace Nuvanta.Application.Interfaces
{
    public class BudgetService : IBudgetServices
    {
        private readonly IUnitOfWork _uow;
        private readonly Nuvanta.Application.Interfaces.ICurrentUserService _currentUser;
        private const string Draft = "Draft";
        private const string Submitted = "Submitted";
        private const string Approved = "Approved";
        private const string Rejected = "Rejected";

        private readonly Nuvanta.Application.Common.Security.IDataScopeService _scope;

        public BudgetService(IUnitOfWork uow, Nuvanta.Application.Interfaces.ICurrentUserService currentUser, Nuvanta.Application.Common.Security.IDataScopeService scope) { _uow = uow; _currentUser = currentUser; _scope = scope; }

        // Data scope: people who build or approve budgets (Budget.Create / Budget.Approve) and Company / All scope see every
        // budget. Everyone else sees only the budgets that give their own department(s) an allocation, and only those allocations:
        // the other departments' amounts (and the budget's overall total) are not theirs to see.
        private async Task<bool> SeesAllBudgetsAsync(CancellationToken ct)
        {
            var scope = await _scope.GetAsync(ct);
            return scope.SeesWholeCompany || scope.HasAnyPermission("Budget.Create", "Budget.Approve");
        }

        private static bool Mine(Nuvanta.Application.Common.Security.DataScope scope, BudgetAllocation a)
            => a.DepartmentID is { } d && scope.DepartmentIds.Contains(d);
        public async Task<IReadOnlyList<FinancialPeriodDto>> GetPeriodsAsync(CancellationToken ct = default)
        {
            var companyId = _currentUser.CompanyId;
            var periods = await _uow.Repository<FinancialPeriod>().FindAsync(p => p.CompanyID == companyId, ct);
            return periods.OrderByDescending(p => p.StartDate)
                .Select(p => new FinancialPeriodDto(p.FinancialPeriodID, p.PeriodName, p.StartDate, p.EndDate, p.Status)).ToList();
        }

        public async Task<BudgetDtos> CreateAsync(CreatedBudgetDto dto, CancellationToken ct = default)
        {
            var budget = new Domain.Entities.Budget
            {
                CompanyID = dto.CompanyID,
                FinancialPeriodID = dto.FinancialPeriodID,
                BudgetName = dto.BudgetName,
                TotalAmount = dto.TotalAmount,
                CurrencyCode = dto.CurrencyCode.Trim().ToUpper(),
                Status = Draft,
                CreatedBy = dto.CreatedBy
            };
            await _uow.Repository<Budget>().AddAsync(budget, ct);
            await _uow.SaveChangesAsync(ct);
            return ToDto(budget);
        }

        public async Task<BudgetDetailDto?> GetBudgetDetailsAsync(int budgetId, CancellationToken ct = default)
        {
            var budget = await _uow.Repository<Budget>().FirstOrDefaultAsync(b => b.BudgetID == budgetId, ct);
            if(budget is null) return null;
            if (!Nuvanta.Application.Common.Security.CurrentUserExtensions.IsInCompany(_currentUser, budget.CompanyID)) return null;

            var allocations = await _uow.Repository<BudgetAllocation>().FindAsync(a => a.BudgetID == budgetId, ct);
            var dto = ToDto(budget);
            if (!await SeesAllBudgetsAsync(ct))
            {
                var scope = await _scope.GetAsync(ct);
                allocations = allocations.Where(a => Mine(scope, a)).ToList();
                if (allocations.Count == 0) return null;
                dto = dto with { TotalAmount = allocations.Sum(a => a.AllocatedAmount) };
            }
            var allocationDtos = allocations.Select(a => new BudgetAllocationDto(a.AllocationID, a.BudgetID, a.DepartmentID, a.CostCenterID, a.CategoryID, a.AllocatedAmount)).ToList();

            return new BudgetDetailDto(dto, allocationDtos, allocationDtos.Sum(a => a.AllocatedAmount));
        }

        public async Task<PagedResult<BudgetDtos>> GetBudgetsByCompanyAsync(int companyId, int? financialPeriodId, string? status, int? departmentId, int page, int pageSize, CancellationToken ct = default)
        {
            var budgets = await _uow.Repository<Budget>().FindAsync(
             b => b.CompanyID == companyId
                && (financialPeriodId == null || b.FinancialPeriodID == financialPeriodId)
                && (status == null || b.Status == status), ct);

            if (departmentId != null)
            {
                var allocations = await _uow.Repository<BudgetAllocation>()
                    .FindAsync(a => a.DepartmentID == departmentId, ct);
                var budgetIds = allocations.Select(a => a.BudgetID).ToHashSet();
                budgets = budgets.Where(b => budgetIds.Contains(b.BudgetID)).ToList();
            }

            // what each budget shows its viewer: the full budget, or only the viewer's own departments' share
            var share = new Dictionary<int, decimal>();
            if (!await SeesAllBudgetsAsync(ct))
            {
                var scope = await _scope.GetAsync(ct);
                var ids = budgets.Select(b => b.BudgetID).ToList();
                var mine = (await _uow.Repository<BudgetAllocation>().FindAsync(a => ids.Contains(a.BudgetID), ct)).Where(a => Mine(scope, a)).ToList();
                share = mine.GroupBy(a => a.BudgetID).ToDictionary(g => g.Key, g => g.Sum(a => a.AllocatedAmount));
                budgets = budgets.Where(b => share.ContainsKey(b.BudgetID)).ToList();
            }

            var items = budgets
                .OrderByDescending(b => b.CreatedAt)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(b => share.TryGetValue(b.BudgetID, out var part) ? ToDto(b) with { TotalAmount = part } : ToDto(b))
                .ToList();

            return new PagedResult<BudgetDtos>(page, pageSize, budgets.Count, items);
        }

        public Task<bool> PeriodExistsAsync(int companyId, int financialPeriodId, CancellationToken ct = default)
            => _uow.Repository<FinancialPeriod>().AnyAsync(
            p => p.CompanyID == companyId && p.FinancialPeriodID == financialPeriodId, ct);

        public async Task<GenericResult<BudgetDtos>> UpdateAsync(int id, UpdateBudgetDto dto, CancellationToken ct = default)
        {
            var budget = await _uow.Repository<Budget>().GetByIdAsync(id, ct);
            if (budget is null) return GenericResult<BudgetDtos>.Failure("NOT_FOUND", "Budget not found.");
            if (!Nuvanta.Application.Common.Security.CurrentUserExtensions.IsInCompany(_currentUser, budget.CompanyID)) return GenericResult<BudgetDtos>.Failure("NOT_FOUND", "Budget not found.");
            if (budget.Status != Draft)
                return GenericResult<BudgetDtos>.Failure("INVALID_STATE", "Only a Draft budget can be edited");
            var allocated = (await _uow.Repository<BudgetAllocation>().FindAsync(a => a.BudgetID == id, ct))
                .Sum(a => a.AllocatedAmount);
            if (dto.TotalAmount < allocated)
                return GenericResult<BudgetDtos>.Failure("ALLOCATION_EXCEEDS_BUDGET", "The new amount is less than the amount already allocated");

            budget.BudgetName = dto.BudgetName.Trim();
            budget.TotalAmount = dto.TotalAmount;
            budget.CurrencyCode = dto.CurrencyCode.Trim().ToUpper();

            await _uow.SaveChangesAsync();
            return GenericResult<BudgetDtos>.Success(ToDto(budget));
        }

        public async Task<GenericResult<BudgetDetailDto>> UpsertAllocationsAsync(int id, UpsertAllocationsDto dto, CancellationToken ct = default)
        {
            var budget = await _uow.Repository<Budget>().FirstOrDefaultAsync(a => a.BudgetID == id, ct);
            if (budget is null)
                return GenericResult<BudgetDetailDto>.Failure("NOT_FOUND", "Budget not found.");
            if (!Nuvanta.Application.Common.Security.CurrentUserExtensions.IsInCompany(_currentUser, budget.CompanyID)) return GenericResult<BudgetDetailDto>.Failure("NOT_FOUND", "Budget not found.");
            
            if (budget.Status != Draft)
                return GenericResult<BudgetDetailDto>.Failure("INVALID_STATE", "Allocations can only be changed while the budget is Draft.");

            var amount = (await _uow.Repository<BudgetAllocation>().FindAsync(a => a.BudgetID == id, ct))
                .ToDictionary(a => a.AllocationID, a => a.AllocatedAmount);

            decimal addedTotal = 0;
            // Pass 1: check everything, save nothing
            foreach (var item in dto.Allocations)
            {
                if (item.AllocatedAmount <= 0)
                    return GenericResult<BudgetDetailDto>.Failure("VALIDATION", "Each allocation amount must be greater than zero.");

                if (item.DepartmentId is null && item.CostCenterId is null && item.CategoryId is null)
                    return GenericResult<BudgetDetailDto>.Failure("VALIDATION", "Each allocation needs a department, a cost center or a category.");

                if (item.DepartmentId is not null &&
                    !await _uow.Repository<Department>().AnyAsync(d => d.DepartmentID == item.DepartmentId && d.CompanyID == budget.CompanyID, ct))
                    return GenericResult<BudgetDetailDto>.Failure("VALIDATION", $"Department {item.DepartmentId} was not found in this company.");

                if (item.CostCenterId is not null &&
                    !await _uow.Repository<CostCenter>().AnyAsync(c => c.CostCenterID == item.CostCenterId && c.CompanyID == budget.CompanyID, ct))
                    return GenericResult<BudgetDetailDto>.Failure("VALIDATION", $"Cost center {item.CostCenterId} was not found in this company.");

                if (item.CategoryId is not null &&
                    !await _uow.Repository<ExpenseCategory>().AnyAsync(c => c.CategoryID == item.CategoryId && c.CompanyID == budget.CompanyID, ct))
                    return GenericResult<BudgetDetailDto>.Failure("VALIDATION", $"Category {item.CategoryId} was not found in this company.");

                if (item.AllocationId is not null)
                {
                    if (!amount.ContainsKey(item.AllocationId.Value))
                        return GenericResult<BudgetDetailDto>.Failure("VALIDATION", $"Allocation {item.AllocationId} does not belong to this budget.");
                    amount[item.AllocationId.Value] = item.AllocatedAmount;
                }
                else
                {
                    addedTotal += item.AllocatedAmount;
                }
            }

            if (amount.Values.Sum() + addedTotal > budget.TotalAmount)
                return GenericResult<BudgetDetailDto>.Failure("ALLOCATION_EXCEEDS_BUDGET", "Total allocations cannot exceed the budget amount.");

            // Pass 2: everything is valid, now apply the changes
            foreach (var item in dto.Allocations)
            {
                if (item.AllocationId is not null)
                {
                    var allocation = await _uow.Repository<BudgetAllocation>().GetByIdAsync(item.AllocationId.Value, ct);
                    allocation!.DepartmentID = item.DepartmentId;
                    allocation.CostCenterID = item.CostCenterId;
                    allocation.CategoryID = item.CategoryId;
                    allocation.AllocatedAmount = item.AllocatedAmount;
                }
                else
                {
                    await _uow.Repository<BudgetAllocation>().AddAsync(new BudgetAllocation
                    {
                        BudgetID = id,
                        DepartmentID = item.DepartmentId,
                        CostCenterID = item.CostCenterId,
                        CategoryID = item.CategoryId,
                        AllocatedAmount = item.AllocatedAmount
                    }, ct);
                }
            }

            await _uow.SaveChangesAsync(ct);

            var detail = await GetBudgetDetailsAsync(id, ct);
            return GenericResult<BudgetDetailDto>.Success(detail!);
        }

        public async Task<GenericResult<BudgetDtos>> SubmitAsync(int id, CancellationToken ct)
        {
            var budget = await _uow.Repository<Budget>().GetByIdAsync(id, ct);

            if (budget is null)
                return GenericResult<BudgetDtos>.Failure("NOT_FOUND", "Budget not found.");
            if (!Nuvanta.Application.Common.Security.CurrentUserExtensions.IsInCompany(_currentUser, budget.CompanyID)) return GenericResult<BudgetDtos>.Failure("NOT_FOUND", "Budget not found.");

            if (budget.Status != Draft)
                return GenericResult<BudgetDtos>.Failure("INVALID_STATE", "Only a Draft budget can be submitted.");

            var problem = await CheckAllocationsAsync(budget, ct);
            if (problem is not null)
                return GenericResult<BudgetDtos>.Failure("VALIDATION", problem);

            budget.Status = Submitted;
            await _uow.SaveChangesAsync(ct);
            return GenericResult<BudgetDtos>.Success(ToDto(budget));
        }

        public async Task<GenericResult<BudgetDtos>> ApproveAsync(int id, ApproveBudgetDto dto, CancellationToken ct = default)
        {
            var budget = await _uow.Repository<Budget>().GetByIdAsync(id, ct);

            if (budget is null)
                return GenericResult<BudgetDtos>.Failure("NOT_FOUND", "Budget not found.");
            if (!Nuvanta.Application.Common.Security.CurrentUserExtensions.IsInCompany(_currentUser, budget.CompanyID)) return GenericResult<BudgetDtos>.Failure("NOT_FOUND", "Budget not found.");

            if (budget.Status != Submitted)
                return GenericResult<BudgetDtos>.Failure("INVALID_STATE", "Only a Submitted budget can be approved.");
            if (budget.CreatedBy == dto.UserId)
                return GenericResult<BudgetDtos>.Failure("MAKER_CANNOT_APPROVE", "The creator of a budget cannot approve it.");
            if (!await IsVaildUserAsync(dto.UserId, budget.CompanyID, ct))
                return GenericResult<BudgetDtos>.Failure("VALIDATION", "The approving user is not valid for this company.");

            var problem = await CheckAllocationsAsync(budget, ct);
            if (problem is not null)
                return GenericResult<BudgetDtos>.Failure("VALIDATION", problem);

            budget.Status = Approved;
            budget.ApprovedBy = dto.UserId;
            budget.ApprovedAt = DateTime.UtcNow;

            await _uow.SaveChangesAsync(ct);
            return GenericResult<BudgetDtos>.Success(ToDto(budget));
        }

        /// <summary>The creator abandons a budget that was never approved (Draft, Submitted or Rejected). Approved budgets are locked.</summary>
        public async Task<GenericResult<BudgetDtos>> CancelAsync(int id, CancellationToken ct = default)
        {
            var budget = await _uow.Repository<Budget>().GetByIdAsync(id, ct);
            if (budget is null || !Nuvanta.Application.Common.Security.CurrentUserExtensions.IsInCompany(_currentUser, budget.CompanyID))
                return GenericResult<BudgetDtos>.Failure("NOT_FOUND", "Budget not found.");
            if (budget.CreatedBy != _currentUser.UserId)
                return GenericResult<BudgetDtos>.Failure("FORBIDDEN", "Only the creator of a budget can cancel it.");
            if (budget.Status == "Cancelled")
                return GenericResult<BudgetDtos>.Success(ToDto(budget));   // idempotent
            if (budget.Status is not (Draft or Submitted or Rejected))
                return GenericResult<BudgetDtos>.Failure("INVALID_STATE", $"A {budget.Status} budget cannot be cancelled.");

            budget.Status = "Cancelled";
            budget.UpdatedAt = DateTime.UtcNow;
            await _uow.SaveChangesAsync(ct);
            return GenericResult<BudgetDtos>.Success(ToDto(budget));
        }

        public async Task<GenericResult<BudgetDtos>> RejectAsync(int id, RejectBudgetDto dto, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(dto.Reson))
                return GenericResult<BudgetDtos>.Failure("VALIDATION", "A rejection reason is required.");
            var budget = await _uow.Repository<Budget>().GetByIdAsync(id, ct);
            if (budget is null)
                return GenericResult<BudgetDtos>.Failure("NOT_FOUND", "Budget not found.");
            if (!Nuvanta.Application.Common.Security.CurrentUserExtensions.IsInCompany(_currentUser, budget.CompanyID)) return GenericResult<BudgetDtos>.Failure("NOT_FOUND", "Budget not found.");

            if (budget.Status != Submitted)
                return GenericResult<BudgetDtos>.Failure("INVALID_STATE", "Only a Submitted budget can be rejected.");
            if (!await IsVaildUserAsync(dto.UserId, budget.CompanyID, ct))
                return GenericResult<BudgetDtos>.Failure("VALIDATION", "The rejecting user is not valid for this company.");

            budget.Status = Rejected;

            await _uow.SaveChangesAsync(ct);
            return GenericResult<BudgetDtos>.Success(ToDto(budget));
        }

        public async Task<BudgetSummaryDto?> GetSummaryAsync(int id, CancellationToken ct = default)
        {
            var budget = await _uow.Repository<Budget>().FirstOrDefaultAsync(b => b.BudgetID == id, ct);
            if (budget is null) return null;
            if (!Nuvanta.Application.Common.Security.CurrentUserExtensions.IsInCompany(_currentUser, budget.CompanyID)) return null;

            var allocations = await _uow.Repository<BudgetAllocation>().FindAsync(a => a.BudgetID == id, ct);
            var restricted = !await SeesAllBudgetsAsync(ct);
            if (restricted)
            {
                var scope = await _scope.GetAsync(ct);
                allocations = allocations.Where(a => Mine(scope, a)).ToList();
                if (allocations.Count == 0) return null;
            }
            var allocationIds = allocations.Select(a => a.AllocationID).ToList();

            var reservations = await _uow.Repository<BudgetReservation>()
                .FindAsync(r => allocationIds.Contains(r.AllocationID) && r.Status == "Reserved", ct);

            // a restricted viewer's "spent" covers only the requests reserved against their own allocations
            var requestIds = restricted
                ? reservations.Select(r => r.PurchaseRequestID).Distinct().ToList()
                : (await _uow.Repository<PurchaseRequest>().FindAsync(r => r.BudgetID == id, ct)).Select(r => r.PurchaseRequestID).ToList();
            var paidByRequest = await GetPaidByRequestAsync(requestIds, ct);

            var approved = budget.Status == Approved ? (restricted ? allocations.Sum(a => a.AllocatedAmount) : budget.TotalAmount) : 0m;
            var planned = allocations.Sum(a => a.AllocatedAmount);
            var spent = paidByRequest.Values.Sum();
            var committed = OutstandingCommitment(reservations, paidByRequest);

            return new BudgetSummaryDto(
                budget.BudgetID, budget.CurrencyCode, approved, planned, committed, spent,
                approved - committed - spent);
        }

        public async Task<DepartmentBudgetSummaryDto?> GetDepartmentSummaryAsync(int departmentId, CancellationToken ct = default)
        {
            var department = await _uow.Repository<Department>().FirstOrDefaultAsync(d => d.DepartmentID == departmentId, ct);
            if (department is null) return null;
            if (!Nuvanta.Application.Common.Security.CurrentUserExtensions.IsInCompany(_currentUser, department.CompanyID)) return null;
            if (!await SeesAllBudgetsAsync(ct) && !(await _scope.GetAsync(ct)).DepartmentIds.Contains(departmentId)) return null;

            var allocations = await _uow.Repository<BudgetAllocation>().FindAsync(a => a.DepartmentID == departmentId, ct);
            var budgetIds = allocations.Select(a => a.BudgetID).Distinct().ToList();

            var budgets = await _uow.Repository<Budget>().FindAsync(b => budgetIds.Contains(b.BudgetID), ct);
            var approvedBudgetIds = budgets.Where(b => b.Status == Approved).Select(b => b.BudgetID).ToHashSet();

            var approvedAllocations = allocations.Where(a => approvedBudgetIds.Contains(a.BudgetID)).ToList();
            var approvedAllocationIds = approvedAllocations.Select(a => a.AllocationID).ToList();

            var reservations = await _uow.Repository<BudgetReservation>()
                .FindAsync(r => approvedAllocationIds.Contains(r.AllocationID) && r.Status == "Reserved", ct);

            var requestIds = reservations.Select(r => r.PurchaseRequestID).Distinct().ToList();
            var paidByRequest = await GetPaidByRequestAsync(requestIds, ct);

            var approved = approvedAllocations.Sum(a => a.AllocatedAmount);
            var planned = allocations.Sum(a => a.AllocatedAmount);
            var spent = paidByRequest.Values.Sum();
            var committed = OutstandingCommitment(reservations, paidByRequest);

            return new DepartmentBudgetSummaryDto(
                department.DepartmentID, department.DepartmentName, approved, planned, committed, spent,
                approved - committed - spent);
        }

        private static BudgetDtos ToDto(Budget b) => new(
           b.BudgetID, b.CompanyID, b.FinancialPeriodID, b.BudgetName, b.TotalAmount,
           b.CurrencyCode, b.Status, b.CreatedBy, b.ApprovedBy, b.ApprovedAt, b.CreatedAt);

        private async Task<string?> CheckAllocationsAsync(Budget budget,CancellationToken ct)
        {
            var allocations = await _uow.Repository<BudgetAllocation>().FindAsync(a => a.BudgetID == budget.BudgetID, ct);
            if (allocations.Count == 0) return "The Budget Has No Allocation";
            if (allocations.Sum(a => a.AllocatedAmount) > budget.TotalAmount) return "Total allocations exceed the budget amount";

            return null;
        }

        private Task<bool> IsVaildUserAsync(int userId, int companyId, CancellationToken ct)
            => _uow.Repository<User>().AnyAsync(u => u.UserID == userId && u.IsActive && u.CompanyID == companyId, ct);

        private async Task<Dictionary<int, decimal>> GetPaidByRequestAsync(List<int> requestIds, CancellationToken ct)
        {
            var paidByRequest = new Dictionary<int, decimal>();
            if (requestIds.Count == 0) return paidByRequest;

            var orders = await _uow.Repository<PurchaseOrder>()
                .FindAsync(o => o.PurchaseRequestID != null && requestIds.Contains(o.PurchaseRequestID.Value), ct);
            var orderIds = orders.Select(o => o.PurchaseOrderID).ToList();

            var invoices = await _uow.Repository<SupplierInvoice>()
                .FindAsync(i => i.PurchaseOrderID != null && orderIds.Contains(i.PurchaseOrderID.Value), ct);
            var invoiceIds = invoices.Select(i => i.SupplierInvoiceID).ToList();

            var allocations = await _uow.Repository<PaymentAllocation>()
                .FindAsync(a => invoiceIds.Contains(a.SupplierInvoiceID), ct);
            var paymentIds = allocations.Select(a => a.PaymentID).Distinct().ToList();

            var completedPaymentIds = (await _uow.Repository<Payment>()
                    .FindAsync(p => paymentIds.Contains(p.PaymentID) && p.Status == "Completed", ct))
                .Select(p => p.PaymentID)
                .ToHashSet();

            var requestByOrder = orders.ToDictionary(o => o.PurchaseOrderID, o => o.PurchaseRequestID!.Value);
            var orderByInvoice = invoices.ToDictionary(i => i.SupplierInvoiceID, i => i.PurchaseOrderID!.Value);

            foreach (var allocation in allocations.Where(a => completedPaymentIds.Contains(a.PaymentID)))
            {
                var requestId = requestByOrder[orderByInvoice[allocation.SupplierInvoiceID]];
                paidByRequest[requestId] = paidByRequest.GetValueOrDefault(requestId) + allocation.AllocatedAmount;
            }

            return paidByRequest;
        }

        // Committed = what is still reserved after subtracting what was already paid
        private static decimal OutstandingCommitment(IEnumerable<BudgetReservation> reservations, Dictionary<int, decimal> paidByRequest)
            => reservations
                .GroupBy(r => r.PurchaseRequestID)
                .Sum(g => Math.Max(g.Sum(r => r.ReservedAmount) - paidByRequest.GetValueOrDefault(g.Key), 0m));
    }
}
