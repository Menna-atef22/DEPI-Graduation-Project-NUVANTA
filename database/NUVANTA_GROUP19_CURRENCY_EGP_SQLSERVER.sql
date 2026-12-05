-- NUVANTA GROUP19: the company works in Egyptian pounds (EGP); rows created in SAR are converted.
-- Idempotent: safe to run more than once. Run after GROUP18.
-- Only the currency code changes. Amounts are kept as they are (no exchange rate is applied): the seed data was never real money.

USE NUVANTA;
GO

UPDATE dbo.Companies         SET CurrencyCode = N'EGP' WHERE CurrencyCode = N'SAR';
UPDATE dbo.Budgets           SET CurrencyCode = N'EGP' WHERE CurrencyCode = N'SAR';
UPDATE dbo.PurchaseOrders    SET CurrencyCode = N'EGP' WHERE CurrencyCode = N'SAR';
UPDATE dbo.SupplierInvoices  SET CurrencyCode = N'EGP' WHERE CurrencyCode = N'SAR';
UPDATE dbo.LedgerEntries     SET CurrencyCode = N'EGP' WHERE CurrencyCode = N'SAR';
UPDATE dbo.CashAccounts      SET CurrencyCode = N'EGP' WHERE CurrencyCode = N'SAR';

-- the seed company's address: only if it still has the original sample values
UPDATE dbo.Companies
SET Phone = N'+20225550100', Street = N'Tahrir Street', City = N'Cairo', Country = N'Egypt'
WHERE CompanyID = 1 AND Country = N'Saudi Arabia' AND City = N'Riyadh';
GO
