-- =====================================================
-- NUVANTA | SQL Server | GROUP 10: Authorization Hierarchy & RBAC Seed
-- Adds ManagerUserID on dbo.Users, Hierarchy fields on dbo.Roles,
-- and idempotently seeds Departments, L0-L5 Roles, Permissions,
-- RolePermissions matrix, and hierarchical Users.
-- =====================================================
USE nuvanta;
GO

-- ---------- 1. SCHEMA UPDATES (Idempotent) ----------
IF COL_LENGTH(N'dbo.Users', N'ManagerUserID') IS NULL
BEGIN
    ALTER TABLE dbo.Users ADD ManagerUserID INT NULL;
END;
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.foreign_keys
    WHERE name = N'FK_Users_ManagerUserID' AND parent_object_id = OBJECT_ID(N'dbo.Users')
)
BEGIN
    ALTER TABLE dbo.Users
        ADD CONSTRAINT FK_Users_ManagerUserID
        FOREIGN KEY (ManagerUserID) REFERENCES dbo.Users(UserID);
END;
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_Users_ManagerUserID' AND object_id = OBJECT_ID(N'dbo.Users')
)
BEGIN
    CREATE INDEX IX_Users_ManagerUserID ON dbo.Users(ManagerUserID);
END;
GO

IF COL_LENGTH(N'dbo.Roles', N'HierarchyLevel') IS NULL
BEGIN
    ALTER TABLE dbo.Roles ADD HierarchyLevel TINYINT NULL;
END;
GO

IF COL_LENGTH(N'dbo.Roles', N'ReportsToRoleID') IS NULL
BEGIN
    ALTER TABLE dbo.Roles ADD ReportsToRoleID INT NULL;
END;
GO

IF COL_LENGTH(N'dbo.Roles', N'IsTechnicalOnly') IS NULL
BEGIN
    ALTER TABLE dbo.Roles ADD IsTechnicalOnly BIT NOT NULL
        CONSTRAINT DF_Roles_IsTechnicalOnly DEFAULT (0);
END;
GO

IF COL_LENGTH(N'dbo.Roles', N'DataScope') IS NULL
BEGIN
    ALTER TABLE dbo.Roles ADD DataScope NVARCHAR(30) NULL;
END;
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.foreign_keys
    WHERE name = N'FK_Roles_ReportsToRoleID' AND parent_object_id = OBJECT_ID(N'dbo.Roles')
)
BEGIN
    ALTER TABLE dbo.Roles
        ADD CONSTRAINT FK_Roles_ReportsToRoleID
        FOREIGN KEY (ReportsToRoleID) REFERENCES dbo.Roles(RoleID);
END;
GO

-- ---------- 2. DEPARTMENTS SEED (Company 1, Branch 1) ----------
-- Preserves existing Finance Department (ID=1) and Procurement Department (ID=2)
IF NOT EXISTS (SELECT 1 FROM dbo.Departments WHERE CompanyID = 1 AND DepartmentName = N'Executive Office')
BEGIN
    INSERT INTO dbo.Departments (CompanyID, BranchID, ParentDepartmentID, DepartmentName, Description)
    VALUES (1, 1, NULL, N'Executive Office', N'Executive leadership, operations direction, and independent internal audit');
END;

IF NOT EXISTS (SELECT 1 FROM dbo.Departments WHERE CompanyID = 1 AND DepartmentName = N'Finance Department')
BEGIN
    INSERT INTO dbo.Departments (CompanyID, BranchID, ParentDepartmentID, DepartmentName, Description)
    VALUES (1, 1, NULL, N'Finance Department', N'Department responsible for accounts and budgets');
END;

IF NOT EXISTS (SELECT 1 FROM dbo.Departments WHERE CompanyID = 1 AND DepartmentName = N'Procurement Department')
BEGIN
    INSERT INTO dbo.Departments (CompanyID, BranchID, ParentDepartmentID, DepartmentName, Description)
    VALUES (1, 1, NULL, N'Procurement Department', N'Department responsible for company supplies');
END;

IF NOT EXISTS (SELECT 1 FROM dbo.Departments WHERE CompanyID = 1 AND DepartmentName = N'Warehouse')
BEGIN
    INSERT INTO dbo.Departments (CompanyID, BranchID, ParentDepartmentID, DepartmentName, Description)
    VALUES (1, 1, NULL, N'Warehouse', N'Warehouse receiving, storage, and inventory operations');
END;

IF NOT EXISTS (SELECT 1 FROM dbo.Departments WHERE CompanyID = 1 AND DepartmentName = N'IT & Ops')
BEGIN
    INSERT INTO dbo.Departments (CompanyID, BranchID, ParentDepartmentID, DepartmentName, Description)
    VALUES (1, 1, NULL, N'IT & Ops', N'Platform administration, IT infrastructure, and general operations');
END;
GO

-- ---------- 3. ROLES SEED (L0 - L5 Hierarchy) ----------
-- Keep existing System Administrator (ID=1) and Procurement Officer (ID=2), and upsert all L0-L5 roles
DECLARE @CompanyId INT = 1;

IF NOT EXISTS (SELECT 1 FROM dbo.Roles WHERE CompanyID = @CompanyId AND RoleName = N'Platform Administrator')
    INSERT INTO dbo.Roles (CompanyID, RoleName, Description, HierarchyLevel, IsTechnicalOnly, DataScope)
    VALUES (@CompanyId, N'Platform Administrator', N'L0: Technical administrator outside business approval chain', 0, 1, N'All');

UPDATE dbo.Roles
SET HierarchyLevel = 0, IsTechnicalOnly = 1, DataScope = N'All'
WHERE CompanyID = @CompanyId AND RoleName IN (N'Platform Administrator', N'System Administrator');

IF NOT EXISTS (SELECT 1 FROM dbo.Roles WHERE CompanyID = @CompanyId AND RoleName = N'CEO')
    INSERT INTO dbo.Roles (CompanyID, RoleName, Description, HierarchyLevel, IsTechnicalOnly, DataScope)
    VALUES (@CompanyId, N'CEO', N'L1: Chief Executive Officer / Company Owner', 1, 0, N'Company');

IF NOT EXISTS (SELECT 1 FROM dbo.Roles WHERE CompanyID = @CompanyId AND RoleName = N'CFO')
    INSERT INTO dbo.Roles (CompanyID, RoleName, Description, HierarchyLevel, IsTechnicalOnly, DataScope)
    VALUES (@CompanyId, N'CFO', N'L2: Chief Financial Officer', 2, 0, N'Company');

IF NOT EXISTS (SELECT 1 FROM dbo.Roles WHERE CompanyID = @CompanyId AND RoleName = N'Operations Director')
    INSERT INTO dbo.Roles (CompanyID, RoleName, Description, HierarchyLevel, IsTechnicalOnly, DataScope)
    VALUES (@CompanyId, N'Operations Director', N'L2: Director of Operations', 2, 0, N'Company');

IF NOT EXISTS (SELECT 1 FROM dbo.Roles WHERE CompanyID = @CompanyId AND RoleName = N'Internal Audit Manager')
    INSERT INTO dbo.Roles (CompanyID, RoleName, Description, HierarchyLevel, IsTechnicalOnly, DataScope)
    VALUES (@CompanyId, N'Internal Audit Manager', N'L2: Independent Internal Audit Manager', 2, 0, N'Company');

IF NOT EXISTS (SELECT 1 FROM dbo.Roles WHERE CompanyID = @CompanyId AND RoleName = N'Finance Manager')
    INSERT INTO dbo.Roles (CompanyID, RoleName, Description, HierarchyLevel, IsTechnicalOnly, DataScope)
    VALUES (@CompanyId, N'Finance Manager', N'L3: Finance Department Manager', 3, 0, N'Department');

IF NOT EXISTS (SELECT 1 FROM dbo.Roles WHERE CompanyID = @CompanyId AND RoleName = N'Procurement Manager')
    INSERT INTO dbo.Roles (CompanyID, RoleName, Description, HierarchyLevel, IsTechnicalOnly, DataScope)
    VALUES (@CompanyId, N'Procurement Manager', N'L3: Procurement Department Manager', 3, 0, N'Department');

IF NOT EXISTS (SELECT 1 FROM dbo.Roles WHERE CompanyID = @CompanyId AND RoleName = N'Warehouse Manager')
    INSERT INTO dbo.Roles (CompanyID, RoleName, Description, HierarchyLevel, IsTechnicalOnly, DataScope)
    VALUES (@CompanyId, N'Warehouse Manager', N'L3: Warehouse Department Manager', 3, 0, N'Warehouse');

IF NOT EXISTS (SELECT 1 FROM dbo.Roles WHERE CompanyID = @CompanyId AND RoleName = N'IT Manager')
    INSERT INTO dbo.Roles (CompanyID, RoleName, Description, HierarchyLevel, IsTechnicalOnly, DataScope)
    VALUES (@CompanyId, N'IT Manager', N'L3: IT & Ops Department Manager', 3, 0, N'Department');

IF NOT EXISTS (SELECT 1 FROM dbo.Roles WHERE CompanyID = @CompanyId AND RoleName = N'Accountant')
    INSERT INTO dbo.Roles (CompanyID, RoleName, Description, HierarchyLevel, IsTechnicalOnly, DataScope)
    VALUES (@CompanyId, N'Accountant', N'L4: Finance Accountant', 4, 0, N'Department');

IF NOT EXISTS (SELECT 1 FROM dbo.Roles WHERE CompanyID = @CompanyId AND RoleName = N'Procurement Officer')
    INSERT INTO dbo.Roles (CompanyID, RoleName, Description, HierarchyLevel, IsTechnicalOnly, DataScope)
    VALUES (@CompanyId, N'Procurement Officer', N'L4: Procurement Officer', 4, 0, N'Department');

IF NOT EXISTS (SELECT 1 FROM dbo.Roles WHERE CompanyID = @CompanyId AND RoleName = N'Warehouse Officer')
    INSERT INTO dbo.Roles (CompanyID, RoleName, Description, HierarchyLevel, IsTechnicalOnly, DataScope)
    VALUES (@CompanyId, N'Warehouse Officer', N'L4: Warehouse Officer', 4, 0, N'Warehouse');

IF NOT EXISTS (SELECT 1 FROM dbo.Roles WHERE CompanyID = @CompanyId AND RoleName = N'Auditor')
    INSERT INTO dbo.Roles (CompanyID, RoleName, Description, HierarchyLevel, IsTechnicalOnly, DataScope)
    VALUES (@CompanyId, N'Auditor', N'L4: Read-only Internal Auditor', 4, 0, N'Company');

IF NOT EXISTS (SELECT 1 FROM dbo.Roles WHERE CompanyID = @CompanyId AND RoleName = N'Employee')
    INSERT INTO dbo.Roles (CompanyID, RoleName, Description, HierarchyLevel, IsTechnicalOnly, DataScope)
    VALUES (@CompanyId, N'Employee', N'L5: Standard Employee / Requester', 5, 0, N'Own');

-- Set HierarchyLevel, DataScope, and ReportsToRoleID links
DECLARE @CeoRoleId INT = (SELECT TOP 1 RoleID FROM dbo.Roles WHERE CompanyID = @CompanyId AND RoleName = N'CEO');
DECLARE @CfoRoleId INT = (SELECT TOP 1 RoleID FROM dbo.Roles WHERE CompanyID = @CompanyId AND RoleName = N'CFO');
DECLARE @OpsDirRoleId INT = (SELECT TOP 1 RoleID FROM dbo.Roles WHERE CompanyID = @CompanyId AND RoleName = N'Operations Director');
DECLARE @AuditMgrRoleId INT = (SELECT TOP 1 RoleID FROM dbo.Roles WHERE CompanyID = @CompanyId AND RoleName = N'Internal Audit Manager');
DECLARE @FinMgrRoleId INT = (SELECT TOP 1 RoleID FROM dbo.Roles WHERE CompanyID = @CompanyId AND RoleName = N'Finance Manager');
DECLARE @ProcMgrRoleId INT = (SELECT TOP 1 RoleID FROM dbo.Roles WHERE CompanyID = @CompanyId AND RoleName = N'Procurement Manager');
DECLARE @WhMgrRoleId INT = (SELECT TOP 1 RoleID FROM dbo.Roles WHERE CompanyID = @CompanyId AND RoleName = N'Warehouse Manager');

UPDATE dbo.Roles SET HierarchyLevel = 1, ReportsToRoleID = NULL, IsTechnicalOnly = 0, DataScope = N'Company'
WHERE CompanyID = @CompanyId AND RoleName = N'CEO';

UPDATE dbo.Roles SET HierarchyLevel = 2, ReportsToRoleID = @CeoRoleId, IsTechnicalOnly = 0, DataScope = N'Company'
WHERE CompanyID = @CompanyId AND RoleName IN (N'CFO', N'Operations Director', N'Internal Audit Manager');

UPDATE dbo.Roles SET HierarchyLevel = 3, ReportsToRoleID = @CfoRoleId, IsTechnicalOnly = 0, DataScope = N'Department'
WHERE CompanyID = @CompanyId AND RoleName = N'Finance Manager';

UPDATE dbo.Roles SET HierarchyLevel = 3, ReportsToRoleID = @OpsDirRoleId, IsTechnicalOnly = 0, DataScope = N'Department'
WHERE CompanyID = @CompanyId AND RoleName IN (N'Procurement Manager', N'IT Manager');

UPDATE dbo.Roles SET HierarchyLevel = 3, ReportsToRoleID = @OpsDirRoleId, IsTechnicalOnly = 0, DataScope = N'Warehouse'
WHERE CompanyID = @CompanyId AND RoleName = N'Warehouse Manager';

UPDATE dbo.Roles SET HierarchyLevel = 4, ReportsToRoleID = @FinMgrRoleId, IsTechnicalOnly = 0, DataScope = N'Department'
WHERE CompanyID = @CompanyId AND RoleName = N'Accountant';

UPDATE dbo.Roles SET HierarchyLevel = 4, ReportsToRoleID = @ProcMgrRoleId, IsTechnicalOnly = 0, DataScope = N'Department'
WHERE CompanyID = @CompanyId AND RoleName = N'Procurement Officer';

UPDATE dbo.Roles SET HierarchyLevel = 4, ReportsToRoleID = @WhMgrRoleId, IsTechnicalOnly = 0, DataScope = N'Warehouse'
WHERE CompanyID = @CompanyId AND RoleName = N'Warehouse Officer';

UPDATE dbo.Roles SET HierarchyLevel = 4, ReportsToRoleID = @AuditMgrRoleId, IsTechnicalOnly = 0, DataScope = N'Company'
WHERE CompanyID = @CompanyId AND RoleName = N'Auditor';

UPDATE dbo.Roles SET HierarchyLevel = 5, ReportsToRoleID = NULL, IsTechnicalOnly = 0, DataScope = N'Own'
WHERE CompanyID = @CompanyId AND RoleName = N'Employee';
GO

-- ---------- 4. PERMISSIONS CATALOGUE SEED ----------
DECLARE @Perms TABLE (PermissionName NVARCHAR(150), Description NVARCHAR(500));
INSERT INTO @Perms (PermissionName, Description) VALUES
    (N'Users.View', N'View users and organizational hierarchy'),
    (N'Users.Manage', N'Create, update, activate/deactivate users and assign roles/managers'),
    (N'Roles.View', N'View roles and permission catalogue'),
    (N'Roles.Manage', N'Create, update roles and assign permissions'),
    (N'Company.View', N'View company details'),
    (N'Company.Manage', N'Update company settings'),
    (N'Organization.View', N'View branches, departments and cost centers'),
    (N'Organization.Manage', N'Create and update branches and departments'),
    (N'Budget.View', N'View budgets, allocations and summaries'),
    (N'Budget.Create', N'Create and edit draft budgets and allocations'),
    (N'Budget.Manage', N'Manage financial periods, cost centers and expense categories'),
    (N'Budget.Approve', N'Approve or reject budgets and budget transfers'),
    (N'Budget.Transfer', N'Request budget transfers between allocations'),
    (N'Period.Close', N'Close financial periods'),
    (N'Request.View', N'View purchase requests'),
    (N'Request.Create', N'Create, edit, submit or cancel own draft purchase requests'),
    (N'Approval.View', N'View approval requests and timelines'),
    (N'Approval.Decide', N'Approve, reject or return pending approval steps'),
    (N'Approval.Configure', N'Configure approval rules'),
    (N'Supplier.View', N'View suppliers'),
    (N'Supplier.Manage', N'Create, update or deactivate suppliers'),
    (N'PO.View', N'View purchase orders'),
    (N'PO.Manage', N'Create, issue, cancel or close purchase orders'),
    (N'Receipt.View', N'View goods receipts'),
    (N'Receipt.Record', N'Create, post or cancel goods receipts'),
    (N'Inventory.View', N'View inventory items, balances, movements and low-stock alerts'),
    (N'Inventory.Manage', N'Manage inventory items, warehouses and stock adjustments/transfers'),
    (N'Invoice.View', N'View supplier invoices and three-way match'),
    (N'Invoice.Manage', N'Register and submit supplier invoices'),
    (N'Invoice.Approve', N'Approve or reject supplier invoices'),
    (N'Payment.View', N'View payments and allocations'),
    (N'Payment.Record', N'Record and manage supplier payments'),
    (N'Payment.Approve', N'Confirm/approve completed payments'),
    (N'Cash.View', N'View cash accounts and transactions'),
    (N'Cash.Manage', N'Manage cash and bank accounts'),
    (N'Ledger.View', N'View chart of accounts and ledger entries'),
    (N'Ledger.Manage', N'Manage chart of accounts'),
    (N'Ledger.Post', N'Post or reverse manual adjusting ledger entries'),
    (N'Report.View', N'View financial and operational reports'),
    (N'Report.Export', N'Export reports to PDF or Excel'),
    (N'Attachment.View', N'View and download attachments'),
    (N'Attachment.Add', N'Upload and delete draft attachments'),
    (N'Audit.View', N'View immutable audit logs'),
    (N'AI.View', N'View AI cash-flow forecasts, budget risk and anomaly alerts'),
    (N'AI.Review', N'Confirm or dismiss flagged AI anomalies'),
    (N'AI.Assistant', N'Query the permission-respecting AI business assistant');

INSERT INTO dbo.Permissions (PermissionName, Description)
SELECT p.PermissionName, p.Description
FROM @Perms p
WHERE NOT EXISTS (SELECT 1 FROM dbo.Permissions existing WHERE existing.PermissionName = p.PermissionName);
GO

-- ---------- 5. ROLE-PERMISSION MATRIX SEED ----------
DECLARE @Matrix TABLE (RoleName NVARCHAR(100), PermissionName NVARCHAR(150));

-- L0: Platform Administrator & System Administrator (technical administration & system config)
INSERT INTO @Matrix (RoleName, PermissionName)
SELECT r, p FROM (VALUES (N'Platform Administrator'), (N'System Administrator')) AS Roles(r)
CROSS JOIN (VALUES
    (N'Users.View'), (N'Users.Manage'), (N'Roles.View'), (N'Roles.Manage'),
    (N'Company.View'), (N'Company.Manage'), (N'Organization.View'), (N'Organization.Manage'),
    (N'Approval.Configure'), (N'Audit.View'), (N'MANAGE_USERS')
) AS Perms(p);

-- Keep System Administrator able to decide PR approvals if legacy ApprovalSteps reference it
INSERT INTO @Matrix (RoleName, PermissionName) VALUES
    (N'System Administrator', N'Approval.View'),
    (N'System Administrator', N'Approval.Decide');

-- L1: CEO (company-wide executive oversight + high-level approvals)
INSERT INTO @Matrix (RoleName, PermissionName) VALUES
    (N'CEO', N'Users.View'), (N'CEO', N'Roles.View'), (N'CEO', N'Company.View'), (N'CEO', N'Organization.View'),
    (N'CEO', N'Budget.View'), (N'CEO', N'Budget.Approve'),
    (N'CEO', N'Request.View'), (N'CEO', N'Approval.View'), (N'CEO', N'Approval.Decide'),
    (N'CEO', N'Supplier.View'), (N'CEO', N'PO.View'), (N'CEO', N'Receipt.View'), (N'CEO', N'Inventory.View'),
    (N'CEO', N'Invoice.View'), (N'CEO', N'Payment.View'), (N'CEO', N'Cash.View'), (N'CEO', N'Ledger.View'),
    (N'CEO', N'Report.View'), (N'CEO', N'Report.Export'), (N'CEO', N'Attachment.View'),
    (N'CEO', N'Audit.View'), (N'CEO', N'AI.View'), (N'CEO', N'AI.Review'), (N'CEO', N'AI.Assistant');

-- L2: CFO (full financial governance, budgeting, payments, ledger, approvals)
INSERT INTO @Matrix (RoleName, PermissionName) VALUES
    (N'CFO', N'Users.View'), (N'CFO', N'Roles.View'), (N'CFO', N'Company.View'), (N'CFO', N'Organization.View'),
    (N'CFO', N'Budget.View'), (N'CFO', N'Budget.Create'), (N'CFO', N'Budget.Manage'),
    (N'CFO', N'Budget.Approve'), (N'CFO', N'Budget.Transfer'), (N'CFO', N'Period.Close'),
    (N'CFO', N'Request.View'), (N'CFO', N'Approval.View'), (N'CFO', N'Approval.Decide'), (N'CFO', N'Approval.Configure'),
    (N'CFO', N'Supplier.View'), (N'CFO', N'PO.View'),
    (N'CFO', N'Invoice.View'), (N'CFO', N'Invoice.Manage'), (N'CFO', N'Invoice.Approve'),
    (N'CFO', N'Payment.View'), (N'CFO', N'Payment.Record'), (N'CFO', N'Payment.Approve'),
    (N'CFO', N'Cash.View'), (N'CFO', N'Cash.Manage'),
    (N'CFO', N'Ledger.View'), (N'CFO', N'Ledger.Manage'), (N'CFO', N'Ledger.Post'),
    (N'CFO', N'Report.View'), (N'CFO', N'Report.Export'), (N'CFO', N'Attachment.View'),
    (N'CFO', N'Audit.View'), (N'CFO', N'AI.View'), (N'CFO', N'AI.Review'), (N'CFO', N'AI.Assistant');

-- L2: Operations Director (procurement, warehouse, IT operations oversight + approvals)
INSERT INTO @Matrix (RoleName, PermissionName) VALUES
    (N'Operations Director', N'Users.View'), (N'Operations Director', N'Organization.View'),
    (N'Operations Director', N'Budget.View'), (N'Operations Director', N'Request.View'),
    (N'Operations Director', N'Approval.View'), (N'Operations Director', N'Approval.Decide'),
    (N'Operations Director', N'Supplier.View'), (N'Operations Director', N'PO.View'),
    (N'Operations Director', N'Receipt.View'), (N'Operations Director', N'Inventory.View'),
    (N'Operations Director', N'Report.View'), (N'Operations Director', N'Attachment.View'),
    (N'Operations Director', N'AI.View'), (N'Operations Director', N'AI.Assistant');

-- L2: Internal Audit Manager (independent read-only audit + anomaly review)
INSERT INTO @Matrix (RoleName, PermissionName) VALUES
    (N'Internal Audit Manager', N'Users.View'), (N'Internal Audit Manager', N'Roles.View'),
    (N'Internal Audit Manager', N'Company.View'), (N'Internal Audit Manager', N'Organization.View'),
    (N'Internal Audit Manager', N'Budget.View'), (N'Internal Audit Manager', N'Request.View'),
    (N'Internal Audit Manager', N'Approval.View'), (N'Internal Audit Manager', N'Supplier.View'),
    (N'Internal Audit Manager', N'PO.View'), (N'Internal Audit Manager', N'Receipt.View'),
    (N'Internal Audit Manager', N'Inventory.View'), (N'Internal Audit Manager', N'Invoice.View'),
    (N'Internal Audit Manager', N'Payment.View'), (N'Internal Audit Manager', N'Cash.View'),
    (N'Internal Audit Manager', N'Ledger.View'), (N'Internal Audit Manager', N'Report.View'),
    (N'Internal Audit Manager', N'Report.Export'), (N'Internal Audit Manager', N'Attachment.View'),
    (N'Internal Audit Manager', N'Audit.View'), (N'Internal Audit Manager', N'AI.View'), (N'Internal Audit Manager', N'AI.Review');

-- L3: Finance Manager
INSERT INTO @Matrix (RoleName, PermissionName) VALUES
    (N'Finance Manager', N'Users.View'), (N'Finance Manager', N'Organization.View'),
    (N'Finance Manager', N'Budget.View'), (N'Finance Manager', N'Budget.Create'), (N'Finance Manager', N'Budget.Manage'),
    (N'Finance Manager', N'Budget.Approve'), (N'Finance Manager', N'Budget.Transfer'),
    (N'Finance Manager', N'Request.View'), (N'Finance Manager', N'Request.Create'),
    (N'Finance Manager', N'Approval.View'), (N'Finance Manager', N'Approval.Decide'),
    (N'Finance Manager', N'Invoice.View'), (N'Finance Manager', N'Invoice.Manage'), (N'Finance Manager', N'Invoice.Approve'),
    (N'Finance Manager', N'Payment.View'), (N'Finance Manager', N'Payment.Record'), (N'Finance Manager', N'Payment.Approve'),
    (N'Finance Manager', N'Cash.View'), (N'Finance Manager', N'Cash.Manage'),
    (N'Finance Manager', N'Ledger.View'), (N'Finance Manager', N'Ledger.Manage'), (N'Finance Manager', N'Ledger.Post'),
    (N'Finance Manager', N'Report.View'), (N'Finance Manager', N'Report.Export'),
    (N'Finance Manager', N'Attachment.View'), (N'Finance Manager', N'Attachment.Add'),
    (N'Finance Manager', N'AI.View'), (N'Finance Manager', N'AI.Assistant');

-- L3: Procurement Manager (Dept Manager)
INSERT INTO @Matrix (RoleName, PermissionName) VALUES
    (N'Procurement Manager', N'Users.View'), (N'Procurement Manager', N'Organization.View'),
    (N'Procurement Manager', N'Budget.View'), (N'Procurement Manager', N'Request.View'), (N'Procurement Manager', N'Request.Create'),
    (N'Procurement Manager', N'Approval.View'), (N'Procurement Manager', N'Approval.Decide'),
    (N'Procurement Manager', N'Supplier.View'), (N'Procurement Manager', N'Supplier.Manage'),
    (N'Procurement Manager', N'PO.View'), (N'Procurement Manager', N'PO.Manage'),
    (N'Procurement Manager', N'Receipt.View'), (N'Procurement Manager', N'Inventory.View'),
    (N'Procurement Manager', N'Invoice.View'), (N'Procurement Manager', N'Report.View'),
    (N'Procurement Manager', N'Attachment.View'), (N'Procurement Manager', N'Attachment.Add');

-- L3: Warehouse Manager (Dept Manager)
INSERT INTO @Matrix (RoleName, PermissionName) VALUES
    (N'Warehouse Manager', N'Users.View'), (N'Warehouse Manager', N'Organization.View'),
    (N'Warehouse Manager', N'Budget.View'), (N'Warehouse Manager', N'Request.View'), (N'Warehouse Manager', N'Request.Create'),
    (N'Warehouse Manager', N'Approval.View'), (N'Warehouse Manager', N'Approval.Decide'),
    (N'Warehouse Manager', N'Supplier.View'), (N'Warehouse Manager', N'PO.View'),
    (N'Warehouse Manager', N'Receipt.View'), (N'Warehouse Manager', N'Receipt.Record'),
    (N'Warehouse Manager', N'Inventory.View'), (N'Warehouse Manager', N'Inventory.Manage'),
    (N'Warehouse Manager', N'Report.View'), (N'Warehouse Manager', N'Attachment.View'), (N'Warehouse Manager', N'Attachment.Add');

-- L3: IT Manager (Dept Manager)
INSERT INTO @Matrix (RoleName, PermissionName) VALUES
    (N'IT Manager', N'Users.View'), (N'IT Manager', N'Organization.View'),
    (N'IT Manager', N'Budget.View'), (N'IT Manager', N'Request.View'), (N'IT Manager', N'Request.Create'),
    (N'IT Manager', N'Approval.View'), (N'IT Manager', N'Approval.Decide'),
    (N'IT Manager', N'Inventory.View'), (N'IT Manager', N'Attachment.View'), (N'IT Manager', N'Attachment.Add');

-- L4: Accountant
INSERT INTO @Matrix (RoleName, PermissionName) VALUES
    (N'Accountant', N'Budget.View'), (N'Accountant', N'PO.View'), (N'Accountant', N'Receipt.View'),
    (N'Accountant', N'Invoice.View'), (N'Accountant', N'Invoice.Manage'),
    (N'Accountant', N'Payment.View'), (N'Accountant', N'Payment.Record'),
    (N'Accountant', N'Cash.View'), (N'Accountant', N'Cash.Manage'),
    (N'Accountant', N'Ledger.View'), (N'Accountant', N'Ledger.Manage'), (N'Accountant', N'Ledger.Post'),
    (N'Accountant', N'Report.View'), (N'Accountant', N'Report.Export'),
    (N'Accountant', N'Attachment.View'), (N'Accountant', N'Attachment.Add');

-- L4: Procurement Officer
INSERT INTO @Matrix (RoleName, PermissionName) VALUES
    (N'Procurement Officer', N'Budget.View'), (N'Procurement Officer', N'Request.View'), (N'Procurement Officer', N'Request.Create'),
    (N'Procurement Officer', N'Supplier.View'), (N'Procurement Officer', N'Supplier.Manage'),
    (N'Procurement Officer', N'PO.View'), (N'Procurement Officer', N'PO.Manage'),
    (N'Procurement Officer', N'Receipt.View'), (N'Procurement Officer', N'Inventory.View'),
    (N'Procurement Officer', N'Invoice.View'), (N'Procurement Officer', N'Invoice.Manage'),
    (N'Procurement Officer', N'Attachment.View'), (N'Procurement Officer', N'Attachment.Add'),
    (N'Procurement Officer', N'CREATE_PURCHASE_REQUEST');

-- L4: Warehouse Officer
INSERT INTO @Matrix (RoleName, PermissionName) VALUES
    (N'Warehouse Officer', N'PO.View'), (N'Warehouse Officer', N'Receipt.View'), (N'Warehouse Officer', N'Receipt.Record'),
    (N'Warehouse Officer', N'Inventory.View'), (N'Warehouse Officer', N'Inventory.Manage'),
    (N'Warehouse Officer', N'Attachment.View'), (N'Warehouse Officer', N'Attachment.Add');

-- L4: Auditor (read-only)
INSERT INTO @Matrix (RoleName, PermissionName) VALUES
    (N'Auditor', N'Budget.View'), (N'Auditor', N'Request.View'), (N'Auditor', N'Approval.View'),
    (N'Auditor', N'Supplier.View'), (N'Auditor', N'PO.View'), (N'Auditor', N'Receipt.View'),
    (N'Auditor', N'Inventory.View'), (N'Auditor', N'Invoice.View'), (N'Auditor', N'Payment.View'),
    (N'Auditor', N'Cash.View'), (N'Auditor', N'Ledger.View'), (N'Auditor', N'Report.View'),
    (N'Auditor', N'Report.Export'), (N'Auditor', N'Attachment.View'),
    (N'Auditor', N'Audit.View'), (N'Auditor', N'AI.View');

-- L5: Employee / Requester
INSERT INTO @Matrix (RoleName, PermissionName) VALUES
    (N'Employee', N'Budget.View'), (N'Employee', N'Request.View'), (N'Employee', N'Request.Create'),
    (N'Employee', N'Inventory.View'), (N'Employee', N'Attachment.View'), (N'Employee', N'Attachment.Add'),
    (N'Employee', N'CREATE_PURCHASE_REQUEST');

INSERT INTO dbo.RolePermissions (RoleID, PermissionID)
SELECT r.RoleID, p.PermissionID
FROM @Matrix m
JOIN dbo.Roles r ON r.CompanyID = 1 AND r.RoleName = m.RoleName
JOIN dbo.Permissions p ON p.PermissionName = m.PermissionName
WHERE NOT EXISTS (
    SELECT 1 FROM dbo.RolePermissions rp
    WHERE rp.RoleID = r.RoleID AND rp.PermissionID = p.PermissionID
);
GO

-- ---------- 6. HIERARCHICAL USERS SEED & ManagerUserID ----------
-- Placeholder dev hash '$2y$10$abcdef...' works in Development when Auth:DevSeedPassword is set.
DECLARE @CompanyId INT = 1;
DECLARE @BranchId INT = 1;
DECLARE @DevHash NVARCHAR(255) = N'$2y$10$abcdef0123456789abcdef0123456789abcdef0123456789abcd';

DECLARE @DeptExec INT = (SELECT TOP 1 DepartmentID FROM dbo.Departments WHERE CompanyID = @CompanyId AND DepartmentName = N'Executive Office');
DECLARE @DeptFin  INT = (SELECT TOP 1 DepartmentID FROM dbo.Departments WHERE CompanyID = @CompanyId AND DepartmentName = N'Finance Department');
DECLARE @DeptProc INT = (SELECT TOP 1 DepartmentID FROM dbo.Departments WHERE CompanyID = @CompanyId AND DepartmentName = N'Procurement Department');
DECLARE @DeptWh   INT = (SELECT TOP 1 DepartmentID FROM dbo.Departments WHERE CompanyID = @CompanyId AND DepartmentName = N'Warehouse');
DECLARE @DeptIt   INT = (SELECT TOP 1 DepartmentID FROM dbo.Departments WHERE CompanyID = @CompanyId AND DepartmentName = N'IT & Ops');

-- Upsert users for each L0-L5 role (preserving UserID 1 & 2)
DECLARE @Users TABLE (
    FirstName NVARCHAR(50),
    LastName NVARCHAR(50),
    Email NVARCHAR(150),
    DeptId INT,
    RoleName NVARCHAR(100)
);

INSERT INTO @Users (FirstName, LastName, Email, DeptId, RoleName) VALUES
    (N'Tarek',   N'Hassan',   N'platform.admin@advancedtech.com', @DeptIt,   N'Platform Administrator'),
    (N'Karim',   N'Mansour',  N'ceo@advancedtech.com',            @DeptExec, N'CEO'),
    (N'Nadia',   N'Fawzy',    N'cfo@advancedtech.com',            @DeptFin,  N'CFO'),
    (N'Hossam',  N'Nabil',    N'ops.director@advancedtech.com',   @DeptExec, N'Operations Director'),
    (N'Salma',   N'Ibrahim',  N'audit.manager@advancedtech.com',  @DeptExec, N'Internal Audit Manager'),
    (N'Khaled',  N'Adel',     N'finance.manager@advancedtech.com',@DeptFin,  N'Finance Manager'),
    (N'Mona',    N'Samir',    N'proc.manager@advancedtech.com',   @DeptProc, N'Procurement Manager'),
    (N'Youssef', N'Gamal',    N'wh.manager@advancedtech.com',     @DeptWh,   N'Warehouse Manager'),
    (N'Omar',    N'Saeed',    N'it.manager@advancedtech.com',     @DeptIt,   N'IT Manager'),
    (N'Dina',    N'Emad',     N'accountant@advancedtech.com',     @DeptFin,  N'Accountant'),
    (N'Mostafa', N'Kamel',    N'wh.officer@advancedtech.com',     @DeptWh,   N'Warehouse Officer'),
    (N'Laila',   N'Shaker',   N'auditor@advancedtech.com',        @DeptExec, N'Auditor'),
    (N'Ziad',    N'Tamer',    N'employee@advancedtech.com',       @DeptIt,   N'Employee');

INSERT INTO dbo.Users (CompanyID, BranchID, DepartmentID, FirstName, LastName, Email, PasswordHash, IsActive)
SELECT @CompanyId, @BranchId, u.DeptId, u.FirstName, u.LastName, u.Email, @DevHash, 1
FROM @Users u
WHERE NOT EXISTS (SELECT 1 FROM dbo.Users existing WHERE existing.Email = u.Email);

-- Assign roles to newly seeded users
INSERT INTO dbo.UserRoles (UserID, RoleID)
SELECT usr.UserID, r.RoleID
FROM @Users seed
JOIN dbo.Users usr ON usr.Email = seed.Email
JOIN dbo.Roles r ON r.CompanyID = @CompanyId AND r.RoleName = seed.RoleName
WHERE NOT EXISTS (
    SELECT 1 FROM dbo.UserRoles ur WHERE ur.UserID = usr.UserID AND ur.RoleID = r.RoleID
);

-- Wire ManagerUserID reporting lines according to the L0-L5 hierarchy
DECLARE @CeoId       INT = (SELECT TOP 1 UserID FROM dbo.Users WHERE Email = N'ceo@advancedtech.com');
DECLARE @CfoId       INT = (SELECT TOP 1 UserID FROM dbo.Users WHERE Email = N'cfo@advancedtech.com');
DECLARE @OpsDirId    INT = (SELECT TOP 1 UserID FROM dbo.Users WHERE Email = N'ops.director@advancedtech.com');
DECLARE @AuditMgrId  INT = (SELECT TOP 1 UserID FROM dbo.Users WHERE Email = N'audit.manager@advancedtech.com');
DECLARE @FinMgrId    INT = (SELECT TOP 1 UserID FROM dbo.Users WHERE Email = N'finance.manager@advancedtech.com');
DECLARE @ProcMgrId   INT = (SELECT TOP 1 UserID FROM dbo.Users WHERE Email = N'proc.manager@advancedtech.com');
DECLARE @WhMgrId     INT = (SELECT TOP 1 UserID FROM dbo.Users WHERE Email = N'wh.manager@advancedtech.com');
DECLARE @ItMgrId     INT = (SELECT TOP 1 UserID FROM dbo.Users WHERE Email = N'it.manager@advancedtech.com');

-- L0 (Platform Admin / System Admin) & L1 (CEO) -> NULL (outside chain / top of chain)
UPDATE dbo.Users SET ManagerUserID = NULL
WHERE Email IN (N'platform.admin@advancedtech.com', N'ceo@advancedtech.com');

-- Existing User 1 (Ahmed Mohamed, System Administrator) -> NULL (outside approval chain)
UPDATE dbo.Users SET ManagerUserID = NULL, DepartmentID = @DeptIt
WHERE Email = N'ahmed.mohamed@advancedtech.com';

-- L2 -> CEO
UPDATE dbo.Users SET ManagerUserID = @CeoId
WHERE Email IN (N'cfo@advancedtech.com', N'ops.director@advancedtech.com', N'audit.manager@advancedtech.com');

-- L3 -> L2
UPDATE dbo.Users SET ManagerUserID = @CfoId WHERE Email = N'finance.manager@advancedtech.com';
UPDATE dbo.Users SET ManagerUserID = @OpsDirId WHERE Email IN (N'proc.manager@advancedtech.com', N'wh.manager@advancedtech.com', N'it.manager@advancedtech.com');

-- L4 -> L3
UPDATE dbo.Users SET ManagerUserID = @FinMgrId WHERE Email = N'accountant@advancedtech.com';
UPDATE dbo.Users SET ManagerUserID = @ProcMgrId WHERE Email IN (N'sara.ali@advancedtech.com');
UPDATE dbo.Users SET ManagerUserID = @WhMgrId WHERE Email = N'wh.officer@advancedtech.com';
UPDATE dbo.Users SET ManagerUserID = @AuditMgrId WHERE Email = N'auditor@advancedtech.com';

-- L5 -> their Department Manager (IT Manager for IT & Ops)
UPDATE dbo.Users SET ManagerUserID = @ItMgrId WHERE Email = N'employee@advancedtech.com';
GO
