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
    /// <summary>Suppliers of the company.</summary>
    public class SupplierService : ISupplierService
    {
        private const string Active = "Active";
        private static readonly string[] AllowedStatuses = { "Active", "Inactive" };
        private readonly IUnitOfWork _uow;
        private readonly Nuvanta.Application.Interfaces.ICurrentUserService _currentUser;
        /// <summary>Creates the service with the dependencies it needs.</summary>
        public SupplierService(IUnitOfWork uow, Nuvanta.Application.Interfaces.ICurrentUserService currentUser) { _uow = uow; _currentUser = currentUser; }
        /// <inheritdoc />
        public async Task<GenericResult<DTOs.SupplierDto>> CreateAsync(DTOs.CreateSupplierDto dto, CancellationToken ct = default)
        {
            if (!await _uow.Repository<Company>().AnyAsync(c => c.CompanyID == dto.CompanyID, ct))
                return GenericResult<DTOs.SupplierDto>.Failure("VALIDATION", "Company was not found.");

            var problem = CheckFields(dto.SupplierName, dto.TaxNumber, dto.Email, dto.Phone, dto.Address);
            if (problem is not null)
                return GenericResult<DTOs.SupplierDto>.Failure("VALIDATION", problem);

            var name = dto.SupplierName.Trim();
            var tax = Clean(dto.TaxNumber);

            if (await _uow.Repository<Supplier>().AnyAsync(s => s.CompanyID == dto.CompanyID && s.SupplierName == name, ct))
                return GenericResult<DTOs.SupplierDto>.Failure("CONFLICT", "A supplier with this name already exists in the company.");

            if (tax is not null &&
                await _uow.Repository<Supplier>().AnyAsync(s => s.CompanyID == dto.CompanyID && s.TaxNumber == tax, ct))
                return GenericResult<DTOs.SupplierDto>.Failure("CONFLICT", "A supplier with this tax number already exists in the company.");

            var supplier = new Supplier
            {
                CompanyID = dto.CompanyID,
                SupplierName = name,
                TaxNumber = tax,
                Email = Clean(dto.Email),
                Phone = Clean(dto.Phone),
                Address = Clean(dto.Address),
                Status = Active
            };

            await _uow.Repository<Supplier>().AddAsync(supplier, ct);
            await _uow.SaveChangesAsync(ct);
            return GenericResult<DTOs.SupplierDto>.Success(ToDto(supplier));
        }

        /// <inheritdoc />
        public async Task<DTOs.SupplierDetailDto?> GetDetailAsync(int id, CancellationToken ct = default)
        {
            var supplier = await _uow.Repository<Supplier>().FirstOrDefaultAsync(s => s.SupplierID == id, ct);
            if (supplier is null) return null;
            if (!Nuvanta.Application.Common.Security.CurrentUserExtensions.IsInCompany(_currentUser, supplier.CompanyID)) return null;

            var orders = await _uow.Repository<PurchaseOrder>().FindAsync(o => o.SupplierID == id && o.Status != "Cancelled", ct);
            var invoices = await _uow.Repository<SupplierInvoice>().FindAsync(i => i.SupplierID == id && i.Status != "Cancelled", ct);

            var invoiceIds = invoices.Select(i => i.SupplierInvoiceID).ToList();
            var allocations = await _uow.Repository<PaymentAllocation>().FindAsync(a => invoiceIds.Contains(a.SupplierInvoiceID), ct);
            var paymentIds = allocations.Select(a => a.PaymentID).Distinct().ToList();
            var completedIds = (await _uow.Repository<Payment>()
                    .FindAsync(p => paymentIds.Contains(p.PaymentID) && p.Status == PaymentStatuses.Paid, ct))
                .Select(p => p.PaymentID)
                .ToHashSet();
            var paid = allocations.Where(a => completedIds.Contains(a.PaymentID)).Sum(a => a.AllocatedAmount);

            var summary = new SupplierSummaryDto(
                orders.Count, orders.Sum(o => o.TotalAmount), invoices.Count, invoices.Sum(i => i.TotalAmount), paid);

            return new SupplierDetailDto(ToDto(supplier), summary);
        }

        /// <inheritdoc />
        public async Task<PagedResult<DTOs.SupplierDto>> GetPagedAsync(int companyId, string? search, string? status, int page, int pageSize, CancellationToken ct = default)
        {
            var result = await _uow.Repository<Supplier>().GetPageAsync(
            s => s.CompanyID == companyId
                 && (search == null || s.SupplierName.Contains(search))
                 && (status == null || s.Status == status),
            q => q.OrderBy(s => s.SupplierName).ThenBy(s => s.SupplierID), page, pageSize, ct);

            return new PagedResult<DTOs.SupplierDto>(page, pageSize, result.TotalCount, result.Items.Select(ToDto).ToList());
        }

        /// <inheritdoc />
        public async Task<GenericResult<DTOs.SupplierDto>> UpdateAsync(int id, DTOs.UpdateSupplierDto dto, CancellationToken ct = default)
        {
            var supplier = await _uow.Repository<Supplier>().GetByIdAsync(id, ct);
            if (supplier is null)
                return GenericResult<DTOs.SupplierDto>.Failure("NOT_FOUND", "Supplier not found.");
            if (!Nuvanta.Application.Common.Security.CurrentUserExtensions.IsInCompany(_currentUser, supplier.CompanyID)) return GenericResult<DTOs.SupplierDto>.Failure("NOT_FOUND", "Supplier not found.");

            var problem = CheckFields(dto.SupplierName, dto.TaxNumber, dto.Email, dto.Phone, dto.Address);
            if (problem is not null)
                return GenericResult<DTOs.SupplierDto>.Failure("VALIDATION", problem);

            if (!AllowedStatuses.Contains(dto.Status))
                return GenericResult<DTOs.SupplierDto>.Failure("VALIDATION", "Status must be Active or Inactive.");

            var name = dto.SupplierName.Trim();
            var tax = Clean(dto.TaxNumber);

            if (await _uow.Repository<Supplier>().AnyAsync(
                    s => s.CompanyID == supplier.CompanyID && s.SupplierName == name && s.SupplierID != id, ct))
                return GenericResult<DTOs.SupplierDto>.Failure("CONFLICT", "A supplier with this name already exists in the company.");

            if (tax is not null && await _uow.Repository<Supplier>().AnyAsync(
                    s => s.CompanyID == supplier.CompanyID && s.TaxNumber == tax && s.SupplierID != id, ct))
                return GenericResult<DTOs.SupplierDto>.Failure("CONFLICT", "A supplier with this tax number already exists in the company.");
            // only the supplier row changes: purchase orders and invoices keep pointing to it by id, so history is preserved
            supplier.SupplierName = name;
            supplier.TaxNumber = tax;
            supplier.Email = Clean(dto.Email);
            supplier.Phone = Clean(dto.Phone);
            supplier.Address = Clean(dto.Address);
            supplier.Status = dto.Status;

            await _uow.SaveChangesAsync(ct);
            return GenericResult<DTOs.SupplierDto>.Success(ToDto(supplier));
        }

        // checks the limits of the real database columns
        private static string? CheckFields(string name, string? tax, string? email, string? phone, string? address)
        {
            if (string.IsNullOrWhiteSpace(name)) return "SupplierName is required.";
            if (name.Trim().Length > 150) return "SupplierName cannot be longer than 150 characters.";
            if (tax is not null && tax.Trim().Length > 50) return "TaxNumber cannot be longer than 50 characters.";
            if (email is not null && (email.Trim().Length > 150 || !email.Contains('@'))) return "Email is not valid.";
            if (phone is not null && phone.Trim().Length > 50) return "Phone cannot be longer than 50 characters.";
            if (address is not null && address.Trim().Length > 500) return "Address cannot be longer than 500 characters.";
            return null;
        }

        private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

        private static DTOs.SupplierDto ToDto(Supplier s) => new(
            s.SupplierID, s.CompanyID, s.SupplierName, s.TaxNumber, s.Email, s.Phone, s.Address, s.Status, s.CreatedAt);

    
    }
}
