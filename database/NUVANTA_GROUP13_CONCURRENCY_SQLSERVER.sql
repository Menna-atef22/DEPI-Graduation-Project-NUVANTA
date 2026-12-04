-- NUVANTA GROUP13: optimistic concurrency (race-condition protection)
-- Idempotent. Run after GROUP12.
--
-- A rowversion column changes automatically every time a row is updated. EF Core adds "AND RowVersion = <value I read>"
-- to its UPDATE statements, so when two people change the same record at the same moment the second save finds 0 rows
-- and fails with 409 instead of silently overwriting (or over-spending) what the first one did.
--   BudgetAllocations.LastCommitmentAt: touched every time money is reserved against the allocation, so two approvals
--                                       that reserve from the same allocation always collide on its RowVersion.
--   Budgets / SupplierInvoices:         concurrent status changes and concurrent payment settlement collide the same way.

USE NUVANTA;
GO

IF COL_LENGTH('dbo.Budgets', 'RowVersion') IS NULL
    ALTER TABLE dbo.Budgets ADD RowVersion ROWVERSION NOT NULL;
GO
IF COL_LENGTH('dbo.BudgetAllocations', 'RowVersion') IS NULL
    ALTER TABLE dbo.BudgetAllocations ADD RowVersion ROWVERSION NOT NULL;
GO
IF COL_LENGTH('dbo.BudgetAllocations', 'LastCommitmentAt') IS NULL
    ALTER TABLE dbo.BudgetAllocations ADD LastCommitmentAt DATETIME2(3) NULL;
GO
IF COL_LENGTH('dbo.SupplierInvoices', 'RowVersion') IS NULL
    ALTER TABLE dbo.SupplierInvoices ADD RowVersion ROWVERSION NOT NULL;
GO
