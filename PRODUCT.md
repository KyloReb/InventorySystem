# Product

<!-- impeccable:product-schema 1 -->

## Platform

web

## Users

Two confirmed audiences in one workflow: administrators (Administrator/Admin roles) who add, edit, and delete inventory records, and read-only users (Guest and other roles) who browse, search, and export inventory data. They work at a Windows desktop in an office/warehouse setting, checking stock and keeping two inventory tables accurate.

## Product Purpose

A single Windows desktop application for viewing and maintaining supplies and assets stored in a local SQL Server database. Success means a user can find the right item quickly, understand its current state at a glance, and — when authorized — change it without mistakes.

## Positioning

One focused desktop tool for two inventory tables (SuppliesInventory and AssetsInventory) with role-based edit permissions, local SQL Server integration, and action logging. It is deliberately a small internal operations app rather than a general-purpose inventory platform.

## Operating Context

Windows desktop app (.NET 8 Windows Forms) using Windows integrated authentication against SQL Server `DESKTOP-TK48S3J`, database `InventoryManagement`. Users switch between Supplies and Assets tables, search the grid, switch to edit mode when authorized, and print or export to Excel, CSV, PDF, or images. A Guest login bypasses the database. Status information is shown in a status strip with a progress bar.

## Capabilities and Constraints

- .NET 8 WinForms, single project; build with `dotnet build InventorySystem/InventorySystem.csproj -c Debug` and keep zero warnings.
- Tables: Users (UserId, Username, Password, Role), SuppliesInventory (PK ItemCode), AssetsInventory (PK AssetCode).
- Roles: Administrator/Admin can edit; Guest and all other roles are read-only. Edit actions are gated by both role and edit mode.
- Search, print/export, and logging are existing capabilities that must keep working.
- Passwords are currently plaintext in the database; do not change them or expose them. Hashing is a separate, explicitly approved task.
- Keep edits file-scoped; Roslynator and SonarAnalyzer are enabled.
- Actual runtime is Windows desktop WinForms, not a browser. The `web` platform value is the nearest available schema value; apply design guidance as desktop-app conventions, and note that Impeccable's automatic detector and live mode are web-only and do not apply here.

## Brand Commitments

Application name: "Inventory Management System". Established terminology: Supplies, Assets, Edit Mode, Guest. Voice is plain, functional, and task-oriented; no marketing tone.

## Evidence on Hand

`AGENTS.md` (authoritative project notes), `README.md`, `InventorySystem/appsettings.json`, `database/01_schema.sql`, and the WinForms sources `ViewFrm.cs`/`ViewFrm.Designer.cs` and `LoginFrm.cs`. No screenshots, brand assets, or user research are present.

## Product Principles

- **Find first.** Finding the right record quickly outranks visual flourish.
- **Permissions should be visible.** Users can tell at a glance what they may change.
- **Accuracy over cleverness.** Familiar desktop patterns and explicit feedback beat novel interactions.
- **Respect local operations.** Preserve the SQL Server setup, role model, and zero-warning build.
- **Keep it small.** Solve the two-table inventory job well instead of expanding scope.

## Accessibility & Inclusion

Not formally specified. Assume keyboard-driven desktop use; controls should remain reachable by keyboard and use clear, unambiguous labels.
