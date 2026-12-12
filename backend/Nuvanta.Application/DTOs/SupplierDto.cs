using System;
using System.Collections.Generic;
using System.Text;

namespace Nuvanta.Application.DTOs
{
    /// <summary>A supplier as returned by the API.</summary>
    public record SupplierDto(
            int SupplierID, int CompanyID, string SupplierName, string? TaxNumber,
            string? Email, string? Phone, string? Address, string Status, DateTime? CreatedAt);

    /// <summary>The open amounts and counts of a supplier.</summary>
    public record SupplierSummaryDto(
            int PurchaseOrdersCount, decimal TotalOrdered, int InvoicesCount, decimal TotalInvoiced, decimal TotalPaid);

        /// <summary>A supplier with its summary.</summary>
        public record SupplierDetailDto(SupplierDto Supplier, SupplierSummaryDto Summary);

        /// <summary>The data needed to create a supplier.</summary>
        public record CreateSupplierDto(
            [property: System.Text.Json.Serialization.JsonIgnore] int CompanyID, string SupplierName, string? TaxNumber, string? Email, string? Phone, string? Address);

        /// <summary>The data that can be changed on a supplier.</summary>
        public record UpdateSupplierDto(
            string SupplierName, string? TaxNumber, string? Email, string? Phone, string? Address, string Status);

        /// <summary>A purchase order as shown in lists.</summary>
        public record PurchaseOrderDto(
            int PurchaseOrderID, int CompanyID, int SupplierID, int? PurchaseRequestID,
            DateOnly OrderDate, DateOnly? ExpectedDeliveryDate, string? DeliveryAddress,
            string CurrencyCode, string Status, decimal TotalAmount, int CreatedBy);

        /// <summary>One ordered line of a purchase order.</summary>
        public record PurchaseOrderLineDto(
            int PurchaseOrderItemID, int? RequestItemID, int ItemID, string? ItemName,
            decimal Quantity, decimal UnitPrice, decimal LineTotal, decimal ReceivedQuantity, decimal OutstandingQuantity);

        /// <summary>A purchase order with its lines.</summary>
        public record PurchaseOrderDetailDto(
            PurchaseOrderDto Order, SupplierDto Supplier, IReadOnlyList<PurchaseOrderLineDto> Lines, string ReceiptStatus);

        /// <summary>The data needed to create a purchase order from an approved request.</summary>
        public record CreatePurchaseOrderDto(
            int PurchaseRequestID, int SupplierID, [property: System.Text.Json.Serialization.JsonIgnore] int CreatedBy, DateOnly? ExpectedDeliveryDate, string? DeliveryAddress);

        /// <summary>The submission of an order to the supplier. The user id is filled from the token.</summary>
        public record SubmitPurchaseOrderDto([property: System.Text.Json.Serialization.JsonIgnore] int UserID);

        /// <summary>The cancellation of an order with an optional reason. The user id is filled from the token.</summary>
        public record CancelPurchaseOrderDto([property: System.Text.Json.Serialization.JsonIgnore] int UserID, string? Reason);
}
