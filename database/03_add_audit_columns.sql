USE InventoryManagement;
GO

-- Adds app-managed audit columns to the existing inventory tables.
-- Safe to re-run: each column is added only when it does not exist.
-- Existing rows keep NULL until they are edited; new records get both timestamps.

IF COL_LENGTH('dbo.SuppliesInventory', 'DateAdded') IS NULL
BEGIN
    ALTER TABLE dbo.SuppliesInventory ADD DateAdded datetime2(0) NULL;
END
GO

IF COL_LENGTH('dbo.SuppliesInventory', 'LastEdited') IS NULL
BEGIN
    ALTER TABLE dbo.SuppliesInventory ADD LastEdited datetime2(0) NULL;
END
GO

IF COL_LENGTH('dbo.AssetsInventory', 'DateAdded') IS NULL
BEGIN
    ALTER TABLE dbo.AssetsInventory ADD DateAdded datetime2(0) NULL;
END
GO

IF COL_LENGTH('dbo.AssetsInventory', 'LastEdited') IS NULL
BEGIN
    ALTER TABLE dbo.AssetsInventory ADD LastEdited datetime2(0) NULL;
END
GO
