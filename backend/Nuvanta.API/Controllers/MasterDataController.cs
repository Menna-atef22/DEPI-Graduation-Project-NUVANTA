using Microsoft.AspNetCore.Mvc;
using Nuvanta.API.Authorization;
using Nuvanta.Application.DTOs;
using Nuvanta.Application.Interfaces;
using Nuvanta.Application.Services;

namespace Nuvanta.API.Controllers;

/// <summary>
/// Creating and editing reference data: financial periods, expense categories, cost centers, inventory categories / items /
/// warehouses, cash accounts and the chart of accounts. Each write needs the matching "Manage" permission; nothing is deleted
/// (deactivate instead) and the company always comes from the token.
/// </summary>
[Route("api/v1")]
public class MasterDataController : ApiControllerBase
{
    private readonly IMasterDataService _data;
    public MasterDataController(IMasterDataService data) => _data = data;

    private ActionResult<T> Created<T>(GenericResult<T> result)
        => result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : ToError(result.ErrorCode!, result.Error!);

    // ---------- financial periods ----------
    [HasPermission("Budget.Manage")]
    [HttpPost("financial-periods")]
    public async Task<ActionResult<FinancialPeriodDto>> CreatePeriod([FromBody] PeriodUpsertDto dto, CancellationToken ct) => Created(await _data.CreatePeriodAsync(dto, ct));

    [HasPermission("Budget.Manage")]
    [HttpPut("financial-periods/{id:int}")]
    public async Task<ActionResult<FinancialPeriodDto>> UpdatePeriod(int id, [FromBody] PeriodUpsertDto dto, CancellationToken ct) => Respond(await _data.UpdatePeriodAsync(id, dto, ct));

    // ---------- expense categories ----------
    [HasPermission("Budget.View", "Budget.Manage")]
    [HttpGet("expense-categories")]
    public async Task<ActionResult<IReadOnlyList<ExpenseCategoryDto>>> ExpenseCategories(CancellationToken ct) => Ok(await _data.GetExpenseCategoriesAsync(ct));

    [HasPermission("Budget.Manage")]
    [HttpPost("expense-categories")]
    public async Task<ActionResult<ExpenseCategoryDto>> CreateExpenseCategory([FromBody] ExpenseCategoryUpsertDto dto, CancellationToken ct) => Created(await _data.CreateExpenseCategoryAsync(dto, ct));

    [HasPermission("Budget.Manage")]
    [HttpPut("expense-categories/{id:int}")]
    public async Task<ActionResult<ExpenseCategoryDto>> UpdateExpenseCategory(int id, [FromBody] ExpenseCategoryUpsertDto dto, CancellationToken ct) => Respond(await _data.UpdateExpenseCategoryAsync(id, dto, ct));

    // ---------- cost centers (reading stays at GET /cost-centers) ----------
    [HasPermission("Budget.Manage")]
    [HttpPost("cost-centers")]
    public async Task<ActionResult<CostCenterDto>> CreateCostCenter([FromBody] CostCenterUpsertDto dto, CancellationToken ct) => Created(await _data.CreateCostCenterAsync(dto, ct));

    [HasPermission("Budget.Manage")]
    [HttpPut("cost-centers/{id:int}")]
    public async Task<ActionResult<CostCenterDto>> UpdateCostCenter(int id, [FromBody] CostCenterUpsertDto dto, CancellationToken ct) => Respond(await _data.UpdateCostCenterAsync(id, dto, ct));

    // ---------- inventory ----------
    [HasPermission("Inventory.View", "Inventory.Manage")]
    [HttpGet("inventory/categories")]
    public async Task<ActionResult<IReadOnlyList<InventoryCategoryDto>>> InventoryCategories(CancellationToken ct) => Ok(await _data.GetInventoryCategoriesAsync(ct));

    [HasPermission("Inventory.Manage")]
    [HttpPost("inventory/categories")]
    public async Task<ActionResult<InventoryCategoryDto>> CreateInventoryCategory([FromBody] InventoryCategoryUpsertDto dto, CancellationToken ct) => Created(await _data.CreateInventoryCategoryAsync(dto, ct));

    [HasPermission("Inventory.Manage")]
    [HttpPut("inventory/categories/{id:int}")]
    public async Task<ActionResult<InventoryCategoryDto>> UpdateInventoryCategory(int id, [FromBody] InventoryCategoryUpsertDto dto, CancellationToken ct) => Respond(await _data.UpdateInventoryCategoryAsync(id, dto, ct));

    [HasPermission("Inventory.Manage")]
    [HttpPost("inventory/items")]
    public async Task<ActionResult<InventoryItemDto>> CreateItem([FromBody] InventoryItemUpsertDto dto, CancellationToken ct) => Created(await _data.CreateItemAsync(dto, ct));

    [HasPermission("Inventory.Manage")]
    [HttpPut("inventory/items/{id:int}")]
    public async Task<ActionResult<InventoryItemDto>> UpdateItem(int id, [FromBody] InventoryItemUpsertDto dto, CancellationToken ct) => Respond(await _data.UpdateItemAsync(id, dto, ct));

    [HasPermission("Inventory.Manage")]
    [HttpPost("inventory/warehouses")]
    public async Task<ActionResult<WarehouseDto>> CreateWarehouse([FromBody] WarehouseUpsertDto dto, CancellationToken ct) => Created(await _data.CreateWarehouseAsync(dto, ct));

    [HasPermission("Inventory.Manage")]
    [HttpPut("inventory/warehouses/{id:int}")]
    public async Task<ActionResult<WarehouseDto>> UpdateWarehouse(int id, [FromBody] WarehouseUpsertDto dto, CancellationToken ct) => Respond(await _data.UpdateWarehouseAsync(id, dto, ct));

    // ---------- cash accounts (reading stays at GET /cash-transactions/accounts) ----------
    [HasPermission("Cash.Manage")]
    [HttpPost("cash-accounts")]
    public async Task<ActionResult<CashAccountDto>> CreateCashAccount([FromBody] CashAccountUpsertDto dto, CancellationToken ct) => Created(await _data.CreateCashAccountAsync(dto, ct));

    [HasPermission("Cash.Manage")]
    [HttpPut("cash-accounts/{id:int}")]
    public async Task<ActionResult<CashAccountDto>> UpdateCashAccount(int id, [FromBody] CashAccountUpsertDto dto, CancellationToken ct) => Respond(await _data.UpdateCashAccountAsync(id, dto, ct));

    // ---------- chart of accounts (reading stays at GET /ledger/accounts) ----------
    [HasPermission("Ledger.Manage")]
    [HttpPost("ledger/accounts")]
    public async Task<ActionResult<AccountDto>> CreateAccount([FromBody] AccountUpsertDto dto, CancellationToken ct) => Created(await _data.CreateAccountAsync(dto, ct));

    [HasPermission("Ledger.Manage")]
    [HttpPut("ledger/accounts/{id:int}")]
    public async Task<ActionResult<AccountDto>> UpdateAccount(int id, [FromBody] AccountUpsertDto dto, CancellationToken ct) => Respond(await _data.UpdateAccountAsync(id, dto, ct));
}
