using Microsoft.AspNetCore.Identity;
using Nuvanta.Application.Common.Security;
using Nuvanta.Application.Interfaces;
using Nuvanta.Application.Services;
using Nuvanta.Domain.Entities;
using Nuvanta.UnitTests.TestSupport;

namespace Nuvanta.UnitTests;

/// <summary>Data scope applied to budgets, users and the dashboard.</summary>
public class DataScopeModuleTests
{
    // ---------- budgets ----------
    private static (BudgetService Service, InMemoryUnitOfWork Uow) Budgets(FixedScope scope)
    {
        var uow = new InMemoryUnitOfWork();
        uow.Set<Department>().AddRange(new[]
        {
            new Department { DepartmentID = 5, CompanyID = 1, DepartmentName = "IT" },
            new Department { DepartmentID = 6, CompanyID = 1, DepartmentName = "Finance" },
        });
        uow.Set<Budget>().AddRange(new[]
        {
            new Budget { BudgetID = 1, CompanyID = 1, FinancialPeriodID = 1, BudgetName = "Shared", TotalAmount = 3000m, CurrencyCode = "EGP", Status = "Approved", CreatedBy = 99 },
            new Budget { BudgetID = 2, CompanyID = 1, FinancialPeriodID = 1, BudgetName = "Finance only", TotalAmount = 5000m, CurrencyCode = "EGP", Status = "Approved", CreatedBy = 99 },
        });
        uow.Set<BudgetAllocation>().AddRange(new[]
        {
            new BudgetAllocation { AllocationID = 1, BudgetID = 1, DepartmentID = 5, AllocatedAmount = 1000m },
            new BudgetAllocation { AllocationID = 2, BudgetID = 1, DepartmentID = 6, AllocatedAmount = 2000m },
            new BudgetAllocation { AllocationID = 3, BudgetID = 2, DepartmentID = 6, AllocatedAmount = 5000m },
        });
        return (new BudgetService(uow, new FakeUser { UserId = 5, CompanyId = 1 }, scope), uow);
    }

    [Fact]
    public async Task A_department_user_sees_only_budgets_with_an_allocation_for_their_department_and_only_that_share()
    {
        var (service, _) = Budgets(Scopes.At(DataScopeLevel.Department, 5, new[] { 5 }));

        var list = await service.GetBudgetsByCompanyAsync(1, null, null, null, 1, 50);
        var only = Assert.Single(list.Items);
        Assert.Equal(1, only.BudgetID);
        Assert.Equal(1000m, only.TotalAmount);          // their share, not the budget's 3,000

        var detail = (await service.GetBudgetDetailsAsync(1))!;
        Assert.Equal(new[] { 1 }, detail.Allocations.Select(a => a.AllocationId));
        Assert.Equal(1000m, detail.Budget.TotalAmount);
        Assert.Null(await service.GetBudgetDetailsAsync(2));   // no allocation for them: looks like it does not exist
    }

    [Fact]
    public async Task A_departments_summary_covers_only_its_own_allocation_and_other_departments_are_refused()
    {
        var (service, _) = Budgets(Scopes.At(DataScopeLevel.Department, 5, new[] { 5 }));

        var summary = (await service.GetSummaryAsync(1))!;
        Assert.Equal(1000m, summary.ApprovedAmount);
        Assert.Equal(1000m, summary.PlannedAmount);
        Assert.Null(await service.GetSummaryAsync(2));

        Assert.NotNull(await service.GetDepartmentSummaryAsync(5));
        Assert.Null(await service.GetDepartmentSummaryAsync(6));
    }

    [Theory]
    [InlineData(DataScopeLevel.Company, null)]
    [InlineData(DataScopeLevel.Own, "Budget.Create")]
    [InlineData(DataScopeLevel.Department, "Budget.Approve")]
    public async Task Whole_company_scope_and_budget_owners_see_every_budget_in_full(DataScopeLevel level, string? permission)
    {
        var (service, _) = Budgets(Scopes.At(level, 5, new[] { 5 }, permission is null ? Array.Empty<string>() : new[] { permission }));

        var list = await service.GetBudgetsByCompanyAsync(1, null, null, null, 1, 50);
        Assert.Equal(new[] { 1, 2 }, list.Items.Select(b => b.BudgetID).OrderBy(i => i));
        Assert.Equal(3000m, list.Items.Single(b => b.BudgetID == 1).TotalAmount);
        Assert.Equal(2, (await service.GetBudgetDetailsAsync(1))!.Allocations.Count);
        Assert.NotNull(await service.GetDepartmentSummaryAsync(6));
    }

    // ---------- users ----------
    private static UserManagementService Users(FixedScope scope, out InMemoryUnitOfWork uow)
    {
        uow = new InMemoryUnitOfWork();
        uow.Set<Department>().AddRange(new[]
        {
            new Department { DepartmentID = 10, CompanyID = 1, DepartmentName = "IT" },
            new Department { DepartmentID = 20, CompanyID = 1, DepartmentName = "Finance" },
        });
        uow.Set<User>().AddRange(new[]
        {
            new User { UserID = 5, CompanyID = 1, FirstName = "Me", LastName = "A", Email = "me@x.com", IsActive = true, DepartmentID = 10 },
            new User { UserID = 6, CompanyID = 1, FirstName = "Colleague", LastName = "B", Email = "b@x.com", IsActive = true, DepartmentID = 10 },
            new User { UserID = 7, CompanyID = 1, FirstName = "Other", LastName = "C", Email = "c@x.com", IsActive = true, DepartmentID = 20 },
        });
        return new UserManagementService(uow, new PasswordHasher<User>(), new FakeUser { UserId = 5, CompanyId = 1 }, scope);
    }

    [Fact]
    public async Task Users_are_listed_and_opened_within_the_callers_scope()
    {
        var department = Users(Scopes.At(DataScopeLevel.Department, 5, new[] { 10 }), out _);
        var list = await department.GetPagedAsync(1, null, null, null, null, 1, 50);
        Assert.Equal(new[] { 5, 6 }, list.Items.Select(u => u.UserID).OrderBy(i => i));
        Assert.NotNull(await department.GetByIdAsync(6));
        Assert.Null(await department.GetByIdAsync(7));

        var own = Users(Scopes.At(DataScopeLevel.Own, 5, new[] { 10 }), out _);
        Assert.Equal(new[] { 5 }, (await own.GetPagedAsync(1, null, null, null, null, 1, 50)).Items.Select(u => u.UserID));
        Assert.Null(await own.GetByIdAsync(6));

        var company = Users(Scopes.WholeCompany(5), out _);
        Assert.Equal(3, (await company.GetPagedAsync(1, null, null, null, null, 1, 50)).TotalCount);
    }

    // ---------- dashboard overview ----------
    private static DashboardService Dashboard(FixedScope scope)
    {
        var uow = new InMemoryUnitOfWork();
        uow.Set<Company>().Add(new Company { CompanyID = 1, CompanyName = "A", CurrencyCode = "EGP", IsActive = true });
        uow.Set<PurchaseRequest>().AddRange(new[]
        {
            new PurchaseRequest { PurchaseRequestID = 1, CompanyID = 1, RequestedBy = 5, DepartmentID = 10, Status = "Submitted", Justification = "x" },
            new PurchaseRequest { PurchaseRequestID = 2, CompanyID = 1, RequestedBy = 6, DepartmentID = 20, Status = "Submitted", Justification = "x" },
            new PurchaseRequest { PurchaseRequestID = 3, CompanyID = 1, RequestedBy = 6, DepartmentID = 20, Status = "Approved", Justification = "x" },
        });
        uow.Set<PurchaseOrder>().Add(new PurchaseOrder { PurchaseOrderID = 1, CompanyID = 1, SupplierID = 1, Status = "Issued" });
        uow.Set<SupplierInvoice>().Add(new SupplierInvoice { SupplierInvoiceID = 1, CompanyID = 1, SupplierID = 1, InvoiceNumber = "I1", TotalAmount = 700m, Status = "Matched", CurrencyCode = "EGP" });
        uow.Set<Payment>().Add(new Payment { PaymentID = 1, CompanyID = 1, Amount = 300m, Status = "Completed" });
        return new DashboardService(uow, null!, null!, scope);
    }

    [Fact]
    public async Task The_overview_of_an_employee_has_their_own_requests_and_no_company_finance_figures()
    {
        var overview = (await Dashboard(Scopes.At(DataScopeLevel.Own, 5, new[] { 10 })).GetOverViewAsync(1, null))!;

        Assert.Equal(1, overview.PurchaseRequests.Sum(s => s.Count));
        Assert.Empty(overview.PurchaseOrders);
        Assert.Equal(0, overview.UnpaidInvoicesCount);
        Assert.Equal(0m, overview.UnpaidInvoicesAmount);
        Assert.Equal(0m, overview.PaymentsCompletedAmount);
    }

    [Fact]
    public async Task The_overview_shows_the_finance_figures_to_holders_of_the_matching_view_permissions()
    {
        var overview = (await Dashboard(Scopes.At(DataScopeLevel.Company, 5, null, "PO.View", "Invoice.View", "Payment.View")).GetOverViewAsync(1, null))!;

        Assert.Equal(3, overview.PurchaseRequests.Sum(s => s.Count));
        Assert.Equal(1, overview.PurchaseOrders.Sum(s => s.Count));
        Assert.Equal(1, overview.UnpaidInvoicesCount);
        Assert.Equal(700m, overview.UnpaidInvoicesAmount);
        Assert.Equal(300m, overview.PaymentsCompletedAmount);

        // invoices visible, payments not: each figure follows its own permission
        var partial = (await Dashboard(Scopes.At(DataScopeLevel.Company, 5, null, "Invoice.View")).GetOverViewAsync(1, null))!;
        Assert.Equal(700m, partial.UnpaidInvoicesAmount);
        Assert.Equal(0m, partial.PaymentsCompletedAmount);
    }
}
