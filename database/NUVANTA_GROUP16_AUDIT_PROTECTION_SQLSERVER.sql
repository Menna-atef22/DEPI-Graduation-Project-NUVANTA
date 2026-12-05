-- NUVANTA GROUP16: the audit log cannot be changed or deleted (FR-SYS-003: "cannot be silently deleted")
-- Idempotent: safe to run more than once. Run after GROUP15.
-- The application only ever INSERTs audit rows. This trigger refuses any UPDATE or DELETE of dbo.AuditLogs, whoever runs it,
-- by throwing inside the statement so it (and its transaction) is rolled back. It is an AFTER trigger because the table has
-- cascading foreign keys, which SQL Server does not allow together with INSTEAD OF triggers.
-- Removing it needs an explicit DROP TRIGGER, which is itself a deliberate, visible act.

USE NUVANTA;
GO

CREATE OR ALTER TRIGGER dbo.TR_AuditLogs_Immutable
ON dbo.AuditLogs
AFTER UPDATE, DELETE
AS
BEGIN
    SET NOCOUNT ON;
    THROW 51000, N'Audit log rows are immutable: they cannot be updated or deleted.', 1;
END
GO
