using Nuvanta.Application.Common;
using Nuvanta.Application.DTOs;
using Nuvanta.Application.Services;
using Nuvanta.Domain.Entities;
using Nuvanta.UnitTests.TestSupport;

namespace Nuvanta.UnitTests;

/// <summary>Creating and editing the reference data: unique names, company isolation, and no rewriting of history.</summary>
public class MasterDataTests
{
    private static (MasterDataService Service, InMemoryUnitOfWork Uow) Setup()
    {
        var uow = new InMemoryUnitOfWork();
        var service = new MasterDataService(uow, new FakeUser { UserId = 1, CompanyId = 1 }, Opts.Of(new FinanceSettings()));
        return (service, uow);
    }

    // ---------- financial periods ----------
    [Fact]
    public async Task A_new_period_is_created_open_and_may_not_overlap_or_repeat_a_name()
    {
        var (service, uow) = Setup();
        uow.Set<FinancialPeriod>().Add(new FinancialPeriod { FinancialPeriodID = 1, CompanyID = 1, PeriodName = "FY2026", StartDate = new(2026, 1, 1), EndDate = new(2026, 12, 31), Status = "Open" });

        var next = await service.CreatePeriodAsync(new PeriodUpsertDto("FY2027", new(2027, 1, 1), new(2027, 12, 31)));
        Assert.True(next.IsSuccess);
        Assert.Equal("Open", next.Value!.Status);

        Assert.Equal("CONFLICT", (await service.CreatePeriodAsync(new PeriodUpsertDto("Mid", new(2027, 6, 1), new(2028, 1, 31)))).ErrorCode);       // overlaps FY2027
        Assert.Equal("CONFLICT", (await service.CreatePeriodAsync(new PeriodUpsertDto("fy2026", new(2030, 1, 1), new(2030, 12, 31)))).ErrorCode);   // same name, any case
        Assert.Equal("VALIDATION", (await service.CreatePeriodAsync(new PeriodUpsertDto("Backwards", new(2031, 12, 31), new(2031, 1, 1)))).ErrorCode);
    }

    [Fact]
    public async Task The_dates_of_a_period_that_budgets_use_are_locked_but_its_name_can_change()
    {
        var (service, uow) = Setup();
        uow.Set<FinancialPeriod>().Add(new FinancialPeriod { FinancialPeriodID = 1, CompanyID = 1, PeriodName = "FY2026", StartDate = new(2026, 1, 1), EndDate = new(2026, 12, 31), Status = "Open" });
        uow.Set<Budget>().Add(new Budget { BudgetID = 1, CompanyID = 1, FinancialPeriodID = 1, BudgetName = "B", CurrencyCode = "EGP", Status = "Approved" });

        Assert.Equal("INVALID_STATE", (await service.UpdatePeriodAsync(1, new PeriodUpsertDto("FY2026", new(2026, 1, 1), new(2026, 11, 30)))).ErrorCode);
        Assert.True((await service.UpdatePeriodAsync(1, new PeriodUpsertDto("Fiscal Year 2026", new(2026, 1, 1), new(2026, 12, 31)))).IsSuccess);
    }

    // ---------- inventory ----------
    [Fact]
    public async Task An_item_needs_a_unique_sku_a_unit_and_a_category_from_this_company()
    {
        var (service, uow) = Setup();
        uow.Set<InventoryCategory>().AddRange(new[] { new InventoryCategory { InventoryCategoryID = 1, CompanyID = 1, CategoryName = "IT" }, new InventoryCategory { InventoryCategoryID = 2, CompanyID = 2, CategoryName = "Theirs" } });

        var created = await service.CreateItemAsync(new InventoryItemUpsertDto(1, " Laptop ", " LAP-1 ", null, "pcs", 5m));
        Assert.True(created.IsSuccess);
        Assert.Equal("Laptop", created.Value!.ItemName);
        Assert.Equal("LAP-1", created.Value.SKU);

        Assert.Equal("CONFLICT", (await service.CreateItemAsync(new InventoryItemUpsertDto(1, "Other", "lap-1", null, "pcs", null))).ErrorCode);   // SKU repeated, any case
        Assert.Equal("VALIDATION", (await service.CreateItemAsync(new InventoryItemUpsertDto(2, "X", "X-1", null, "pcs", null))).ErrorCode);     // another company's category
        Assert.Equal("VALIDATION", (await service.CreateItemAsync(new InventoryItemUpsertDto(null, "X", "X-2", null, " ", null))).ErrorCode);    // no unit
        Assert.Equal("VALIDATION", (await service.CreateItemAsync(new InventoryItemUpsertDto(null, "X", "X-3", null, "pcs", -1m))).ErrorCode);   // negative minimum
    }

    [Fact]
    public async Task An_item_or_warehouse_that_still_holds_stock_cannot_be_deactivated()
    {
        var (service, uow) = Setup();
        uow.Set<InventoryItem>().Add(new InventoryItem { ItemID = 1, CompanyID = 1, ItemName = "Laptop", SKU = "L1", UnitOfMeasure = "pcs", IsActive = true });
        uow.Set<Warehouse>().Add(new Warehouse { WarehouseID = 1, CompanyID = 1, WarehouseName = "Main", Status = "Active" });
        uow.Set<InventoryBalance>().Add(new InventoryBalance { InventoryBalanceID = 1, ItemID = 1, WarehouseID = 1, QuantityOnHand = 4m });

        Assert.Equal("INVALID_STATE", (await service.UpdateItemAsync(1, new InventoryItemUpsertDto(null, "Laptop", "L1", null, "pcs", null, false))).ErrorCode);
        Assert.Equal("INVALID_STATE", (await service.UpdateWarehouseAsync(1, new WarehouseUpsertDto("Main", null, "Inactive"))).ErrorCode);

        uow.Set<InventoryBalance>().Single().QuantityOnHand = 0m;
        Assert.True((await service.UpdateItemAsync(1, new InventoryItemUpsertDto(null, "Laptop", "L1", null, "pcs", null, false))).IsSuccess);
        Assert.True((await service.UpdateWarehouseAsync(1, new WarehouseUpsertDto("Main", null, "Inactive"))).IsSuccess);
    }

    [Fact]
    public async Task Another_companys_records_look_missing_and_names_only_clash_inside_one_company()
    {
        var (service, uow) = Setup();
        uow.Set<Warehouse>().AddRange(new[] { new Warehouse { WarehouseID = 1, CompanyID = 2, WarehouseName = "Main", Status = "Active" } });

        Assert.Equal("NOT_FOUND", (await service.UpdateWarehouseAsync(1, new WarehouseUpsertDto("Renamed", null))).ErrorCode);
        Assert.True((await service.CreateWarehouseAsync(new WarehouseUpsertDto("Main", "Cairo"))).IsSuccess);        // the other company's "Main" does not count
        Assert.Equal("CONFLICT", (await service.CreateWarehouseAsync(new WarehouseUpsertDto("main", null))).ErrorCode);
        Assert.Equal("VALIDATION", (await service.CreateWarehouseAsync(new WarehouseUpsertDto("X", null, "Closed"))).ErrorCode);
    }

    // ---------- cash accounts ----------
    [Fact]
    public async Task A_cash_account_has_a_valid_type_and_currency_and_its_opening_balance_locks_once_it_has_movements()
    {
        var (service, uow) = Setup();
        var created = await service.CreateCashAccountAsync(new CashAccountUpsertDto("Petty cash", "Cash", "egp", 500m));
        Assert.True(created.IsSuccess);
        Assert.Equal("EGP", created.Value!.CurrencyCode);
        Assert.Equal(500m, created.Value.CurrentBalance);

        Assert.Equal("VALIDATION", (await service.CreateCashAccountAsync(new CashAccountUpsertDto("X", "Crypto", "EGP", 0m))).ErrorCode);
        Assert.Equal("VALIDATION", (await service.CreateCashAccountAsync(new CashAccountUpsertDto("Y", "Bank", "EGYPT", 0m))).ErrorCode);

        var id = created.Value.CashAccountID;
        Assert.True((await service.UpdateCashAccountAsync(id, new CashAccountUpsertDto("Petty cash", "Cash", "EGP", 800m))).IsSuccess);   // still free to change

        uow.Set<CashTransaction>().Add(new CashTransaction { CashTransactionID = 1, CashAccountID = id, TransactionType = "Outgoing", Amount = 100m, Status = "Completed" });
        Assert.Equal("INVALID_STATE", (await service.UpdateCashAccountAsync(id, new CashAccountUpsertDto("Petty cash", "Cash", "EGP", 900m))).ErrorCode);
        Assert.Equal("INVALID_STATE", (await service.UpdateCashAccountAsync(id, new CashAccountUpsertDto("Petty cash", "Cash", "USD", 800m))).ErrorCode);
        var renamed = await service.UpdateCashAccountAsync(id, new CashAccountUpsertDto("Petty cash (HQ)", "Cash", "EGP", 800m));
        Assert.Equal(700m, renamed.Value!.CurrentBalance);   // 800 opening - 100 out
    }

    // ---------- chart of accounts ----------
    [Fact]
    public async Task An_account_has_a_unique_code_a_known_type_and_a_parent_that_does_not_loop()
    {
        var (service, _) = Setup();
        var assets = (await service.CreateAccountAsync(new AccountUpsertDto(null, "1000", "Assets", "Asset"))).Value!;
        var cash = (await service.CreateAccountAsync(new AccountUpsertDto(assets.AccountID, "1100", "Cash", "Asset"))).Value!;

        Assert.Equal("CONFLICT", (await service.CreateAccountAsync(new AccountUpsertDto(null, "1100", "Again", "Asset"))).ErrorCode);
        Assert.Equal("VALIDATION", (await service.CreateAccountAsync(new AccountUpsertDto(null, "9000", "Odd", "Misc"))).ErrorCode);
        Assert.Equal("VALIDATION", (await service.CreateAccountAsync(new AccountUpsertDto(999, "9100", "Orphan", "Asset"))).ErrorCode);
        Assert.Equal("VALIDATION", (await service.UpdateAccountAsync(assets.AccountID, new AccountUpsertDto(cash.AccountID, "1000", "Assets", "Asset"))).ErrorCode);   // would loop
        Assert.Equal("VALIDATION", (await service.UpdateAccountAsync(assets.AccountID, new AccountUpsertDto(assets.AccountID, "1000", "Assets", "Asset"))).ErrorCode);   // own parent
    }

    [Fact]
    public async Task The_code_and_type_of_an_account_with_postings_are_fixed_and_the_posting_accounts_stay_active()
    {
        var (service, uow) = Setup();
        uow.Set<Account>().AddRange(new[]
        {
            new Account { AccountID = 1, CompanyID = 1, AccountCode = "1100", AccountName = "Cash and Bank", AccountType = "Asset", IsActive = true },   // the configured cash account
            new Account { AccountID = 2, CompanyID = 1, AccountCode = "7000", AccountName = "Misc", AccountType = "Expense", IsActive = true },
        });
        uow.Set<LedgerEntryLine>().Add(new LedgerEntryLine { LedgerEntryLineID = 1, LedgerEntryID = 1, AccountID = 2, DebitAmount = 10m });

        Assert.Equal("INVALID_STATE", (await service.UpdateAccountAsync(2, new AccountUpsertDto(null, "7001", "Misc", "Expense"))).ErrorCode);   // code of a posted account
        Assert.Equal("INVALID_STATE", (await service.UpdateAccountAsync(2, new AccountUpsertDto(null, "7000", "Misc", "Asset"))).ErrorCode);     // type of a posted account
        Assert.True((await service.UpdateAccountAsync(2, new AccountUpsertDto(null, "7000", "Miscellaneous", "Expense"))).IsSuccess);            // the name is free
        Assert.Equal("INVALID_STATE", (await service.UpdateAccountAsync(1, new AccountUpsertDto(null, "1100", "Cash and Bank", "Asset", false))).ErrorCode);   // used by automatic posting
    }

    // ---------- cost centers and categories ----------
    [Fact]
    public async Task Cost_centers_and_expense_categories_need_a_name_and_a_department_of_this_company()
    {
        var (service, uow) = Setup();
        uow.Set<Department>().AddRange(new[] { new Department { DepartmentID = 5, CompanyID = 1, DepartmentName = "IT" }, new Department { DepartmentID = 6, CompanyID = 2, DepartmentName = "Theirs" } });

        Assert.True((await service.CreateCostCenterAsync(new CostCenterUpsertDto(5, "IT Ops", null))).IsSuccess);
        Assert.Equal("VALIDATION", (await service.CreateCostCenterAsync(new CostCenterUpsertDto(6, "Hack", null))).ErrorCode);
        Assert.Equal("CONFLICT", (await service.CreateCostCenterAsync(new CostCenterUpsertDto(null, "it ops", null))).ErrorCode);

        Assert.True((await service.CreateExpenseCategoryAsync(new ExpenseCategoryUpsertDto("Hardware", "Computers"))).IsSuccess);
        Assert.Equal("CONFLICT", (await service.CreateExpenseCategoryAsync(new ExpenseCategoryUpsertDto("HARDWARE", null))).ErrorCode);
        Assert.Equal("VALIDATION", (await service.CreateExpenseCategoryAsync(new ExpenseCategoryUpsertDto("  ", null))).ErrorCode);
        Assert.Single(await service.GetExpenseCategoriesAsync());
    }
}
