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
        private readonly TextBox confirmPasswordBox = new TextBox();
        private readonly Button sendButton = new Button();
        private readonly Button verifyOtpButton = new Button();
        private readonly Button verifyAnswerButton = new Button();
        private readonly Button resetButton = new Button();
        private readonly Label questionLabel = new Label();
        private readonly Label timerLabel = new Label();
        private readonly Timer countdown = new Timer { Interval = 1000 };
        private readonly RecoveryService recovery = new RecoveryService();
        private readonly bool answerOnlyMode;
        private bool otpVerified;
        private bool answerVerified;
        private string verifiedUsername;
        private int? issuedOtpId;
        private int? claimedOtpId;
        private DateTime resendDeadline;

        public ForgotPasswordFrm()
        {
            Text = "Forgot password";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            Font = new Font("Segoe UI", 9F);
            ClientSize = new Size(460, 512);
            BackColor = Color.White;

            AddField("Username", userBox, 18);
            AddField("Email one-time code", otpBox, 82);

            sendButton.Text = "Send code";
            sendButton.AccessibleName = "Send code";
            sendButton.Location = new Point(20, 140);
            sendButton.Size = new Size(120, 30);
            sendButton.Click += Send_Click;

            verifyOtpButton.Text = "Verify code";
            verifyOtpButton.AccessibleName = "Verify code";
            verifyOtpButton.Location = new Point(150, 140);
            verifyOtpButton.Size = new Size(120, 30);
            verifyOtpButton.Click += VerifyOtp_Click;

            timerLabel.Location = new Point(282, 148);
            timerLabel.Size = new Size(158, 20);
            timerLabel.ForeColor = Color.FromArgb(109, 119, 139);

            questionLabel.Location = new Point(20, 186);
            questionLabel.Size = new Size(420, 30);
            questionLabel.ForeColor = Color.FromArgb(109, 119, 139);
            questionLabel.Text = "Verify your emailed code to see your security question.";

            AddField("Security answer", answerBox, 226, true);

            verifyAnswerButton.Text = "Verify answer";
            verifyAnswerButton.AccessibleName = "Verify answer";
            verifyAnswerButton.Location = new Point(20, 286);
            verifyAnswerButton.Size = new Size(140, 30);
            verifyAnswerButton.Enabled = false;
            verifyAnswerButton.Click += VerifyAnswer_Click;

            AddField("New password", newPasswordBox, 332, true);
            AddField("Confirm new password", confirmPasswordBox, 396, true);

            resetButton.Text = "Set new password";
            resetButton.AccessibleName = "Set new password";
            resetButton.Location = new Point(20, 460);
            resetButton.Size = new Size(160, 34);
            resetButton.Enabled = false;
            resetButton.Click += Reset_Click;

            var cancelButton = new Button
            {
                Text = "Cancel",
                AccessibleName = "Cancel",
                DialogResult = DialogResult.Cancel,
                Location = new Point(200, 460),
                Size = new Size(110, 34)
            };

            Controls.Add(sendButton);
            Controls.Add(verifyOtpButton);
            Controls.Add(timerLabel);
            Controls.Add(questionLabel);
            Controls.Add(verifyAnswerButton);
            Controls.Add(resetButton);
            Controls.Add(cancelButton);

            AcceptButton = sendButton;
            CancelButton = cancelButton;
            otpBox.TextChanged += (s, e) =>
            {
                if (!otpVerified && otpBox.Text.Length > 0)
                {
                    AcceptButton = verifyOtpButton;
                }
            };

            countdown.Tick += Countdown_Tick;
            FormClosing += (s, e) => countdown.Stop();

            answerOnlyMode = !AppSettings.SmtpConfigured;
            if (answerOnlyMode)
            {
                sendButton.Enabled = false;
                verifyOtpButton.Enabled = false;
                otpBox.Enabled = false;
                timerLabel.Visible = false;
                verifyAnswerButton.Enabled = true;
                questionLabel.Text = "Enter your username, then answer your security question.";
                AcceptButton = verifyAnswerButton;
                userBox.Leave += UserBox_Leave;
            }
        }

        private void UserBox_Leave(object sender, EventArgs e)
        {
            if (!answerOnlyMode)
            {
                return;
            }

            string username = userBox.Text.Trim();
            if (username.Length == 0)
            {
                return;
            }

            try
            {
                string question = recovery.GetQuestion(username);
                questionLabel.ForeColor = Color.FromArgb(51, 65, 85);
                questionLabel.Text = "Security question: " +
                    (string.IsNullOrEmpty(question) ? "(no security question on file)" : question);
            }
            catch (Exception)
            {
                questionLabel.Text = "Enter your username, then answer your security question.";
            }
        }

        private void AddField(string caption, TextBox box, int top, bool password = false)
        {
            var label = new Label
            {
                Text = caption,
                Location = new Point(20, top),
                AutoSize = true,
                ForeColor = Color.FromArgb(51, 65, 85)
            };
            box.Location = new Point(20, top + 22);
            box.Size = new Size(420, 26);
            box.UseSystemPasswordChar = password;
            box.AccessibleName = caption + " field";
            Controls.Add(label);
            Controls.Add(box);
        }

        private void ClearVerificationState()
        {
            otpVerified = false;
            answerVerified = false;
            verifiedUsername = null;
            issuedOtpId = null;
            claimedOtpId = null;
            userBox.Enabled = true;
            verifyOtpButton.Enabled = !answerOnlyMode;
            verifyAnswerButton.Enabled = answerOnlyMode;
            resetButton.Enabled = false;
            questionLabel.ForeColor = Color.FromArgb(109, 119, 139);
            questionLabel.Text = answerOnlyMode
                ? "Enter your username, then answer your security question."
                : "Verify your emailed code to see your security question.";
            AcceptButton = answerOnlyMode ? verifyAnswerButton : sendButton;
        }

        private void Send_Click(object sender, EventArgs e)
        {
            string username = userBox.Text.Trim();
            if (username.Length == 0)
            {
                MessageBox.Show(this, "Enter your username first.", "Forgot password", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            ClearVerificationState();
            try
            {
                issuedOtpId = recovery.SendOtp(username);
            }
            catch (Exception ex)
            {
                // Keep the response identical for every username and delivery outcome.
                System.Diagnostics.Trace.TraceError("Password reset code request failed: {0}", ex.Message);
            }

            resendDeadline = DateTime.Now.AddSeconds(AppSettings.OtpResendSeconds);
            sendButton.Enabled = false;
            countdown.Start();
            timerLabel.Text = "Resend available in " + AppSettings.OtpResendSeconds + "s";
            MessageBox.Show(this,
                "If the account exists and has an email on file, a code has been sent.",
                "Code sent", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void Countdown_Tick(object sender, EventArgs e)
        {
            TimeSpan remaining = resendDeadline - DateTime.Now;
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
            string username = userBox.Text.Trim();
            int? claimed = null;
            try
            {
                if (issuedOtpId.HasValue)
                {
                    claimed = recovery.VerifyOtp(username, otpBox.Text.Trim(), issuedOtpId.Value);
                }
            }
            catch (Exception)
            {
                MessageBox.Show(this, "Could not verify the code. Please try again later.",
                    "Verify code", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            if (!claimed.HasValue)
            {
                ClearVerificationState();
                MessageBox.Show(this, "The code is invalid, expired, or used.",
                    "Verify code", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string question;
            try
            {
                question = recovery.GetQuestion(username);
            }
            catch (Exception)
            {
                MessageBox.Show(this, "Could not load the security question. Please try again later.",
                    "Verify code", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            otpVerified = true;
            answerVerified = false;
            claimedOtpId = claimed;
            verifiedUsername = username;
            userBox.Enabled = false;
            verifyOtpButton.Enabled = false;
            verifyAnswerButton.Enabled = true;
            resetButton.Enabled = false;
            questionLabel.ForeColor = Color.FromArgb(51, 65, 85);
            questionLabel.Text = "Security question: " +
                (string.IsNullOrEmpty(question) ? "(no security question on file)" : question);
            AcceptButton = verifyAnswerButton;
            MessageBox.Show(this, "Code verified.",
                "Verify code", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void VerifyAnswer_Click(object sender, EventArgs e)
        {
            if (answerOnlyMode)
            {
                string username = userBox.Text.Trim();
                if (username.Length == 0)
                {
                    MessageBox.Show(this, "Enter your username first.", "Verify answer", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                bool isValid;
                try
                {
                    isValid = recovery.VerifyAnswer(username, answerBox.Text.Trim());
                }
                catch (Exception)
                {
                    MessageBox.Show(this, "Could not verify the answer. Please try again later.",
                        "Verify answer", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                answerVerified = isValid;
                verifiedUsername = isValid ? username : null;
                userBox.Enabled = !isValid;
                resetButton.Enabled = isValid;
                if (isValid)
                {
                    AcceptButton = resetButton;
                }

                MessageBox.Show(this, isValid ? "Answer verified." : "That answer is not correct.",
                    "Verify answer", MessageBoxButtons.OK, isValid ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
                return;
            }

            if (!otpVerified || !string.Equals(userBox.Text.Trim(), verifiedUsername, StringComparison.OrdinalIgnoreCase))
            {
                MessageBox.Show(this, "Verify your emailed code first.",
                    "Verify answer", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            try
            {
                answerVerified = recovery.VerifyAnswer(verifiedUsername, answerBox.Text.Trim());
                resetButton.Enabled = otpVerified && answerVerified;
                if (answerVerified)
                {
                    AcceptButton = resetButton;
                }

                MessageBox.Show(this, answerVerified ? "Answer verified." : "That answer is not correct.",
                    "Verify answer", MessageBoxButtons.OK, answerVerified ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
            }
            catch (Exception)
            {
                answerVerified = false;
                resetButton.Enabled = false;
                MessageBox.Show(this, "Could not verify the answer. Please try again later.",
                    "Verify answer", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void Reset_Click(object sender, EventArgs e)
        {
            bool authorized = answerOnlyMode
                ? answerVerified && !string.IsNullOrEmpty(verifiedUsername)
                : otpVerified && answerVerified && claimedOtpId.HasValue && !string.IsNullOrEmpty(verifiedUsername);
            if (!authorized ||
                !string.Equals(userBox.Text.Trim(), verifiedUsername, StringComparison.OrdinalIgnoreCase))
            {
                MessageBox.Show(this, answerOnlyMode
                        ? "Verify your security answer first."
                        : "Verify your code and security answer first.",
                    "Forgot password", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (string.IsNullOrWhiteSpace(newPasswordBox.Text) || newPasswordBox.Text.Length < 6)
            {
                MessageBox.Show(this, "New password must be at least 6 non-whitespace characters.",
                    "Forgot password", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                newPasswordBox.Focus();
                return;
            }

            if (newPasswordBox.Text != confirmPasswordBox.Text)
            {
                MessageBox.Show(this, "New password and confirmation do not match.",
                    "Forgot password", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                confirmPasswordBox.Focus();
                confirmPasswordBox.SelectAll();
                return;
            }

            try
            {
                if (!RecoveryService.SetPassword(verifiedUsername, newPasswordBox.Text, claimedOtpId))
                {
                    MessageBox.Show(this, answerOnlyMode
                            ? "Could not reset the password. Please try again."
                            : "Verification expired. Request a new code and try again.",
                        "Reset failed", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                DialogResult = DialogResult.OK;
                Close();
            }
            catch (Exception)
            {
                MessageBox.Show(this, "Could not reset the password. Please try again later.",
                    "Reset failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
