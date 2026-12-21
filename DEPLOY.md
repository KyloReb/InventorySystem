# Deployment (single offline laptop)

## What the client needs
- Windows 10/11 x64. No .NET installation is required (the app is self-contained).
- SQL Server Express LocalDB — installed once by `setup.exe` (requires local admin rights).
- No database knowledge: the app creates its database, tables, and admin account on first launch.

## Building the package
Run `scripts\publish.ps1`, then publish `deploy\SetupBootstrapper\SetupBootstrapper.csproj` into `publish\Bootstrapper`.
Copy the bootstrapper output into `publish\ClientPackage`, put the published app in `publish\ClientPackage\app`, and place the Microsoft `SqlLocalDB.msi` beside `setup.exe`. The MSI is not bundled here (size/licensing); download it from Microsoft.

## Client steps
1. Run `setup.exe` and approve the Windows UAC prompt.
2. Open the **Inventory Management System** shortcut (if you left "Launch app when finished" checked, it opens automatically).
3. On first launch, enter an administrator username, password, security question + answer, and optionally an email and SMTP password. Click **Finish setup**.
4. Use the app normally. The security question is required; email is optional and enables OTP recovery only when SMTP is configured.

## What setup does
- Installs/starts LocalDB if needed.
- Copies the app to `%LOCALAPPDATA%\InventorySystem`.
- Writes `%APPDATA%\InventorySystem\appsettings.json` pointing at `(localdb)\MSSQLLocalDB`.
- Creates a desktop shortcut and launches the app.

## First-run setup
Creates the `InventoryManagement` database, runs `database\01_schema.sql` and
`database\03_add_audit_columns.sql`, and creates the first Administrator account.

## Backups
Menu → Backup creates a dated `.zip` in Documents\InventorySystemBackups.
Menu → Restore creates a backup of the current database first, then restores the selected file.
**Backup files contain the Users table, and passwords are currently plaintext. Store backups securely.**

## Passwords and recovery
- On first launch the client chooses the admin password — there is no default password to change.
- Menu → Change Password lets the admin replace it after entering the current password.
- Login → Forgot password offers two ways to set a new password: an emailed OTP (valid 5 minutes, resend after 3 minutes) or the security question.
- Email is optional. If the client skips it, OTP is unavailable and the security question still works.
- The SMTP password is encrypted with Windows DPAPI under the current Windows account. If the account changes, re-enter it during first-run setup (or delete `%APPDATA%\InventorySystem\smtp.dat`).
- If all recovery options are lost, run `setup.exe --reset-password`: after UAC, enter the admin username and a new password. This changes only the password — no data is reset.

## Important notes
- Setup and the app must run under the same Windows account (LocalDB is per-user).
- Reinstalling does not overwrite the user config in `%APPDATA%\InventorySystem`.
- Keep `database\02_seed.local.sql` out of any client package — it contains local passwords.
- Licensing: AntdUI is Apache-2.0. EPPlus 5.2 is free for non-commercial use only. iText 8 is AGPL/commercial. This deployment is for personal/non-commercial use; review licenses before any commercial distribution.
