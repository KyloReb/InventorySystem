using System;
using System.Drawing;
using System.Windows.Forms;
using InventorySystem.Services;

namespace InventorySystem
{
    internal sealed class ForgotPasswordFrm : Form
    {
        private readonly TextBox userBox = new TextBox();
        private readonly TextBox otpBox = new TextBox();
        private readonly TextBox answerBox = new TextBox();
        private readonly TextBox newPasswordBox = new TextBox();
        private readonly Button sendButton = new Button();
        private readonly Button verifyOtpButton = new Button();
        private readonly Button verifyAnswerButton = new Button();
        private readonly Label questionLabel = new Label();
        private readonly Label timerLabel = new Label();
        private readonly Timer countdown = new Timer { Interval = 1000 };
        private readonly RecoveryService recovery = new RecoveryService();
        private bool verified;

        public ForgotPasswordFrm()
        {
            Text = "Forgot password";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            Font = new Font("Segoe UI", 9F);
            ClientSize = new Size(460, 360);

            AddField("Username", userBox, 20);
            AddField("Email one-time code", otpBox, 74);

            sendButton.Text = "Send code";
            sendButton.Location = new Point(20, 102);
            sendButton.Size = new Size(120, 28);
            sendButton.Click += Send_Click;

            verifyOtpButton.Text = "Verify code";
            verifyOtpButton.Location = new Point(150, 102);
            verifyOtpButton.Size = new Size(120, 28);
            verifyOtpButton.Click += VerifyOtp_Click;

            timerLabel.Location = new Point(280, 106);
            timerLabel.AutoSize = true;
            timerLabel.ForeColor = Color.FromArgb(109, 119, 139);

            questionLabel.Location = new Point(20, 146);
            questionLabel.Size = new Size(420, 30);
            questionLabel.ForeColor = Color.FromArgb(51, 65, 85);

            AddField("Security answer", answerBox, 182);

            verifyAnswerButton.Text = "Verify answer";
            verifyAnswerButton.Location = new Point(20, 210);
            verifyAnswerButton.Size = new Size(130, 28);
            verifyAnswerButton.Click += VerifyAnswer_Click;

            AddField("New password", newPasswordBox, 248, true);

            var resetButton = new Button
            {
                Text = "Set new password",
                Location = new Point(20, 294),
                Size = new Size(160, 32)
            };
            resetButton.Click += Reset_Click;

            Controls.Add(sendButton);
            Controls.Add(verifyOtpButton);
            Controls.Add(timerLabel);
            Controls.Add(questionLabel);
            Controls.Add(verifyAnswerButton);
            Controls.Add(resetButton);

            countdown.Tick += Countdown_Tick;
            FormClosing += (s, e) => countdown.Stop();
        }

        private void AddField(string caption, TextBox box, int top, bool password = false)
        {
            var label = new Label { Text = caption, Location = new Point(20, top), AutoSize = true };
            box.Location = new Point(20, top + 22);
            box.Size = new Size(420, 26);
            box.UseSystemPasswordChar = password;
            Controls.Add(label);
            Controls.Add(box);
        }

        private void Send_Click(object sender, EventArgs e)
        {
            string username = userBox.Text.Trim();
            if (username.Length == 0)
            {
                MessageBox.Show(this, "Enter your username first.", "Forgot password", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            try
            {
                questionLabel.Text = "Security question: " + recovery.GetQuestion(username);
                recovery.SendOtp(username);
                sendButton.Enabled = false;
                countdown.Start();
                timerLabel.Text = "Resend available in " + AppSettings.OtpResendSeconds + "s";
                MessageBox.Show(this, "A code was sent to the email on file.", "Code sent", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Could not send code", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void Countdown_Tick(object sender, EventArgs e)
        {
            TimeSpan remaining = recovery.ResendRemaining(userBox.Text.Trim());
            if (remaining <= TimeSpan.Zero)
            {
                countdown.Stop();
                sendButton.Enabled = true;
                timerLabel.Text = "You can request another code.";
                return;
            }

            timerLabel.Text = "Resend available in " + ((int)remaining.TotalSeconds) + "s";
        }

        private void VerifyOtp_Click(object sender, EventArgs e)
        {
            verified = recovery.VerifyOtp(userBox.Text.Trim(), otpBox.Text.Trim());
            MessageBox.Show(this, verified ? "Code verified." : "The code is invalid, expired, or used.",
                "Verify code", MessageBoxButtons.OK, verified ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
        }

        private void VerifyAnswer_Click(object sender, EventArgs e)
        {
            verified = recovery.VerifyAnswer(userBox.Text.Trim(), answerBox.Text.Trim());
            MessageBox.Show(this, verified ? "Answer verified." : "That answer is not correct.",
                "Verify answer", MessageBoxButtons.OK, verified ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
        }

        private void Reset_Click(object sender, EventArgs e)
        {
            if (!verified)
            {
                MessageBox.Show(this, "Verify the code or security answer first.", "Forgot password", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (newPasswordBox.Text.Length == 0)
            {
                MessageBox.Show(this, "Enter a new password.", "Forgot password", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            try
            {
                RecoveryService.SetPassword(userBox.Text.Trim(), newPasswordBox.Text);
                DialogResult = DialogResult.OK;
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Reset failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
