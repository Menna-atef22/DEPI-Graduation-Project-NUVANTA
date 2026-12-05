-- NUVANTA GROUP20: opening cash on the budget (FR-BUD-001: "budget for a period with total and opening cash").
-- Idempotent: safe to run more than once. Run after GROUP19.
-- The cash on hand at the start of the budget period, kept next to the budget total. Existing budgets start at 0.

USE NUVANTA;
GO

IF COL_LENGTH('dbo.Budgets', 'OpeningCash') IS NULL
BEGIN
    ALTER TABLE dbo.Budgets ADD OpeningCash DECIMAL(18,4) NOT NULL CONSTRAINT DF_Budgets_OpeningCash DEFAULT 0;
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = 'CK_Budgets_OpeningCash')
BEGIN
    ALTER TABLE dbo.Budgets ADD CONSTRAINT CK_Budgets_OpeningCash CHECK (OpeningCash >= 0);
END
GO
