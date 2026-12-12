using Nuvanta.Application.DTOs;
using Nuvanta.Application.Interfaces;
using Nuvanta.Domain.Entities;
using Nuvanta.Domain.Interfaces;
using System;
using System.Collections.Generic;
using System.Text;

namespace Nuvanta.Application.Services
{
    /// <summary>Builds the dashboard figures from budgets, requests, payments and cash.</summary>
    public class DashboardService : IDashboardService
    {
        private readonly IUnitOfWork _uow;
        private readonly IBudgetServices _budgets;
        private readonly IPurchaseRequestService _requests;
        private readonly Nuvanta.Application.Common.Security.IDataScopeService _scope;

        /// <summary>Creates the service with the dependencies it needs.</summary>
        public DashboardService(IUnitOfWork uow, IBudgetServices budgets, IPurchaseRequestService requests, Nuvanta.Application.Common.Security.IDataScopeService scope)
        {
            _uow = uow;
            _budgets = budgets;
            _requests = requests;
            _scope = scope;
        }

        /// <inheritdoc />
        public async Task<DashboardBudgetDto?> GetBudgetAsync(int companyId, int? financialPeriodId, CancellationToken ct = default)
        {
            var company = await _uow.Repository<Company>().FirstOrDefaultAsync(c => c.CompanyID == companyId, ct);
            if (company is null) return null;

            var budgets = await _uow.Repository<Budget>().FindAsync(
                b => b.CompanyID == companyId
                     && b.Status == "Approved"
                     && (financialPeriodId == null || b.FinancialPeriodID == financialPeriodId), ct);

            decimal approved = 0, planned = 0, committed = 0, spent = 0, available = 0;
            var visibleBudgets = 0;
            foreach (var budget in budgets)
            {
                var summary = await _budgets.GetSummaryAsync(budget.BudgetID, ct);   // null when the budget is outside the caller's scope
                if (summary is null) continue;
                visibleBudgets++;

                approved += summary.ApprovedAmount;
                planned += summary.PlannedAmount;
                committed += summary.CommittedAmount;
                spent += summary.SpentAmount;
                available += summary.AvailableAmount;
            }

            var budgetIds = budgets.Select(b => b.BudgetID).ToList();
            var allocations = await _uow.Repository<BudgetAllocation>()
                .FindAsync(a => budgetIds.Contains(a.BudgetID) && a.DepartmentID != null, ct);
            var departmentIds = allocations.Select(a => a.DepartmentID!.Value).Distinct().ToList();

            var departments = new List<DepartmentBudgetSummaryDto>();
            foreach (var departmentId in departmentIds)
            {
                var summary = await _budgets.GetDepartmentSummaryAsync(departmentId, ct);
                if (summary is not null) departments.Add(summary);
            }

            return new DashboardBudgetDto(
                companyId, company.CurrencyCode, visibleBudgets,
                approved, planned, committed, spent, available, departments);
        }

        /// <inheritdoc />
        public async Task<DashboardCashFlowDto?> GetCashFollowAsync(int companyId, DateTime fromDate, DateTime toDate, CancellationToken ct = default)
        {
            if (!await CompanyExistsAsync(companyId, ct)) return null;

            var accounts = await _uow.Repository<CashAccount>().FindAsync(a => a.CompanyID == companyId && a.IsActive, ct);
            var accountIds = accounts.Select(a => a.CashAccountID).ToList();
            var transactions = await _uow.Repository<CashTransaction>()
                .FindAsync(t => accountIds.Contains(t.CashAccountID) && t.Status == "Completed", ct);

            var start = fromDate.Date;
            var endExclusive = toDate.Date.AddDays(1);

            var accountDtos = accounts.Select(account =>
            {
                var mine = transactions.Where(t => t.CashAccountID == account.CashAccountID).ToList();
                var inPeriod = mine.Where(t => t.TransactionDate >= start && t.TransactionDate < endExclusive).ToList();

                var inflow = inPeriod.Where(t => IsInflow(t.TransactionType)).Sum(t => t.Amount);
                var outflow = inPeriod.Where(t => IsOutflow(t.TransactionType)).Sum(t => t.Amount);

                var inflowAllTime = mine.Where(t => IsInflow(t.TransactionType)).Sum(t => t.Amount);
                var outflowAllTime = mine.Where(t => IsOutflow(t.TransactionType)).Sum(t => t.Amount);

                return new CashAccountFlowDto(
                    account.CashAccountID, account.AccountName, account.CurrencyCode, account.OpeningBalance,
                    inflow, outflow, account.OpeningBalance + inflowAllTime - outflowAllTime);
            }).ToList();

            var totalInflow = accountDtos.Sum(a => a.Inflow);
            var totalOutflow = accountDtos.Sum(a => a.Outflow);

            return new DashboardCashFlowDto(
                companyId, start, toDate.Date, totalInflow, totalOutflow,
                totalInflow - totalOutflow, accountDtos.Sum(a => a.CurrentBalance), accountDtos);
        }

        /// <inheritdoc />
        public async Task<DashboardOverviewDto?> GetOverViewAsync(int companyId, int? userId, CancellationToken ct = default)
        {
            if (!await CompanyExistsAsync(companyId, ct)) return null;

            // The overview is shown to every signed-in user, so each figure follows what that user may see: requests by data scope,
            // orders / invoices / payments / stock only for holders of the matching View permission (otherwise they read 0).
            var scope = await _scope.GetAsync(ct);
            var requests = (await _uow.Repository<PurchaseRequest>().FindAsync(r => r.CompanyID == companyId, ct))
                .Where(r => scope.Allows(r.RequestedBy, r.DepartmentID)).ToList();
            var orders = scope.HasAnyPermission("PO.View")
                ? await _uow.Repository<PurchaseOrder>().FindAsync(o => o.CompanyID == companyId, ct)
                : new List<PurchaseOrder>();
            var seesInvoices = scope.HasAnyPermission("Invoice.View");
            var seesPayments = scope.HasAnyPermission("Payment.View");

            // unpaid invoices = invoices that still have an amount left after the completed payments
            var invoices = !seesInvoices ? new List<SupplierInvoice>() : await _uow.Repository<SupplierInvoice>()
                .FindAsync(i => i.CompanyID == companyId && i.Status != "Cancelled", ct);
            var invoiceIds = invoices.Select(i => i.SupplierInvoiceID).ToList();
            var allocations = await _uow.Repository<PaymentAllocation>()
                .FindAsync(a => invoiceIds.Contains(a.SupplierInvoiceID), ct);

            var completedPayments = !seesPayments ? new List<Payment>() : await _uow.Repository<Payment>()
                .FindAsync(p => p.CompanyID == companyId && p.Status == PaymentStatuses.Paid, ct);
            var completedIds = completedPayments.Select(p => p.PaymentID).ToHashSet();

            var paidByInvoice = allocations
                .Where(a => completedIds.Contains(a.PaymentID))
                .GroupBy(a => a.SupplierInvoiceID)
                .ToDictionary(g => g.Key, g => g.Sum(a => a.AllocatedAmount));

            var outstanding = invoices
                .Select(i => i.TotalAmount - paidByInvoice.GetValueOrDefault(i.SupplierInvoiceID))
                .Where(amount => amount > 0)
                .ToList();

            // low stock = total on hand (all warehouses) is at or below the item's minimum
            var items = !scope.HasAnyPermission("Inventory.View") ? new List<InventoryItem>() : await _uow.Repository<InventoryItem>().FindAsync(i => i.CompanyID == companyId && i.IsActive, ct);
            var itemIds = items.Select(i => i.ItemID).ToList();
            var balances = await _uow.Repository<InventoryBalance>().FindAsync(b => itemIds.Contains(b.ItemID), ct);
            var onHandByItem = balances
                .GroupBy(b => b.ItemID)
                .ToDictionary(g => g.Key, g => g.Sum(b => b.QuantityOnHand));
            var lowStock = items.Count(i => i.MinimumStockLevel > 0
                                            && onHandByItem.GetValueOrDefault(i.ItemID) <= i.MinimumStockLevel);

            int? myPending = userId is null
                ? null
                : (await _requests.GetInboxAsync(userId.Value, 1, 1, ct)).TotalCount;

            return new DashboardOverviewDto(
                companyId,
                CountByStatus(requests.Select(r => r.Status)),
                CountByStatus(orders.Select(o => o.Status)),
                outstanding.Count,
                outstanding.Sum(),
                completedPayments.Sum(p => p.Amount),
                lowStock,
                myPending);
        }

        // helpers 
        private Task<bool> CompanyExistsAsync(int companyId, CancellationToken ct)
            => _uow.Repository<Company>().AnyAsync(c => c.CompanyID == companyId, ct);

        private static List<StatusCountDto> CountByStatus(IEnumerable<string> statuses)
            => statuses
                .GroupBy(s => s)
                .Select(g => new StatusCountDto(g.Key, g.Count()))
                .OrderBy(s => s.Status)
                .ToList();

        private static bool IsInflow(string type)
            => type.Equals("Incoming", StringComparison.OrdinalIgnoreCase)
               || type.Equals("Inflow", StringComparison.OrdinalIgnoreCase);

        private static bool IsOutflow(string type)
            => type.Equals("Outgoing", StringComparison.OrdinalIgnoreCase)
               || type.Equals("Outflow", StringComparison.OrdinalIgnoreCase);
    }
}
