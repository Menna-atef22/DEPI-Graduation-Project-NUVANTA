using System;
using System.Collections.Generic;
using System.Text;

namespace Nuvanta.Application.DTOs
{
    public record SupplierDto(
            int SupplierID, int CompanyID, string SupplierName, string? TaxNumber,
            string? Email, string? Phone, string? Address, string Status, DateTime? CreatedAt);

    public record SupplierSummaryDto(
            int PurchaseOrdersCount, decimal TotalOrdered, int InvoicesCount, decimal TotalInvoiced, decimal TotalPaid);

        public record SupplierDetailDto(SupplierDto Supplier, SupplierSummaryDto Summary);

        public record CreateSupplierDto(
            int CompanyID, string SupplierName, string? TaxNumber, string? Email, string? Phone, string? Address);

        public record UpdateSupplierDto(
            string SupplierName, string? TaxNumber, string? Email, string? Phone, string? Address, string Status);

        public record PurchaseOrderDto(
            int PurchaseOrderID, int CompanyID, int SupplierID, int? PurchaseRequestID,
            DateOnly OrderDate, DateOnly? ExpectedDeliveryDate, string? DeliveryAddress,
            string CurrencyCode, string Status, decimal TotalAmount, int CreatedBy);

        public record PurchaseOrderLineDto(
            int PurchaseOrderItemID, int? RequestItemID, int ItemID, string? ItemName,
            decimal Quantity, decimal UnitPrice, decimal LineTotal, decimal ReceivedQuantity, decimal OutstandingQuantity);

        public record PurchaseOrderDetailDto(
            PurchaseOrderDto Order, SupplierDto Supplier, IReadOnlyList<PurchaseOrderLineDto> Lines, string ReceiptStatus);

        public record CreatePurchaseOrderDto(
            int PurchaseRequestID, int SupplierID, int CreatedBy, DateOnly? ExpectedDeliveryDate, string? DeliveryAddress);

        public record SubmitPurchaseOrderDto(int UserID);

        public record CancelPurchaseOrderDto(int UserID, string? Reason);
}
