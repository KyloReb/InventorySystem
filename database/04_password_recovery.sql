USE InventoryManagement;
GO

-- Password recovery fields and one-time-code storage.
-- Safe to re-run.

IF COL_LENGTH('dbo.Users', 'Email') IS NULL
BEGIN
    ALTER TABLE dbo.Users ADD Email nvarchar(256) NULL;
END
GO

IF COL_LENGTH('dbo.Users', 'SecurityQuestion') IS NULL
BEGIN
    ALTER TABLE dbo.Users ADD SecurityQuestion nvarchar(200) NULL;
END
GO

IF COL_LENGTH('dbo.Users', 'SecurityAnswerHash') IS NULL
BEGIN
    ALTER TABLE dbo.Users ADD SecurityAnswerHash nvarchar(200) NULL;
END
GO

IF COL_LENGTH('dbo.Users', 'SecurityAnswerSalt') IS NULL
BEGIN
    ALTER TABLE dbo.Users ADD SecurityAnswerSalt nvarchar(100) NULL;
END
GO

IF OBJECT_ID('dbo.PasswordResets', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.PasswordResets
    (
        Id           int IDENTITY(1,1) NOT NULL,
        Username     nvarchar(100) NOT NULL,
        OtpHash      nvarchar(200) NULL,
        Salt         nvarchar(100) NULL,
        ExpiresAt    datetime2(0) NOT NULL,
        CreatedAt    datetime2(0) NOT NULL,
        Attempts     int NOT NULL DEFAULT(0),
        Used         bit NOT NULL DEFAULT(0),
        CONSTRAINT PK_PasswordResets PRIMARY KEY CLUSTERED (Id)
    );
END
GO
