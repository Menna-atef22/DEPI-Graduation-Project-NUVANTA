using Nuvanta.Application.DTOs;
using Nuvanta.Application.Services;

namespace Nuvanta.Application.Interfaces;

public interface IPaymentService
{
    Task<GenericResult<PaymentDetailDto>> CreateAsync(CreatePaymentDto dto, CancellationToken ct = default);
    Task<PagedResult<PaymentDto>> GetPagedAsync(int? supplierId, string? status, DateTime? fromDate, DateTime? toDate, int page, int pageSize, CancellationToken ct = default);
    Task<PaymentDetailDto?> GetDetailAsync(int id, CancellationToken ct = default);
    Task<GenericResult<PaymentDetailDto>> ConfirmAsync(int id, ConfirmPaymentDto dto, CancellationToken ct = default);
    Task<GenericResult<PaymentDetailDto>> FailAsync(int id, FailPaymentDto dto, CancellationToken ct = default);
    Task<GenericResult<PaymentDetailDto>> ProcessAsync(int id, CancellationToken ct = default);
    Task<GenericResult<PaymentDetailDto>> RefundAsync(int id, RefundPaymentDto dto, CancellationToken ct = default);
}
