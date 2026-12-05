using FluentValidation.TestHelper;
using Nuvanta.Application.Common.Security;
using Nuvanta.Application.Interfaces;
using Nuvanta.Application.DTOs;
using Nuvanta.Application.Services;
using Nuvanta.Application.Validators;
using Nuvanta.Domain.Entities;
using Nuvanta.UnitTests.TestSupport;

namespace Nuvanta.UnitTests;

/// <summary>FR-BUD-001: a budget carries the cash on hand at the start of its period.</summary>
public class BudgetOpeningCashTests
{
    private static (BudgetService Service, InMemoryUnitOfWork Uow) Setup(FixedScope scope)
    {
        var uow = new InMemoryUnitOfWork();
        uow.Set<Department>().Add(new Department { DepartmentID = 5, CompanyID = 1, DepartmentName = "IT" });
        return (new BudgetService(uow, new FakeUser { UserId = 5, CompanyId = 1 }, scope), uow);
    }

    [Fact]
    public async Task A_budget_is_created_with_its_opening_cash_and_shows_it_back()
    {
        var (service, uow) = Setup(Scopes.WholeCompany(5));
        var created = await service.CreateAsync(new CreatedBudgetDto(1, 1, "2026", 100000m, "egp", 5, 25000m));

        Assert.Equal(25000m, created.OpeningCash);
        Assert.Equal(25000m, uow.Set<Budget>().Single().OpeningCash);
        Assert.Equal(25000m, (await service.GetBudgetDetailsAsync(created.BudgetID))!.Budget.OpeningCash);
    }

    [Fact]
    public async Task Opening_cash_defaults_to_zero_and_an_update_that_leaves_it_out_keeps_the_value()
    {
        var (service, _) = Setup(Scopes.WholeCompany(5));
        var plain = await service.CreateAsync(new CreatedBudgetDto(1, 1, "No cash", 1000m, "EGP", 5));
        Assert.Equal(0m, plain.OpeningCash);

        var withCash = await service.CreateAsync(new CreatedBudgetDto(1, 1, "With cash", 1000m, "EGP", 5, 300m));
        var renamed = await service.UpdateAsync(withCash.BudgetID, new UpdateBudgetDto("Renamed", 1500m, "EGP"));
        Assert.Equal(300m, renamed.Value!.OpeningCash);

        var changed = await service.UpdateAsync(withCash.BudgetID, new UpdateBudgetDto("Renamed", 1500m, "EGP", 450m));
        Assert.Equal(450m, changed.Value!.OpeningCash);
    }

    [Fact]
    public async Task A_department_that_only_shares_the_budget_does_not_see_the_companys_opening_cash()
    {
        var (service, uow) = Setup(Scopes.At(DataScopeLevel.Department, 5, new[] { 5 }));
        uow.Set<Budget>().Add(new Budget { BudgetID = 1, CompanyID = 1, FinancialPeriodID = 1, BudgetName = "B", TotalAmount = 3000m, OpeningCash = 9000m, CurrencyCode = "EGP", Status = "Approved", CreatedBy = 99 });
        uow.Set<BudgetAllocation>().Add(new BudgetAllocation { AllocationID = 1, BudgetID = 1, DepartmentID = 5, AllocatedAmount = 1000m });

        Assert.Equal(0m, (await service.GetBudgetDetailsAsync(1))!.Budget.OpeningCash);
        Assert.Equal(0m, (await service.GetBudgetsByCompanyAsync(1, null, null, null, 1, 50)).Items.Single().OpeningCash);
    }

    [Fact]
    public void Negative_opening_cash_is_refused()
    {
        new CreatedBudgetDtoValidator().TestValidate(new CreatedBudgetDto(1, 1, "B", 10m, "EGP", 5, -1m)).ShouldHaveValidationErrorFor(x => x.OpeningCash);
        new CreatedBudgetDtoValidator().TestValidate(new CreatedBudgetDto(1, 1, "B", 10m, "EGP", 5, 0m)).ShouldNotHaveValidationErrorFor(x => x.OpeningCash);
        new UpdateBudgetDtoValidator().TestValidate(new UpdateBudgetDto("B", 10m, "EGP", -5m)).ShouldHaveValidationErrorFor(x => x.OpeningCash);
        new UpdateBudgetDtoValidator().TestValidate(new UpdateBudgetDto("B", 10m, "EGP")).ShouldNotHaveValidationErrorFor(x => x.OpeningCash);
    }
}
