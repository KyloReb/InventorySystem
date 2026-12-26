using System;
using System.IO;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;

namespace InventorySystem.Services
{
    internal static class MigrationService
    {
        public static void EnsureSchema()
        {
            if (!ColumnExists("dbo.Users", "Email") || !ObjectExists("dbo.PasswordResets"))
            {
                RunScript("04_password_recovery.sql");
            }

            if (!ColumnExists("dbo.Users", "SecurityAnswerAttempts") ||
                !ColumnExists("dbo.Users", "SecurityAnswerLockedUntil"))
            {
                RunScript("05_recovery_hardening.sql");
            }

            if (!ColumnExists("dbo.PasswordResets", "ConsumedAt") ||
                !ObjectExists("dbo.UX_PasswordResets_OneActivePerUser", "IX"))
            {
                RunScript("06_otp_hardening.sql");
            }
        }

        public static void RunScript(string fileName)
        {
            string path = Path.Combine(AppContext.BaseDirectory, "database", fileName);
            if (!File.Exists(path))
            {
                throw new FileNotFoundException("Database script not found: " + fileName, path);
            }

            string script = File.ReadAllText(path);
            string[] batches = Regex.Split(script, @"(?im)^\s*GO\s*$", RegexOptions.None, TimeSpan.FromSeconds(5));

            using (var connection = new SqlConnection(AppSettings.ConnectionString))
            {
                connection.Open();
                foreach (string batch in batches)
                {
                    if (string.IsNullOrWhiteSpace(batch))
                    {
                        continue;
                    }

                    using (var command = new SqlCommand(batch, connection))
                    {
                        command.CommandTimeout = AppSettings.GetInt("CommandTimeoutSeconds", 30);
                        command.ExecuteNonQuery();
                    }
                }
            }
        }

        private static bool ColumnExists(string table, string column)
        {
            using (var connection = new SqlConnection(AppSettings.ConnectionString))
            {
                connection.Open();
                using (var command = new SqlCommand("SELECT COL_LENGTH(@t, @c)", connection))
                {
                    command.Parameters.AddWithValue("@t", table);
                    command.Parameters.AddWithValue("@c", column);
                    return command.ExecuteScalar() != DBNull.Value;
                }
            }
        }

        private static bool ObjectExists(string objectName, string type = "U")
        {
            using (var connection = new SqlConnection(AppSettings.ConnectionString))
            {
                connection.Open();
                string sql = type == "IX"
                    ? "SELECT 1 FROM sys.indexes WHERE name = @o AND object_id = OBJECT_ID('dbo.PasswordResets')"
                    : "SELECT OBJECT_ID(@o, @t)";
                using (var command = new SqlCommand(sql, connection))
                {
                    command.Parameters.AddWithValue("@o", objectName);
                    command.Parameters.AddWithValue("@t", type);
                    return command.ExecuteScalar() != DBNull.Value;
                }
            }
        }
    }
}
