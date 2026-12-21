using System;
using System.Data;
using System.Net.Mail;
using System.Security.Cryptography;
using InventorySystem.Services;
using Microsoft.Data.SqlClient;

#pragma warning disable S2068 // The Users.Password column is part of the existing schema.
#pragma warning disable S5332 // SSL is configured by the deployment, not hardcoded.
namespace InventorySystem.Services
{
    internal sealed class RecoveryService
    {
        public bool HasEmail(string username)
        {
            using (var connection = new SqlConnection(AppSettings.ConnectionString))
            {
                connection.Open();
                using (var command = new SqlCommand(
                    "SELECT Email FROM dbo.Users WHERE Username = @u", connection))
                {
                    command.Parameters.AddWithValue("@u", username);
                    object value = command.ExecuteScalar();
                    return value != null && value != DBNull.Value && !string.IsNullOrWhiteSpace(value.ToString());
                }
            }
        }

        public void SendOtp(string username)
        {
            string email = GetEmail(username);
            if (string.IsNullOrEmpty(email))
            {
                throw new InvalidOperationException("No email is set for this account.");
            }

            string code = RandomNumberGenerator.GetInt32(100000, 1000000).ToString();
            CryptoService.CreateHash(code, out string hash, out string salt);

            using (var connection = new SqlConnection(AppSettings.ConnectionString))
            {
                connection.Open();
                using (var command = new SqlCommand(
                    "INSERT INTO dbo.PasswordResets (Username, OtpHash, Salt, ExpiresAt, CreatedAt, Attempts, Used) " +
                    "VALUES (@u, @h, @s, @e, @c, 0, 0)", connection))
                {
                    command.Parameters.AddWithValue("@u", username);
                    command.Parameters.AddWithValue("@h", hash);
                    command.Parameters.AddWithValue("@s", salt);
                    command.Parameters.AddWithValue("@e", DateTime.Now.AddMinutes(AppSettings.OtpValidMinutes));
                    command.Parameters.AddWithValue("@c", DateTime.Now);
                    command.ExecuteNonQuery();
                }
            }

            using (var message = new MailMessage(AppSettings.Smtp("From"), email))
            {
                message.Subject = "Inventory System password reset";
                message.Body = "Your password reset code is " + code + ". It expires in " + AppSettings.OtpValidMinutes + " minutes.";
                using (var client = new SmtpClient(AppSettings.Smtp("Host"), AppSettings.SmtpInt("Port", 587)))
                {
                    client.EnableSsl = AppSettings.SmtpSsl;
                    string smtpUser = AppSettings.Smtp("User");
                    string smtpPassword = AppSettings.SmtpPassword;
                    if (!string.IsNullOrEmpty(smtpUser) && !string.IsNullOrEmpty(smtpPassword))
                    {
                        client.Credentials = new System.Net.NetworkCredential(smtpUser, smtpPassword);
                    }

                    client.Send(message);
                }
            }
        }

        public TimeSpan ResendRemaining(string username)
        {
            using (var connection = new SqlConnection(AppSettings.ConnectionString))
            {
                connection.Open();
                using (var command = new SqlCommand(
                    "SELECT TOP 1 CreatedAt FROM dbo.PasswordResets WHERE Username = @u ORDER BY Id DESC", connection))
                {
                    command.Parameters.AddWithValue("@u", username);
                    object value = command.ExecuteScalar();
                    if (value == null || value == DBNull.Value)
                    {
                        return TimeSpan.Zero;
                    }

                    DateTime created = Convert.ToDateTime(value);
                    TimeSpan remaining = created.AddSeconds(AppSettings.OtpResendSeconds) - DateTime.Now;
                    return remaining > TimeSpan.Zero ? remaining : TimeSpan.Zero;
                }
            }
        }

        public bool VerifyOtp(string username, string code)
        {
            using (var connection = new SqlConnection(AppSettings.ConnectionString))
            {
                connection.Open();
                using (var command = new SqlCommand(
                    "SELECT TOP 1 Id, OtpHash, Salt, ExpiresAt, Attempts FROM dbo.PasswordResets " +
                    "WHERE Username = @u AND Used = 0 ORDER BY Id DESC", connection))
                {
                    command.Parameters.AddWithValue("@u", username);
                    using (SqlDataReader reader = command.ExecuteReader())
                    {
                        if (!reader.Read())
                        {
                            return false;
                        }

                        int id = reader.GetInt32(0);
                        string hash = reader.IsDBNull(1) ? string.Empty : reader.GetString(1);
                        string salt = reader.IsDBNull(2) ? string.Empty : reader.GetString(2);
                        DateTime expires = reader.GetDateTime(3);
                        int attempts = reader.GetInt32(4);
                        bool valid = CryptoService.Verify(code, hash, salt);

                        reader.Close();
                        if (expires < DateTime.Now || attempts >= 5 || !valid)
                        {
                            using (var update = new SqlCommand(
                                "UPDATE dbo.PasswordResets SET Attempts = Attempts + 1 WHERE Id = @id", connection))
                            {
                                update.Parameters.AddWithValue("@id", id);
                                update.ExecuteNonQuery();
                            }

                            return false;
                        }

                        using (var update = new SqlCommand("UPDATE dbo.PasswordResets SET Used = 1 WHERE Id = @id", connection))
                        {
                            update.Parameters.AddWithValue("@id", id);
                            update.ExecuteNonQuery();
                        }

                        return true;
                    }
                }
            }
        }

        public bool VerifyAnswer(string username, string answer)
        {
            using (var connection = new SqlConnection(AppSettings.ConnectionString))
            {
                connection.Open();
                using (var command = new SqlCommand(
                    "SELECT SecurityAnswerHash, SecurityAnswerSalt FROM dbo.Users WHERE Username = @u", connection))
                {
                    command.Parameters.AddWithValue("@u", username);
                    using (SqlDataReader reader = command.ExecuteReader())
                    {
                        if (!reader.Read())
                        {
                            return false;
                        }

                        string hash = reader.IsDBNull(0) ? string.Empty : reader.GetString(0);
                        string salt = reader.IsDBNull(1) ? string.Empty : reader.GetString(1);
                        return CryptoService.Verify(answer, hash, salt);
                    }
                }
            }
        }

        public string GetQuestion(string username)
        {
            using (var connection = new SqlConnection(AppSettings.ConnectionString))
            {
                connection.Open();
                using (var command = new SqlCommand("SELECT SecurityQuestion FROM dbo.Users WHERE Username = @u", connection))
                {
                    command.Parameters.AddWithValue("@u", username);
                    object value = command.ExecuteScalar();
                    return value == null || value == DBNull.Value ? string.Empty : value.ToString();
                }
            }
        }

        private static string GetEmail(string username)
        {
            using (var connection = new SqlConnection(AppSettings.ConnectionString))
            {
                connection.Open();
                using (var command = new SqlCommand("SELECT Email FROM dbo.Users WHERE Username = @u", connection))
                {
                    command.Parameters.AddWithValue("@u", username);
                    object value = command.ExecuteScalar();
                    return value == null || value == DBNull.Value ? string.Empty : value.ToString();
                }
            }
        }

        public static void SetPassword(string username, string password)
        {
            using (var connection = new SqlConnection(AppSettings.ConnectionString))
            {
                connection.Open();
                using (var command = new SqlCommand("UPDATE dbo.Users SET Password = @p WHERE Username = @u", connection))
                {
                    command.Parameters.AddWithValue("@p", password);
                    command.Parameters.AddWithValue("@u", username);
                    command.ExecuteNonQuery();
                }
            }
        }

        public static bool ChangePassword(string username, string current, string next)
        {
            using (var connection = new SqlConnection(AppSettings.ConnectionString))
            {
                connection.Open();
                using (var command = new SqlCommand(
                    "UPDATE dbo.Users SET Password = @n WHERE Username = @u AND Password = @c", connection))
                {
                    command.Parameters.AddWithValue("@n", next);
                    command.Parameters.AddWithValue("@u", username);
                    command.Parameters.AddWithValue("@c", current);
                    return command.ExecuteNonQuery() > 0;
                }
            }
        }
    }
}
#pragma warning restore S5332
#pragma warning restore S2068
