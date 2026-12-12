using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Nuvanta.API.Authorization;
using Nuvanta.Application.DTOs;
using Nuvanta.Application.Interfaces;
using Nuvanta.Application.Services;

namespace Nuvanta.API.Controllers
{
    /// <summary>Suppliers of the company.</summary>
    [Route("api/v1/suppliers")]
    public class SuppliersController : ApiControllerBase
    {
        private readonly ISupplierService _suppliers;

        /// <summary>Creates the controller with the services it uses.</summary>
        public SuppliersController(ISupplierService suppliers) => _suppliers = suppliers;

        /// <summary>Lists suppliers with search and status filters.</summary>
        /// <remarks>Route: <c>GET /api/v1/suppliers</c>. Requires permission <c>Supplier.View</c>.</remarks>
        [HasPermission("Supplier.View")]
        [HttpGet]
        public async Task<ActionResult<PagedResult<SupplierDto>>> GetAll([FromQuery] string? search, [FromQuery] string? status,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
        {
            if (page < 1 || pageSize < 1 || pageSize > 100)
                return BadRequest("Page must be >= 1 and pageSize must be between 1 and 100.");

            return Ok(await _suppliers.GetPagedAsync(CurrentCompanyId, search, status, page, pageSize, ct));
        }


        /// <summary>Gets a supplier with its summary.</summary>
        /// <remarks>Route: <c>GET /api/v1/suppliers/{id:int}</c>. Requires permission <c>Supplier.View</c>.</remarks>
        [HasPermission("Supplier.View")]
        [HttpGet("{id:int}")]
        public async Task<ActionResult<SupplierDetailDto>> GetById(int id, CancellationToken ct)
        {
            var supplier = await _suppliers.GetDetailAsync(id, ct);
            return supplier is null ? NotFound() : Ok(supplier);
        }

        /// <summary>Creates a supplier.</summary>
        /// <remarks>Route: <c>POST /api/v1/suppliers</c>. Requires permission <c>Supplier.Manage</c>.</remarks>
        [HasPermission("Supplier.Manage")]
        [HttpPost]
        public async Task<ActionResult<SupplierDto>> Create([FromBody] CreateSupplierDto dto, CancellationToken ct)
        {
            var result = await _suppliers.CreateAsync(dto with { CompanyID = CurrentCompanyId }, ct);
            if (!result.IsSuccess) return ToError(result.ErrorCode!, result.Error!);

            return CreatedAtAction(nameof(GetById), new { id = result.Value!.SupplierID }, result.Value);
        }

        /// <summary>Changes a supplier.</summary>
        /// <remarks>Route: <c>PUT /api/v1/suppliers/{id:int}</c>. Requires permission <c>Supplier.Manage</c>.</remarks>
        [HasPermission("Supplier.Manage")]
        [HttpPut("{id:int}")]
        public async Task<ActionResult<SupplierDto>> Update(int id, [FromBody] UpdateSupplierDto dto, CancellationToken ct)
            => Respond(await _suppliers.UpdateAsync(id, dto, ct));

    }
}
