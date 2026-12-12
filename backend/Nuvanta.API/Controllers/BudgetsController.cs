using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Nuvanta.API.Authorization;
using Microsoft.EntityFrameworkCore.Metadata.Internal;
using Nuvanta.Application.DTOs;
using Nuvanta.Application.Interfaces;
using Nuvanta.Domain.Entities;
using System.Reflection.Metadata.Ecma335;
using System.Runtime.InteropServices;

namespace Nuvanta.API.Controllers
{
    /// <summary>Budgets, their allocations and the approval workflow, plus financial periods and department summaries.</summary>
    [Route("api/v1/budgets")]
    [ApiController]
    public class BudgetsController : ApiControllerBase
    {
        private readonly IBudgetServices _budgetServices;
        /// <summary>Creates the controller with the services it uses.</summary>
        public BudgetsController(IBudgetServices budgetServices )=>  _budgetServices = budgetServices;

        /// <summary>Lists the budgets the user may see, with period, status and department filters.</summary>
        /// <remarks>Route: <c>GET /api/v1/budgets</c>. Requires permission <c>Budget.View</c>.</remarks>
        [HasPermission("Budget.View")]
        [HttpGet]
        public async Task<ActionResult<PagedResult<BudgetDtos>>> GetAll([FromQuery] int? financialPeriodId, [FromQuery] string? status, [FromQuery] int? departmentId, [FromQuery] int page = 1, [FromQuery] int pageSize = 10,  CancellationToken ct = default)
        {
            if (page < 1 || pageSize < 1 || pageSize > 100)
                return BadRequest("Page must be >=1 and pageSize must be between 1 and 100");
            return Ok(await _budgetServices.GetBudgetsByCompanyAsync(CurrentCompanyId, financialPeriodId, status, departmentId, page, pageSize, ct));
        }

        /// <summary>Gets a budget with its allocations.</summary>
        /// <remarks>Route: <c>GET /api/v1/budgets/{budgetId:int}</c>. Requires permission <c>Budget.View</c>.</remarks>
        [HasPermission("Budget.View")]
        [HttpGet("{budgetId:int}")]
        public async Task<ActionResult<BudgetDetailDto>> GetBudgetDetails(int budgetId, CancellationToken ct = default)
        {
            var budgetDetails = await _budgetServices.GetBudgetDetailsAsync(budgetId, ct);
            return budgetDetails is null ? NotFound() : Ok(budgetDetails);
        }

        /// <summary>Creates a draft budget.</summary>
        /// <remarks>Route: <c>POST /api/v1/budgets</c>. Requires permission <c>Budget.Create</c>.</remarks>
        [HasPermission("Budget.Create")]
        [HttpPost]
        public async Task<ActionResult<BudgetDtos>> create([FromBody] CreatedBudgetDto dto,CancellationToken ct)
        {
            dto = dto with { CompanyID = CurrentCompanyId, CreatedBy = CurrentUserId };
            if (string.IsNullOrWhiteSpace(dto.BudgetName))
                return BadRequest("BudgetName Is Requird");

            if (string.IsNullOrWhiteSpace(dto.CurrencyCode))
                return BadRequest("CurrencyCode Is Required");

            if (dto.TotalAmount <= 0)
                return BadRequest("totalAmount Must ne greter than Zero");

            if (!await _budgetServices.PeriodExistsAsync(dto.CompanyID, dto.FinancialPeriodID, ct))
                return BadRequest("FinancialPeriodId does not exist for this company");

            var created = await _budgetServices.CreateAsync(dto, ct);
                return CreatedAtAction(nameof(GetBudgetDetails), new { budgetId = created.BudgetID }, created);
        }

        /// <summary>Changes a draft budget.</summary>
        /// <remarks>Route: <c>PUT /api/v1/budgets/{id:int}</c>. Requires permission <c>Budget.Create</c>.</remarks>
        [HasPermission("Budget.Create")]
        [HttpPut("{id:int}")]
        public async Task<ActionResult<BudgetDtos>> Update(int id , [FromBody] UpdateBudgetDto dto,CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(dto.BudgetName))
                return BadRequest("BudgetName is required.");
            if (string.IsNullOrWhiteSpace(dto.CurrencyCode))
                return BadRequest("CurrencyCode is required.");
            if (dto.TotalAmount <= 0)
                return BadRequest("TotalAmount must be greater than zero.");

            var result = await _budgetServices.UpdateAsync(id, dto, ct);

            if (!result.IsSuccess)
                return ToError(result.ErrorCode!, result.Error!);
            return Ok(result.Value);
        }

        /// <summary>Replaces the allocations of a draft budget.</summary>
        /// <remarks>Route: <c>POST /api/v1/budgets/{id:int}/allocations</c>. Requires permission <c>Budget.Create</c>.</remarks>
        [HasPermission("Budget.Create")]
        [HttpPost("{id:int}/allocations")]
        public async Task<ActionResult<BudgetDetailDto>> UpsertAllocations(int id, [FromBody] UpsertAllocationsDto dto,CancellationToken ct)
        {
            if (dto.Allocations is null || dto.Allocations.Count == 0)
                return BadRequest("At least one allocation is required.");

            var result = await _budgetServices.UpsertAllocationsAsync(id, dto, ct);
            if (!result.IsSuccess)
                return ToError(result.ErrorCode!, result.Error!);
            return Ok(result.Value);
        }

        /// <summary>Submits a draft budget for approval.</summary>
        /// <remarks>Route: <c>POST /api/v1/budgets/{id:int}/submit</c>. Requires permission <c>Budget.Create</c>.</remarks>
        [HasPermission("Budget.Create")]
        [HttpPost("{id:int}/submit")]
        public async Task<ActionResult<BudgetDtos>> submit(int id , CancellationToken ct)
        {
            var result = await _budgetServices.SubmitAsync(id, ct);
            if (!result.IsSuccess)
                return ToError(result.ErrorCode!, result.Error!);
            return Ok(result.Value);
        }

        /// <summary>Approves a submitted budget. The creator can never approve it (<c>MAKER_CANNOT_APPROVE</c>).</summary>
        /// <remarks>Route: <c>POST /api/v1/budgets/{id:int}/approve</c>. Requires permission <c>Budget.Approve</c>.</remarks>
        [HasPermission("Budget.Approve")]
        [HttpPost("{id:int}/approve")]
        public async Task<ActionResult<BudgetDtos>> approve(int id , [FromBody] ApproveBudgetDto dto,CancellationToken ct)
        {
            var result = await _budgetServices.ApproveAsync(id, dto with { UserId = CurrentUserId }, ct);
            if (!result.IsSuccess)
                return ToError(result.ErrorCode!, result.Error!);
            return Ok(result.Value);
        }

        /// <summary>The creator abandons a budget that was never approved.</summary>
        [HasPermission("Budget.Create")]
        [HttpPost("{id:int}/cancel")]
        public async Task<ActionResult<BudgetDtos>> Cancel(int id, CancellationToken ct)
        {
            var result = await _budgetServices.CancelAsync(id, ct);
            if (!result.IsSuccess) return ToError(result.ErrorCode!, result.Error!);
            return Ok(result.Value);
        }

        /// <summary>Rejects a submitted budget with a reason.</summary>
        /// <remarks>Route: <c>POST /api/v1/budgets/{id:int}/reject</c>. Requires permission <c>Budget.Approve</c>.</remarks>
        [HasPermission("Budget.Approve")]
        [HttpPost("{id:int}/reject")]
        public async Task<ActionResult<BudgetDtos>> Reject(int id, [FromBody] RejectBudgetDto dto, CancellationToken ct)
        {
            var result = await _budgetServices.RejectAsync(id, dto with { UserId = CurrentUserId }, ct);
            if (!result.IsSuccess) return ToError(result.ErrorCode!, result.Error!);
            return Ok(result.Value);
        }

        /// <summary>Lists the financial periods.</summary>
        /// <remarks>Route: <c>GET /api/v1/financial-periods</c>. Requires permission <c>Budget.View</c>.</remarks>
        [HasPermission("Budget.View")]
        [HttpGet("/api/v1/financial-periods")]
        public async Task<ActionResult<IReadOnlyList<FinancialPeriodDto>>> GetPeriods(CancellationToken ct)
            => Ok(await _budgetServices.GetPeriodsAsync(ct));

        /// <summary>Gets allocated, committed, spent and available amounts of a budget.</summary>
        /// <remarks>Route: <c>GET /api/v1/budgets/{id:int}/summary</c>. Requires permission <c>Budget.View</c>.</remarks>
        [HasPermission("Budget.View")]
        [HttpGet("{id:int}/summary")]
        public async Task<ActionResult<BudgetSummaryDto>> GetSummary(int id, CancellationToken ct)
        {
            var summary = await _budgetServices.GetSummaryAsync(id, ct);
            return summary is null ? NotFound() : Ok(summary);
        }

        /// <summary>Gets the budget position of one department.</summary>
        /// <remarks>Route: <c>GET /api/v1/departments/{id:int}/budget-summary</c>. Requires permission <c>Budget.View</c>.</remarks>
        [HasPermission("Budget.View")]
        [HttpGet("/api/v1/departments/{id:int}/budget-summary")]
        public async Task<ActionResult<DepartmentBudgetSummaryDto>> GetDepartmentSummary(int id, CancellationToken ct)
        {
            var summary = await _budgetServices.GetDepartmentSummaryAsync(id, ct);
            return summary is null ? NotFound() : Ok(summary);
        }

    }
}
