using System.Text.Json.Serialization;

namespace Nuvanta.Application.DTOs;

// ---------- Supplier invoices ----------
/// <summary>One invoiced line in a request to record a supplier invoice.</summary>
public record InvoiceLineInputDto(
    int PurchaseOrderItemID, string? Description, decimal Quantity, decimal UnitPrice,
    decimal TaxAmount = 0m, decimal DiscountAmount = 0m);

/// <summary>The data needed to record a supplier invoice.</summary>
public record CreateSupplierInvoiceDto(
    int PurchaseOrderID, string InvoiceNumber, DateOnly InvoiceDate, DateOnly? DueDate,
    IReadOnlyList<InvoiceLineInputDto> Lines);

/// <summary>A supplier invoice as shown in lists.</summary>
public record SupplierInvoiceDto(
    int SupplierInvoiceID, int CompanyID, int SupplierID, string? SupplierName, int? PurchaseOrderID,
    string InvoiceNumber, DateOnly InvoiceDate, DateOnly? DueDate, string CurrencyCode,
    decimal TotalAmount, decimal PaidAmount, decimal OutstandingAmount, string Status, int CreatedBy, DateTime? CreatedAt);

/// <summary>One line of a supplier invoice.</summary>
public record SupplierInvoiceLineDto(
    int InvoiceItemID, int? PurchaseOrderItemID, int? ItemID, string Description,
    decimal Quantity, decimal UnitPrice, decimal TaxAmount, decimal DiscountAmount, decimal LineTotal);

/// <summary>One difference found when matching an invoice with its order and receipt.</summary>
public record InvoiceMatchIssueDto(string Code, string Message, int? PurchaseOrderItemID);

/// <summary>The result of three-way matching: whether it matched and the differences found.</summary>
public record InvoiceMatchResultDto(bool IsMatch, IReadOnlyList<InvoiceMatchIssueDto> Issues);

/// <summary>A supplier invoice with its lines and matching result.</summary>
public record SupplierInvoiceDetailDto(
    SupplierInvoiceDto Invoice, IReadOnlyList<SupplierInvoiceLineDto> Lines, InvoiceMatchResultDto Matching);

// ---------- Payments ----------
/// <summary>The amount of a new payment that is applied to one invoice.</summary>
public record PaymentAllocationInputDto(int SupplierInvoiceID, decimal Amount);

/// <summary>The data needed to create a payment.</summary>
public record CreatePaymentDto(
    int SupplierID, string PaymentMethod, string? ProviderName,
    string PaymentReference, string? Notes, IReadOnlyList<PaymentAllocationInputDto> Allocations);

/// <summary>The data needed to confirm a payment: the cash account and the provider references.</summary>
public record ConfirmPaymentDto(int CashAccountID, string? TransactionReference, string? ProviderTransactionID);

/// <summary>The reason a payment failed.</summary>
public record FailPaymentDto(string Reason);

/// <summary>The reason a payment is refunded.</summary>
public record RefundPaymentDto(string Reason);

/// <summary>A payment as shown in lists.</summary>
public record PaymentDto(
    int PaymentID, int CompanyID, int? SupplierID, DateTime PaymentDate, decimal Amount, string PaymentMethod,
    string? ProviderName, string? ProviderTransactionID, string? PaymentReference, string? TransactionReference,
    string? FailureReason, string Status, int RecordedBy, string? Notes);

/// <summary>The part of a payment applied to one invoice.</summary>
public record PaymentAllocationDto(int PaymentAllocationID, int SupplierInvoiceID, string? InvoiceNumber, decimal AllocatedAmount);

/// <summary>A payment with its allocations.</summary>
public record PaymentDetailDto(
    PaymentDto Payment, IReadOnlyList<PaymentAllocationDto> Allocations, int? CashTransactionID, int? LedgerEntryID);

// ---------- Ledger and cash ----------
/// <summary>A ledger account of the chart of accounts.</summary>
public record AccountDto(int AccountID, int? ParentAccountID, string AccountCode, string AccountName, string AccountType, bool IsActive);

/// <summary>One debit or credit line of a journal entry.</summary>
public record JournalEntryLineDto(int LedgerEntryLineID, int AccountID, string AccountCode, string AccountName,
    decimal DebitAmount, decimal CreditAmount, string? Description);

/// <summary>A journal entry as shown in lists.</summary>
public record JournalEntryDto(
    int LedgerEntryID, int CompanyID, int FinancialPeriodID, DateOnly EntryDate, string? Description,
    string? SourceType, int? SourceID, string Status, int CreatedBy, DateTime? PostedAt, int? ReversedByEntryID,
    string CurrencyCode, decimal TotalDebit, decimal TotalCredit);

/// <summary>A journal entry with its lines.</summary>
public record JournalEntryDetailDto(JournalEntryDto Entry, IReadOnlyList<JournalEntryLineDto> Lines);

/// <summary>The reason for reversing a posted journal entry.</summary>
public record ReverseJournalEntryDto(string Reason);

/// <summary>A cash or bank account with its current balance.</summary>
public record CashAccountDto(int CashAccountID, string AccountName, string AccountType, string CurrencyCode, bool IsActive, decimal CurrentBalance);

/// <summary>One cash movement as returned by the API.</summary>
public record CashTransactionDto(
    int CashTransactionID, int CashAccountID, string CashAccountName, int? PaymentID, DateTime TransactionDate,
    string TransactionType, decimal Amount, string? ReferenceNumber, string Status);

/// <summary>The data needed to record a manual cash movement.</summary>
public record CreateCashTransactionDto(
    int CashAccountID, string TransactionType, decimal Amount, int CounterAccountID,
    string? ReferenceNumber, string? Description, DateTime? TransactionDate);
