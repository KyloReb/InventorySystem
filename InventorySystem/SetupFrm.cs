using System;
using System.Drawing;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using InventorySystem.Services;
using Microsoft.Data.SqlClient;

namespace InventorySystem
{
    internal sealed class SetupFrm : Form
    {
        private readonly TextBox userBox = new TextBox();
        private readonly TextBox passwordBox = new TextBox();
        private readonly TextBox emailBox = new TextBox();
        private readonly ComboBox questionCombo = new ComboBox();
        private readonly TextBox answerBox = new TextBox();
        private readonly TextBox smtpBox = new TextBox();

        public SetupFrm()
        {
            Text = "First-time setup";
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            AutoScroll = true;
            BackColor = Color.White;
            Font = new Font("Segoe UI", 9F);
            ClientSize = new Size(460, 390);

            var intro = new Label
            {
                Text = "The database will be created automatically.\nSet up the administrator account and password recovery.",
                Location = new Point(20, 14),
                Size = new Size(420, 40),
                ForeColor = Color.FromArgb(51, 65, 85)
            };

            AddField("Administrator username", userBox, 60, false);
            AddField("Password", passwordBox, 114, true);
            AddField("Email for password reset (optional)", emailBox, 168, false);

            var questionLabel = new Label { Text = "Security question", Location = new Point(20, 222), AutoSize = true };
            questionCombo.Location = new Point(20, 242);
            questionCombo.Size = new Size(420, 26);
            questionCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            questionCombo.Items.AddRange(AppSettings.SecurityQuestions);
            if (questionCombo.Items.Count > 0)
            {
                questionCombo.SelectedIndex = 0;
            }

            AddField("Security answer", answerBox, 274, false);
            AddField("SMTP password for OTP email (optional)", smtpBox, 328, true);

            var finish = new AntdUI.Button
            {
                Text = "Finish setup",
                Location = new Point(310, 360),
                Size = new Size(130, 30)
            };
            finish.Click += Finish_Click;

            Controls.Add(intro);
            Controls.Add(questionLabel);
            Controls.Add(questionCombo);
            Controls.Add(finish);
        }

        private void AddField(string caption, TextBox box, int top, bool password)
        {
            var label = new Label { Text = caption, Location = new Point(20, top - 6), AutoSize = true };
            box.Location = new Point(20, top + 16);
            box.Size = new Size(420, 26);
            box.UseSystemPasswordChar = password;
            Controls.Add(label);
            Controls.Add(box);
        }

        private void Finish_Click(object sender, EventArgs e)
        {
            string username = userBox.Text.Trim();
            string password = passwordBox.Text;
            string answer = answerBox.Text.Trim();
            string question = questionCombo.SelectedItem == null ? string.Empty : questionCombo.SelectedItem.ToString();

            if (username.Length == 0 || password.Length == 0 || answer.Length == 0 || question.Length == 0)
            {
                MessageBox.Show(this, "Enter a username, password, security question, and answer.", "Setup", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            try
            {
                EnsureDatabase();
                RunScript("01_schema.sql");
                RunScript("03_add_audit_columns.sql");
                RunScript("04_password_recovery.sql");

                CryptoService.CreateHash(answer, out string answerHash, out string answerSalt);
                CreateAdmin(username, password, emailBox.Text.Trim(), question, answerHash, answerSalt);

                if (smtpBox.Text.Length > 0)
                {
                    AppSettings.SaveSmtpPassword(smtpBox.Text);
                }

                WriteConfig();
                DialogResult = DialogResult.OK;
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this,
                    "Setup could not be completed.\n\n" + ex.Message + "\n\nCheck that SQL Server LocalDB is installed and try again.",
                    "Setup failed",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }

        private static SqlConnectionStringBuilder Builder(string database)
        {
            return new SqlConnectionStringBuilder(AppSettings.ConnectionString) { InitialCatalog = database };
        }

        private static void EnsureDatabase()
        {
            string name = Builder(string.Empty).InitialCatalog;
            if (string.IsNullOrWhiteSpace(name))
            {
                name = "InventoryManagement";
            }

            if (name.IndexOfAny(new[] { ']', '[', ';', '\'' }) >= 0)
            {
                throw new InvalidOperationException("The configured database name is invalid.");
            }

            using (var connection = new SqlConnection(Builder("master").ConnectionString))
            {
                connection.Open();
                using (var command = new SqlCommand($"IF DB_ID('{name}') IS NULL CREATE DATABASE [{name}]", connection))
                {
                    command.CommandTimeout = AppSettings.GetInt("CommandTimeoutSeconds", 30);
                    command.ExecuteNonQuery();
                }
            }
        }

        private static void RunScript(string fileName)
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

        private static void CreateAdmin(string username, string password, string email, string question, string answerHash, string answerSalt)
        {
            using (var connection = new SqlConnection(AppSettings.ConnectionString))
            {
                connection.Open();
                using (var command = new SqlCommand(
                    "IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE Username = @u) " +
                    "INSERT INTO dbo.Users (Username, Password, Role, Email, SecurityQuestion, SecurityAnswerHash, SecurityAnswerSalt) " +
                    "VALUES (@u, @p, 'Administrator', @e, @q, @h, @s)",
                    connection))
                {
                    command.CommandTimeout = AppSettings.GetInt("CommandTimeoutSeconds", 30);
                    command.Parameters.AddWithValue("@u", username);
                    command.Parameters.AddWithValue("@p", password);
                    command.Parameters.AddWithValue("@e", string.IsNullOrEmpty(email) ? DBNull.Value : (object)email);
                    command.Parameters.AddWithValue("@q", question);
                    command.Parameters.AddWithValue("@h", answerHash);
                    command.Parameters.AddWithValue("@s", answerSalt);
                    command.ExecuteNonQuery();
                }
            }
        }

        private static void WriteConfig()
        {
            string connection = AppSettings.ConnectionString
                .Replace("\\", "\\\\")
                .Replace("\"", "\\\"");

            string json = "{\n" +
                          "  \"ConnectionStrings\": {\n" +
                          "    \"InventoryManagementConnection\": \"" + connection + "\"\n" +
                          "  },\n" +
                          "  \"AppSettings\": { \"IsConfigured\": true }\n" +
                          "}\n";

            AppSettings.WriteUserConfig(json);
        }
    }
}
