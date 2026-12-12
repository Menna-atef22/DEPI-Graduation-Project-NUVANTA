using Nuvanta.Application.DTOs;
using Nuvanta.Application.Interfaces;
using Nuvanta.Domain.Entities;
using Nuvanta.Domain.Interfaces;
using System;
using System.Collections.Generic;
using System.Text;
using static Nuvanta.Application.DTOs.SupplierDto;

namespace Nuvanta.Application.Services
{
    /// <summary>Purchase orders and their life cycle.</summary>
    public class PurchaseOrderService : IPurchaseOrderService
    {
        private const string Draft = "Draft";
        private const string Issued = "Issued";
        private const string Cancelled = "Cancelled";

        private readonly IUnitOfWork _uow;
        private readonly Nuvanta.Application.Interfaces.ICurrentUserService _currentUser;
        private readonly Nuvanta.Application.Interfaces.INotificationService _notifications;
        private readonly Nuvanta.Application.Common.Security.IRecordScope? _recordScope;
        private static readonly string[] FullView = { "PO.Manage", "Receipt.Record", "Invoice.Manage" };
        /// <summary>Creates the service with the dependencies it needs.</summary>
        public PurchaseOrderService(IUnitOfWork uow, Nuvanta.Application.Interfaces.ICurrentUserService currentUser, Nuvanta.Application.Interfaces.INotificationService notifications, Nuvanta.Application.Common.Security.IRecordScope? recordScope = null) { _uow = uow; _currentUser = currentUser; _notifications = notifications; _recordScope = recordScope; }

        /// <inheritdoc />
        public async Task<GenericResult<PurchaseOrderDetailDto>> CancelAsync(int id, CancelPurchaseOrderDto dto, CancellationToken ct = default)
        {
            var order = await _uow.Repository<PurchaseOrder>().GetByIdAsync(id, ct);
            if (order is null)
                return GenericResult<PurchaseOrderDetailDto>.Failure("NOT_FOUND", "Purchase order not found.");
            if (!Nuvanta.Application.Common.Security.CurrentUserExtensions.IsInCompany(_currentUser, order.CompanyID)) return GenericResult<PurchaseOrderDetailDto>.Failure("NOT_FOUND", "Purchase order not found.");

            if (!await IsValidUserAsync(dto.UserID, order.CompanyID, ct))
                return GenericResult<PurchaseOrderDetailDto>.Failure("VALIDATION", "The acting user is not valid for this company.");

            if (order.Status != Draft && order.Status != Issued)
                return GenericResult<PurchaseOrderDetailDto>.Failure("INVALID_STATE", "Only a Draft or Issued purchase order can be cancelled.");

            if (await _uow.Repository<GoodsReceipt>().AnyAsync(g => g.PurchaseOrderID == id, ct))
                return GenericResult<PurchaseOrderDetailDto>.Failure("INVALID_STATE", "Goods were already received against this purchase order.");

            if (await _uow.Repository<SupplierInvoice>().AnyAsync(i => i.PurchaseOrderID == id && i.Status != Cancelled, ct))
                return GenericResult<PurchaseOrderDetailDto>.Failure("INVALID_STATE", "A supplier invoice already exists for this purchase order.");

            // NOTE: there is no column to store the cancellation reason
            order.Status = Cancelled;
            await _uow.SaveChangesAsync(ct);
            await NotifyAsync(order, "PurchaseOrderCancelled", $"Purchase order #{id} was cancelled.", ct);

            var detail = await GetDetailAsync(id, ct);
            return GenericResult<PurchaseOrderDetailDto>.Success(detail!);
        }

        /// <inheritdoc />
        public async Task<GenericResult<DTOs.PurchaseOrderDetailDto>> CreateAsync(DTOs.CreatePurchaseOrderDto dto, CancellationToken ct = default)
        {
            var request = await _uow.Repository<PurchaseRequest>().GetByIdAsync(dto.PurchaseRequestID, ct);
            if (request is null)
                return GenericResult<PurchaseOrderDetailDto>.Failure("NOT_FOUND", "Purchase request not found.");
            if (!Nuvanta.Application.Common.Security.CurrentUserExtensions.IsInCompany(_currentUser, request.CompanyID)) return GenericResult<PurchaseOrderDetailDto>.Failure("NOT_FOUND", "Purchase request not found.");

            if (request.Status != "Approved")
                return GenericResult<PurchaseOrderDetailDto>.Failure("INVALID_STATE", "A purchase order can only be created from an Approved purchase request.");

            var supplier = await _uow.Repository<Supplier>()
                .FirstOrDefaultAsync(s => s.SupplierID == dto.SupplierID && s.CompanyID == request.CompanyID, ct);
            if (supplier is null)
                return GenericResult<PurchaseOrderDetailDto>.Failure("VALIDATION", "Supplier was not found in this company.");
            if (supplier.Status != "Active")
                return GenericResult<PurchaseOrderDetailDto>.Failure("VALIDATION", "The supplier is not active.");

            if (!await IsValidUserAsync(dto.CreatedBy, request.CompanyID, ct))
                return GenericResult<PurchaseOrderDetailDto>.Failure("VALIDATION", "The creating user is not valid for this company.");

            // one active purchase order per request (partial ordering is not supported)
            if (await _uow.Repository<PurchaseOrder>().AnyAsync(
                    o => o.PurchaseRequestID == request.PurchaseRequestID && o.Status != Cancelled, ct))
                return GenericResult<PurchaseOrderDetailDto>.Failure("CONFLICT", "An active purchase order already exists for this request.");

            var requestItems = await _uow.Repository<PurchaseRequestItem>()
                .FindAsync(i => i.PurchaseRequestID == request.PurchaseRequestID, ct);
            if (requestItems.Count == 0)
                return GenericResult<PurchaseOrderDetailDto>.Failure("VALIDATION", "The purchase request has no items.");
            if (requestItems.Any(i => i.ItemID == null))
                return GenericResult<PurchaseOrderDetailDto>.Failure("VALIDATION", "Every request item must be linked to an inventory item before a purchase order can be created.");

            var budget = await _uow.Repository<Budget>().FirstOrDefaultAsync(b => b.BudgetID == request.BudgetID, ct);

            // quantities and prices come from the approved request, never from the client
            var order = new PurchaseOrder
            {
                CompanyID = request.CompanyID,
                SupplierID = supplier.SupplierID,
                PurchaseRequestID = request.PurchaseRequestID,
                OrderDate = DateOnly.FromDateTime(DateTime.UtcNow),
                ExpectedDeliveryDate = dto.ExpectedDeliveryDate,
                DeliveryAddress = string.IsNullOrWhiteSpace(dto.DeliveryAddress) ? null : dto.DeliveryAddress.Trim(),
                CurrencyCode = budget!.CurrencyCode,
                Status = Draft,
                TotalAmount = requestItems.Sum(i => i.Quantity * i.EstimatedUnitPrice),
                CreatedBy = dto.CreatedBy
            };

            await _uow.ExecuteInTransactionAsync(async () =>
            {
                await _uow.Repository<PurchaseOrder>().AddAsync(order, ct);
                await _uow.SaveChangesAsync(ct);   // now order.PurchaseOrderID has its real value

                foreach (var item in requestItems)
                {
                    await _uow.Repository<PurchaseOrderItem>().AddAsync(new PurchaseOrderItem
                    {
                        PurchaseOrderID = order.PurchaseOrderID,
                        RequestItemID = item.RequestItemID,
                        ItemID = item.ItemID!.Value,
                        Quantity = item.Quantity,
                        UnitPrice = item.EstimatedUnitPrice
                    }, ct);
                }

                await _uow.SaveChangesAsync(ct);
                return true;
            }, ct);

            var detail = await GetDetailAsync(order.PurchaseOrderID, ct);
            return GenericResult<PurchaseOrderDetailDto>.Success(detail!);
        }

        /// <inheritdoc />
        public async Task<DTOs.PurchaseOrderDetailDto?> GetDetailAsync(int id, CancellationToken ct = default)
        {
            var order = await _uow.Repository<PurchaseOrder>().FirstOrDefaultAsync(o => o.PurchaseOrderID == id, ct);
            if (order is null) return null;
            if (!Nuvanta.Application.Common.Security.CurrentUserExtensions.IsInCompany(_currentUser, order.CompanyID)) return null;
            if (_recordScope is not null && await _recordScope.VisibleOrderIdsAsync(order.CompanyID, FullView, ct) is { } visible && !visible.Contains(id)) return null;

            var supplier = await _uow.Repository<Supplier>().FirstOrDefaultAsync(s => s.SupplierID == order.SupplierID, ct);
            var lines = await _uow.Repository<PurchaseOrderItem>().FindAsync(l => l.PurchaseOrderID == id, ct);

            var lineIds = lines.Select(l => l.PurchaseOrderItemID).ToList();
            var receivedByLine = await GetReceivedByLineAsync(lineIds, ct);

            var itemIds = lines.Select(l => l.ItemID).Distinct().ToList();
            var itemNames = (await _uow.Repository<InventoryItem>().FindAsync(i => itemIds.Contains(i.ItemID), ct))
                .ToDictionary(i => i.ItemID, i => i.ItemName);

            var lineDtos = lines.Select(l =>
            {
                var received = receivedByLine.GetValueOrDefault(l.PurchaseOrderItemID);
                return new PurchaseOrderLineDto(
                    l.PurchaseOrderItemID, l.RequestItemID, l.ItemID, itemNames.GetValueOrDefault(l.ItemID),
                    l.Quantity, l.UnitPrice, l.Quantity * l.UnitPrice,
                    received, Math.Max(l.Quantity - received, 0m));
            }).ToList();

            var receiptStatus = lineDtos.Sum(l => l.ReceivedQuantity) <= 0
                ? "NotReceived"
                : lineDtos.All(l => l.OutstandingQuantity <= 0) ? "FullyReceived" : "PartiallyReceived";

            return new PurchaseOrderDetailDto(ToDto(order), ToSupplierDto(supplier!), lineDtos, receiptStatus);
        }

        /// <inheritdoc />
        public async Task<PagedResult<DTOs.PurchaseOrderDto>> GetPagedAsync(int companyId, string? status, int? supplierId, int? purchaseRequestId, DateOnly? fromDate, DateOnly? toDate, int page, int pageSize, CancellationToken ct = default)
        {
            var visible = _recordScope is null ? null : await _recordScope.VisibleOrderIdsAsync(companyId, FullView, ct);
            var result = await _uow.Repository<PurchaseOrder>().GetPageAsync(
            o => o.CompanyID == companyId
                 && (visible == null || visible.Contains(o.PurchaseOrderID))
                 && (status == null || o.Status == status)
                 && (supplierId == null || o.SupplierID == supplierId)
                 && (purchaseRequestId == null || o.PurchaseRequestID == purchaseRequestId)
                 && (fromDate == null || o.OrderDate >= fromDate)
                 && (toDate == null || o.OrderDate <= toDate),
            q => q.OrderByDescending(o => o.OrderDate).ThenByDescending(o => o.PurchaseOrderID), page, pageSize, ct);

            return new PagedResult<PurchaseOrderDto>(page, pageSize, result.TotalCount, result.Items.Select(ToDto).ToList());
        }

        /// <inheritdoc />
        public async Task<GenericResult<DTOs.PurchaseOrderDetailDto>> SubmitAsync(int id, DTOs.SubmitPurchaseOrderDto dto, CancellationToken ct = default)
        {
            var order = await _uow.Repository<PurchaseOrder>().GetByIdAsync(id, ct);
            if (order is null)
                return GenericResult<PurchaseOrderDetailDto>.Failure("NOT_FOUND", "Purchase order not found.");
            if (!Nuvanta.Application.Common.Security.CurrentUserExtensions.IsInCompany(_currentUser, order.CompanyID)) return GenericResult<PurchaseOrderDetailDto>.Failure("NOT_FOUND", "Purchase order not found.");

            if (order.CreatedBy != dto.UserID)
                return GenericResult<PurchaseOrderDetailDto>.Failure("FORBIDDEN", "Only the creator can submit this purchase order.");

            if (order.Status != Draft)
                return GenericResult<PurchaseOrderDetailDto>.Failure("INVALID_STATE", "Only a Draft purchase order can be submitted.");

            var supplier = await _uow.Repository<Supplier>().FirstOrDefaultAsync(s => s.SupplierID == order.SupplierID, ct);
            if (supplier is null || supplier.Status != "Active")
                return GenericResult<PurchaseOrderDetailDto>.Failure("VALIDATION", "The supplier is not active.");

            order.Status = Issued;
            await _uow.SaveChangesAsync(ct);
            await NotifyAsync(order, "PurchaseOrderIssued", $"Purchase order #{id} was issued to the supplier.", ct);

            var detail = await GetDetailAsync(id, ct);
            return GenericResult<PurchaseOrderDetailDto>.Success(detail!);
        }
        // ---------- helpers ----------
        private async Task NotifyAsync(PurchaseOrder order, string type, string message, CancellationToken ct)
        {
            var recipients = new List<int> { order.CreatedBy };
            if (order.PurchaseRequestID is int requestId)
            {
                var request = await _uow.Repository<PurchaseRequest>().GetByIdAsync(requestId, ct);
                if (request is not null) recipients.Add(request.RequestedBy);
            }
            await _notifications.NotifyAsync(order.CompanyID, recipients, type, "Purchase order update", message, "PurchaseOrder", order.PurchaseOrderID, ct);
        }

        private async Task<Dictionary<int, decimal>> GetReceivedByLineAsync(List<int> lineIds, CancellationToken ct)
        {
            if (lineIds.Count == 0) return new Dictionary<int, decimal>();

            var receiptItems = await _uow.Repository<GoodsReceiptItem>()
                .FindAsync(g => lineIds.Contains(g.PurchaseOrderItemID), ct);

            return receiptItems
                .GroupBy(g => g.PurchaseOrderItemID)
                .ToDictionary(g => g.Key, g => g.Sum(x => x.ReceivedQuantity));
        }

        private Task<bool> IsValidUserAsync(int userId, int companyId, CancellationToken ct)
            => _uow.Repository<User>().AnyAsync(u => u.UserID == userId && u.IsActive && u.CompanyID == companyId, ct);

        private static PurchaseOrderDto ToDto(PurchaseOrder o) => new(
            o.PurchaseOrderID, o.CompanyID, o.SupplierID, o.PurchaseRequestID, o.OrderDate, o.ExpectedDeliveryDate,
            o.DeliveryAddress, o.CurrencyCode, o.Status, o.TotalAmount, o.CreatedBy);

        private static DTOs.SupplierDto ToSupplierDto(Supplier s) => new(
            s.SupplierID, s.CompanyID, s.SupplierName, s.TaxNumber, s.Email, s.Phone, s.Address, s.Status, s.CreatedAt);
    }
}
