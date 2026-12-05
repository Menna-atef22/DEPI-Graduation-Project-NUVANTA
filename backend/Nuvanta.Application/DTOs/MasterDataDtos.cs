namespace Nuvanta.Application.DTOs;

// ---- what the screens send (identity and company are never part of a request: they come from the token) ----
public sealed record PeriodUpsertDto(string PeriodName, DateOnly StartDate, DateOnly EndDate);
public sealed record CostCenterUpsertDto(int? DepartmentID, string CostCenterName, string? Description);
public sealed record ExpenseCategoryUpsertDto(string CategoryName, string? Description);
public sealed record InventoryCategoryUpsertDto(string CategoryName, string? Description, bool IsActive = true);
public sealed record InventoryItemUpsertDto(int? InventoryCategoryID, string ItemName, string SKU, string? Description, string UnitOfMeasure, decimal? MinimumStockLevel, bool IsActive = true);
public sealed record WarehouseUpsertDto(string WarehouseName, string? Location, string Status = "Active");
public sealed record CashAccountUpsertDto(string AccountName, string AccountType, string CurrencyCode, decimal OpeningBalance, bool IsActive = true);
public sealed record AccountUpsertDto(int? ParentAccountID, string AccountCode, string AccountName, string AccountType, bool IsActive = true);

// ---- what comes back (existing read DTOs are reused where they fit) ----
public sealed record ExpenseCategoryDto(int CategoryID, string CategoryName, string? Description);
public sealed record InventoryCategoryDto(int InventoryCategoryID, string CategoryName, string? Description, bool IsActive);
