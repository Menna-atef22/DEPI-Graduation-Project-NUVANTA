using Nuvanta.Application.DTOs;
using Nuvanta.Application.Services;
using System;
using System.Collections.Generic;
using System.Text;

namespace Nuvanta.Application.Interfaces
{
    public interface IGoodsReceiptService
    {
        Task<GenericResult<GoodsReceiptDetailDto>> CreateAsync(CreateGoodsReceiptDto dto, CancellationToken ct = default);
        Task<GoodsReceiptDetailDto?> GetDetailAsync(int id, CancellationToken ct = default);
    }
}
