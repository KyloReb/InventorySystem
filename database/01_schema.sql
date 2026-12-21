-- Inventory Management System schema (SQL Server)
-- Source of truth: live InventoryManagement database on DESKTOP-TK48S3J
-- Run with: sqlcmd -S <server> -E -C -i database/01_schema.sql

IF DB_ID('InventoryManagement') IS NULL
    CREATE DATABASE InventoryManagement;
GO

USE InventoryManagement;
GO

IF OBJECT_ID('dbo.Users', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.Users
    (
        UserId   int           IDENTITY(1, 1) NOT NULL,
        Username nvarchar(100) NOT NULL,
        Password nvarchar(200) NOT NULL,
        Role     nvarchar(40)  NOT NULL,
        CONSTRAINT PK_Users PRIMARY KEY CLUSTERED (UserId),
        CONSTRAINT UQ_Users_Username UNIQUE (Username)
    );
END
GO

IF OBJECT_ID('dbo.SuppliesInventory', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.SuppliesInventory
    (
        ItemCode    nvarchar(30)  NOT NULL,
        ItemName    nvarchar(100) NULL,
        Description nvarchar(MAX) NULL,
        Quantity    int           NULL,
        Unit        nvarchar(100) NULL,
        Location    nvarchar(100) NULL,
        Remarks     nvarchar(100) NULL,
        DateAdded   datetime2(0) NULL,
        LastEdited  datetime2(0) NULL,
        CONSTRAINT PK_SuppliesInventory PRIMARY KEY CLUSTERED (ItemCode)
    );
END
GO

IF OBJECT_ID('dbo.AssetsInventory', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.AssetsInventory
    (
        AssetCode     nvarchar(100) NOT NULL,
        Classification nvarchar(100) NULL,
        AssetName     nvarchar(100) NULL,
        Description   nvarchar(MAX) NULL,
        Location      nvarchar(MAX) NULL,
        DateTagged    datetime      NULL,
        Tagger        nvarchar(100) NULL,
        DateAdded     datetime2(0) NULL,
        LastEdited    datetime2(0) NULL,
        CONSTRAINT PK_AssetsInventory PRIMARY KEY CLUSTERED (AssetCode)
    );
END
GO
