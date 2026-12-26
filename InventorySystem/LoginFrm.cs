using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Data.SqlClient;
using InventorySystem.Services;

namespace InventorySystem
{
    public partial class LoginFrm : Form
    {
        private DatabaseService _databaseService;
        private LoggingService _loggingService;
        private AuthService _authService;
        private bool isLoading = false;
        private bool forgotDialogOpen = false;

        public static string CurrentUsername { get; private set; }
        public static string CurrentRole { get; private set; }

        public event Action LoginSucceeded;

        public LoginFrm()
        {
            InitializeComponent();
            this.Text = AppSettings.Get("ApplicationName", "Inventory Management System");
            InitializeServices();
            ConfigurePasswordField();
            ConfigureEnterKeyBehavior();
            ConfigureProgressBar();
            lblForgotPassword.TabStop = true;
        }

        private void InitializeServices()
        {
            try
            {
                // Initialize logging service first
                _loggingService = new LoggingService();

                // Initialize database service with connection string from configuration
                string connectionString = AppSettings.ConnectionString;
                _databaseService = new DatabaseService(connectionString, _loggingService);

                // Initialize auth service
                _authService = new AuthService(_databaseService, _loggingService);

                // Test connection on startup
                if (!_databaseService.TestConnection())
                {
                    MessageBox.Show("Database connection failed. Please check configuration.",
                        "Connection Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Service initialization failed: {ex.Message}",
                    "Initialization Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                // Continue without services - will handle errors in login methods
            }
        }

        private void ConfigurePasswordField()
        {
            // Set password character to mask input
            passwordTxtBox.UseSystemPasswordChar = true;
            passwordTxtBox.PasswordChar = '•'; // Bullet character for masking
        }

        private void ConfigureEnterKeyBehavior()
        {
            // Set AcceptButton for form to trigger login when Enter is pressed
            this.AcceptButton = loginBtn;

            // Alternatively, you can handle KeyDown events for specific controls
            userTxtBox.KeyDown += TextBox_KeyDown;
            passwordTxtBox.KeyDown += TextBox_KeyDown;
        }

        private void ConfigureProgressBar()
        {
            // Configure progress bar to be properly sized and centered
            toolStripProgressBar1.Alignment = ToolStripItemAlignment.Right;
            toolStripProgressBar1.Margin = new Padding(50, 3, 50, 3);
            toolStripProgressBar1.Width = 600; // Adjust based on your form size
            toolStripProgressBar1.Visible = false;
        }

        private void TextBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter && !isLoading)
            {
                // Trigger login button click
                loginBtn.PerformClick();
                e.Handled = true;
                e.SuppressKeyPress = true; // Prevent the beep sound
            }
        }

        private async void loginBtn_Click(object sender, EventArgs e)
        {
            if (isLoading) return;

            await PerformLoginAction(async () =>
            {
                ClearErrors();

                string username = userTxtBox.Text.Trim();
                string password = passwordTxtBox.Text;

                if (string.IsNullOrEmpty(username))
                {
                    ShowUsernameError("Username is required");
                    userTxtBox.Focus();
                    return false;
                }

                if (string.IsNullOrEmpty(password))
                {
                    ShowPasswordError("Password is required");
                    passwordTxtBox.Focus();
                    return false;
                }

                try
                {
                    // Use AuthService for authentication
                    if (_authService == null)
                    {
                        MessageBox.Show("Authentication service is not available", "Service Error",
                            MessageBoxButtons.OK, MessageBoxIcon.Error);
                        return false;
                    }

                    // Validate user credentials using AuthService - run on background thread
                    bool isValidUser = await Task.Run(() => _authService.ValidateUserCredentials(username, password));

                    if (isValidUser)
                    {
                        // Get user role using AuthService - run on background thread
                        string userRole = await Task.Run(() => _authService.GetUserRole(username));

                        CurrentUsername = username;
                        CurrentRole = userRole;

                        // Log successful login using AuthService
                        await Task.Run(() => _authService.LogUserLogin(username, userRole));

                        // Simulate loading time
                        await Task.Delay(1000);

                        // Log successful login
                        _loggingService?.LogMessage("AUTH", $"User {username} logged in successfully as {CurrentRole}");

                        LoginSucceeded?.Invoke();
                        return true;
                    }
                    else
                    {
                        ShowPasswordError("Invalid username or password");
                        passwordTxtBox.Focus();
                        passwordTxtBox.SelectAll();
                        return false;
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Error during login: {ex.Message}", "Login Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return false;
                }
            });
        }

        private async void viewerBtn_Click(object sender, EventArgs e)
        {
            if (isLoading) return;

            await PerformLoginAction(async () =>
            {
                CurrentUsername = AppSettings.Get("GuestUsername", "Guest");
                CurrentRole = AppSettings.Get("GuestRole", "Guest");

                // Log guest access using AuthService - run on background thread
                if (_authService != null)
                {
                    await Task.Run(() => _authService.LogUserLogin("Guest", "Guest"));
                }

                LoginSucceeded?.Invoke();
                return true;
            });
        }

        private void lblForgotPassword_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            lblForgotPassword_Click(sender, EventArgs.Empty);
        }

        private void lblForgotPassword_Click(object sender, EventArgs e)
        {
            if (isLoading || forgotDialogOpen) return;

            forgotDialogOpen = true;
            try
            {
                using (var dialog = new ForgotPasswordFrm())
                {
                    dialog.ShowDialog(this);
                }
            }
            finally
            {
                forgotDialogOpen = false;
            }
        }

        private async Task PerformLoginAction(Func<Task<bool>> action)
        {
            if (isLoading) return;

            try
            {
                await SetLoadingStateAsync(true);

                // Show progress bar
                toolStripProgressBar1.Visible = true;
                toolStripProgressBar1.Style = ProgressBarStyle.Marquee;

                bool success = await action();

                if (!success)
                {
                    await SetLoadingStateAsync(false);
                }
                // If successful, the form will be hidden so we don't need to reset loading state
            }
            catch (Exception ex)
            {
                MessageBox.Show($"An error occurred: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                await SetLoadingStateAsync(false);
            }
        }

        private async Task SetLoadingStateAsync(bool loading)
        {
            if (this.InvokeRequired)
            {
                await this.InvokeAsync(() => SetLoadingState(loading));
                return;
            }

            SetLoadingState(loading);
        }

        private void SetLoadingState(bool loading)
        {
            isLoading = loading;

            // Enable/disable controls
            loginBtn.Enabled = !loading;
            viewerBtn.Enabled = !loading;
            userTxtBox.Enabled = !loading;
            passwordTxtBox.Enabled = !loading;
            lblForgotPassword.Enabled = !loading;

            // Show/hide progress bar
            toolStripProgressBar1.Visible = loading;

            // Update button texts to show loading state
            if (loading)
            {
                loginBtn.Text = "Loading...";
                viewerBtn.Text = "Loading...";
            }
            else
            {
                loginBtn.Text = "Login";
                viewerBtn.Text = "Continue as viewer only";
            }

            // Refresh the form to ensure UI updates
            this.Refresh();
        }

        // Helper method for safe Invoke operations
        private async Task InvokeAsync(Action action)
        {
            if (this.InvokeRequired)
            {
                await Task.Run(() => this.Invoke(action));
            }
            else
            {
                action();
            }
        }

        private void ShowUsernameError(string message)
        {
            if (this.InvokeRequired)
            {
                this.Invoke(new Action<string>(ShowUsernameError), message);
                return;
            }

            // Remove existing error label if any
            Control existingError = this.Controls.Find("usernameErrorLabel", true).FirstOrDefault();
            if (existingError != null)
            {
                this.Controls.Remove(existingError);
                existingError.Dispose();
            }

            Label errorLabel = new Label();
            errorLabel.Name = "usernameErrorLabel";
            errorLabel.Text = message;
            errorLabel.ForeColor = Color.Red;
            errorLabel.Location = new Point(userTxtBox.Left, userTxtBox.Bottom + 2);
            errorLabel.Size = new Size(userTxtBox.Width, 20);
            errorLabel.Font = new Font("Microsoft Sans Serif", 8F, FontStyle.Regular);
            this.Controls.Add(errorLabel);
            errorLabel.BringToFront();
        }

        private void ShowPasswordError(string message)
        {
            if (this.InvokeRequired)
            {
                this.Invoke(new Action<string>(ShowPasswordError), message);
                return;
            }

            // Remove existing error label if any
            Control existingError = this.Controls.Find("passwordErrorLabel", true).FirstOrDefault();
            if (existingError != null)
            {
                this.Controls.Remove(existingError);
                existingError.Dispose();
            }

            Label errorLabel = new Label();
            errorLabel.Name = "passwordErrorLabel";
            errorLabel.Text = message;
            errorLabel.ForeColor = Color.Red;
            errorLabel.Location = new Point(passwordTxtBox.Left, passwordTxtBox.Bottom + 2);
            errorLabel.Size = new Size(passwordTxtBox.Width, 20);
            errorLabel.Font = new Font("Microsoft Sans Serif", 8F, FontStyle.Regular);
            this.Controls.Add(errorLabel);
            errorLabel.BringToFront();
        }

        private void ClearErrors()
        {
            if (this.InvokeRequired)
            {
                this.Invoke(new Action(ClearErrors));
                return;
            }

            // Remove username error label if exists
            Control usernameError = this.Controls.Find("usernameErrorLabel", true).FirstOrDefault();
            if (usernameError != null)
            {
                this.Controls.Remove(usernameError);
                usernameError.Dispose();
            }

            // Remove password error label if exists
            Control passwordError = this.Controls.Find("passwordErrorLabel", true).FirstOrDefault();
            if (passwordError != null)
            {
                this.Controls.Remove(passwordError);
                passwordError.Dispose();
            }
        }

        private void userTxtBox_TextChanged(object sender, EventArgs e)
        {
            ClearErrors();
        }

        private void passwordTxtBox_TextChanged(object sender, EventArgs e)
        {
            ClearErrors();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            // Clean up resources
            if (isLoading)
            {
                SetLoadingState(false);
            }

            // Don't dispose services here - they might be needed by other forms
            // Let the application exit handle disposal
            base.OnFormClosing(e);
        }
    }
}
