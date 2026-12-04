-- NUVANTA GROUP12: amount-based approval chains
-- Idempotent. Run after GROUP10 and GROUP11.
--
-- ApprovalRules (GROUP8) only stored an amount range. ApprovalRuleSteps stores WHO must approve, in order:
--   StepType = 'DirectManager' : the requester's ManagerUserID (hierarchy from GROUP10)
--   StepType = 'Role'          : any active user holding RequiredRoleID in the company
--
-- !! The thresholds below are a PROPOSAL so the workflow can run end to end. The team must confirm the
-- !! real approval thresholds and chain (open decision in Documents/STATUS.md); they can then be changed
-- !! through the /api/v1/approval-rules endpoints without touching code.

USE NUVANTA;
GO

IF OBJECT_ID(N'dbo.ApprovalRuleSteps', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ApprovalRuleSteps (
        ApprovalRuleStepID INT IDENTITY(1,1) NOT NULL,
        ApprovalRuleID INT NOT NULL,
        StepNumber INT NOT NULL,
        StepType NVARCHAR(30) NOT NULL,
        RequiredRoleID INT NULL,
        IsRequired BIT NOT NULL CONSTRAINT DF_ApprovalRuleSteps_IsRequired DEFAULT (1),
        CONSTRAINT PK_ApprovalRuleSteps PRIMARY KEY (ApprovalRuleStepID),
        CONSTRAINT FK_ApprovalRuleSteps_ApprovalRuleID FOREIGN KEY (ApprovalRuleID) REFERENCES dbo.ApprovalRules(ApprovalRuleID) ON DELETE CASCADE,
        CONSTRAINT FK_ApprovalRuleSteps_RequiredRoleID FOREIGN KEY (RequiredRoleID) REFERENCES dbo.Roles(RoleID),
        CONSTRAINT CK_ApprovalRuleSteps_Type CHECK (StepType IN (N'DirectManager', N'Role')),
        CONSTRAINT CK_ApprovalRuleSteps_RoleRequired CHECK (StepType <> N'Role' OR RequiredRoleID IS NOT NULL)
    );
    CREATE UNIQUE INDEX UX_ApprovalRuleSteps_Rule_Step ON dbo.ApprovalRuleSteps (ApprovalRuleID, StepNumber);
END
GO

DECLARE @CompanyId INT = 1;
DECLARE @CfoRoleId INT = (SELECT TOP 1 RoleID FROM dbo.Roles WHERE CompanyID = @CompanyId AND RoleName = N'CFO');
DECLARE @CeoRoleId INT = (SELECT TOP 1 RoleID FROM dbo.Roles WHERE CompanyID = @CompanyId AND RoleName = N'CEO');

-- Tier 1 (existing rule from GROUP8, 0 - 50,000): direct manager only.
DECLARE @Tier1 INT = (SELECT TOP 1 ApprovalRuleID FROM dbo.ApprovalRules
                      WHERE CompanyID = @CompanyId AND EntityType = N'PurchaseRequest' AND MinAmount = 0 ORDER BY ApprovalRuleID);

-- Tier 2: 50,000.0001 - 250,000 : direct manager, then CFO.
IF NOT EXISTS (SELECT 1 FROM dbo.ApprovalRules WHERE CompanyID = @CompanyId AND EntityType = N'PurchaseRequest' AND RuleName = N'High value purchase (manager + CFO)')
    INSERT INTO dbo.ApprovalRules (CompanyID, RuleName, EntityType, MinAmount, MaxAmount, Priority, IsActive)
    VALUES (@CompanyId, N'High value purchase (manager + CFO)', N'PurchaseRequest', 50000.0001, 250000.0000, 2, 1);
DECLARE @Tier2 INT = (SELECT ApprovalRuleID FROM dbo.ApprovalRules WHERE CompanyID = @CompanyId AND EntityType = N'PurchaseRequest' AND RuleName = N'High value purchase (manager + CFO)');

-- Tier 3: above 250,000 : direct manager, CFO, then CEO.
IF NOT EXISTS (SELECT 1 FROM dbo.ApprovalRules WHERE CompanyID = @CompanyId AND EntityType = N'PurchaseRequest' AND RuleName = N'Very high value purchase (manager + CFO + CEO)')
    INSERT INTO dbo.ApprovalRules (CompanyID, RuleName, EntityType, MinAmount, MaxAmount, Priority, IsActive)
    VALUES (@CompanyId, N'Very high value purchase (manager + CFO + CEO)', N'PurchaseRequest', 250000.0001, NULL, 3, 1);
DECLARE @Tier3 INT = (SELECT ApprovalRuleID FROM dbo.ApprovalRules WHERE CompanyID = @CompanyId AND EntityType = N'PurchaseRequest' AND RuleName = N'Very high value purchase (manager + CFO + CEO)');

IF @Tier1 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM dbo.ApprovalRuleSteps WHERE ApprovalRuleID = @Tier1)
    INSERT INTO dbo.ApprovalRuleSteps (ApprovalRuleID, StepNumber, StepType, RequiredRoleID) VALUES (@Tier1, 1, N'DirectManager', NULL);

IF @Tier2 IS NOT NULL AND @CfoRoleId IS NOT NULL AND NOT EXISTS (SELECT 1 FROM dbo.ApprovalRuleSteps WHERE ApprovalRuleID = @Tier2)
    INSERT INTO dbo.ApprovalRuleSteps (ApprovalRuleID, StepNumber, StepType, RequiredRoleID)
    VALUES (@Tier2, 1, N'DirectManager', NULL), (@Tier2, 2, N'Role', @CfoRoleId);

IF @Tier3 IS NOT NULL AND @CfoRoleId IS NOT NULL AND @CeoRoleId IS NOT NULL AND NOT EXISTS (SELECT 1 FROM dbo.ApprovalRuleSteps WHERE ApprovalRuleID = @Tier3)
    INSERT INTO dbo.ApprovalRuleSteps (ApprovalRuleID, StepNumber, StepType, RequiredRoleID)
    VALUES (@Tier3, 1, N'DirectManager', NULL), (@Tier3, 2, N'Role', @CfoRoleId), (@Tier3, 3, N'Role', @CeoRoleId);
GO
