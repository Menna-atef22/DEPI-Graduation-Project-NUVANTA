using Nuvanta.Application.DTOs;
using Nuvanta.Application.Services;
using System;
using System.Collections.Generic;
using System.Text;

namespace Nuvanta.Application.Interfaces
{
    /// <summary>Goods receipts. Posting one increases stock and records the stock movements in the same transaction.</summary>
    public interface IGoodsReceiptService
    {
        /// <summary>
        /// Records the receipt of goods for a purchase order and updates the stock.
        /// </summary>
        /// <returns>The receipt or a failure.</returns>
        Task<GenericResult<GoodsReceiptDetailDto>> CreateAsync(CreateGoodsReceiptDto dto, CancellationToken ct = default);
        /// <summary>
        /// Gets a receipt with its lines.
        /// </summary>
        /// <returns>The receipt, or <c>null</c> if it is not visible.</returns>
        Task<GoodsReceiptDetailDto?> GetDetailAsync(int id, CancellationToken ct = default);
    }
}
