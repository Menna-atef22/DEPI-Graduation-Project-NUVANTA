using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Nuvanta.API.Authorization;
using Nuvanta.Application.DTOs;
using Nuvanta.Application.Interfaces;
using Nuvanta.Application.Services;

namespace Nuvanta.API.Controllers
{
    [ApiController]
    [Route("api/v1/goods-receipts")]
    public class GoodsReceiptsController : ControllerBase
    {
        private readonly IGoodsReceiptService _receipts;

        public GoodsReceiptsController(IGoodsReceiptService receipts) => _receipts = receipts;

        [HasPermission("Receipt.Record")]
        [HttpPost]
        public async Task<ActionResult<GoodsReceiptDetailDto>> Create([FromBody] CreateGoodsReceiptDto dto, CancellationToken ct)
        {
            var result = await _receipts.CreateAsync(dto, ct);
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
