using System;
using System.Windows.Forms;
using InventorySystem.Services;

namespace InventorySystem
{
    internal static class Program
    {
        /// <summary>
        /// The main entry point for the application.
        /// </summary>
        [STAThread]
        static void Main()
        {
            ApplicationConfiguration.Initialize();
            if (AppSettings.IsFirstRun)
            {
                using (var setup = new SetupFrm())
                {
                    if (setup.ShowDialog() != DialogResult.OK)
                    {
                        return;
                    }
                }
            }

            try
            {
                MigrationService.EnsureSchema();
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Database schema upgrade failed. Check the SQL Server connection and permissions, then restart the application.\n\n" + ex.Message,
                    "Database Upgrade Failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            Application.Run(new InventoryAppContext());
        }
    }

    internal sealed class InventoryAppContext : ApplicationContext
    {
        private Form _current;

        public InventoryAppContext()
        {
            ShowLogin();
        }

        private void ShowLogin()
        {
            LoginFrm loginForm = new LoginFrm();
            loginForm.LoginSucceeded += ShowMain;
            SwitchTo(loginForm);
        }

        private void ShowMain()
        {
            ViewFrm viewForm = new ViewFrm();
            viewForm.LogoutRequested += ShowLogin;
            SwitchTo(viewForm);
        }

        private void SwitchTo(Form next)
        {
            Form previous = _current;
            _current = next;
            MainForm = next;
            next.Show();
            previous?.Close();
        }
    }
}
