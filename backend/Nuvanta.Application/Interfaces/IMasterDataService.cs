using Nuvanta.Application.DTOs;
using Nuvanta.Application.Services;

namespace Nuvanta.Application.Interfaces;

/// <summary>Creating and editing the reference data everything else points at (FR-INV-001, FR-BUD-001, FR-ACC-002, cash accounts).</summary>
public interface IMasterDataService
{
    /// <summary>
    /// Creates a financial period in the company.
    /// </summary>
    /// <returns>The created record or a failure such as a duplicate code.</returns>
    Task<GenericResult<FinancialPeriodDto>> CreatePeriodAsync(PeriodUpsertDto dto, CancellationToken ct = default);
    /// <summary>
    /// Changes a financial period.
    /// </summary>
    /// <returns>The updated record or a failure.</returns>
    Task<GenericResult<FinancialPeriodDto>> UpdatePeriodAsync(int id, PeriodUpsertDto dto, CancellationToken ct = default);

    /// <summary>
    /// Lists the expense categories of the company.
    /// </summary>
    /// <returns>The list.</returns>
    Task<IReadOnlyList<ExpenseCategoryDto>> GetExpenseCategoriesAsync(CancellationToken ct = default);
    /// <summary>
    /// Creates a expense category in the company.
    /// </summary>
    /// <returns>The created record or a failure such as a duplicate code.</returns>
    Task<GenericResult<ExpenseCategoryDto>> CreateExpenseCategoryAsync(ExpenseCategoryUpsertDto dto, CancellationToken ct = default);
    /// <summary>
    /// Changes a expense category.
    /// </summary>
    /// <returns>The updated record or a failure.</returns>
    Task<GenericResult<ExpenseCategoryDto>> UpdateExpenseCategoryAsync(int id, ExpenseCategoryUpsertDto dto, CancellationToken ct = default);

    /// <summary>
    /// Creates a cost center in the company.
    /// </summary>
    /// <returns>The created record or a failure such as a duplicate code.</returns>
    Task<GenericResult<CostCenterDto>> CreateCostCenterAsync(CostCenterUpsertDto dto, CancellationToken ct = default);
    /// <summary>
    /// Changes a cost center.
    /// </summary>
    /// <returns>The updated record or a failure.</returns>
    Task<GenericResult<CostCenterDto>> UpdateCostCenterAsync(int id, CostCenterUpsertDto dto, CancellationToken ct = default);

    /// <summary>
    /// Lists the inventory categories of the company.
    /// </summary>
    /// <returns>The list.</returns>
    Task<IReadOnlyList<InventoryCategoryDto>> GetInventoryCategoriesAsync(CancellationToken ct = default);
    /// <summary>
    /// Creates a inventory category in the company.
    /// </summary>
    /// <returns>The created record or a failure such as a duplicate code.</returns>
    Task<GenericResult<InventoryCategoryDto>> CreateInventoryCategoryAsync(InventoryCategoryUpsertDto dto, CancellationToken ct = default);
    /// <summary>
    /// Changes a inventory category.
    /// </summary>
    /// <returns>The updated record or a failure.</returns>
    Task<GenericResult<InventoryCategoryDto>> UpdateInventoryCategoryAsync(int id, InventoryCategoryUpsertDto dto, CancellationToken ct = default);

    /// <summary>
    /// Creates a inventory item in the company.
    /// </summary>
    /// <returns>The created record or a failure such as a duplicate code.</returns>
    Task<GenericResult<InventoryItemDto>> CreateItemAsync(InventoryItemUpsertDto dto, CancellationToken ct = default);
    /// <summary>
    /// Changes a inventory item.
    /// </summary>
    /// <returns>The updated record or a failure.</returns>
    Task<GenericResult<InventoryItemDto>> UpdateItemAsync(int id, InventoryItemUpsertDto dto, CancellationToken ct = default);

    /// <summary>
    /// Creates a warehouse in the company.
    /// </summary>
    /// <returns>The created record or a failure such as a duplicate code.</returns>
    Task<GenericResult<WarehouseDto>> CreateWarehouseAsync(WarehouseUpsertDto dto, CancellationToken ct = default);
    /// <summary>
    /// Changes a warehouse.
    /// </summary>
    /// <returns>The updated record or a failure.</returns>
    Task<GenericResult<WarehouseDto>> UpdateWarehouseAsync(int id, WarehouseUpsertDto dto, CancellationToken ct = default);

    /// <summary>
    /// Creates a cash account in the company.
    /// </summary>
    /// <returns>The created record or a failure such as a duplicate code.</returns>
    Task<GenericResult<CashAccountDto>> CreateCashAccountAsync(CashAccountUpsertDto dto, CancellationToken ct = default);
    /// <summary>
    /// Changes a cash account.
    /// </summary>
    /// <returns>The updated record or a failure.</returns>
    Task<GenericResult<CashAccountDto>> UpdateCashAccountAsync(int id, CashAccountUpsertDto dto, CancellationToken ct = default);

    /// <summary>
    /// Creates a ledger account in the company.
    /// </summary>
    /// <returns>The created record or a failure such as a duplicate code.</returns>
    Task<GenericResult<AccountDto>> CreateAccountAsync(AccountUpsertDto dto, CancellationToken ct = default);
    /// <summary>
    /// Changes a ledger account.
    /// </summary>
    /// <returns>The updated record or a failure.</returns>
    Task<GenericResult<AccountDto>> UpdateAccountAsync(int id, AccountUpsertDto dto, CancellationToken ct = default);
}
