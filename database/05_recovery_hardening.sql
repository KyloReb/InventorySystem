USE InventoryManagement;
GO

-- Server-side throttling for security-answer verification.
-- Safe to re-run.

IF COL_LENGTH('dbo.Users', 'SecurityAnswerAttempts') IS NULL
BEGIN
    ALTER TABLE dbo.Users ADD SecurityAnswerAttempts int NOT NULL DEFAULT(0);
END
GO

IF COL_LENGTH('dbo.Users', 'SecurityAnswerLockedUntil') IS NULL
BEGIN
    ALTER TABLE dbo.Users ADD SecurityAnswerLockedUntil datetime2(0) NULL;
END
GO
