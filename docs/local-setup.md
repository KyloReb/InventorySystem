# Local setup

The solution targets .NET 8 (WinForms) and expects a local SQL Server instance.

## Database connection

- Server / database: `DESKTOP-TK48S3J` / `InventoryManagement`
- Authentication: Windows Integrated Security (`Integrated Security=True`)
- Configured in `InventorySystem/appsettings.json`, with a fallback in `InventorySystem/LoginFrm.cs`.
- The app calls `DatabaseService.TestConnection()` on startup; a failure shows a connection warning.

## Recreating the database

From the repository root:

```powershell
sqlcmd -S DESKTOP-TK48S3J -E -C -i database\01_schema.sql
```

Then copy `database\02_seed.local.sql.example` to `database\02_seed.local.sql`, fill in the
placeholders, and run:

```powershell
sqlcmd -S DESKTOP-TK48S3J -E -C -i database\02_seed.local.sql
```

`02_seed.local.sql` is git-ignored because it contains plaintext credentials. Keep a private
backup of that file; without it the accounts can still be read from the live database:

```sql
SELECT Username, Password, Role FROM dbo.Users;
```

Passwords are currently stored in plaintext. Do not change them as part of local maintenance;
hashing is a separate, explicitly approved task.

## Application roles

- `Administrator` (and `Admin`): full edit/save/delete access.
- `User`, `Manager`, `Guest`: read-only. Guest login bypasses the database entirely.

Role checks live in `InventorySystem/ViewFrm.cs` (`CheckUserPermissions`) and
`InventorySystem/Services/DataGridViewEditService.cs` (`EnableEditMode`).
