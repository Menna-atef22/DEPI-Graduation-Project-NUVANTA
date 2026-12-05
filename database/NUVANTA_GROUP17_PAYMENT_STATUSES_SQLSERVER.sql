-- NUVANTA GROUP17: payment statuses Pending / Processing / Paid / Failed / Refunded (FR-PAY-001)
-- Idempotent: safe to run more than once. Run after GROUP16.
-- A settled payment used to be called "Completed"; the requirement calls it "Paid". Processing and Refunded are new.

USE NUVANTA;
GO

UPDATE dbo.Payments SET Status = N'Paid' WHERE Status = N'Completed';
GO
