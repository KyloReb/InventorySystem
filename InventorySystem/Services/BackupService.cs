using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using Microsoft.Data.SqlClient;

namespace InventorySystem.Services
{
    internal sealed class BackupService
    {
        public string Backup(string folder)
        {
            Directory.CreateDirectory(folder);
            var builder = new SqlConnectionStringBuilder(AppSettings.ConnectionString);
            string database = builder.InitialCatalog.Replace("]", "]]");
            builder.InitialCatalog = "master";

            string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
            string backupFile = Path.Combine(Path.GetTempPath(), "Inventory_" + stamp + ".bak");
            string zipFile = Path.Combine(folder, "Inventory_" + stamp + ".zip");

            try
            {
                using (var connection = new SqlConnection(builder.ConnectionString))
                {
                    connection.Open();
                    using (var command = new SqlCommand(
                        "BACKUP DATABASE [" + database + "] TO DISK = @path WITH INIT", connection))
                    {
                        command.CommandTimeout = AppSettings.GetInt("CommandTimeoutSeconds", 30);
                        command.Parameters.AddWithValue("@path", backupFile);
                        command.ExecuteNonQuery();
                    }
                }

                if (File.Exists(zipFile))
                {
                    File.Delete(zipFile);
                }

                using (var archive = ZipFile.Open(zipFile, ZipArchiveMode.Create))
                {
                    archive.CreateEntryFromFile(backupFile, Path.GetFileName(backupFile));
                }

                return zipFile;
            }
            finally
            {
                if (File.Exists(backupFile))
                {
                    File.Delete(backupFile);
                }
            }
        }

        public void Restore(string archivePath)
        {
            string backupFile = Path.Combine(Path.GetTempPath(), "InventoryRestore.bak");
            if (File.Exists(backupFile))
            {
                File.Delete(backupFile);
            }

            if (string.Equals(Path.GetExtension(archivePath), ".zip", StringComparison.OrdinalIgnoreCase))
            {
                using (var archive = ZipFile.OpenRead(archivePath))
                {
                    ZipArchiveEntry entry = archive.Entries.FirstOrDefault(item =>
                        item.FullName.EndsWith(".bak", StringComparison.OrdinalIgnoreCase));
                    if (entry == null)
                    {
                        throw new InvalidOperationException("The zip does not contain a .bak backup.");
                    }

                    entry.ExtractToFile(backupFile, true);
                }
            }
            else
            {
                File.Copy(archivePath, backupFile, true);
            }

            SqlConnection.ClearAllPools();
            var builder = new SqlConnectionStringBuilder(AppSettings.ConnectionString);
            string database = builder.InitialCatalog.Replace("]", "]]");
            builder.InitialCatalog = "master";

            try
            {
                using (var connection = new SqlConnection(builder.ConnectionString))
                {
                    connection.Open();
                    Execute(connection, "ALTER DATABASE [" + database + "] SET SINGLE_USER WITH ROLLBACK IMMEDIATE");
                    using (var command = new SqlCommand(
                        "RESTORE DATABASE [" + database + "] FROM DISK = @path WITH REPLACE", connection))
                    {
                        command.CommandTimeout = AppSettings.GetInt("CommandTimeoutSeconds", 120);
                        command.Parameters.AddWithValue("@path", backupFile);
                        command.ExecuteNonQuery();
                    }

                    Execute(connection, "ALTER DATABASE [" + database + "] SET MULTI_USER");
                }
            }
            finally
            {
                if (File.Exists(backupFile))
                {
                    File.Delete(backupFile);
                }
            }
        }

        private static void Execute(SqlConnection connection, string sql)
        {
            using (var command = new SqlCommand(sql, connection))
            {
                command.CommandTimeout = AppSettings.GetInt("CommandTimeoutSeconds", 120);
                command.ExecuteNonQuery();
            }
        }
    }
}
