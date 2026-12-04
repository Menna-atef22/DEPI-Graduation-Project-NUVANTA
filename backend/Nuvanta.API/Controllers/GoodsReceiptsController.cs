using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Nuvanta.API.Authorization;
using Nuvanta.Application.DTOs;
using Nuvanta.Application.Interfaces;
using Nuvanta.Application.Services;

namespace Nuvanta.API.Controllers
{
    [Route("api/v1/goods-receipts")]
    public class GoodsReceiptsController : ApiControllerBase
    {
        private readonly IGoodsReceiptService _receipts;

        public GoodsReceiptsController(IGoodsReceiptService receipts) => _receipts = receipts;

        [HasPermission("Receipt.Record")]
        [HttpPost]
        public async Task<ActionResult<GoodsReceiptDetailDto>> Create([FromBody] CreateGoodsReceiptDto dto, CancellationToken ct)
        {
            var result = await _receipts.CreateAsync(dto with { ReceivedBy = CurrentUserId }, ct);
            if (!result.IsSuccess) return ToError(result.ErrorCode!, result.Error!);

            return CreatedAtAction(nameof(GetById), new { id = result.Value!.Receipt.GoodsReceiptID }, result.Value);
        }

        [HasPermission("Receipt.View")]
        [HttpGet("{id:int}")]
        public async Task<ActionResult<GoodsReceiptDetailDto>> GetById(int id, CancellationToken ct)
        {
            var receipt = await _receipts.GetDetailAsync(id, ct);
            return receipt is null ? NotFound() : Ok(receipt);
        }

    }
}
