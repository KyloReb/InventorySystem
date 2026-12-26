using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Microsoft.Extensions.Configuration;

namespace InventorySystem.Services
{
    internal static class AppSettings
    {
        private static readonly IConfiguration Configuration = BuildConfiguration();

        private static IConfiguration BuildConfiguration()
        {
            var builder = new ConfigurationBuilder()
                .SetBasePath(AppContext.BaseDirectory)
                .AddJsonFile("appsettings.json", optional: false);

            if (File.Exists(UserConfigPath))
            {
                builder.AddJsonFile(UserConfigPath, optional: true);
            }

            return builder.Build();
        }

        public static string UserConfigPath => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "InventorySystem",
            "appsettings.json");

        public static bool IsFirstRun
        {
            get
            {
                string value = Get("IsConfigured", "true");
                return !bool.TryParse(value, out bool configured) || !configured;
            }
        }

        public static void WriteUserConfig(string json)
        {
            string directory = Path.GetDirectoryName(UserConfigPath);
            Directory.CreateDirectory(directory);
            File.WriteAllText(UserConfigPath, json);
        }

        public static string ConnectionString =>
            Configuration.GetConnectionString("InventoryManagementConnection");

        public static string Get(string key, string defaultValue = "")
        {
            string value = Configuration[$"AppSettings:{key}"];
            return string.IsNullOrWhiteSpace(value) ? defaultValue : value;
        }

        public static int GetInt(string key, int defaultValue)
        {
            string value = Get(key);
            return int.TryParse(value, out int result) ? result : defaultValue;
        }

        public static string[] GetArray(string key, string[] defaultValue)
        {
            string[] values = Configuration.GetSection($"AppSettings:{key}")
                .GetChildren()
                .Select(child => child.Value)
                .Where(value => !string.IsNullOrWhiteSpace(value))
                .ToArray();

            return values.Length > 0 ? values : defaultValue;
        }

        public static string ReportTitle(string table) =>
            string.Format(Get("ReportTitleFormat", "{0} Inventory Report"), table);

        public static string Logging(string key) => Configuration[$"LoggingConfiguration:{key}"];

        public static int DashboardLowStockThreshold
        {
            get
            {
                string value = Configuration["Dashboard:LowStockThreshold"];
                return int.TryParse(value, out int result) ? result : 10;
            }
        }

        public static int GridPageSize
        {
            get
            {
                string value = Configuration["Grid:PageSize"];
                return int.TryParse(value, out int result) && result > 0 ? result : 50;
            }
        }

        public static string Audit(string key, string defaultValue = "")
        {
            string value = Configuration[$"Audit:{key}"];
            return string.IsNullOrWhiteSpace(value) ? defaultValue : value;
        }

        public static string AuditDateAddedColumn => Audit("DateAddedColumn", "DateAdded");

        public static string AuditLastEditedColumn => Audit("LastEditedColumn", "LastEdited");

        public static string AuditDateTimeFormat => Audit("DateTimeFormat", "MM/dd/yyyy HH:mm");

        public static string SuppliesCodePrefix => Get("SuppliesCodePrefix", "SUP");

        public static string AssetsCodePrefix => Get("AssetsCodePrefix", "AST");

        public static string QuantityColumn => Get("QuantityColumn", "Quantity");

        public static string RemarksColumn => Get("RemarksColumn", "Remarks");

        public static string LocationColumn => Get("LocationColumn", "Location");

        public static string InStockText => Get("InStockText", "In stock");

        public static string OutOfStockText => Get("OutOfStockText", "Out of stock");

        public static string[] SecurityQuestions => GetArray("SecurityQuestions", new[]
        {
            "What was the name of your first pet?",
            "In which city were you born?",
            "What was your mother's maiden name?"
        });

        public static string Smtp(string key, string defaultValue = "")
        {
            string value = Configuration[$"Smtp:{key}"];
            return string.IsNullOrWhiteSpace(value) ? defaultValue : value;
        }

        public static int SmtpInt(string key, int defaultValue)
        {
            return int.TryParse(Smtp(key), out int result) ? result : defaultValue;
        }

        public static bool SmtpSsl => bool.TryParse(Smtp("UseSsl", "true"), out bool result) && result;

        public static bool SmtpConfigured =>
            !string.IsNullOrWhiteSpace(Smtp("Host")) && !string.IsNullOrWhiteSpace(Smtp("From"));

        public static int OtpValidMinutes => SmtpInt("OtpValidMinutes", 5);

        public static int OtpResendSeconds => SmtpInt("OtpResendSeconds", 180);

        public static string SmtpPasswordFile => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "InventorySystem",
            "smtp.dat");

        public static string SmtpPassword
        {
            get
            {
                if (File.Exists(SmtpPasswordFile))
                {
                    try
                    {
                        byte[] encrypted = Convert.FromBase64String(File.ReadAllText(SmtpPasswordFile));
                        byte[] plain = ProtectedData.Unprotect(encrypted, null, DataProtectionScope.CurrentUser);
                        return System.Text.Encoding.UTF8.GetString(plain);
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Trace.TraceError("Could not read DPAPI SMTP password: {0}", ex.Message);
                    }
                }

                return Smtp("Password");
            }
        }

        public static void SaveSmtpPassword(string password)
        {
            string directory = Path.GetDirectoryName(SmtpPasswordFile);
            Directory.CreateDirectory(directory);
            byte[] plain = System.Text.Encoding.UTF8.GetBytes(password);
            byte[] encrypted = ProtectedData.Protect(plain, null, DataProtectionScope.CurrentUser);
            File.WriteAllText(SmtpPasswordFile, Convert.ToBase64String(encrypted));
        }
    }
}
