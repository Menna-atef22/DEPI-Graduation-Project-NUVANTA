using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Nuvanta.API.Authorization;
using Nuvanta.Application.DTOs;
using Nuvanta.Application.Interfaces;
using Nuvanta.Application.Services;

namespace Nuvanta.API.Controllers
{
    [ApiController]
    [Route("api/v1/suppliers")]
    public class SuppliersController : ControllerBase
    {
        private readonly ISupplierService _suppliers;

        public SuppliersController(ISupplierService suppliers) => _suppliers = suppliers;

        [HasPermission("Supplier.View")]
        [HttpGet]
        public async Task<ActionResult<PagedResult<SupplierDto>>> GetAll([FromQuery] int companyId, [FromQuery] string? search, [FromQuery] string? status,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
        {
            if (page < 1 || pageSize < 1 || pageSize > 100)
                return BadRequest("Page must be >= 1 and pageSize must be between 1 and 100.");

            return Ok(await _suppliers.GetPagedAsync(companyId, search, status, page, pageSize, ct));
        }


        [HasPermission("Supplier.View")]
        [HttpGet("{id:int}")]
        public async Task<ActionResult<SupplierDetailDto>> GetById(int id, CancellationToken ct)
        {
            var supplier = await _suppliers.GetDetailAsync(id, ct);
            return supplier is null ? NotFound() : Ok(supplier);
        }

        [HasPermission("Supplier.Manage")]
        [HttpPost]
        public async Task<ActionResult<SupplierDto>> Create([FromBody] CreateSupplierDto dto, CancellationToken ct)
        {
            var result = await _suppliers.CreateAsync(dto, ct);
            if (!result.IsSuccess) return ToError(result.ErrorCode!, result.Error!);

            return CreatedAtAction(nameof(GetById), new { id = result.Value!.SupplierID }, result.Value);
        }

        [HasPermission("Supplier.Manage")]
        [HttpPut("{id:int}")]
        public async Task<ActionResult<SupplierDto>> Update(int id, [FromBody] UpdateSupplierDto dto, CancellationToken ct)
            => Respond(await _suppliers.UpdateAsync(id, dto, ct));

        protected ObjectResult ToError(string code, string message)
        {
            var status = code switch
            {
                "NOT_FOUND" => 404,
                "FORBIDDEN" => 403,
                "MAKER_CANNOT_APPROVE" => 403,
                "INVALID_STATE" => 409,
                "BUDGET_EXCEEDED" => 409,
                "CONFLICT" => 409,
                _ => 400
            };

            var problem = new ProblemDetails { Status = status, Title = message };
            problem.Extensions["errorCode"] = code;
            return StatusCode(status, problem);
        }

        protected ActionResult<T> Respond<T>(GenericResult<T> result)
        {
            if (!result.IsSuccess) return ToError(result.ErrorCode!, result.Error!);
            return Ok(result.Value);
        }
    }
}
