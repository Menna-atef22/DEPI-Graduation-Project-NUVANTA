using Microsoft.AspNetCore.Mvc;
using Nuvanta.API.Authorization;
using Nuvanta.Application.DTOs;
using Nuvanta.Application.Interfaces;

namespace Nuvanta.API.Controllers;

/// <summary>Supplier invoices and three-way matching.</summary>
[Route("api/v1/supplier-invoices")]
public class SupplierInvoicesController : ApiControllerBase
{
    private readonly ISupplierInvoiceService _invoices;
    /// <summary>Creates the controller with the services it uses.</summary>
    public SupplierInvoicesController(ISupplierInvoiceService invoices) => _invoices = invoices;

    /// <summary>Records a supplier invoice.</summary>
    /// <remarks>Route: <c>POST /api/v1/supplier-invoices</c>. Requires permission <c>Invoice.Manage</c>.</remarks>
    [HasPermission("Invoice.Manage")]
    [HttpPost]
    public async Task<ActionResult<SupplierInvoiceDetailDto>> Create([FromBody] CreateSupplierInvoiceDto dto, CancellationToken ct)
    {
        var result = await _invoices.CreateAsync(dto, ct);
        if (!result.IsSuccess) return ToError(result.ErrorCode!, result.Error!);
        return CreatedAtAction(nameof(GetById), new { id = result.Value!.Invoice.SupplierInvoiceID }, result.Value);
    }

    /// <summary>Lists invoices with supplier, status and due-date filters.</summary>
    /// <remarks>Route: <c>GET /api/v1/supplier-invoices</c>. Requires permission <c>Invoice.View</c>.</remarks>
    [HasPermission("Invoice.View")]
    [HttpGet]
    public async Task<ActionResult<PagedResult<SupplierInvoiceDto>>> GetAll(
        [FromQuery] int? supplierId, [FromQuery] string? status, [FromQuery] DateOnly? dueBefore,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
    {
        if (page < 1 || pageSize < 1 || pageSize > 100)
            return BadRequest("page must be >= 1 and pageSize must be between 1 and 100.");
        return Ok(await _invoices.GetPagedAsync(supplierId, status, dueBefore, page, pageSize, ct));
    }

    /// <summary>Gets an invoice with its lines.</summary>
    /// <remarks>Route: <c>GET /api/v1/supplier-invoices/{id:int}</c>. Requires permission <c>Invoice.View</c>.</remarks>
    [HasPermission("Invoice.View")]
    [HttpGet("{id:int}")]
    public async Task<ActionResult<SupplierInvoiceDetailDto>> GetById(int id, CancellationToken ct)
    {
        var invoice = await _invoices.GetDetailAsync(id, ct);
        return invoice is null ? NotFound() : Ok(invoice);
    }

    /// <summary>Matches the invoice with its order and receipt (three-way matching).</summary>
    /// <remarks>Route: <c>POST /api/v1/supplier-invoices/{id:int}/validate</c>. Requires permission <c>Invoice.Manage</c>.</remarks>
    [HasPermission("Invoice.Manage")]
    [HttpPost("{id:int}/validate")]
    public async Task<ActionResult<SupplierInvoiceDetailDto>> Validate(int id, CancellationToken ct)
        => Respond(await _invoices.ValidateAsync(id, ct));
}
