-- NUVANTA GROUP14: rule-based anomaly review decisions
-- Idempotent: safe to run more than once. Run after GROUP13.
-- Alerts are computed from the data on demand; only the human decision (Confirmed / Dismissed) is stored here.

USE NUVANTA;
GO

IF OBJECT_ID(N'dbo.AnomalyReviews', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.AnomalyReviews
    (
        AnomalyReviewID INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_AnomalyReviews PRIMARY KEY,
        CompanyID       INT           NOT NULL,
        RuleCode        NVARCHAR(50)  NOT NULL,
        SourceType      NVARCHAR(50)  NOT NULL,
        SourceID        INT           NOT NULL,
        Decision        NVARCHAR(20)  NOT NULL,
        Note            NVARCHAR(500) NULL,
        ReviewedBy      INT           NOT NULL,
        ReviewedAt      DATETIME2(3)  NOT NULL CONSTRAINT DF_AnomalyReviews_ReviewedAt DEFAULT SYSDATETIME(),
        CONSTRAINT CK_AnomalyReviews_Decision CHECK (Decision IN (N'Confirmed', N'Dismissed')),
        CONSTRAINT FK_AnomalyReviews_CompanyID FOREIGN KEY (CompanyID) REFERENCES dbo.Companies (CompanyID),
        CONSTRAINT FK_AnomalyReviews_ReviewedBy FOREIGN KEY (ReviewedBy) REFERENCES dbo.Users (UserID)
    );
END
GO

-- One decision per (company, rule, source record).
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_AnomalyReviews_Source' AND object_id = OBJECT_ID(N'dbo.AnomalyReviews'))
    CREATE UNIQUE INDEX UX_AnomalyReviews_Source
        ON dbo.AnomalyReviews (CompanyID, RuleCode, SourceType, SourceID);
GO
