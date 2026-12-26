using System;
using System.Data;
using System.Net.Mail;
using System.Security.Cryptography;
using Microsoft.Data.SqlClient;

#pragma warning disable S2068 // The Users.Password column is part of the existing schema.
#pragma warning disable S5332 // SSL is configured by the deployment, not hardcoded.
namespace InventorySystem.Services
{
    internal sealed class RecoveryService
    {
        private const int MaxAnswerAttempts = 5;
        private const int AnswerLockoutMinutes = 15;
        private const int MaxFailedOtpAttemptsPerWindow = 15;
        private static readonly string DummyHash;
        private static readonly string DummySalt;

        static RecoveryService()
        {
            CryptoService.CreateHash("000000", out DummyHash, out DummySalt);
        }

        public int? SendOtp(string username)
        {
            if (!AppSettings.SmtpConfigured)
            {
                _ = CryptoService.Verify("000000", DummyHash, DummySalt);
                return null;
            }

            string email = GetEmail(username);
            if (string.IsNullOrEmpty(email))
            {
                // Do not reveal whether the account exists or has an email on file.
                _ = CryptoService.Verify("000000", DummyHash, DummySalt);
                return null;
            }

            string code = RandomNumberGenerator.GetInt32(100000, 1000000).ToString();
            CryptoService.CreateHash(code, out string hash, out string salt);
            DateTime now = DateTime.Now;
            int otpId;

            using (var connection = new SqlConnection(AppSettings.ConnectionString))
            {
                connection.Open();
                using (var transaction = connection.BeginTransaction(IsolationLevel.Serializable))
                {
                    using (var check = new SqlCommand(
                        "SELECT TOP 1 CreatedAt FROM dbo.PasswordResets WITH (UPDLOCK, HOLDLOCK) " +
                        "WHERE Username = @u ORDER BY Id DESC", connection, transaction))
                    {
                        check.Parameters.AddWithValue("@u", username);
                        object last = check.ExecuteScalar();
                        if (last != null && last != DBNull.Value)
                        {
                            TimeSpan remaining = Convert.ToDateTime(last)
                                .AddSeconds(AppSettings.OtpResendSeconds) - now;
                            if (remaining > TimeSpan.Zero)
                            {
                                // Uniform response to the UI; the server-side cooldown remains enforced.
                                return null;
                            }
                        }
                    }

                    using (var failed = new SqlCommand(
                        "SELECT COUNT(*) FROM dbo.PasswordResets WITH (UPDLOCK, HOLDLOCK) " +
                        "WHERE Username = @u AND Attempts > 0 AND CreatedAt >= DATEADD(minute, -@window, @now)",
                        connection, transaction))
                    {
                        failed.Parameters.AddWithValue("@u", username);
                        failed.Parameters.AddWithValue("@window", AppSettings.OtpValidMinutes);
                        failed.Parameters.AddWithValue("@now", now);
                        if (Convert.ToInt32(failed.ExecuteScalar()) >= MaxFailedOtpAttemptsPerWindow)
                        {
                            return null;
                        }
                    }

                    using (var invalidate = new SqlCommand(
                        "UPDATE dbo.PasswordResets SET Used = 1 WHERE Username = @u AND Used = 0",
                        connection, transaction))
                    {
                        invalidate.Parameters.AddWithValue("@u", username);
                        invalidate.ExecuteNonQuery();
                    }

                    using (var command = new SqlCommand(
                        "INSERT INTO dbo.PasswordResets (Username, OtpHash, Salt, ExpiresAt, CreatedAt, Attempts, Used) " +
                        "VALUES (@u, @h, @s, @e, @c, 0, 0); SELECT SCOPE_IDENTITY();", connection, transaction))
                    {
                        command.Parameters.AddWithValue("@u", username);
                        command.Parameters.AddWithValue("@h", hash);
                        command.Parameters.AddWithValue("@s", salt);
                        command.Parameters.AddWithValue("@e", now.AddMinutes(AppSettings.OtpValidMinutes));
                        command.Parameters.AddWithValue("@c", now);
                        otpId = Convert.ToInt32(command.ExecuteScalar());
                    }

                    transaction.Commit();
                }
            }

            try
            {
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

                return otpId;
            }
            catch (Exception ex)
            {
                // Neutralize the code in place so CreatedAt still backs the resend throttle.
                try
                {
                    using (var connection = new SqlConnection(AppSettings.ConnectionString))
                    {
                        connection.Open();
                        using (var command = new SqlCommand(
                            "UPDATE dbo.PasswordResets SET Used = 1, OtpHash = NULL, Salt = NULL " +
                            "WHERE Id = @id AND Used = 0", connection))
                        {
                            command.Parameters.AddWithValue("@id", otpId);
                            command.ExecuteNonQuery();
                        }
                    }
                }
                catch (Exception cleanupEx)
                {
                    System.Diagnostics.Trace.TraceError("OTP cleanup failed for id {0}: {1}", otpId, cleanupEx.Message);
                }

                System.Diagnostics.Trace.TraceError("OTP mail delivery failed: {0}", ex.Message);
                return null;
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

        public int? VerifyOtp(string username, string code, int otpId)
        {
            DateTime now = DateTime.Now;
            using (var connection = new SqlConnection(AppSettings.ConnectionString))
            {
                connection.Open();
                using (var transaction = connection.BeginTransaction(IsolationLevel.Serializable))
                {
                    string hash;
                    string salt;
                    DateTime expires;
                    int attempts;

                    using (var command = new SqlCommand(
                        "SELECT OtpHash, Salt, ExpiresAt, Attempts FROM dbo.PasswordResets WITH (UPDLOCK, HOLDLOCK) " +
                        "WHERE Id = @id AND Username = @u AND Used = 0", connection, transaction))
                    {
                        command.Parameters.AddWithValue("@id", otpId);
                        command.Parameters.AddWithValue("@u", username);
                        using (SqlDataReader reader = command.ExecuteReader())
                        {
                            if (!reader.Read())
                            {
                                return null;
                            }

                            hash = reader.IsDBNull(0) ? string.Empty : reader.GetString(0);
                            salt = reader.IsDBNull(1) ? string.Empty : reader.GetString(1);
                            expires = reader.GetDateTime(2);
                            attempts = reader.GetInt32(3);
                        }
                    }

                    bool valid = expires >= now && attempts < 5 && CryptoService.Verify(code, hash, salt);
                    if (!valid)
                    {
                        using (var update = new SqlCommand(
                            "UPDATE dbo.PasswordResets SET Attempts = Attempts + 1 WHERE Id = @id", connection, transaction))
                        {
                            update.Parameters.AddWithValue("@id", otpId);
                            update.ExecuteNonQuery();
                        }

                        transaction.Commit();
                        return null;
                    }

                    using (var claim = new SqlCommand(
                        "UPDATE dbo.PasswordResets SET Used = 1 " +
                        "WHERE Id = @id AND Used = 0 AND Attempts < 5 AND ExpiresAt >= @now", connection, transaction))
                    {
                        claim.Parameters.AddWithValue("@id", otpId);
                        claim.Parameters.AddWithValue("@now", now);
                        int claimed = claim.ExecuteNonQuery();
                        transaction.Commit();
                        return claimed == 1 ? (int?)otpId : null;
                    }
                }
            }
        }

        public bool VerifyAnswer(string username, string answer)
        {
            DateTime now = DateTime.Now;
            using (var connection = new SqlConnection(AppSettings.ConnectionString))
            {
                connection.Open();
                using (var transaction = connection.BeginTransaction(IsolationLevel.Serializable))
                {
                    string hash;
                    string salt;
                    int attempts;
                    DateTime? lockedUntil;

                    using (var command = new SqlCommand(
                        "SELECT SecurityAnswerHash, SecurityAnswerSalt, SecurityAnswerAttempts, SecurityAnswerLockedUntil " +
                        "FROM dbo.Users WITH (UPDLOCK, HOLDLOCK) WHERE Username = @u", connection, transaction))
                    {
                        command.Parameters.AddWithValue("@u", username);
                        using (SqlDataReader reader = command.ExecuteReader())
                        {
                            if (!reader.Read())
                            {
                                _ = CryptoService.Verify(answer, DummyHash, DummySalt);
                                return false;
                            }

                            hash = reader.IsDBNull(0) ? string.Empty : reader.GetString(0);
                            salt = reader.IsDBNull(1) ? string.Empty : reader.GetString(1);
                            attempts = reader.GetInt32(2);
                            lockedUntil = reader.IsDBNull(3) ? (DateTime?)null : reader.GetDateTime(3);
                        }
                    }

                    if (lockedUntil.HasValue && lockedUntil.Value > now)
                    {
                        transaction.Commit();
                        _ = CryptoService.Verify(answer, DummyHash, DummySalt);
                        return false;
                    }

                    if (string.IsNullOrWhiteSpace(hash) || string.IsNullOrWhiteSpace(salt))
                    {
                        transaction.Commit();
                        _ = CryptoService.Verify(answer, DummyHash, DummySalt);
                        return false;
                    }

                    if (attempts >= MaxAnswerAttempts)
                    {
                        attempts = 0;
                    }

                    bool valid = CryptoService.Verify(answer, hash, salt);
                    int nextAttempts = valid ? 0 : attempts + 1;
                    DateTime? nextLock = !valid && nextAttempts >= MaxAnswerAttempts
                        ? now.AddMinutes(AnswerLockoutMinutes)
                        : (DateTime?)null;

                    using (var update = new SqlCommand(
                        "UPDATE dbo.Users SET SecurityAnswerAttempts = @a, SecurityAnswerLockedUntil = @l WHERE Username = @u",
                        connection, transaction))
                    {
                        update.Parameters.AddWithValue("@a", nextAttempts);
                        update.Parameters.AddWithValue("@l", (object)nextLock ?? DBNull.Value);
                        update.Parameters.AddWithValue("@u", username);
                        update.ExecuteNonQuery();
                    }

                    transaction.Commit();
                    return valid;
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

        public static bool SetPassword(string username, string password, int? otpId)
        {
            if (otpId.HasValue && AppSettings.SmtpConfigured)
            {
                DateTime now = DateTime.Now;
                using (var connection = new SqlConnection(AppSettings.ConnectionString))
                {
                    connection.Open();
                    using (var transaction = connection.BeginTransaction(IsolationLevel.Serializable))
                    {
                        using (var check = new SqlCommand(
                            "SELECT Username FROM dbo.PasswordResets WITH (UPDLOCK, HOLDLOCK) " +
                            "WHERE Id = @id AND Used = 1 AND ConsumedAt IS NULL AND ExpiresAt >= @now",
                            connection, transaction))
                        {
                            check.Parameters.AddWithValue("@id", otpId.Value);
                            check.Parameters.AddWithValue("@now", now);
                            object owner = check.ExecuteScalar();
                            if (owner == null ||
                                !string.Equals(owner.ToString(), username, StringComparison.OrdinalIgnoreCase))
                            {
                                return false;
                            }
                        }

                        using (var update = new SqlCommand(
                            "UPDATE dbo.Users SET Password = @p WHERE Username = @u", connection, transaction))
                        {
                            update.Parameters.AddWithValue("@p", password);
                            update.Parameters.AddWithValue("@u", username);
                            if (update.ExecuteNonQuery() != 1)
                            {
                                return false;
                            }
                        }

                        using (var consume = new SqlCommand(
                            "UPDATE dbo.PasswordResets SET ConsumedAt = @now " +
                            "WHERE Id = @id AND Used = 1 AND ConsumedAt IS NULL", connection, transaction))
                        {
                            consume.Parameters.AddWithValue("@now", now);
                            consume.Parameters.AddWithValue("@id", otpId.Value);
                            if (consume.ExecuteNonQuery() != 1)
                            {
                                return false;
                            }
                        }

                        transaction.Commit();
                        return true;
                    }
                }
            }

            if (AppSettings.SmtpConfigured)
            {
                return false;
            }

            // Answer-only fallback when email recovery is not configured.
            using (var connection = new SqlConnection(AppSettings.ConnectionString))
            {
                connection.Open();
                using (var command = new SqlCommand(
                    "UPDATE dbo.Users WITH (UPDLOCK, HOLDLOCK) SET Password = @p WHERE Username = @u", connection))
                {
                    command.Parameters.AddWithValue("@p", password);
                    command.Parameters.AddWithValue("@u", username);
                    return command.ExecuteNonQuery() == 1;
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
