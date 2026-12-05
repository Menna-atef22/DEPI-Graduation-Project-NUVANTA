-- NUVANTA GROUP18: attachments on purchase requests, supplier invoices, goods receipts and payments (FR-REQ-001, FR-PAY-003, FR-SYS-004)
-- Idempotent: safe to run more than once. Run after GROUP17.
-- The details live in dbo.Attachments; the bytes in dbo.AttachmentContents so that listing never reads them.
-- The files are stored in the database, so a database backup also backs up the documents.

USE NUVANTA;
GO

IF OBJECT_ID(N'dbo.Attachments', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Attachments
    (
        AttachmentID INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Attachments PRIMARY KEY,
        CompanyID    INT           NOT NULL,
        EntityType   NVARCHAR(50)  NOT NULL,
        EntityID     INT           NOT NULL,
        FileName     NVARCHAR(255) NOT NULL,
        ContentType  NVARCHAR(100) NOT NULL,
        SizeBytes    INT           NOT NULL,
        Sha256       CHAR(64)      NOT NULL,
        UploadedBy   INT           NOT NULL,
        UploadedAt   DATETIME2(3)  NOT NULL CONSTRAINT DF_Attachments_UploadedAt DEFAULT SYSDATETIME(),
        CONSTRAINT FK_Attachments_CompanyID  FOREIGN KEY (CompanyID)  REFERENCES dbo.Companies (CompanyID),
        CONSTRAINT FK_Attachments_UploadedBy FOREIGN KEY (UploadedBy) REFERENCES dbo.Users (UserID),
        CONSTRAINT CK_Attachments_EntityType CHECK (EntityType IN (N'PurchaseRequest', N'SupplierInvoice', N'GoodsReceipt', N'Payment')),
        CONSTRAINT CK_Attachments_Size CHECK (SizeBytes > 0 AND SizeBytes <= 5242880)
    );
END
GO

IF OBJECT_ID(N'dbo.AttachmentContents', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.AttachmentContents
    (
        AttachmentID INT           NOT NULL CONSTRAINT PK_AttachmentContents PRIMARY KEY,
        Content      VARBINARY(MAX) NOT NULL,
        CONSTRAINT FK_AttachmentContents_AttachmentID FOREIGN KEY (AttachmentID) REFERENCES dbo.Attachments (AttachmentID) ON DELETE CASCADE
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Attachments_Entity' AND object_id = OBJECT_ID(N'dbo.Attachments'))
    CREATE INDEX IX_Attachments_Entity ON dbo.Attachments (CompanyID, EntityType, EntityID);
GO
