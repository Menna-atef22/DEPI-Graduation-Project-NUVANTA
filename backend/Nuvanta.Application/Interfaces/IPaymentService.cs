using Nuvanta.Application.DTOs;
using Nuvanta.Application.Services;

namespace Nuvanta.Application.Interfaces;

/// <summary>Supplier payments. A payment is created pending, processed and then confirmed or failed. Confirmation is idempotent, and a failed payment leaves the invoice unpaid.</summary>
public interface IPaymentService
{
    /// <summary>
    /// Creates a pending payment against one or more invoices. A repeated idempotency reference returns the existing payment.
    /// </summary>
    /// <returns>The payment or a failure.</returns>
    Task<GenericResult<PaymentDetailDto>> CreateAsync(CreatePaymentDto dto, CancellationToken ct = default);
    /// <summary>
    /// Lists payments with filters.
    /// </summary>
    /// <returns>One page.</returns>
    Task<PagedResult<PaymentDto>> GetPagedAsync(int? supplierId, string? status, DateTime? fromDate, DateTime? toDate, int page, int pageSize, CancellationToken ct = default);
    /// <summary>
    /// Gets a payment with its allocations.
    /// </summary>
    /// <returns>The payment, or <c>null</c>.</returns>
    Task<PaymentDetailDto?> GetDetailAsync(int id, CancellationToken ct = default);
    /// <summary>
    /// Confirms a payment: settles the invoices, moves cash and posts the journal entry, once only.
    /// </summary>
    /// <returns>The payment or a failure.</returns>
    Task<GenericResult<PaymentDetailDto>> ConfirmAsync(int id, ConfirmPaymentDto dto, CancellationToken ct = default);
    /// <summary>
    /// Marks a payment as failed with a reason. The invoices stay unpaid.
    /// </summary>
    /// <returns>The payment or a failure.</returns>
    Task<GenericResult<PaymentDetailDto>> FailAsync(int id, FailPaymentDto dto, CancellationToken ct = default);
    /// <summary>
    /// Moves a pending payment to processing, the state in which the provider result is awaited.
    /// </summary>
    /// <returns>The payment or a failure.</returns>
    Task<GenericResult<PaymentDetailDto>> ProcessAsync(int id, CancellationToken ct = default);
    /// <summary>
    /// Refunds a paid payment and reverses its effect on the invoices, cash and ledger.
    /// </summary>
    /// <returns>The payment or a failure.</returns>
    Task<GenericResult<PaymentDetailDto>> RefundAsync(int id, RefundPaymentDto dto, CancellationToken ct = default);
}
