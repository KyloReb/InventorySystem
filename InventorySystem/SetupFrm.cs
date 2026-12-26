using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text.Json;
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
        private readonly ComboBox questionCombo = new ComboBox();
        private readonly TextBox answerBox = new TextBox();
        private readonly CheckBox emailCheck = new CheckBox();
        private readonly TextBox emailBox = new TextBox();
        private readonly TextBox hostBox = new TextBox();
        private readonly TextBox fromBox = new TextBox();
        private readonly TextBox smtpBox = new TextBox();
        private readonly AntdUI.Button finish = new AntdUI.Button();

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

            var intro = new Label
            {
                Text = "The database will be created automatically.\nSet up the administrator account and password recovery.",
                Location = new Point(20, 14),
                Size = new Size(420, 40),
                ForeColor = Color.FromArgb(51, 65, 85)
            };

            AddField("Administrator username", userBox, 60, false);
            AddField("Password", passwordBox, 114, true);

            var questionLabel = new Label { Text = "Security question", Location = new Point(20, 168), AutoSize = true };
            questionCombo.Location = new Point(20, 188);
            questionCombo.Size = new Size(420, 26);
            questionCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            questionCombo.Items.AddRange(AppSettings.SecurityQuestions);
            if (questionCombo.Items.Count > 0)
            {
                questionCombo.SelectedIndex = 0;
            }

            AddField("Security answer", answerBox, 232, false);

            emailCheck.Text = "Enable password reset by email (optional)";
            emailCheck.Location = new Point(20, 292);
            emailCheck.Size = new Size(420, 24);
            emailCheck.CheckedChanged += EmailCheck_CheckedChanged;

            AddField("Your email address", emailBox, 330, false, true);
            var emailHint = new Label
            {
                Text = "Ask your email provider or IT admin for the email server details\n(for example, smtp.gmail.com).",
                Location = new Point(20, 380),
                Size = new Size(420, 32),
                ForeColor = Color.FromArgb(109, 119, 139),
                Tag = "email"
            };
            AddField("Email server address", hostBox, 420, false, true);
            AddField("Send reset emails from", fromBox, 474, false, true);
            AddField("Email password (optional)", smtpBox, 528, true, true);

            finish.Text = "Finish setup";
            finish.Size = new Size(130, 30);
            finish.Click += Finish_Click;

            Controls.Add(intro);
            Controls.Add(questionLabel);
            Controls.Add(questionCombo);
            Controls.Add(emailCheck);
            Controls.Add(emailHint);
            Controls.Add(finish);

            EmailCheck_CheckedChanged(this, EventArgs.Empty);
        }

        private void EmailCheck_CheckedChanged(object sender, EventArgs e)
        {
            bool enabled = emailCheck.Checked;
            foreach (Control control in Controls)
            {
                if (Equals(control.Tag, "email"))
                {
                    control.Visible = enabled;
                }
            }

            finish.Location = new Point(310, enabled ? 586 : 332);
            ClientSize = new Size(460, enabled ? 628 : 376);
        }

        private void AddField(string caption, TextBox box, int top, bool password, bool emailField = false)
        {
            var label = new Label
            {
                Text = caption,
                Location = new Point(20, top - 6),
                AutoSize = true,
                Tag = emailField ? "email" : null
            };
            box.Location = new Point(20, top + 16);
            box.Size = new Size(420, 26);
            box.UseSystemPasswordChar = password;
            box.Tag = emailField ? "email" : null;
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

            string email = string.Empty;
            string smtpHost = string.Empty;
            string smtpFrom = string.Empty;
            string smtpPassword = string.Empty;

            if (emailCheck.Checked)
            {
                email = emailBox.Text.Trim();
                smtpHost = hostBox.Text.Trim();
                smtpFrom = fromBox.Text.Trim();
                smtpPassword = smtpBox.Text;

                if (email.Length == 0 || smtpHost.Length == 0)
                {
                    MessageBox.Show(this,
                        "To turn on email password reset, enter your email address and email server details.\nOtherwise untick 'Enable password reset by email'.",
                        "Setup", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                if (smtpFrom.Length == 0)
                {
                    smtpFrom = email;
                }
            }

            try
            {
                EnsureDatabase();
                MigrationService.RunScript("01_schema.sql");
                MigrationService.RunScript("03_add_audit_columns.sql");
                MigrationService.EnsureSchema();

                if (UserCount() > 0)
                {
                    MessageBox.Show(this,
                        "An administrator already exists in this database. First-run setup cannot overwrite it; use Login → Forgot Password or setup.exe --reset-password.",
                        "Setup", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                CryptoService.CreateHash(answer, out string answerHash, out string answerSalt);
                CreateAdmin(username, password, email, question, answerHash, answerSalt);

                if (smtpPassword.Length > 0)
                {
                    AppSettings.SaveSmtpPassword(smtpPassword);
                }

                WriteConfig(smtpHost, smtpFrom);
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

        private static int UserCount()
        {
            using (var connection = new SqlConnection(AppSettings.ConnectionString))
            {
                connection.Open();
                using (var command = new SqlCommand("SELECT COUNT(*) FROM dbo.Users", connection))
                {
                    return Convert.ToInt32(command.ExecuteScalar());
                }
            }
        }

        private static void CreateAdmin(string username, string password, string email, string question, string answerHash, string answerSalt)
        {
            using (var connection = new SqlConnection(AppSettings.ConnectionString))
            {
                connection.Open();
                using (var command = new SqlCommand(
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
                    if (command.ExecuteNonQuery() != 1)
                    {
                        throw new InvalidOperationException("The administrator account already exists; setup did not update it.");
                    }
                }
            }
        }

        private static void WriteConfig(string smtpHost, string smtpFrom)
        {
            var config = new
            {
                ConnectionStrings = new Dictionary<string, string>
                {
                    ["InventoryManagementConnection"] = AppSettings.ConnectionString
                },
                AppSettings = new { IsConfigured = true },
                Smtp = new { Host = smtpHost, From = smtpFrom }
            };

            AppSettings.WriteUserConfig(JsonSerializer.Serialize(config, new JsonSerializerOptions { WriteIndented = true }));
        }
    }
}
