namespace Nuvanta.Application.DTOs;

// ---- what the screens send (identity and company are never part of a request: they come from the token) ----
/// <summary>The data to create or change a financial period.</summary>
public sealed record PeriodUpsertDto(string PeriodName, DateOnly StartDate, DateOnly EndDate);
/// <summary>The data to create or change a cost center.</summary>
public sealed record CostCenterUpsertDto(int? DepartmentID, string CostCenterName, string? Description);
/// <summary>The data to create or change an expense category.</summary>
public sealed record ExpenseCategoryUpsertDto(string CategoryName, string? Description);
/// <summary>The data to create or change an inventory category.</summary>
public sealed record InventoryCategoryUpsertDto(string CategoryName, string? Description, bool IsActive = true);
/// <summary>The data to create or change an inventory item.</summary>
public sealed record InventoryItemUpsertDto(int? InventoryCategoryID, string ItemName, string SKU, string? Description, string UnitOfMeasure, decimal? MinimumStockLevel, bool IsActive = true);
/// <summary>The data to create or change a warehouse.</summary>
public sealed record WarehouseUpsertDto(string WarehouseName, string? Location, string Status = "Active");
/// <summary>The data to create or change a cash account.</summary>
public sealed record CashAccountUpsertDto(string AccountName, string AccountType, string CurrencyCode, decimal OpeningBalance, bool IsActive = true);
/// <summary>The data to create or change a ledger account.</summary>
public sealed record AccountUpsertDto(int? ParentAccountID, string AccountCode, string AccountName, string AccountType, bool IsActive = true);

// ---- what comes back (existing read DTOs are reused where they fit) ----
/// <summary>An expense category as returned by the API.</summary>
public sealed record ExpenseCategoryDto(int CategoryID, string CategoryName, string? Description);
/// <summary>An inventory category as returned by the API.</summary>
public sealed record InventoryCategoryDto(int InventoryCategoryID, string CategoryName, string? Description, bool IsActive);
