USE InventoryManagement;
GO
SET QUOTED_IDENTIFIER ON;
GO

-- Claim consumption and one-active-code enforcement for password recovery.
-- Safe to re-run.

IF COL_LENGTH('dbo.PasswordResets', 'ConsumedAt') IS NULL
BEGIN
    ALTER TABLE dbo.PasswordResets ADD ConsumedAt datetime2(0) NULL;
END
GO

UPDATE dbo.PasswordResets SET Used = 1
WHERE Used = 0 AND Id NOT IN
(
    SELECT MAX(Id) FROM dbo.PasswordResets WHERE Used = 0 GROUP BY Username
);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'UX_PasswordResets_OneActivePerUser' AND object_id = OBJECT_ID('dbo.PasswordResets'))
BEGIN
    CREATE UNIQUE NONCLUSTERED INDEX UX_PasswordResets_OneActivePerUser
        ON dbo.PasswordResets (Username) WHERE Used = 0;
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_PasswordResets_Username_Used_Id' AND object_id = OBJECT_ID('dbo.PasswordResets'))
BEGIN
    CREATE NONCLUSTERED INDEX IX_PasswordResets_Username_Used_Id
        ON dbo.PasswordResets (Username, Used, Id DESC);
END
GO
