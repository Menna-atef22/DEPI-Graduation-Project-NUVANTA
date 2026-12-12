using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Nuvanta.API.Authorization;
using Nuvanta.Application.DTOs;
using Nuvanta.Application.Interfaces;
using Nuvanta.Application.Services;

namespace Nuvanta.API.Controllers
{
    /// <summary>Goods receipts that increase stock for a purchase order.</summary>
    [Route("api/v1/goods-receipts")]
    public class GoodsReceiptsController : ApiControllerBase
    {
        private readonly IGoodsReceiptService _receipts;

        /// <summary>Creates the controller with the services it uses.</summary>
        public GoodsReceiptsController(IGoodsReceiptService receipts) => _receipts = receipts;

        /// <summary>Records the receipt of goods for a purchase order and updates the stock.</summary>
        /// <remarks>Route: <c>POST /api/v1/goods-receipts</c>. Requires permission <c>Receipt.Record</c>.</remarks>
        [HasPermission("Receipt.Record")]
        [HttpPost]
        public async Task<ActionResult<GoodsReceiptDetailDto>> Create([FromBody] CreateGoodsReceiptDto dto, CancellationToken ct)
        {
            var result = await _receipts.CreateAsync(dto with { ReceivedBy = CurrentUserId }, ct);
            if (!result.IsSuccess) return ToError(result.ErrorCode!, result.Error!);

            return CreatedAtAction(nameof(GetById), new { id = result.Value!.Receipt.GoodsReceiptID }, result.Value);
        }

        /// <summary>Gets a goods receipt with its lines.</summary>
        /// <remarks>Route: <c>GET /api/v1/goods-receipts/{id:int}</c>. Requires permission <c>Receipt.View</c>.</remarks>
        [HasPermission("Receipt.View")]
        [HttpGet("{id:int}")]
        public async Task<ActionResult<GoodsReceiptDetailDto>> GetById(int id, CancellationToken ct)
        {
            var receipt = await _receipts.GetDetailAsync(id, ct);
            return receipt is null ? NotFound() : Ok(receipt);
        }

    }
}
