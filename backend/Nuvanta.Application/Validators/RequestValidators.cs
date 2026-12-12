using FluentValidation;
using Nuvanta.Application.DTOs;

namespace Nuvanta.Application.Validators;

// Shape checks only (required, positive, length). Business rules (state, scope, balances) stay in the services.
// Identity fields (companyId, userId, createdBy...) are filled from the JWT, so they are never validated here.

/// <summary>Validates a <see cref="CreatedBudgetDto"/> before it reaches the service.</summary>
public class CreatedBudgetDtoValidator : AbstractValidator<CreatedBudgetDto>
{
    /// <summary>Defines the validation rules.</summary>
    public CreatedBudgetDtoValidator()
    {
        RuleFor(x => x.FinancialPeriodID).GreaterThan(0);
        RuleFor(x => x.BudgetName).NotEmpty().MaximumLength(200);
        RuleFor(x => x.TotalAmount).GreaterThan(0);
        RuleFor(x => x.OpeningCash).GreaterThanOrEqualTo(0);
        RuleFor(x => x.CurrencyCode).NotEmpty().Length(3);
    }
}

/// <summary>Validates a <see cref="UpdateBudgetDto"/> before it reaches the service.</summary>
public class UpdateBudgetDtoValidator : AbstractValidator<UpdateBudgetDto>
{
    /// <summary>Defines the validation rules.</summary>
    public UpdateBudgetDtoValidator()
    {
        RuleFor(x => x.BudgetName).NotEmpty().MaximumLength(200);
        RuleFor(x => x.TotalAmount).GreaterThan(0);
        RuleFor(x => x.OpeningCash).GreaterThanOrEqualTo(0).When(x => x.OpeningCash.HasValue);
        RuleFor(x => x.CurrencyCode).NotEmpty().Length(3);
    }
}

/// <summary>Validates a <see cref="UpsertAllocationsDto"/> before it reaches the service.</summary>
public class UpsertAllocationsDtoValidator : AbstractValidator<UpsertAllocationsDto>
{
    /// <summary>Defines the validation rules.</summary>
    public UpsertAllocationsDtoValidator()
    {
        RuleFor(x => x.Allocations).NotEmpty();
        RuleForEach(x => x.Allocations).ChildRules(a =>
        {
            a.RuleFor(i => i.AllocatedAmount).GreaterThan(0);
            a.RuleFor(i => i).Must(i => i.DepartmentId is not null || i.CostCenterId is not null || i.CategoryId is not null)
                .WithMessage("An allocation needs a department, cost center or category.");
        });
    }
}

/// <summary>Validates a <see cref="RejectBudgetDto"/> before it reaches the service.</summary>
public class RejectBudgetDtoValidator : AbstractValidator<RejectBudgetDto>
{
    /// <summary>Defines the validation rules.</summary>
    public RejectBudgetDtoValidator() => RuleFor(x => x.Reson).NotEmpty().MaximumLength(1000);
}

/// <summary>Validates a <see cref="CreateDepartmentDto"/> before it reaches the service.</summary>
public class CreateDepartmentDtoValidator : AbstractValidator<CreateDepartmentDto>
{
    /// <summary>Defines the validation rules.</summary>
    public CreateDepartmentDtoValidator() => RuleFor(x => x.DepartmentName).NotEmpty().MaximumLength(150);
}

/// <summary>Validates a <see cref="CreateSupplierDto"/> before it reaches the service.</summary>
public class CreateSupplierDtoValidator : AbstractValidator<CreateSupplierDto>
{
    /// <summary>Defines the validation rules.</summary>
    public CreateSupplierDtoValidator()
    {
        RuleFor(x => x.SupplierName).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Email).EmailAddress().When(x => !string.IsNullOrWhiteSpace(x.Email));
    }
}

/// <summary>Validates a <see cref="CreatePurchaseRequestDto"/> before it reaches the service.</summary>
public class CreatePurchaseRequestDtoValidator : AbstractValidator<CreatePurchaseRequestDto>
{
    /// <summary>Defines the validation rules.</summary>
    public CreatePurchaseRequestDtoValidator()
    {
        RuleFor(x => x.DepartmentID).GreaterThan(0);
        RuleFor(x => x.BudgetID).GreaterThan(0);
        RuleFor(x => x.Justification).NotEmpty().MaximumLength(2000);
        RuleFor(x => x.Items).NotEmpty();
        RuleForEach(x => x.Items).ChildRules(i =>
        {
            i.RuleFor(p => p.ItemDescription).NotEmpty();
            i.RuleFor(p => p.Quantity).GreaterThan(0);
            i.RuleFor(p => p.EstimatedUnitPrice).GreaterThanOrEqualTo(0);
        });
    }
}

/// <summary>Validates a <see cref="RejectPurchaseRequestDto"/> before it reaches the service.</summary>
public class RejectPurchaseRequestDtoValidator : AbstractValidator<RejectPurchaseRequestDto>
{
    /// <summary>Defines the validation rules.</summary>
    public RejectPurchaseRequestDtoValidator() => RuleFor(x => x.Reason).NotEmpty().MaximumLength(1000);
}

/// <summary>Validates a <see cref="ReturnPurchaseRequestDto"/> before it reaches the service.</summary>
public class ReturnPurchaseRequestDtoValidator : AbstractValidator<ReturnPurchaseRequestDto>
{
    /// <summary>Defines the validation rules.</summary>
    public ReturnPurchaseRequestDtoValidator() => RuleFor(x => x.Reason).NotEmpty().MaximumLength(1000);
}

/// <summary>Validates a <see cref="CreatePurchaseOrderDto"/> before it reaches the service.</summary>
public class CreatePurchaseOrderDtoValidator : AbstractValidator<CreatePurchaseOrderDto>
{
    /// <summary>Defines the validation rules.</summary>
    public CreatePurchaseOrderDtoValidator()
    {
        RuleFor(x => x.PurchaseRequestID).GreaterThan(0);
        RuleFor(x => x.SupplierID).GreaterThan(0);
    }
}

/// <summary>Validates a <see cref="CreateGoodsReceiptDto"/> before it reaches the service.</summary>
public class CreateGoodsReceiptDtoValidator : AbstractValidator<CreateGoodsReceiptDto>
{
    /// <summary>Defines the validation rules.</summary>
    public CreateGoodsReceiptDtoValidator()
    {
        RuleFor(x => x.PurchaseOrderID).GreaterThan(0);
        RuleFor(x => x.WarehouseID).GreaterThan(0);
        RuleFor(x => x.Lines).NotEmpty();
        RuleForEach(x => x.Lines).ChildRules(l =>
        {
            l.RuleFor(p => p.ReceivedQuantity).GreaterThan(0);
            l.RuleFor(p => p.AcceptedQuantity).GreaterThanOrEqualTo(0);
            l.RuleFor(p => p.RejectedQuantity).GreaterThanOrEqualTo(0);
        });
    }
}

/// <summary>Validates a <see cref="CreateSupplierInvoiceDto"/> before it reaches the service.</summary>
public class CreateSupplierInvoiceDtoValidator : AbstractValidator<CreateSupplierInvoiceDto>
{
    /// <summary>Defines the validation rules.</summary>
    public CreateSupplierInvoiceDtoValidator()
    {
        RuleFor(x => x.PurchaseOrderID).GreaterThan(0);
        RuleFor(x => x.InvoiceNumber).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Lines).NotEmpty();
        RuleForEach(x => x.Lines).ChildRules(l =>
        {
            l.RuleFor(p => p.PurchaseOrderItemID).GreaterThan(0);
            l.RuleFor(p => p.Quantity).GreaterThan(0);
            l.RuleFor(p => p.UnitPrice).GreaterThanOrEqualTo(0);
            l.RuleFor(p => p.TaxAmount).GreaterThanOrEqualTo(0);
            l.RuleFor(p => p.DiscountAmount).GreaterThanOrEqualTo(0);
        });
    }
}

/// <summary>Validates a <see cref="CreatePaymentDto"/> before it reaches the service.</summary>
public class CreatePaymentDtoValidator : AbstractValidator<CreatePaymentDto>
{
    /// <summary>Defines the validation rules.</summary>
    public CreatePaymentDtoValidator()
    {
        RuleFor(x => x.SupplierID).GreaterThan(0);
        RuleFor(x => x.PaymentMethod).NotEmpty();
        RuleFor(x => x.PaymentReference).NotEmpty().MaximumLength(150);
        RuleFor(x => x.Allocations).NotEmpty();
        RuleForEach(x => x.Allocations).ChildRules(a =>
        {
            a.RuleFor(p => p.SupplierInvoiceID).GreaterThan(0);
            a.RuleFor(p => p.Amount).GreaterThan(0);
        });
    }
}

/// <summary>Validates a <see cref="ConfirmPaymentDto"/> before it reaches the service.</summary>
public class ConfirmPaymentDtoValidator : AbstractValidator<ConfirmPaymentDto>
{
    /// <summary>Defines the validation rules.</summary>
    public ConfirmPaymentDtoValidator()
    {
        RuleFor(x => x.CashAccountID).GreaterThan(0);
        RuleFor(x => x.TransactionReference).MaximumLength(150);
        RuleFor(x => x.ProviderTransactionID).MaximumLength(150);
    }
}

/// <summary>Validates a <see cref="FailPaymentDto"/> before it reaches the service.</summary>
public class FailPaymentDtoValidator : AbstractValidator<FailPaymentDto>
{
    /// <summary>Defines the validation rules.</summary>
    public FailPaymentDtoValidator() => RuleFor(x => x.Reason).NotEmpty().MaximumLength(1000);
}

/// <summary>Validates a <see cref="ReverseJournalEntryDto"/> before it reaches the service.</summary>
public class ReverseJournalEntryDtoValidator : AbstractValidator<ReverseJournalEntryDto>
{
    /// <summary>Defines the validation rules.</summary>
    public ReverseJournalEntryDtoValidator() => RuleFor(x => x.Reason).NotEmpty().MaximumLength(500);
}

/// <summary>Validates a <see cref="CreateCashTransactionDto"/> before it reaches the service.</summary>
public class CreateCashTransactionDtoValidator : AbstractValidator<CreateCashTransactionDto>
{
    /// <summary>Defines the validation rules.</summary>
    public CreateCashTransactionDtoValidator()
    {
        RuleFor(x => x.CashAccountID).GreaterThan(0);
        RuleFor(x => x.CounterAccountID).GreaterThan(0);
        RuleFor(x => x.TransactionType).Must(t => t is "Incoming" or "Outgoing").WithMessage("TransactionType must be Incoming or Outgoing.");
        RuleFor(x => x.Amount).GreaterThan(0);
        RuleFor(x => x.ReferenceNumber).MaximumLength(100);
    }
}

/// <summary>Validates a <see cref="UpsertApprovalRuleDto"/> before it reaches the service.</summary>
public class UpsertApprovalRuleDtoValidator : AbstractValidator<UpsertApprovalRuleDto>
{
    /// <summary>Defines the validation rules.</summary>
    public UpsertApprovalRuleDtoValidator()
    {
        RuleFor(x => x.RuleName).NotEmpty().MaximumLength(150);
        RuleFor(x => x.EntityType).NotEmpty();
        RuleFor(x => x.MinAmount).GreaterThanOrEqualTo(0);
        RuleFor(x => x.MaxAmount!.Value).GreaterThan(x => x.MinAmount).When(x => x.MaxAmount.HasValue);
        RuleFor(x => x.Steps).NotEmpty();
    }
}
