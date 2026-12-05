using Nuvanta.Application.DTOs;
using Nuvanta.Application.Services;

namespace Nuvanta.Application.Interfaces;

/// <summary>Creating and editing the reference data everything else points at (FR-INV-001, FR-BUD-001, FR-ACC-002, cash accounts).</summary>
public interface IMasterDataService
{
    Task<GenericResult<FinancialPeriodDto>> CreatePeriodAsync(PeriodUpsertDto dto, CancellationToken ct = default);
    Task<GenericResult<FinancialPeriodDto>> UpdatePeriodAsync(int id, PeriodUpsertDto dto, CancellationToken ct = default);

    Task<IReadOnlyList<ExpenseCategoryDto>> GetExpenseCategoriesAsync(CancellationToken ct = default);
    Task<GenericResult<ExpenseCategoryDto>> CreateExpenseCategoryAsync(ExpenseCategoryUpsertDto dto, CancellationToken ct = default);
    Task<GenericResult<ExpenseCategoryDto>> UpdateExpenseCategoryAsync(int id, ExpenseCategoryUpsertDto dto, CancellationToken ct = default);

    Task<GenericResult<CostCenterDto>> CreateCostCenterAsync(CostCenterUpsertDto dto, CancellationToken ct = default);
    Task<GenericResult<CostCenterDto>> UpdateCostCenterAsync(int id, CostCenterUpsertDto dto, CancellationToken ct = default);

    Task<IReadOnlyList<InventoryCategoryDto>> GetInventoryCategoriesAsync(CancellationToken ct = default);
    Task<GenericResult<InventoryCategoryDto>> CreateInventoryCategoryAsync(InventoryCategoryUpsertDto dto, CancellationToken ct = default);
    Task<GenericResult<InventoryCategoryDto>> UpdateInventoryCategoryAsync(int id, InventoryCategoryUpsertDto dto, CancellationToken ct = default);

    Task<GenericResult<InventoryItemDto>> CreateItemAsync(InventoryItemUpsertDto dto, CancellationToken ct = default);
    Task<GenericResult<InventoryItemDto>> UpdateItemAsync(int id, InventoryItemUpsertDto dto, CancellationToken ct = default);

    Task<GenericResult<WarehouseDto>> CreateWarehouseAsync(WarehouseUpsertDto dto, CancellationToken ct = default);
    Task<GenericResult<WarehouseDto>> UpdateWarehouseAsync(int id, WarehouseUpsertDto dto, CancellationToken ct = default);

    Task<GenericResult<CashAccountDto>> CreateCashAccountAsync(CashAccountUpsertDto dto, CancellationToken ct = default);
    Task<GenericResult<CashAccountDto>> UpdateCashAccountAsync(int id, CashAccountUpsertDto dto, CancellationToken ct = default);

    Task<GenericResult<AccountDto>> CreateAccountAsync(AccountUpsertDto dto, CancellationToken ct = default);
    Task<GenericResult<AccountDto>> UpdateAccountAsync(int id, AccountUpsertDto dto, CancellationToken ct = default);
}
