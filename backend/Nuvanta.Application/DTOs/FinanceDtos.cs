using System.Text.Json.Serialization;

namespace Nuvanta.Application.DTOs;

// ---------- Supplier invoices ----------
public record InvoiceLineInputDto(
    int PurchaseOrderItemID, string? Description, decimal Quantity, decimal UnitPrice,
    decimal TaxAmount = 0m, decimal DiscountAmount = 0m);

public record CreateSupplierInvoiceDto(
    int PurchaseOrderID, string InvoiceNumber, DateOnly InvoiceDate, DateOnly? DueDate,
    IReadOnlyList<InvoiceLineInputDto> Lines);

public record SupplierInvoiceDto(
    int SupplierInvoiceID, int CompanyID, int SupplierID, string? SupplierName, int? PurchaseOrderID,
    string InvoiceNumber, DateOnly InvoiceDate, DateOnly? DueDate, string CurrencyCode,
    decimal TotalAmount, decimal PaidAmount, decimal OutstandingAmount, string Status, int CreatedBy, DateTime? CreatedAt);

public record SupplierInvoiceLineDto(
    int InvoiceItemID, int? PurchaseOrderItemID, int? ItemID, string Description,
    decimal Quantity, decimal UnitPrice, decimal TaxAmount, decimal DiscountAmount, decimal LineTotal);

public record InvoiceMatchIssueDto(string Code, string Message, int? PurchaseOrderItemID);

public record InvoiceMatchResultDto(bool IsMatch, IReadOnlyList<InvoiceMatchIssueDto> Issues);

public record SupplierInvoiceDetailDto(
    SupplierInvoiceDto Invoice, IReadOnlyList<SupplierInvoiceLineDto> Lines, InvoiceMatchResultDto Matching);

// ---------- Payments ----------
public record PaymentAllocationInputDto(int SupplierInvoiceID, decimal Amount);

public record CreatePaymentDto(
    int SupplierID, string PaymentMethod, string? ProviderName,
    string PaymentReference, string? Notes, IReadOnlyList<PaymentAllocationInputDto> Allocations);

public record ConfirmPaymentDto(int CashAccountID, string? TransactionReference, string? ProviderTransactionID);

public record FailPaymentDto(string Reason);

public record RefundPaymentDto(string Reason);

public record PaymentDto(
    int PaymentID, int CompanyID, int? SupplierID, DateTime PaymentDate, decimal Amount, string PaymentMethod,
    string? ProviderName, string? ProviderTransactionID, string? PaymentReference, string? TransactionReference,
    string? FailureReason, string Status, int RecordedBy, string? Notes);

public record PaymentAllocationDto(int PaymentAllocationID, int SupplierInvoiceID, string? InvoiceNumber, decimal AllocatedAmount);

public record PaymentDetailDto(
    PaymentDto Payment, IReadOnlyList<PaymentAllocationDto> Allocations, int? CashTransactionID, int? LedgerEntryID);

// ---------- Ledger and cash ----------
public record AccountDto(int AccountID, int? ParentAccountID, string AccountCode, string AccountName, string AccountType, bool IsActive);

public record JournalEntryLineDto(int LedgerEntryLineID, int AccountID, string AccountCode, string AccountName,
    decimal DebitAmount, decimal CreditAmount, string? Description);

public record JournalEntryDto(
    int LedgerEntryID, int CompanyID, int FinancialPeriodID, DateOnly EntryDate, string? Description,
    string? SourceType, int? SourceID, string Status, int CreatedBy, DateTime? PostedAt, int? ReversedByEntryID,
    string CurrencyCode, decimal TotalDebit, decimal TotalCredit);

public record JournalEntryDetailDto(JournalEntryDto Entry, IReadOnlyList<JournalEntryLineDto> Lines);

public record ReverseJournalEntryDto(string Reason);

public record CashAccountDto(int CashAccountID, string AccountName, string AccountType, string CurrencyCode, bool IsActive, decimal CurrentBalance);

public record CashTransactionDto(
    int CashTransactionID, int CashAccountID, string CashAccountName, int? PaymentID, DateTime TransactionDate,
    string TransactionType, decimal Amount, string? ReferenceNumber, string Status);

public record CreateCashTransactionDto(
    int CashAccountID, string TransactionType, decimal Amount, int CounterAccountID,
    string? ReferenceNumber, string? Description, DateTime? TransactionDate);
