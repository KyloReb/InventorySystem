using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using Microsoft.Data.SqlClient;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        if (Array.Exists(args, arg => string.Equals(arg, "--reset-password", StringComparison.OrdinalIgnoreCase)))
        {
            Application.Run(new ResetPasswordFrm());
            return;
        }

        Application.Run(new InstallerFrm());
    }
}

internal static class Installer
{
    public static void EnsureLocalDb(string root)
    {
        bool installed = Run("sqllocaldb", "info MSSQLLocalDB", false) == 0;
        if (!installed)
        {
            string msi = Path.Combine(root, "SqlLocalDB.msi");
            if (!File.Exists(msi))
            {
                throw new FileNotFoundException("SqlLocalDB.msi must be placed beside setup.exe.", msi);
            }

            int code = Run("msiexec", "/i \"" + msi + "\" IACCEPTSQLLOCALDBLICENSETERMS=YES /qn /norestart", true);
            if (code != 0)
            {
                throw new InvalidOperationException("LocalDB installation failed with exit code " + code + ".");
            }
        }

        Run("sqllocaldb", "create MSSQLLocalDB", false);
        Run("sqllocaldb", "start MSSQLLocalDB", false);
    }

    public static void CopyFolder(string source, string target)
    {
        Directory.CreateDirectory(target);
        foreach (string file in Directory.GetFiles(source))
        {
            File.Copy(file, Path.Combine(target, Path.GetFileName(file)), true);
        }

        foreach (string directory in Directory.GetDirectories(source))
        {
            CopyFolder(directory, Path.Combine(target, Path.GetFileName(directory)));
        }
    }

    public static void WriteConfig(string configDir, string sourceConfig)
    {
        Directory.CreateDirectory(configDir);
        string target = Path.Combine(configDir, "appsettings.json");
        if (!File.Exists(target))
        {
            File.Copy(sourceConfig, target, true);
        }
    }

    public static void CreateShortcut(string target)
    {
        string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        string shortcut = Path.Combine(desktop, "Inventory Management System.lnk");
        Type shellType = Type.GetTypeFromProgID("WScript.Shell");
        object shell = Activator.CreateInstance(shellType);
        object link = shellType.InvokeMember("CreateShortcut",
            System.Reflection.BindingFlags.InvokeMethod, null, shell, new object[] { shortcut });
        link.GetType().InvokeMember("TargetPath", System.Reflection.BindingFlags.SetProperty, null, link, new object[] { target });
        link.GetType().InvokeMember("WorkingDirectory", System.Reflection.BindingFlags.SetProperty, null, link, new object[] { Path.GetDirectoryName(target) });
        link.GetType().InvokeMember("Save", System.Reflection.BindingFlags.InvokeMethod, null, link, null);
    }

    public static int Run(string file, string arguments, bool waitForExit)
    {
        try
        {
            var start = new ProcessStartInfo(file, arguments)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };

            using (Process process = Process.Start(start))
            {
                if (process == null)
                {
                    return -1;
                }

                if (waitForExit)
                {
                    process.WaitForExit();
                    return process.ExitCode;
                }

                process.WaitForExit(10000);
                return process.HasExited && process.ExitCode == 0 ? 0 : -1;
            }
        }
        catch
        {
            return -1;
        }
    }
}

internal sealed class InstallerFrm : Form
{
    private readonly TextBox folderBox = new TextBox();
    private readonly CheckBox shortcutCheck = new CheckBox();
    private readonly CheckBox launchCheck = new CheckBox();
    private readonly Label status = new Label();

    public InstallerFrm()
    {
        Text = "Inventory System Setup";
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        Font = new Font("Segoe UI", 9F);
        ClientSize = new Size(540, 260);

        var intro = new Label
        {
            Text = "Install Inventory Management System on this computer.",
            Location = new Point(20, 16),
            AutoSize = true
        };

        var folderLabel = new Label { Text = "Install folder", Location = new Point(20, 54), AutoSize = true };
        folderBox.Location = new Point(20, 74);
        folderBox.Size = new Size(410, 26);
        folderBox.Text = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "InventorySystem");

        var browse = new Button { Text = "Browse...", Location = new Point(440, 73), Size = new Size(80, 28) };
        browse.Click += Browse_Click;

        shortcutCheck.Text = "Create desktop shortcut";
        shortcutCheck.Checked = true;
        shortcutCheck.Location = new Point(20, 116);
        shortcutCheck.Size = new Size(260, 24);

        launchCheck.Text = "Launch app when finished";
        launchCheck.Checked = true;
        launchCheck.Location = new Point(20, 144);
        launchCheck.Size = new Size(260, 24);

        status.Location = new Point(20, 178);
        status.Size = new Size(500, 30);
        status.ForeColor = Color.FromArgb(109, 119, 139);

        var install = new Button { Text = "Install", Location = new Point(390, 214), Size = new Size(130, 32) };
        install.Click += Install_Click;

        Controls.AddRange(new Control[] { intro, folderLabel, folderBox, browse, shortcutCheck, launchCheck, status, install });
    }

    private void Browse_Click(object sender, EventArgs e)
    {
        using (var dialog = new FolderBrowserDialog { SelectedPath = folderBox.Text })
        {
            if (dialog.ShowDialog(this) == DialogResult.OK)
            {
                folderBox.Text = dialog.SelectedPath;
            }
        }
    }

    private void Install_Click(object sender, EventArgs e)
    {
        try
        {
            status.Text = "Installing...";
            string root = AppContext.BaseDirectory;
            string sourceApp = Path.Combine(root, "app");
            string target = folderBox.Text.Trim();

            if (!Directory.Exists(sourceApp) || !File.Exists(Path.Combine(sourceApp, "InventorySystem.exe")))
            {
                throw new FileNotFoundException("The app folder is missing beside setup.exe.");
            }

            if (target.Length == 0 || target.IndexOfAny(Path.GetInvalidPathChars()) >= 0)
            {
                throw new InvalidOperationException("Enter a valid install folder.");
            }

            Installer.EnsureLocalDb(root);
            Installer.CopyFolder(sourceApp, target);
            Installer.WriteConfig(
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "InventorySystem"),
                Path.Combine(sourceApp, "appsettings.json"));

            if (shortcutCheck.Checked)
            {
                Installer.CreateShortcut(Path.Combine(target, "InventorySystem.exe"));
            }

            if (launchCheck.Checked)
            {
                Process.Start(new ProcessStartInfo(Path.Combine(target, "InventorySystem.exe")) { UseShellExecute = true });
            }

            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception ex)
        {
            status.Text = "Install failed.";
            MessageBox.Show(this, ex.Message, "Setup failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}

internal sealed class ResetPasswordFrm : Form
{
    private readonly TextBox userBox = new TextBox();
    private readonly TextBox passwordBox = new TextBox();

    public ResetPasswordFrm()
    {
        Text = "Reset administrator password";
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        Font = new Font("Segoe UI", 9F);
        ClientSize = new Size(420, 160);

        var intro = new Label
        {
            Text = "This changes only the password. No inventory data is modified.",
            Location = new Point(20, 14),
            AutoSize = true
        };

        var userLabel = new Label { Text = "Administrator username", Location = new Point(20, 48), AutoSize = true };
        userBox.Location = new Point(20, 68);
        userBox.Size = new Size(380, 26);

        var passLabel = new Label { Text = "New password", Location = new Point(20, 100), AutoSize = true };
        passwordBox.Location = new Point(20, 120);
        passwordBox.Size = new Size(380, 26);
        passwordBox.UseSystemPasswordChar = true;

        var save = new Button { Text = "Reset", Location = new Point(270, 122), Size = new Size(130, 30) };
        save.Click += Save_Click;

        Controls.AddRange(new Control[] { intro, userLabel, userBox, passLabel, passwordBox, save });
    }

    private void Save_Click(object sender, EventArgs e)
    {
        string username = userBox.Text.Trim();
        string password = passwordBox.Text;

        if (username.Length == 0 || password.Length == 0)
        {
            MessageBox.Show(this, "Enter a username and a new password.", "Reset password", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        try
        {
            string connection = "Data Source=(localdb)\\MSSQLLocalDB;Initial Catalog=InventoryManagement;Integrated Security=True;Encrypt=True;TrustServerCertificate=True";

            using (var sql = new SqlConnection(connection))
            {
                sql.Open();
                using (var command = new SqlCommand("UPDATE dbo.Users SET Password = @p WHERE Username = @u AND Role = 'Administrator'", sql))
                {
                    command.Parameters.AddWithValue("@p", password);
                    command.Parameters.AddWithValue("@u", username);
                    if (command.ExecuteNonQuery() == 0)
                    {
                        throw new InvalidOperationException("No administrator with that username was found.");
                    }
                }
            }

            MessageBox.Show(this, "Password reset. No other data was changed.", "Reset password", MessageBoxButtons.OK, MessageBoxIcon.Information);
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Reset failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
