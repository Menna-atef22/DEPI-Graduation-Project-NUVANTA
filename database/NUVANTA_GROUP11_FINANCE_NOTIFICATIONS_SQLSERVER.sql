-- NUVANTA GROUP11: finance integrity constraints + notifications
-- Idempotent: safe to run more than once. Run after GROUP10.
-- 1) Database-level guards behind the application rules (idempotent payments, no duplicate posting).
-- 2) dbo.Notifications table for the in-app notification centre.

USE NUVANTA;
GO

-- A payment reference is the idempotency key: one payment per (company, reference).
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_Payments_Company_Reference' AND object_id = OBJECT_ID(N'dbo.Payments'))
    CREATE UNIQUE INDEX UX_Payments_Company_Reference
        ON dbo.Payments (CompanyID, PaymentReference)
        WHERE PaymentReference IS NOT NULL;
GO

-- A source transaction (invoice, payment, cash transaction, reversal) can be posted to the ledger only once.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_LedgerEntries_Source' AND object_id = OBJECT_ID(N'dbo.LedgerEntries'))
    CREATE UNIQUE INDEX UX_LedgerEntries_Source
        ON dbo.LedgerEntries (CompanyID, SourceType, SourceID)
        WHERE SourceType IS NOT NULL AND SourceID IS NOT NULL;
GO

-- One cash movement per payment.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_CashTransactions_Payment' AND object_id = OBJECT_ID(N'dbo.CashTransactions'))
    CREATE UNIQUE INDEX UX_CashTransactions_Payment
        ON dbo.CashTransactions (PaymentID)
        WHERE PaymentID IS NOT NULL;
GO

-- A supplier cannot have two open invoices with the same number.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_SupplierInvoices_Supplier_Number' AND object_id = OBJECT_ID(N'dbo.SupplierInvoices'))
    CREATE UNIQUE INDEX UX_SupplierInvoices_Supplier_Number
        ON dbo.SupplierInvoices (CompanyID, SupplierID, InvoiceNumber)
        WHERE Status <> N'Cancelled';
GO

IF OBJECT_ID(N'dbo.Notifications', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Notifications (
        NotificationID INT IDENTITY(1,1) NOT NULL,
        CompanyID INT NOT NULL,
        UserID INT NOT NULL,
        NotificationType NVARCHAR(50) NOT NULL,
        Title NVARCHAR(200) NOT NULL,
        Message NVARCHAR(1000) NOT NULL,
        EntityType NVARCHAR(50) NULL,
        EntityID INT NULL,
        IsRead BIT NOT NULL CONSTRAINT DF_Notifications_IsRead DEFAULT (0),
        CreatedAt DATETIME2(3) NOT NULL CONSTRAINT DF_Notifications_CreatedAt DEFAULT (SYSDATETIME()),
        ReadAt DATETIME2(3) NULL,
        CONSTRAINT PK_Notifications PRIMARY KEY (NotificationID),
        CONSTRAINT FK_Notifications_CompanyID FOREIGN KEY (CompanyID) REFERENCES dbo.Companies(CompanyID),
        CONSTRAINT FK_Notifications_UserID FOREIGN KEY (UserID) REFERENCES dbo.Users(UserID) ON DELETE CASCADE
    );

    CREATE INDEX IX_Notifications_User_Read_Created ON dbo.Notifications (UserID, IsRead, CreatedAt DESC);
END
GO
