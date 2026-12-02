USE nuvanta;
GO

IF OBJECT_ID(N'dbo.RefreshTokens', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.RefreshTokens (
        RefreshTokenID INT IDENTITY(1,1) NOT NULL,
        UserID INT NOT NULL,
        TokenHash NVARCHAR(128) NOT NULL,
        ExpiresAtUtc DATETIME2(3) NOT NULL,
        CreatedAtUtc DATETIME2(3) NOT NULL CONSTRAINT DF_RefreshTokens_CreatedAtUtc DEFAULT (SYSUTCDATETIME()),
        RevokedAtUtc DATETIME2(3) NULL,
        ReplacedByTokenHash NVARCHAR(128) NULL,
        DeviceInfo NVARCHAR(255) NULL,
        CONSTRAINT PK_RefreshTokens PRIMARY KEY (RefreshTokenID),
        CONSTRAINT UQ_RefreshTokens_TokenHash UNIQUE (TokenHash),
        CONSTRAINT FK_RefreshTokens_UserID FOREIGN KEY (UserID) REFERENCES dbo.Users(UserID) ON DELETE CASCADE
    );
    CREATE INDEX IX_RefreshTokens_UserID ON dbo.RefreshTokens(UserID);
END;
GO

IF OBJECT_ID(N'dbo.PasswordResetTokens', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.PasswordResetTokens (
        PasswordResetTokenID INT IDENTITY(1,1) NOT NULL,
        UserID INT NOT NULL,
        TokenHash NVARCHAR(128) NOT NULL,
        ExpiresAtUtc DATETIME2(3) NOT NULL,
        CreatedAtUtc DATETIME2(3) NOT NULL CONSTRAINT DF_PasswordResetTokens_CreatedAtUtc DEFAULT (SYSUTCDATETIME()),
        UsedAtUtc DATETIME2(3) NULL,
        CONSTRAINT PK_PasswordResetTokens PRIMARY KEY (PasswordResetTokenID),
        CONSTRAINT UQ_PasswordResetTokens_TokenHash UNIQUE (TokenHash),
        CONSTRAINT FK_PasswordResetTokens_UserID FOREIGN KEY (UserID) REFERENCES dbo.Users(UserID) ON DELETE CASCADE
    );
    CREATE INDEX IX_PasswordResetTokens_UserID ON dbo.PasswordResetTokens(UserID);
END;
GO
