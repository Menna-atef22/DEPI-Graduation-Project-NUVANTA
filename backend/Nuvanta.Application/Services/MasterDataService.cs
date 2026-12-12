#pragma warning disable CS1591 // property names are self-describing; the types are documented
using Microsoft.Extensions.Options;
using Nuvanta.Application.Common;
using Nuvanta.Application.Common.Security;
using Nuvanta.Application.DTOs;
using Nuvanta.Application.Interfaces;
using Nuvanta.Domain.Entities;
using Nuvanta.Domain.Interfaces;

namespace Nuvanta.Application.Services;

/// <summary>
/// Reference data every other module points at. Rules: everything stays inside the caller's company, names (and SKUs, account codes)
/// are unique, and anything already used by transactions cannot be changed in a way that would rewrite history (dates of a period
/// with budgets, the code or type of an account with postings, the currency or opening balance of a cash account with movements,
/// deactivating an item or warehouse that still holds stock). Nothing here is ever deleted: deactivate instead.
/// </summary>
public sealed class MasterDataService : IMasterDataService
{
    public static readonly string[] AccountTypes = { "Asset", "Liability", "Equity", "Revenue", "Expense" };
    public static readonly string[] CashAccountTypes = { "Bank", "Cash" };
    public static readonly string[] WarehouseStatuses = { "Active", "Inactive" };

    private readonly IUnitOfWork _uow;
    private readonly ICurrentUserService _currentUser;
    private readonly FinanceSettings _finance;

    /// <summary>Creates the service with the dependencies it needs.</summary>
    public MasterDataService(IUnitOfWork uow, ICurrentUserService currentUser, IOptions<FinanceSettings> finance)
    {
        _uow = uow;
        _currentUser = currentUser;
        _finance = finance.Value;
    }

    private int CompanyId => _currentUser.CompanyId ?? throw new InvalidOperationException("No company in token.");
    private static string Clean(string value) => value.Trim();
    private static string? CleanOrNull(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    private static bool Same(string a, string b) => string.Equals(a.Trim(), b.Trim(), StringComparison.OrdinalIgnoreCase);
    private static GenericResult<T> Fail<T>(string code, string message) => GenericResult<T>.Failure(code, message);

    private static string? Required(string? value, string label, int max)
        => string.IsNullOrWhiteSpace(value) ? $"{label} is required." : value.Trim().Length > max ? $"{label} can be at most {max} characters." : null;

    // =====================================================================
    // financial periods
    // =====================================================================
    /// <inheritdoc />
    public async Task<GenericResult<FinancialPeriodDto>> CreatePeriodAsync(PeriodUpsertDto dto, CancellationToken ct = default)
    {
        var problem = CheckPeriod(dto);
        if (problem is not null) return Fail<FinancialPeriodDto>("VALIDATION", problem);
        var overlap = await PeriodConflictAsync(dto, null, ct);
        if (overlap is not null) return Fail<FinancialPeriodDto>("CONFLICT", overlap);

        var period = new FinancialPeriod { CompanyID = CompanyId, PeriodName = Clean(dto.PeriodName), StartDate = dto.StartDate, EndDate = dto.EndDate, Status = "Open" };
        await _uow.Repository<FinancialPeriod>().AddAsync(period, ct);
        await _uow.SaveChangesAsync(ct);
        return GenericResult<FinancialPeriodDto>.Success(ToDto(period));
    }

    /// <inheritdoc />
    public async Task<GenericResult<FinancialPeriodDto>> UpdatePeriodAsync(int id, PeriodUpsertDto dto, CancellationToken ct = default)
    {
        var period = await _uow.Repository<FinancialPeriod>().GetByIdAsync(id, ct);
        if (period is null || !_currentUser.IsInCompany(period.CompanyID)) return Fail<FinancialPeriodDto>("NOT_FOUND", "Financial period not found.");
        var problem = CheckPeriod(dto);
        if (problem is not null) return Fail<FinancialPeriodDto>("VALIDATION", problem);
        var overlap = await PeriodConflictAsync(dto, id, ct);
        if (overlap is not null) return Fail<FinancialPeriodDto>("CONFLICT", overlap);

        var datesChange = period.StartDate != dto.StartDate || period.EndDate != dto.EndDate;
        if (datesChange && (await _uow.Repository<Budget>().AnyAsync(b => b.FinancialPeriodID == id, ct)
                            || await _uow.Repository<LedgerEntry>().AnyAsync(e => e.FinancialPeriodID == id, ct)))
            return Fail<FinancialPeriodDto>("INVALID_STATE", "Budgets or ledger entries already use this period, so its dates cannot change. You can still rename it.");

        period.PeriodName = Clean(dto.PeriodName);
        period.StartDate = dto.StartDate;
        period.EndDate = dto.EndDate;
        await _uow.SaveChangesAsync(ct);
        return GenericResult<FinancialPeriodDto>.Success(ToDto(period));
    }

    private static string? CheckPeriod(PeriodUpsertDto dto)
        => Required(dto.PeriodName, "Name", 100) ?? (dto.EndDate < dto.StartDate ? "The end date must be on or after the start date." : null);

    private async Task<string?> PeriodConflictAsync(PeriodUpsertDto dto, int? exceptId, CancellationToken ct)
    {
        var companyId = CompanyId;
        var others = await _uow.Repository<FinancialPeriod>().FindAsync(p => p.CompanyID == companyId && (exceptId == null || p.FinancialPeriodID != exceptId), ct);
        if (others.Any(p => Same(p.PeriodName, dto.PeriodName))) return "A financial period with this name already exists.";
        var clash = others.FirstOrDefault(p => p.StartDate <= dto.EndDate && dto.StartDate <= p.EndDate);
        return clash is null ? null : $"The dates overlap \"{clash.PeriodName}\" ({clash.StartDate:yyyy-MM-dd} to {clash.EndDate:yyyy-MM-dd}).";
    }

    private static FinancialPeriodDto ToDto(FinancialPeriod p) => new(p.FinancialPeriodID, p.PeriodName, p.StartDate, p.EndDate, p.Status);

    // =====================================================================
    // expense categories
    // =====================================================================
    /// <inheritdoc />
    public async Task<IReadOnlyList<ExpenseCategoryDto>> GetExpenseCategoriesAsync(CancellationToken ct = default)
    {
        var companyId = CompanyId;
        return (await _uow.Repository<ExpenseCategory>().FindAsync(c => c.CompanyID == companyId, ct))
            .OrderBy(c => c.CategoryName).Select(ToDto).ToList();
    }

    /// <inheritdoc />
    public async Task<GenericResult<ExpenseCategoryDto>> CreateExpenseCategoryAsync(ExpenseCategoryUpsertDto dto, CancellationToken ct = default)
    {
        var problem = Required(dto.CategoryName, "Name", 100);
        if (problem is not null) return Fail<ExpenseCategoryDto>("VALIDATION", problem);
        var companyId = CompanyId;
        if ((await _uow.Repository<ExpenseCategory>().FindAsync(c => c.CompanyID == companyId, ct)).Any(c => Same(c.CategoryName, dto.CategoryName)))
            return Fail<ExpenseCategoryDto>("CONFLICT", "An expense category with this name already exists.");

        var category = new ExpenseCategory { CompanyID = companyId, CategoryName = Clean(dto.CategoryName), Description = CleanOrNull(dto.Description) };
        await _uow.Repository<ExpenseCategory>().AddAsync(category, ct);
        await _uow.SaveChangesAsync(ct);
        return GenericResult<ExpenseCategoryDto>.Success(ToDto(category));
    }

    /// <inheritdoc />
    public async Task<GenericResult<ExpenseCategoryDto>> UpdateExpenseCategoryAsync(int id, ExpenseCategoryUpsertDto dto, CancellationToken ct = default)
    {
        var category = await _uow.Repository<ExpenseCategory>().GetByIdAsync(id, ct);
        if (category is null || !_currentUser.IsInCompany(category.CompanyID)) return Fail<ExpenseCategoryDto>("NOT_FOUND", "Expense category not found.");
        var problem = Required(dto.CategoryName, "Name", 100);
        if (problem is not null) return Fail<ExpenseCategoryDto>("VALIDATION", problem);
        var companyId = CompanyId;
        if ((await _uow.Repository<ExpenseCategory>().FindAsync(c => c.CompanyID == companyId && c.CategoryID != id, ct)).Any(c => Same(c.CategoryName, dto.CategoryName)))
            return Fail<ExpenseCategoryDto>("CONFLICT", "An expense category with this name already exists.");

        category.CategoryName = Clean(dto.CategoryName);
        category.Description = CleanOrNull(dto.Description);
        await _uow.SaveChangesAsync(ct);
        return GenericResult<ExpenseCategoryDto>.Success(ToDto(category));
    }

    private static ExpenseCategoryDto ToDto(ExpenseCategory c) => new(c.CategoryID, c.CategoryName, c.Description);

    // =====================================================================
    // cost centers
    // =====================================================================
    /// <inheritdoc />
    public async Task<GenericResult<CostCenterDto>> CreateCostCenterAsync(CostCenterUpsertDto dto, CancellationToken ct = default)
    {
        var check = await CheckCostCenterAsync(dto, null, ct);
        if (check is not null) return Fail<CostCenterDto>(check.Value.Code, check.Value.Message);
        var center = new CostCenter { CompanyID = CompanyId, DepartmentID = dto.DepartmentID, CostCenterName = Clean(dto.CostCenterName), Description = CleanOrNull(dto.Description) };
        await _uow.Repository<CostCenter>().AddAsync(center, ct);
        await _uow.SaveChangesAsync(ct);
        return GenericResult<CostCenterDto>.Success(ToDto(center));
    }

    /// <inheritdoc />
    public async Task<GenericResult<CostCenterDto>> UpdateCostCenterAsync(int id, CostCenterUpsertDto dto, CancellationToken ct = default)
    {
        var center = await _uow.Repository<CostCenter>().GetByIdAsync(id, ct);
        if (center is null || !_currentUser.IsInCompany(center.CompanyID)) return Fail<CostCenterDto>("NOT_FOUND", "Cost center not found.");
        var check = await CheckCostCenterAsync(dto, id, ct);
        if (check is not null) return Fail<CostCenterDto>(check.Value.Code, check.Value.Message);

        center.DepartmentID = dto.DepartmentID;
        center.CostCenterName = Clean(dto.CostCenterName);
        center.Description = CleanOrNull(dto.Description);
        await _uow.SaveChangesAsync(ct);
        return GenericResult<CostCenterDto>.Success(ToDto(center));
    }

    private async Task<(string Code, string Message)?> CheckCostCenterAsync(CostCenterUpsertDto dto, int? exceptId, CancellationToken ct)
    {
        var problem = Required(dto.CostCenterName, "Name", 100);
        if (problem is not null) return ("VALIDATION", problem);
        var companyId = CompanyId;
        if (dto.DepartmentID is { } d && !await _uow.Repository<Department>().AnyAsync(x => x.DepartmentID == d && x.CompanyID == companyId, ct))
            return ("VALIDATION", "The department was not found in this company.");
        if ((await _uow.Repository<CostCenter>().FindAsync(c => c.CompanyID == companyId && (exceptId == null || c.CostCenterID != exceptId), ct)).Any(c => Same(c.CostCenterName, dto.CostCenterName)))
            return ("CONFLICT", "A cost center with this name already exists.");
        return null;
    }

    private static CostCenterDto ToDto(CostCenter c) => new(c.CostCenterID, c.CompanyID, c.DepartmentID, c.CostCenterName, c.Description);

    // =====================================================================
    // inventory: categories, items, warehouses
    // =====================================================================
    /// <inheritdoc />
    public async Task<IReadOnlyList<InventoryCategoryDto>> GetInventoryCategoriesAsync(CancellationToken ct = default)
    {
        var companyId = CompanyId;
        return (await _uow.Repository<InventoryCategory>().FindAsync(c => c.CompanyID == companyId, ct))
            .OrderBy(c => c.CategoryName).Select(ToDto).ToList();
    }

    /// <inheritdoc />
    public async Task<GenericResult<InventoryCategoryDto>> CreateInventoryCategoryAsync(InventoryCategoryUpsertDto dto, CancellationToken ct = default)
    {
        var check = await CheckInventoryCategoryAsync(dto, null, ct);
        if (check is not null) return Fail<InventoryCategoryDto>(check.Value.Code, check.Value.Message);
        var category = new InventoryCategory { CompanyID = CompanyId, CategoryName = Clean(dto.CategoryName), Description = CleanOrNull(dto.Description), IsActive = dto.IsActive };
        await _uow.Repository<InventoryCategory>().AddAsync(category, ct);
        await _uow.SaveChangesAsync(ct);
        return GenericResult<InventoryCategoryDto>.Success(ToDto(category));
    }

    /// <inheritdoc />
    public async Task<GenericResult<InventoryCategoryDto>> UpdateInventoryCategoryAsync(int id, InventoryCategoryUpsertDto dto, CancellationToken ct = default)
    {
        var category = await _uow.Repository<InventoryCategory>().GetByIdAsync(id, ct);
        if (category is null || !_currentUser.IsInCompany(category.CompanyID)) return Fail<InventoryCategoryDto>("NOT_FOUND", "Inventory category not found.");
        var check = await CheckInventoryCategoryAsync(dto, id, ct);
        if (check is not null) return Fail<InventoryCategoryDto>(check.Value.Code, check.Value.Message);

        category.CategoryName = Clean(dto.CategoryName);
        category.Description = CleanOrNull(dto.Description);
        category.IsActive = dto.IsActive;
        await _uow.SaveChangesAsync(ct);
        return GenericResult<InventoryCategoryDto>.Success(ToDto(category));
    }

    private async Task<(string Code, string Message)?> CheckInventoryCategoryAsync(InventoryCategoryUpsertDto dto, int? exceptId, CancellationToken ct)
    {
        var problem = Required(dto.CategoryName, "Name", 100);
        if (problem is not null) return ("VALIDATION", problem);
        var companyId = CompanyId;
        if ((await _uow.Repository<InventoryCategory>().FindAsync(c => c.CompanyID == companyId && (exceptId == null || c.InventoryCategoryID != exceptId), ct)).Any(c => Same(c.CategoryName, dto.CategoryName)))
            return ("CONFLICT", "An inventory category with this name already exists.");
        return null;
    }

    private static InventoryCategoryDto ToDto(InventoryCategory c) => new(c.InventoryCategoryID, c.CategoryName, c.Description, c.IsActive);

    /// <inheritdoc />
    public async Task<GenericResult<InventoryItemDto>> CreateItemAsync(InventoryItemUpsertDto dto, CancellationToken ct = default)
    {
        var check = await CheckItemAsync(dto, null, ct);
        if (check is not null) return Fail<InventoryItemDto>(check.Value.Code, check.Value.Message);
        var item = new InventoryItem
        {
            CompanyID = CompanyId, InventoryCategoryID = dto.InventoryCategoryID, ItemName = Clean(dto.ItemName), SKU = Clean(dto.SKU),
            Description = CleanOrNull(dto.Description), UnitOfMeasure = Clean(dto.UnitOfMeasure), MinimumStockLevel = dto.MinimumStockLevel, IsActive = dto.IsActive
        };
        await _uow.Repository<InventoryItem>().AddAsync(item, ct);
        await _uow.SaveChangesAsync(ct);
        return GenericResult<InventoryItemDto>.Success(ToDto(item, 0m));
    }

    /// <inheritdoc />
    public async Task<GenericResult<InventoryItemDto>> UpdateItemAsync(int id, InventoryItemUpsertDto dto, CancellationToken ct = default)
    {
        var item = await _uow.Repository<InventoryItem>().GetByIdAsync(id, ct);
        if (item is null || !_currentUser.IsInCompany(item.CompanyID)) return Fail<InventoryItemDto>("NOT_FOUND", "Item not found.");
        var check = await CheckItemAsync(dto, id, ct);
        if (check is not null) return Fail<InventoryItemDto>(check.Value.Code, check.Value.Message);

        var onHand = (await _uow.Repository<InventoryBalance>().FindAsync(b => b.ItemID == id, ct)).Sum(b => b.QuantityOnHand);
        if (!dto.IsActive && item.IsActive && onHand > 0)
            return Fail<InventoryItemDto>("INVALID_STATE", $"The item still has {onHand:0.##} in stock; move or issue it before deactivating.");

        item.InventoryCategoryID = dto.InventoryCategoryID;
        item.ItemName = Clean(dto.ItemName);
        item.SKU = Clean(dto.SKU);
        item.Description = CleanOrNull(dto.Description);
        item.UnitOfMeasure = Clean(dto.UnitOfMeasure);
        item.MinimumStockLevel = dto.MinimumStockLevel;
        item.IsActive = dto.IsActive;
        await _uow.SaveChangesAsync(ct);
        return GenericResult<InventoryItemDto>.Success(ToDto(item, onHand));
    }

    private async Task<(string Code, string Message)?> CheckItemAsync(InventoryItemUpsertDto dto, int? exceptId, CancellationToken ct)
    {
        var problem = Required(dto.ItemName, "Name", 200) ?? Required(dto.SKU, "SKU", 50) ?? Required(dto.UnitOfMeasure, "Unit of measure", 30);
        if (problem is not null) return ("VALIDATION", problem);
        if (dto.MinimumStockLevel is < 0) return ("VALIDATION", "The minimum stock level cannot be negative.");
        var companyId = CompanyId;
        if (dto.InventoryCategoryID is { } c && !await _uow.Repository<InventoryCategory>().AnyAsync(x => x.InventoryCategoryID == c && x.CompanyID == companyId, ct))
            return ("VALIDATION", "The category was not found in this company.");
        if ((await _uow.Repository<InventoryItem>().FindAsync(i => i.CompanyID == companyId && (exceptId == null || i.ItemID != exceptId), ct)).Any(i => Same(i.SKU, dto.SKU)))
            return ("CONFLICT", "Another item already uses this SKU.");
        return null;
    }

    private static InventoryItemDto ToDto(InventoryItem i, decimal onHand) => new(
        i.ItemID, i.CompanyID, i.InventoryCategoryID, i.ItemName, i.SKU, i.Description, i.UnitOfMeasure, i.MinimumStockLevel, i.IsActive, onHand);

    /// <inheritdoc />
    public async Task<GenericResult<WarehouseDto>> CreateWarehouseAsync(WarehouseUpsertDto dto, CancellationToken ct = default)
    {
        var check = await CheckWarehouseAsync(dto, null, ct);
        if (check is not null) return Fail<WarehouseDto>(check.Value.Code, check.Value.Message);
        var warehouse = new Warehouse { CompanyID = CompanyId, WarehouseName = Clean(dto.WarehouseName), Location = CleanOrNull(dto.Location), Status = dto.Status };
        await _uow.Repository<Warehouse>().AddAsync(warehouse, ct);
        await _uow.SaveChangesAsync(ct);
        return GenericResult<WarehouseDto>.Success(ToDto(warehouse));
    }

    /// <inheritdoc />
    public async Task<GenericResult<WarehouseDto>> UpdateWarehouseAsync(int id, WarehouseUpsertDto dto, CancellationToken ct = default)
    {
        var warehouse = await _uow.Repository<Warehouse>().GetByIdAsync(id, ct);
        if (warehouse is null || !_currentUser.IsInCompany(warehouse.CompanyID)) return Fail<WarehouseDto>("NOT_FOUND", "Warehouse not found.");
        var check = await CheckWarehouseAsync(dto, id, ct);
        if (check is not null) return Fail<WarehouseDto>(check.Value.Code, check.Value.Message);

        if (dto.Status != "Active" && warehouse.Status == "Active")
        {
            var held = (await _uow.Repository<InventoryBalance>().FindAsync(b => b.WarehouseID == id, ct)).Sum(b => b.QuantityOnHand);
            if (held > 0) return Fail<WarehouseDto>("INVALID_STATE", "The warehouse still holds stock; it cannot be deactivated.");
        }
        warehouse.WarehouseName = Clean(dto.WarehouseName);
        warehouse.Location = CleanOrNull(dto.Location);
        warehouse.Status = dto.Status;
        await _uow.SaveChangesAsync(ct);
        return GenericResult<WarehouseDto>.Success(ToDto(warehouse));
    }

    private async Task<(string Code, string Message)?> CheckWarehouseAsync(WarehouseUpsertDto dto, int? exceptId, CancellationToken ct)
    {
        var problem = Required(dto.WarehouseName, "Name", 100);
        if (problem is not null) return ("VALIDATION", problem);
        if (!WarehouseStatuses.Contains(dto.Status)) return ("VALIDATION", $"Status must be one of: {string.Join(", ", WarehouseStatuses)}.");
        var companyId = CompanyId;
        if ((await _uow.Repository<Warehouse>().FindAsync(w => w.CompanyID == companyId && (exceptId == null || w.WarehouseID != exceptId), ct)).Any(w => Same(w.WarehouseName, dto.WarehouseName)))
            return ("CONFLICT", "A warehouse with this name already exists.");
        return null;
    }

    private static WarehouseDto ToDto(Warehouse w) => new(w.WarehouseID, w.WarehouseName, w.Location, w.Status);

    // =====================================================================
    // cash accounts
    // =====================================================================
    /// <inheritdoc />
    public async Task<GenericResult<CashAccountDto>> CreateCashAccountAsync(CashAccountUpsertDto dto, CancellationToken ct = default)
    {
        var check = await CheckCashAccountAsync(dto, null, ct);
        if (check is not null) return Fail<CashAccountDto>(check.Value.Code, check.Value.Message);
        var account = new CashAccount
        {
            CompanyID = CompanyId, AccountName = Clean(dto.AccountName), AccountType = dto.AccountType,
            CurrencyCode = dto.CurrencyCode.Trim().ToUpperInvariant(), OpeningBalance = dto.OpeningBalance, IsActive = dto.IsActive
        };
        await _uow.Repository<CashAccount>().AddAsync(account, ct);
        await _uow.SaveChangesAsync(ct);
        return GenericResult<CashAccountDto>.Success(ToDto(account, account.OpeningBalance));
    }

    /// <inheritdoc />
    public async Task<GenericResult<CashAccountDto>> UpdateCashAccountAsync(int id, CashAccountUpsertDto dto, CancellationToken ct = default)
    {
        var account = await _uow.Repository<CashAccount>().GetByIdAsync(id, ct);
        if (account is null || !_currentUser.IsInCompany(account.CompanyID)) return Fail<CashAccountDto>("NOT_FOUND", "Cash account not found.");
        var check = await CheckCashAccountAsync(dto, id, ct);
        if (check is not null) return Fail<CashAccountDto>(check.Value.Code, check.Value.Message);

        var movements = await _uow.Repository<CashTransaction>().FindAsync(t => t.CashAccountID == id, ct);
        var currency = dto.CurrencyCode.Trim().ToUpperInvariant();
        if (movements.Count > 0 && (currency != account.CurrencyCode || dto.OpeningBalance != account.OpeningBalance))
            return Fail<CashAccountDto>("INVALID_STATE", "The account already has transactions, so its currency and opening balance cannot change.");

        account.AccountName = Clean(dto.AccountName);
        account.AccountType = dto.AccountType;
        account.CurrencyCode = currency;
        account.OpeningBalance = dto.OpeningBalance;
        account.IsActive = dto.IsActive;
        await _uow.SaveChangesAsync(ct);

        var balance = account.OpeningBalance
            + movements.Where(t => t.Status == "Completed" && t.TransactionType == "Incoming").Sum(t => t.Amount)
            - movements.Where(t => t.Status == "Completed" && t.TransactionType == "Outgoing").Sum(t => t.Amount);
        return GenericResult<CashAccountDto>.Success(ToDto(account, balance));
    }

    private async Task<(string Code, string Message)?> CheckCashAccountAsync(CashAccountUpsertDto dto, int? exceptId, CancellationToken ct)
    {
        var problem = Required(dto.AccountName, "Name", 100);
        if (problem is not null) return ("VALIDATION", problem);
        if (!CashAccountTypes.Contains(dto.AccountType)) return ("VALIDATION", $"Type must be one of: {string.Join(", ", CashAccountTypes)}.");
        if (string.IsNullOrWhiteSpace(dto.CurrencyCode) || dto.CurrencyCode.Trim().Length != 3 || !dto.CurrencyCode.Trim().All(char.IsLetter))
            return ("VALIDATION", "The currency must be a 3-letter code such as EGP or USD.");
        var companyId = CompanyId;
        if ((await _uow.Repository<CashAccount>().FindAsync(a => a.CompanyID == companyId && (exceptId == null || a.CashAccountID != exceptId), ct)).Any(a => Same(a.AccountName, dto.AccountName)))
            return ("CONFLICT", "A cash account with this name already exists.");
        return null;
    }

    private static CashAccountDto ToDto(CashAccount a, decimal balance) => new(a.CashAccountID, a.AccountName, a.AccountType, a.CurrencyCode, a.IsActive, balance);

    // =====================================================================
    // chart of accounts
    // =====================================================================
    /// <inheritdoc />
    public async Task<GenericResult<AccountDto>> CreateAccountAsync(AccountUpsertDto dto, CancellationToken ct = default)
    {
        var check = await CheckAccountAsync(dto, null, ct);
        if (check is not null) return Fail<AccountDto>(check.Value.Code, check.Value.Message);
        var account = new Account { CompanyID = CompanyId, ParentAccountID = dto.ParentAccountID, AccountCode = Clean(dto.AccountCode), AccountName = Clean(dto.AccountName), AccountType = dto.AccountType, IsActive = dto.IsActive };
        await _uow.Repository<Account>().AddAsync(account, ct);
        await _uow.SaveChangesAsync(ct);
        return GenericResult<AccountDto>.Success(ToDto(account));
    }

    /// <inheritdoc />
    public async Task<GenericResult<AccountDto>> UpdateAccountAsync(int id, AccountUpsertDto dto, CancellationToken ct = default)
    {
        var account = await _uow.Repository<Account>().GetByIdAsync(id, ct);
        if (account is null || !_currentUser.IsInCompany(account.CompanyID)) return Fail<AccountDto>("NOT_FOUND", "Account not found.");
        var check = await CheckAccountAsync(dto, id, ct);
        if (check is not null) return Fail<AccountDto>(check.Value.Code, check.Value.Message);

        var posted = await _uow.Repository<LedgerEntryLine>().AnyAsync(l => l.AccountID == id, ct);
        if (posted && (!Same(account.AccountCode, dto.AccountCode) || account.AccountType != dto.AccountType))
            return Fail<AccountDto>("INVALID_STATE", "Entries are already posted to this account, so its code and type cannot change.");
        if (!dto.IsActive && account.IsActive && new[] { _finance.CashAccountCode, _finance.PayablesAccountCode, _finance.DefaultExpenseAccountCode }.Any(c => Same(c, account.AccountCode)))
            return Fail<AccountDto>("INVALID_STATE", "This account is used for automatic posting (cash, payables or expense); it cannot be deactivated.");

        account.ParentAccountID = dto.ParentAccountID;
        account.AccountCode = Clean(dto.AccountCode);
        account.AccountName = Clean(dto.AccountName);
        account.AccountType = dto.AccountType;
        account.IsActive = dto.IsActive;
        await _uow.SaveChangesAsync(ct);
        return GenericResult<AccountDto>.Success(ToDto(account));
    }

    private async Task<(string Code, string Message)?> CheckAccountAsync(AccountUpsertDto dto, int? exceptId, CancellationToken ct)
    {
        var problem = Required(dto.AccountCode, "Code", 20) ?? Required(dto.AccountName, "Name", 150);
        if (problem is not null) return ("VALIDATION", problem);
        if (!AccountTypes.Contains(dto.AccountType)) return ("VALIDATION", $"Type must be one of: {string.Join(", ", AccountTypes)}.");
        var companyId = CompanyId;
        var all = await _uow.Repository<Account>().FindAsync(a => a.CompanyID == companyId, ct);
        if (all.Any(a => a.AccountID != exceptId && Same(a.AccountCode, dto.AccountCode))) return ("CONFLICT", "Another account already uses this code.");
        if (dto.ParentAccountID is { } parentId)
        {
            if (parentId == exceptId) return ("VALIDATION", "An account cannot be its own parent.");
            if (all.All(a => a.AccountID != parentId)) return ("VALIDATION", "The parent account was not found in this company.");
            // no loops: walking up from the parent must never reach the account being edited
            var byId = all.ToDictionary(a => a.AccountID);
            var cursor = (int?)parentId;
            for (var steps = 0; cursor is { } current && steps < 100; steps++)
            {
                if (current == exceptId) return ("VALIDATION", "That parent would make the accounts loop.");
                cursor = byId.GetValueOrDefault(current)?.ParentAccountID;
            }
        }
        return null;
    }

    private static AccountDto ToDto(Account a) => new(a.AccountID, a.ParentAccountID, a.AccountCode, a.AccountName, a.AccountType, a.IsActive);
}
