# Inventory Management System — project notes

.NET 8 Windows Forms app (C#), single project: `InventorySystem/InventorySystem.csproj`.
Build: `dotnet build InventorySystem/InventorySystem.csproj -c Debug` (baseline: 0 errors, 0 warnings).

## Structure

- `Program.cs` — `InventoryAppContext` manages form switching; closing the active window exits the process.
- `LoginFrm.cs` — authentication against the SQL `Users` table; guest login bypasses the DB.
- `ViewFrm.cs` — main UI, search, export, role-based edit permissions. The hidden MenuStrip is replaced by a code-built AntdUI header (Menu → Segmented table switch → Edit → stretchable search), a four-card KPI band, optional grid pager, and an admin-only circular plus button floating at the grid's bottom right. The role hint lives in the window title; the Menu dropdown holds Refresh, Export to Excel, Print, Change Password, Logout, Exit, and Help.
- `Services/AppSettings.cs` — typed access to `appsettings.json`.
- `Services/DatabaseService.cs` — SQL queries, command timeout, table validation.
- `Services/DataLoadingService.cs`, `DataGridViewEditService.cs`, `LoggingService.cs`, `PrintExportService.cs`, `PdfFormatterService.cs`.
- `Services/DashboardService.cs` — computes KPI values from the loaded inventory table.
- `RecordDialogFrm.cs` — admin-only Add dialog; fields are generated from the current table schema, excluding audit columns and Remarks. ItemCode/AssetCode hints appear in-field, Quantity accepts digits only, and Location is multiline. Blanks are stored as NULL; blank keys are auto-generated (`SUP`/`AST` + date + sequence). `DataGridViewEditService` fills blank Remarks with In stock / Out of stock from Quantity on add and on save.
- `Services/BackupService.cs` — zipped `.bak` backup and full restore (auto-backup first); Menu → Backup/Restore, admin-only.
- `SetupFrm.cs` — first-run LocalDB database/schema/admin setup; collects admin username/password, security question + answer (hashed), optional email and SMTP password (DPAPI-encrypted); writes user config to `%APPDATA%`.
- `Services/RecoveryService.cs` and `Services/CryptoService.cs` — OTP email (5-min validity, 3-min resend), hashed security answers, PBKDF2 helper.
- `ForgotPasswordFrm.cs` / `ChangePasswordFrm.cs` — OTP or security-question reset, and admin password change. `setup.exe --reset-password` changes only the password after UAC.
- `appsettings.template.json` — deployment config template using `(localdb)\MSSQLLocalDB` and `IsConfigured: false`.
- `deploy/SetupBootstrapper` — elevated `setup.exe` that installs/starts LocalDB, copies the app, writes user config, and creates a desktop shortcut.
- `scripts/publish.ps1` and `DEPLOY.md` — self-contained publish and client deployment instructions.
- `ViewFrm.cs` also builds a dashboard band (four KPI cards) above the grid.

## Configuration

`InventorySystem/appsettings.json`:
- `ConnectionStrings:InventoryManagementConnection` — SQL Server `DESKTOP-TK48S3J`, database `InventoryManagement`, Windows integrated auth.
- `AppSettings` — `SuppliesTable`, `AssetsTable`, `UsersTable`, `ApplicationName`, `AdminRoles`, `GuestRole`, `GuestUsername`, `CommandTimeoutSeconds`, report/export/date formats, `SearchPlaceholder`, `WelcomeFormat`.
- `LoggingConfiguration` — log folder, prefix, extension, auto-cleanup, retention days.
- `Dashboard` — `LowStockThreshold` (default `10`), used by `DashboardService` for the Supplies low-stock card.
- `Grid` — `PageSize` (default `50`), used by the auto-hiding grid pager.
- `Audit` — column names and `DateTimeFormat` for the read-only `DateAdded`/`LastEdited` grid columns.
- `Smtp` — host/port/SSL/user/from, `OtpValidMinutes` (5), `OtpResendSeconds` (180). SMTP password is DPAPI-encrypted in `%APPDATA%\InventorySystem\smtp.dat` (or `Smtp:Password` in config for deployment). Email/OTP recovery is currently **UI-dormant**: `SetupFrm` and `ForgotPasswordFrm` use security-question-only flows, while the SMTP/OTP backend remains in place for future re-enablement.
- `AppSettings:SecurityQuestions` — fixed list offered during first-run setup.

Prefer adding new configurable values there with a default in `AppSettings.cs`; avoid hardcoded literals.

## Database

Tables: `Users` (UserId, Username, Password, Role), `SuppliesInventory` (PK ItemCode), `AssetsInventory` (PK AssetCode).
Both inventory tables have app-managed `DateAdded` and `LastEdited` columns shown as read-only grid columns.
Schema: `database/01_schema.sql`. Audit-column migration: `database/03_add_audit_columns.sql` (run once on existing databases). Local seed: `database/02_seed.local.sql` (git-ignored).
Roles: `Administrator`/`Admin` can edit; `Guest` and other roles are read-only.
Passwords are currently plaintext in the database. Do not change them during local maintenance; hashing is a separate, explicitly approved task.

## Credentials

Local credentials are only in the database and the git-ignored `database/02_seed.local.sql`. Never commit or paste plaintext passwords into source, docs, or global config.

## Conventions

- Keep edits file-scoped; the local model context is 8192 tokens.
- Roslynator + SonarAnalyzer are enabled via `.editorconfig`; keep the build at zero warnings.
- Verify with a build after code changes.
- UI chrome uses AntdUI 2.5.0 (NuGet); keep the existing logic handlers as the single source of behavior and wire new controls to them. `Panel`/`Label` are ambiguous with `AntdUI` — qualify as `System.Windows.Forms`.
- Global OpenCode reviewer and `/review` are read-only; use them to check diffs before accepting changes.
