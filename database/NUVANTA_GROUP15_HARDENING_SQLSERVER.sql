-- NUVANTA GROUP15: login lockout, one active purchase order per request, system diagnostics permission
-- Idempotent: safe to run more than once. Run after GROUP14.

USE NUVANTA;
GO

-- 1) Login lockout: failed attempts in a row and until when the account is locked.
IF COL_LENGTH(N'dbo.Users', N'FailedLoginCount') IS NULL
    ALTER TABLE dbo.Users ADD FailedLoginCount INT NOT NULL CONSTRAINT DF_Users_FailedLoginCount DEFAULT (0);
GO
IF COL_LENGTH(N'dbo.Users', N'LockoutEndUtc') IS NULL
    ALTER TABLE dbo.Users ADD LockoutEndUtc DATETIME2(3) NULL;
GO

-- 2) At most one active (not cancelled) purchase order per purchase request. The application checks first;
--    this index is what stops two simultaneous requests from both creating one.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_PurchaseOrders_Request_Active' AND object_id = OBJECT_ID(N'dbo.PurchaseOrders'))
    CREATE UNIQUE INDEX UX_PurchaseOrders_Request_Active
        ON dbo.PurchaseOrders (PurchaseRequestID)
        WHERE PurchaseRequestID IS NOT NULL AND Status <> N'Cancelled';
GO

-- 3) Permission for the database diagnostics endpoint (GET /api/v1/health/database): technical administrators only.
IF NOT EXISTS (SELECT 1 FROM dbo.Permissions WHERE PermissionName = N'System.Health')
    INSERT INTO dbo.Permissions (PermissionName, Description)
    VALUES (N'System.Health', N'View system and database diagnostics');
GO
INSERT INTO dbo.RolePermissions (RoleID, PermissionID)
SELECT r.RoleID, p.PermissionID
FROM dbo.Roles r
CROSS JOIN dbo.Permissions p
WHERE r.RoleName IN (N'Platform Administrator', N'System Administrator')
  AND p.PermissionName = N'System.Health'
  AND NOT EXISTS (SELECT 1 FROM dbo.RolePermissions rp WHERE rp.RoleID = r.RoleID AND rp.PermissionID = p.PermissionID);
GO
