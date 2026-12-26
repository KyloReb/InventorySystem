# Deployment (single offline laptop)

## What the client needs
- Windows 10/11 x64. No .NET installation is required (the app is self-contained).
- SQL Server Express LocalDB — installed once during setup (requires local admin rights).
- No database knowledge: the app creates its database, tables, and admin account on first launch.

## Installing on a user's device (single-file installer)
1. Download `InventorySystem-Setup-<version>.exe` from GitHub Releases (or from whoever distributes it).
2. **Unsigned installer:** Windows SmartScreen may show "Windows protected your PC" — click **More info → Run anyway**.
3. Approve the UAC prompt (needed to install SQL Server LocalDB), choose options, and click **Install**.
4. On the final screen, click **Finish** to install LocalDB if needed and finish setup; the app opens automatically.
5. First launch: create the administrator username, password, security question + answer, and (for in-app password recovery) an email plus SMTP host/from. See **Passwords and recovery** below.

**Upgrades:** run the newer installer over the old one. Saved settings (`%APPDATA%\InventorySystem`) and the LocalDB database are preserved, and missing schema migrations are applied automatically at launch.

**Uninstall:** Settings → Apps → **Inventory Management System** → Uninstall. By default your data and settings are kept; if you selected "Also remove saved settings and the local database", you'll be asked to confirm deletion of `%APPDATA%\InventorySystem` and the `MSSQLLocalDB` instance.

## Building the package
Run `scripts\publish.ps1` (publishes the self-contained app + bootstrapper into `publish\ClientPackage`). Place the Microsoft `SqlLocalDB.msi` beside `setup.exe` (the release workflow downloads the pinned 53 MB MSI automatically). With Inno Setup 6 installed and the MSI present, `scripts\publish.ps1` also compiles `deploy\installer\InventorySystem.iss` into `dist\InventorySystem-Setup-<version>.exe`.
Pushing a `v*` tag runs `.github/workflows/release.yml` to build the installer and publish a GitHub Release with checksums.

## Manual client steps (without the single-file installer)
1. Run `setup.exe` and approve the Windows UAC prompt.
2. Open the **Inventory Management System** shortcut (if you left "Launch app when finished" checked, it opens automatically).
3. On first launch, enter an administrator username, password, and security question + answer. To enable in-app password recovery, also enter an email, SMTP host, SMTP from address, and (if required by your mail server) SMTP password. Click **Finish setup**.
4. Use the app normally. Recovery is OTP-first: a verified emailed code is required before the security question is shown and a new password can be set. If email/SMTP are skipped, use `setup.exe --reset-password` to recover.

## What setup does
- Installs/starts LocalDB if needed.
- Copies the app to `%LOCALAPPDATA%\InventorySystem`.
- Writes `%APPDATA%\InventorySystem\appsettings.json` pointing at `(localdb)\MSSQLLocalDB`.
- Creates a desktop shortcut and launches the app.

## First-run setup
Creates the `InventoryManagement` database, runs `database\01_schema.sql` and
`database\03_add_audit_columns.sql`, applies the recovery migrations, and creates the first Administrator account.
On every launch, the app checks for and applies any missing recovery migrations
(`database\04_password_recovery.sql`, `database\05_recovery_hardening.sql`, and `database\06_otp_hardening.sql`) on existing installations.

## Backups
Menu → Backup creates a dated `.zip` in Documents\InventorySystemBackups.
Menu → Restore creates a backup of the current database first, then restores the selected file.
**Backup files contain the Users table, and passwords are currently plaintext. Store backups securely.**

## Passwords and recovery
- On first launch the client chooses the admin password — there is no default password to change.
- Menu → Change Password lets the admin replace it after entering the current password.
- Login → Forgot password uses OTP-first recovery: request an emailed one-time code (valid 5 minutes, resend after 3 minutes), verify it, then confirm your security question/answer and set a new password.
- Email and SMTP host/from are required for in-app recovery. If they are skipped, OTP cannot be delivered; use `setup.exe --reset-password` instead.
- The SMTP password is encrypted with Windows DPAPI under the current Windows account. If the account changes, re-enter it during first-run setup (or delete `%APPDATA%\InventorySystem\smtp.dat`).
- If all recovery options are lost, run `setup.exe --reset-password`: after UAC, enter the admin username and a new password. This changes only the password — no data is reset.

## Important notes
- Setup and the app must run under the same Windows account (LocalDB is per-user).
- Reinstalling does not overwrite the user config in `%APPDATA%\InventorySystem`.
- Keep `database\02_seed.local.sql` out of any client package — it contains local passwords.
- Licensing: AntdUI is Apache-2.0. EPPlus 5.2 is free for non-commercial use only. iText 8 is AGPL/commercial. This deployment is for personal/non-commercial use; review licenses before any commercial distribution.
