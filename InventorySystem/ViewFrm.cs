using System;
using System.Collections.Generic;
using System.Data;
using AntdUI;
using System.Windows.Forms;
using Microsoft.Data.SqlClient;
using System.Drawing;
using System.ComponentModel;
using System.IO;
using System.Text;
using System.Linq;
using System.Drawing.Imaging;
using InventorySystem.Services;

namespace InventorySystem
{
    public partial class ViewFrm : Form
    {
        private DatabaseService databaseService;
        private DataLoadingService dataLoadingService;
        private LoggingService loggingService;
        private PrintExportService printExportService;
        private AuthService authService;

        private string currentTable = "Supplies";
        private DataTable dataTable;
        private DataTable originalDataTable;
        private SqlDataAdapter dataAdapter;
        private bool isAdminUser = false;
        private bool isGuestUser = false;
        private bool isSearchActive = false;

        public event Action LogoutRequested;

        private static string SearchPlaceholder => AppSettings.Get("SearchPlaceholder", "Search...");

        private DataGridViewEditService editService;
        private readonly BindingSource gridBindingSource = new BindingSource();
        private Timer searchDebounceTimer;
        private System.Windows.Forms.TableLayoutPanel modernHeader;
        private AntdUI.Input modernSearch;
        private AntdUI.Segmented tableSwitch;
        private bool switchingTable;
        private AntdUI.Button editButton;
        private AntdUI.Button moreButton;
        private AntdUI.Button addButton;
        private AntdUI.Button backupButton;
        private AntdUI.Button restoreButton;
        private BackupService backupService;
        private System.Windows.Forms.Panel actionsPanel;
        private string roleHint = string.Empty;
        private int pageSize;
        private int currentPage = 1;
        private int pageCount = 1;
        private System.Windows.Forms.FlowLayoutPanel pagerPanel;
        private AntdUI.Button firstPageButton;
        private AntdUI.Button prevPageButton;
        private AntdUI.Button nextPageButton;
        private AntdUI.Button lastPageButton;
        private System.Windows.Forms.Label pagerLabel;
        private DashboardService dashboardService;
        private System.Windows.Forms.Panel dashboardPanel;
        private readonly System.Windows.Forms.Label[] kpiLabels = new System.Windows.Forms.Label[4];
        private readonly System.Windows.Forms.Label[] kpiValues = new System.Windows.Forms.Label[4];
        private readonly ToolTip buttonToolTip = new ToolTip();
        private System.Windows.Forms.Label emptyStateLabel;

        public ViewFrm()
        {
            InitializeComponent();
            searchToolStripTextBox.Text = SearchPlaceholder;
            searchToolStripTextBox.ForeColor = Color.Gray;
            searchDebounceTimer = new Timer { Interval = 200 };
            searchDebounceTimer.Tick += SearchDebounceTimer_Tick;
            pageSize = AppSettings.GridPageSize;
            backupService = new BackupService();
            BuildModernShell();
            BuildPagerPanel();
            BuildAddBar();
            dashboardService = new DashboardService();
            InitializeServices();
            SetupProgressBar();
            CheckUserPermissions();
            InitializeEditService();
            InitializePrintExportService();
            UpdateMenuVisibility();
            dataGridView1.CellValueChanged += (s, e) => UpdateFormTitle();
            dataGridView1.RowsAdded += (s, e) => UpdateFormTitle();
            dataGridView1.RowsRemoved += (s, e) => UpdateFormTitle();
            modernHeader.MouseDown += (s, e) => actionsPanel.Visible = false;
            dashboardPanel.MouseDown += (s, e) => actionsPanel.Visible = false;
            dataGridView1.MouseDown += (s, e) => actionsPanel.Visible = false;
            statusStrip1.MouseDown += (s, e) => actionsPanel.Visible = false;
            Resize += (s, e) =>
            {
                if (emptyStateLabel != null && emptyStateLabel.Visible)
                {
                    UpdateEmptyState();
                }

                PositionAddButton();
            };
            Shown += (s, e) => PositionAddButton();

            emptyStateLabel = new System.Windows.Forms.Label
            {
                Text = "No records match this search.\nClear the search to see all items.",
                TextAlign = ContentAlignment.MiddleCenter,
                BackColor = Color.White,
                ForeColor = Color.FromArgb(109, 119, 139),
                Font = new Font("Segoe UI", 11F),
                Size = new Size(360, 80),
                Visible = false
            };
            Controls.Add(emptyStateLabel);
            emptyStateLabel.BringToFront();
        }

        protected override bool ProcessCmdKey(ref System.Windows.Forms.Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape && actionsPanel.Visible)
            {
                actionsPanel.Visible = false;
                return true;
            }

            if (keyData == Keys.F5)
            {
                refreshToolStripMenuItem_Click(this, EventArgs.Empty);
                return true;
            }

            if (keyData == (Keys.Control | Keys.F))
            {
                modernSearch.Focus();
                return true;
            }

            if (keyData == (Keys.Control | Keys.E) && isAdminUser)
            {
                ModernEditButton_Click(this, EventArgs.Empty);
                return true;
            }

            if (keyData == (Keys.Control | Keys.D1))
            {
                tableSwitch.SelectIndex = 0;
                return true;
            }

            if (keyData == (Keys.Control | Keys.D2))
            {
                tableSwitch.SelectIndex = 1;
                return true;
            }

            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void BuildModernShell()
        {
            menuStrip1.Visible = false;
            searchToolStripTextBox.TextChanged -= searchToolStripTextBox_TextChanged;
            searchToolStripTextBox.KeyDown -= searchToolStripTextBox_KeyDown;
            searchToolStripTextBox.Enter -= searchToolStripTextBox_Enter;
            searchToolStripTextBox.Leave -= searchToolStripTextBox_Leave;

            modernHeader = new System.Windows.Forms.TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 52,
                ColumnCount = 4,
                RowCount = 1,
                BackColor = Color.FromArgb(247, 249, 252),
                Padding = new Padding(10, 8, 10, 8),
                Margin = Padding.Empty
            };

            modernHeader.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            modernHeader.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            modernHeader.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            modernHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            modernHeader.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            moreButton = new AntdUI.Button
            {
                Text = "Menu",
                Size = new Size(80, 36),
                Margin = new Padding(0, 0, 6, 0)
            };
            moreButton.Click += MoreButton_Click;

            tableSwitch = new AntdUI.Segmented
            {
                Size = new Size(140, 36),
                Full = true,
                Margin = new Padding(0, 0, 6, 0)
            };
            tableSwitch.Items.Add(new AntdUI.SegmentedItem { Text = "Supplies" });
            tableSwitch.Items.Add(new AntdUI.SegmentedItem { Text = "Assets" });
            tableSwitch.SelectIndexChanged += TableSwitch_SelectIndexChanged;
            switchingTable = true;
            tableSwitch.SelectIndex = 0;
            switchingTable = false;

            modernSearch = new AntdUI.Input
            {
                Size = new Size(240, 36),
                Margin = new Padding(0, 0, 6, 0),
                PlaceholderText = "Search all columns...",
                AllowClear = true
            };
            modernSearch.TextChanged += ModernSearch_TextChanged;
            modernSearch.KeyDown += ModernSearch_KeyDown;

            editButton = new AntdUI.Button
            {
                Text = "Edit",
                Size = new Size(80, 36),
                Margin = new Padding(0, 0, 6, 0)
            };
            editButton.Click += ModernEditButton_Click;

            actionsPanel = new System.Windows.Forms.Panel
            {
                Visible = false,
                BackColor = Color.White,
                BorderStyle = System.Windows.Forms.BorderStyle.FixedSingle,
                Size = new Size(200, 386)
            };
            AddActionButton("Refresh", 8, () => refreshToolStripMenuItem_Click(this, EventArgs.Empty));
            AddActionButton("Export to Excel", 50, () => saveAsToolStripMenuItem.DropDownItems[0].PerformClick());
            AddActionButton("Print", 92, () => printToolStripMenuItem.DropDownItems[1].PerformClick());
            AddActionButton("Change Password", 134, () => changePasswordToolStripMenuItem_Click(this, EventArgs.Empty));
            AddActionButton("Logout", 176, () => logoutToolStripMenuItem_Click(this, EventArgs.Empty));
            AddActionButton("Exit", 218, () => exitToolStripMenuItem_Click(this, EventArgs.Empty));
            AddActionButton("Help", 260, ShowHelp);
            backupButton = AddActionButton("Backup", 302, BackupButton_Click);
            restoreButton = AddActionButton("Restore", 344, RestoreButton_Click);

            modernSearch.Dock = DockStyle.Fill;
            modernHeader.Controls.Add(moreButton, 0, 0);
            modernHeader.Controls.Add(tableSwitch, 1, 0);
            modernHeader.Controls.Add(editButton, 2, 0);
            modernHeader.Controls.Add(modernSearch, 3, 0);

            buttonToolTip.SetToolTip(modernSearch, "Search all columns (Ctrl+F; Esc clears)");
            buttonToolTip.SetToolTip(moreButton, "Actions menu (F5 refresh, Ctrl+E edit)");
            buttonToolTip.SetToolTip(tableSwitch, "Switch table (Ctrl+1 / Ctrl+2)");

            Controls.Add(modernHeader);
            Controls.Add(actionsPanel);
            BuildDashboardPanel();
        }

        private AntdUI.Button AddActionButton(string text, int top, Action action)
        {
            var button = new AntdUI.Button
            {
                Text = text,
                Location = new Point(8, top),
                Size = new Size(182, 34)
            };
            button.Click += (s, e) =>
            {
                action();
                actionsPanel.Visible = false;
            };

            actionsPanel.Controls.Add(button);
            return button;
        }

        private void BuildDashboardPanel()
        {
            dashboardPanel = new System.Windows.Forms.Panel
            {
                Dock = DockStyle.Top,
                Height = 120,
                BackColor = Color.FromArgb(247, 249, 252),
                Padding = new Padding(10, 8, 10, 8)
            };

            var kpiHost = new System.Windows.Forms.TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 4,
                RowCount = 1,
                BackColor = Color.Transparent,
                Margin = Padding.Empty
            };

            for (int column = 0; column < kpiLabels.Length; column++)
            {
                kpiHost.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));
            }

            kpiHost.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            for (int index = 0; index < kpiLabels.Length; index++)
            {
                var card = new System.Windows.Forms.Panel
                {
                    Dock = DockStyle.Fill,
                    BackColor = Color.White,
                    Margin = new Padding(6, 4, 6, 4)
                };

                kpiLabels[index] = new System.Windows.Forms.Label
                {
                    Dock = DockStyle.Top,
                    Height = 30,
                    TextAlign = ContentAlignment.MiddleLeft,
                    Padding = new Padding(10, 0, 4, 0),
                    Font = new Font("Segoe UI", 8.5F),
                    ForeColor = Color.FromArgb(109, 119, 139)
                };

                kpiValues[index] = new System.Windows.Forms.Label
                {
                    Dock = DockStyle.Fill,
                    TextAlign = ContentAlignment.MiddleLeft,
                    Padding = new Padding(10, 0, 4, 0),
                    Font = new Font("Segoe UI", 18F, FontStyle.Bold),
                    ForeColor = Color.FromArgb(22, 119, 255)
                };

                card.Controls.Add(kpiValues[index]);
                card.Controls.Add(kpiLabels[index]);
                kpiHost.Controls.Add(card, index, 0);
            }

            dashboardPanel.Controls.Add(kpiHost);
            Controls.Add(dashboardPanel);
            Controls.SetChildIndex(modernHeader, Controls.Count - 1);
        }

        private void BuildAddBar()
        {
            addButton = new AntdUI.Button
            {
                Text = string.Empty,
                Size = new Size(48, 48),
                Shape = AntdUI.TShape.Circle,
                Type = AntdUI.TTypeMini.Primary,
                IconSvg = "<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 24 24'><path d='M12 5v14M5 12h14' fill='none' stroke='white' stroke-width='2.5' stroke-linecap='round'/></svg>",
                IconRatio = 0.55F,
                Visible = isAdminUser
            };
            addButton.Click += AddButton_Click;
            Controls.Add(addButton);
            buttonToolTip.SetToolTip(addButton, "Add record (admin only)");
        }

        private void PositionAddButton()
        {
            if (addButton == null)
            {
                return;
            }

            int x = dataGridView1.Right - addButton.Width - 16;
            int y = dataGridView1.Bottom - addButton.Height - 16;
            addButton.Location = new Point(Math.Max(0, x), Math.Max(0, y));
            addButton.BringToFront();
        }

        private void AddButton_Click(object sender, EventArgs e)
        {
            if (!isAdminUser || dataTable == null)
            {
                return;
            }

            using (var dialog = new RecordDialogFrm(dataTable.Clone(), currentTable))
            {
                if (dialog.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }

                if (!editService.AddRecord(dialog.Values, currentTable))
                {
                    return;
                }

                if (!SaveChangesToDatabase())
                {
                    DiscardChanges();
                    return;
                }

                if (currentTable == "Supplies")
                {
                    LoadSuppliesData();
                }
                else
                {
                    LoadAssetsData();
                }

                ShowCompletedState("Record added successfully", 100);
            }
        }

        private void BuildPagerPanel()
        {
            pagerPanel = new System.Windows.Forms.FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                Height = 44,
                Visible = false,
                WrapContents = false,
                FlowDirection = System.Windows.Forms.FlowDirection.LeftToRight,
                BackColor = Color.FromArgb(247, 249, 252),
                Padding = new Padding(12, 6, 12, 6)
            };

            firstPageButton = new AntdUI.Button { Text = "First", Size = new Size(70, 28), Margin = new Padding(0, 0, 6, 0) };
            firstPageButton.Click += (s, e) => { currentPage = 1; ApplyPagination(); };

            prevPageButton = new AntdUI.Button { Text = "Prev", Size = new Size(70, 28), Margin = new Padding(0, 0, 6, 0) };
            prevPageButton.Click += (s, e) => { currentPage = Math.Max(1, currentPage - 1); ApplyPagination(); };

            nextPageButton = new AntdUI.Button { Text = "Next", Size = new Size(70, 28), Margin = new Padding(0, 0, 6, 0) };
            nextPageButton.Click += (s, e) => { currentPage = Math.Min(pageCount, currentPage + 1); ApplyPagination(); };

            lastPageButton = new AntdUI.Button { Text = "Last", Size = new Size(70, 28), Margin = new Padding(0, 0, 6, 0) };
            lastPageButton.Click += (s, e) => { currentPage = pageCount; ApplyPagination(); };

            pagerLabel = new System.Windows.Forms.Label
            {
                AutoSize = true,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(8, 7, 0, 0),
                ForeColor = Color.FromArgb(51, 65, 85)
            };

            pagerPanel.Controls.AddRange(new Control[]
            {
                firstPageButton,
                prevPageButton,
                nextPageButton,
                lastPageButton,
                pagerLabel
            });

            Controls.Add(pagerPanel);
            Controls.SetChildIndex(statusStrip1, Controls.Count - 1);
        }

        private void ConfigureAuditColumns()
        {
            string addedColumn = AppSettings.AuditDateAddedColumn;
            string editedColumn = AppSettings.AuditLastEditedColumn;
            string format = AppSettings.AuditDateTimeFormat;

            foreach (DataGridViewColumn column in dataGridView1.Columns)
            {
                if (string.Equals(column.Name, addedColumn, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(column.Name, editedColumn, StringComparison.OrdinalIgnoreCase))
                {
                    column.ReadOnly = true;
                    column.DefaultCellStyle.Format = format;
                }
            }
        }

        private void ResetPagination()
        {
            currentPage = 1;
            ApplyPagination();
        }

        private void ApplyPagination()
        {
            if (gridBindingSource == null || pagerPanel == null)
            {
                return;
            }

            int total = gridBindingSource.Count;
            pageCount = Math.Max(1, (total + pageSize - 1) / pageSize);
            currentPage = Math.Min(Math.Max(currentPage, 1), pageCount);

            bool pagingDisabled = editService != null && editService.IsEditMode;
            int first = (currentPage - 1) * pageSize;
            int last = Math.Min(first + pageSize, total);

            for (int index = 0; index < dataGridView1.Rows.Count; index++)
            {
                DataGridViewRow row = dataGridView1.Rows[index];
                if (row.IsNewRow)
                {
                    row.Visible = true;
                    continue;
                }

                row.Visible = pagingDisabled || (index >= first && index < last);
            }

            pagerLabel.Text = $"Page {currentPage} of {pageCount} · {total} records";
            firstPageButton.Enabled = prevPageButton.Enabled = currentPage > 1;
            nextPageButton.Enabled = lastPageButton.Enabled = currentPage < pageCount;
            pagerPanel.Visible = !pagingDisabled && pageCount > 1;
        }

        private void UpdateEmptyState()
        {
            if (emptyStateLabel == null)
            {
                return;
            }

            bool empty = gridBindingSource.Count == 0;
            emptyStateLabel.Visible = empty;
            if (empty)
            {
                emptyStateLabel.Location = new Point(
                    Math.Max(0, (ClientSize.Width - emptyStateLabel.Width) / 2),
                    Math.Max(0, (ClientSize.Height - emptyStateLabel.Height) / 2));
            }
        }

        private void UpdateDashboard()
        {
            if (dashboardService == null || originalDataTable == null)
            {
                return;
            }

            DashboardData data = dashboardService.Build(originalDataTable, currentTable);
            string[] labels = { data.Metric1Label, data.Metric2Label, data.Metric3Label, data.Metric4Label };
            string[] values = { data.Metric1Value, data.Metric2Value, data.Metric3Value, data.Metric4Value };

            for (int index = 0; index < kpiLabels.Length; index++)
            {
                kpiLabels[index].Text = labels[index];
                kpiValues[index].Text = values[index];
            }

        }

        private void ModernSearch_TextChanged(object sender, EventArgs e)
        {
            searchToolStripTextBox.Text = modernSearch.Text;
            searchToolStripTextBox_TextChanged(sender, e);
        }

        private void ModernSearch_KeyDown(object sender, KeyEventArgs e)
        {
            searchToolStripTextBox.Text = modernSearch.Text;
            searchToolStripTextBox_KeyDown(sender, e);
        }

        private void MoreButton_Click(object sender, EventArgs e)
        {
            actionsPanel.Visible = !actionsPanel.Visible;
            if (actionsPanel.Visible)
            {
                int left = Math.Max(0, Math.Min(moreButton.Left, ClientSize.Width - actionsPanel.Width - 8));
                actionsPanel.Location = new Point(left, modernHeader.Height + 6);
                actionsPanel.BringToFront();
            }
        }

        private void ShowHelp()
        {
            MessageBox.Show(this,
                "Keyboard shortcuts:\n" +
                "F5 — Refresh\n" +
                "Ctrl+F — Search\n" +
                "Ctrl+E — Toggle edit mode\n" +
                "Ctrl+1 / Ctrl+2 — Supplies / Assets\n" +
                "Esc — Clear search or close the Menu panel\n\n" +
                "Editing requires an Administrator role.",
                "Help",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }

        private void BackupButton_Click()
        {
            if (!isAdminUser)
            {
                return;
            }

            string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "InventorySystemBackups");
            using (var dialog = new SaveFileDialog
            {
                Filter = "Zip file (*.zip)|*.zip",
                FileName = "Inventory_" + DateTime.Now.ToString("yyyyMMdd_HHmm") + ".zip",
                InitialDirectory = folder
            })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }

                try
                {
                    string path = backupService.Backup(Path.GetDirectoryName(dialog.FileName));
                    ShowCompletedState("Backup created", 100);
                    MessageBox.Show(this,
                        "Backup saved to:\n" + path + "\n\nKeep this file secure: it contains user passwords.",
                        "Backup complete",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                }
                catch (Exception ex)
                {
                    ShowUserError("Backup Error", "The backup could not be created",
                        "Check the destination folder and database connection.", ex);
                }
            }
        }

        private void RestoreButton_Click()
        {
            if (!isAdminUser)
            {
                return;
            }

            DialogResult confirm = MessageBox.Show(this,
                "Restoring replaces the current database. A backup will be created first.\n\nContinue?",
                "Restore database",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);
            if (confirm != DialogResult.Yes)
            {
                return;
            }

            using (var dialog = new OpenFileDialog
            {
                Filter = "Inventory backup (*.zip;*.bak)|*.zip;*.bak",
                InitialDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "InventorySystemBackups")
            })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }

                try
                {
                    string preBackup = backupService.Backup(
                        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "InventorySystemBackups"));
                    backupService.Restore(dialog.FileName);

                    if (currentTable == "Supplies")
                    {
                        LoadSuppliesData();
                    }
                    else
                    {
                        LoadAssetsData();
                    }

                    ShowCompletedState("Restore complete", 100);
                    MessageBox.Show(this,
                        "Restore complete.\nA backup of the previous database was saved to:\n" + preBackup,
                        "Restore complete",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                }
                catch (Exception ex)
                {
                    ShowUserError("Restore Error", "The database could not be restored",
                        "Check that the backup file is valid and no other user is connected.", ex);
                }
            }
        }

        private void TableSwitch_SelectIndexChanged(object sender, AntdUI.IntEventArgs e)
        {
            _ = sender;
            int index = e.Value;

            if (switchingTable)
            {
                return;
            }

            if (editService != null && editService.CheckForUnsavedChanges())
            {
                SyncTableSwitch();
                return;
            }

            switchingTable = true;
            try
            {
                if (index == 0)
                {
                    displaySuppliesTableToolStripMenuItem_Click(this, EventArgs.Empty);
                }
                else
                {
                    displayAssetsTableToolStripMenuItem_Click(this, EventArgs.Empty);
                }
            }
            finally
            {
                switchingTable = false;
            }
        }

        private void SyncTableSwitch()
        {
            if (tableSwitch == null || switchingTable)
            {
                return;
            }

            int index = string.Equals(currentTable, "Assets", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
            if (tableSwitch.SelectIndex == index)
            {
                return;
            }

            switchingTable = true;
            tableSwitch.SelectIndex = index;
            switchingTable = false;
        }

        private void ModernEditButton_Click(object sender, EventArgs e)
        {
            if (editService != null && editService.IsEditMode)
            {
                FinishEditMode();
                return;
            }

            ClearSearch();
            EnableEditMode();
        }

        private void FinishEditMode()
        {
            if (editService.HasUnsavedChanges())
            {
                DialogResult result = MessageBox.Show(
                    "You have unsaved changes. Save them before finishing?",
                    "Unsaved Changes",
                    MessageBoxButtons.YesNoCancel,
                    MessageBoxIcon.Question);

                if (result == DialogResult.Cancel)
                {
                    return;
                }

                if (result == DialogResult.Yes)
                {
                    if (!SaveChangesToDatabase())
                    {
                        return;
                    }
                }
                else
                {
                    DiscardChanges();
                }
            }

            DisableEditMode();
            UpdateFormTitle();
        }

        private void InitializeServices()
        {
            try
            {
                loggingService = new LoggingService();
                InitializeDatabaseService();
                InitializeDataLoadingService();
                InitializeAuthService();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Service Initialization Error: {ex.Message}\n\nApplication will now exit.",
                              "Initialization Error",
                              MessageBoxButtons.OK,
                              MessageBoxIcon.Error);
                Environment.Exit(1);
            }
        }

        private void InitializeAuthService()
        {
            try
            {
                authService = new AuthService(databaseService, loggingService);
                LogMessage("AUTH", "AuthService initialized successfully");
            }
            catch (Exception ex)
            {
                LogMessage("ERROR", $"AuthService initialization failed: {ex.Message}");
                throw new Exception($"AuthService initialization failed: {ex.Message}", ex);
            }
        }

        private void InitializeDataLoadingService()
        {
            try
            {
                dataLoadingService = new DataLoadingService(databaseService, loggingService);
            }
            catch (Exception ex)
            {
                LogMessage("ERROR", $"Data loading service initialization failed: {ex.Message}");
                throw new Exception($"Data loading service initialization failed: {ex.Message}", ex);
            }
        }

        private bool ValidateConfiguration()
        {
            try
            {
                if (dataLoadingService == null)
                {
                    LogMessage("ERROR", "Data loading service is not initialized");
                    return false;
                }

                return dataLoadingService.ValidateConfiguration();
            }
            catch (Exception ex)
            {
                LogMessage("ERROR", $"Configuration validation failed: {ex.Message}");
                return false;
            }
        }

        private void InitializeDatabaseService()
        {
            try
            {
                databaseService = new DatabaseService(null, loggingService);
                TestDatabaseConnectionDirect();
            }
            catch (Exception ex)
            {
                LogMessage("ERROR", $"Database service initialization failed: {ex.Message}");

                MessageBox.Show($"Database Service Error: {ex.Message}\n\n" +
                               "Please check:\n" +
                               "1. Database server is running\n" +
                               "2. Connection string in config file\n" +
                               "3. Network connectivity\n\n" +
                               "Application will now exit.",
                              "Database Error",
                              MessageBoxButtons.OK,
                              MessageBoxIcon.Error);
                Environment.Exit(1);
            }
        }

        private void InitializeEditService()
        {
            editService = new DataGridViewEditService(dataGridView1, databaseService, loggingService, isAdminUser);
            editService.OnStatusUpdate += HandleServiceStatusUpdate;
            editService.OnError += HandleServiceError;
        }

        private void InitializePrintExportService()
        {
            try
            {
                printExportService = new PrintExportService(dataGridView1, loggingService);
                printExportService.SetTitle(AppSettings.ReportTitle(currentTable));
                SetupPrintMenu();
                SetupSaveAsMenu();
            }
            catch (Exception ex)
            {
                LogMessage("ERROR", $"Print/Export service initialization failed: {ex.Message}");
                MessageBox.Show($"Print/Export service initialization error: {ex.Message}",
                    "Initialization Warning", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void UpdateMenuVisibility()
        {
            manageAccntsToolStripMenuItem.Visible = isAdminUser;
            logoutToolStripMenuItem.Visible = !isGuestUser;
            changePasswordToolStripMenuItem.Visible = !isGuestUser;
        }

        private void SetupPrintMenu()
        {
            printToolStripMenuItem.DropDownItems.Clear();

            var printPreviewItem = new ToolStripMenuItem("Print Preview");
            printPreviewItem.Click += (s, e) => PrintPreview();
            printToolStripMenuItem.DropDownItems.Add(printPreviewItem);

            var printItem = new ToolStripMenuItem("Print...");
            printItem.Click += (s, e) => Print();
            printToolStripMenuItem.DropDownItems.Add(printItem);

            var pageSetupItem = new ToolStripMenuItem("Page Setup...");
            pageSetupItem.Click += (s, e) => PageSetup();
            printToolStripMenuItem.DropDownItems.Add(pageSetupItem);
        }

        private void SetupSaveAsMenu()
        {
            saveAsToolStripMenuItem.DropDownItems.Clear();

            var excelItem = new ToolStripMenuItem("Export to Excel (.xlsx)");
            excelItem.Click += (s, e) => ExportToExcel();
            saveAsToolStripMenuItem.DropDownItems.Add(excelItem);

            var csvItem = new ToolStripMenuItem("Export to CSV (.csv)");
            csvItem.Click += (s, e) => ExportToCsv();
            saveAsToolStripMenuItem.DropDownItems.Add(csvItem);

            var pdfItem = new ToolStripMenuItem("Export to PDF (.pdf)");
            pdfItem.Click += (s, e) => ExportToPdf();
            saveAsToolStripMenuItem.DropDownItems.Add(pdfItem);

            saveAsToolStripMenuItem.DropDownItems.Add(new ToolStripSeparator());

            var imageMenu = new ToolStripMenuItem("Export to Image");

            var pngItem = new ToolStripMenuItem("PNG Image (.png)");
            pngItem.Click += (s, e) => ExportToImage(ImageFormat.Png, "PNG Image (*.png)|*.png");
            imageMenu.DropDownItems.Add(pngItem);

            var jpgItem = new ToolStripMenuItem("JPEG Image (.jpg)");
            jpgItem.Click += (s, e) => ExportToImage(ImageFormat.Jpeg, "JPEG Image (*.jpg)|*.jpg");
            imageMenu.DropDownItems.Add(jpgItem);

            var bmpItem = new ToolStripMenuItem("Bitmap Image (.bmp)");
            bmpItem.Click += (s, e) => ExportToImage(ImageFormat.Bmp, "Bitmap Image (*.bmp)|*.bmp");
            imageMenu.DropDownItems.Add(bmpItem);

            saveAsToolStripMenuItem.DropDownItems.Add(imageMenu);
        }

        private void PrintPreview()
        {
            try
            {
                if (dataGridView1.DataSource == null || dataGridView1.Rows.Count == 0)
                {
                    MessageBox.Show("No data available to print.", "Print Preview",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                UpdatePrintTitle();
                printExportService.ShowPrintPreview();
            }
            catch (Exception ex)
            {
                ShowUserError("Print Error", "Print preview could not be opened",
                    "Check the printer configuration and try again.", ex);
            }
        }

        private void Print()
        {
            try
            {
                if (dataGridView1.DataSource == null || dataGridView1.Rows.Count == 0)
                {
                    MessageBox.Show("No data available to print.", "Print",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                UpdatePrintTitle();
                printExportService.ShowPrintDialog();
            }
            catch (Exception ex)
            {
                ShowUserError("Print Error", "The report could not be printed",
                    "Check the printer configuration and try again.", ex);
            }
        }

        private void PageSetup()
        {
            try
            {
                printExportService.ShowPageSetup();
            }
            catch (Exception ex)
            {
                ShowUserError("Page Setup Error", "Page setup could not be opened",
                    "Check the printer configuration and try again.", ex);
            }
        }

        private void ExportToExcel()
        {
            try
            {
                if (dataGridView1.DataSource == null || dataGridView1.Rows.Count == 0)
                {
                    MessageBox.Show("No data available to export.", "Export",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                using (SaveFileDialog saveDialog = new SaveFileDialog())
                {
                    saveDialog.Filter = "Excel Workbook (*.xlsx)|*.xlsx";
                    saveDialog.FileName = string.Format(AppSettings.Get("ExportFileNameFormat", "{0}_Inventory_{1}"), currentTable, DateTime.Now.ToString("yyyyMMdd"));
                    saveDialog.Title = "Export to Excel";

                    if (saveDialog.ShowDialog() == DialogResult.OK)
                    {
                        ShowLoadingState("Exporting to Excel...", 50);
                        printExportService.ExportToExcel(saveDialog.FileName);
                        ShowCompletedState("Excel export completed", 100);
                    }
                }
            }
            catch (Exception ex)
            {
                ShowErrorState("Excel export failed");
                ShowUserError("Export Error", "The Excel file could not be created",
                    "Choose a different folder or close the file if it is open.", ex);
            }
        }

        private void ExportToCsv()
        {
            try
            {
                if (dataGridView1.DataSource == null || dataGridView1.Rows.Count == 0)
                {
                    MessageBox.Show("No data available to export.", "Export",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                using (SaveFileDialog saveDialog = new SaveFileDialog())
                {
                    saveDialog.Filter = "CSV File (*.csv)|*.csv";
                    saveDialog.FileName = string.Format(AppSettings.Get("ExportFileNameFormat", "{0}_Inventory_{1}"), currentTable, DateTime.Now.ToString("yyyyMMdd"));
                    saveDialog.Title = "Export to CSV";

                    if (saveDialog.ShowDialog() == DialogResult.OK)
                    {
                        ShowLoadingState("Exporting to CSV...", 50);
                        printExportService.ExportToCsv(saveDialog.FileName);
                        ShowCompletedState("CSV export completed", 100);
                    }
                }
            }
            catch (Exception ex)
            {
                ShowErrorState("CSV export failed");
                ShowUserError("Export Error", "The CSV file could not be created",
                    "Choose a different folder or close the file if it is open.", ex);
            }
        }

        private void ExportToPdf()
        {
            try
            {
                if (dataGridView1.DataSource == null || dataGridView1.Rows.Count == 0)
                {
                    MessageBox.Show("No data available to export.", "Export",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                using (SaveFileDialog saveDialog = new SaveFileDialog())
                {
                    saveDialog.Filter = "PDF Document (*.pdf)|*.pdf";
                    saveDialog.FileName = string.Format(AppSettings.Get("ExportFileNameFormat", "{0}_Inventory_{1}"), currentTable, DateTime.Now.ToString("yyyyMMdd"));
                    saveDialog.Title = "Export to PDF";

                    if (saveDialog.ShowDialog() == DialogResult.OK)
                    {
                        ShowLoadingState("Exporting to PDF...", 50);
                        UpdatePrintTitle();
                        printExportService.ExportToPdf(saveDialog.FileName);
                        ShowCompletedState("PDF export completed", 100);
                    }
                }
            }
            catch (Exception ex)
            {
                ShowErrorState("PDF export failed");
                ShowUserError("Export Error", "The PDF file could not be created",
                    "Choose a different folder or close the file if it is open.", ex);
            }
        }

        private void ExportToImage(ImageFormat format, string filter)
        {
            try
            {
                if (dataGridView1.DataSource == null || dataGridView1.Rows.Count == 0)
                {
                    MessageBox.Show("No data available to export.", "Export",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                using (SaveFileDialog saveDialog = new SaveFileDialog())
                {
                    saveDialog.Filter = filter;
                    saveDialog.FileName = string.Format(AppSettings.Get("ExportFileNameFormat", "{0}_Inventory_{1}"), currentTable, DateTime.Now.ToString("yyyyMMdd"));
                    saveDialog.Title = "Export to Image";

                    if (saveDialog.ShowDialog() == DialogResult.OK)
                    {
                        ShowLoadingState("Exporting to image...", 50);
                        printExportService.ExportToImage(format, saveDialog.FileName);
                        ShowCompletedState("Image export completed", 100);
                    }
                }
            }
            catch (Exception ex)
            {
                ShowErrorState("Image export failed");
                ShowUserError("Export Error", "The image file could not be created",
                    "Choose a different folder or close the file if it is open.", ex);
            }
        }

        private void UpdatePrintTitle()
        {
            string searchSuffix = isSearchActive ? " (Filtered)" : "";
            printExportService.SetTitle(AppSettings.ReportTitle(currentTable) + searchSuffix);
        }

        private void HandleServiceStatusUpdate(string message)
        {
            ShowCompletedState(message, 100);
        }

        private void HandleServiceError(string errorMessage)
        {
            ShowErrorState(errorMessage);
        }

        private void LogMessage(string category, string message)
        {
            loggingService?.LogMessage(category, message);
        }

        private void ShowUserError(string title, string problem, string recovery, Exception ex)
        {
            LogMessage("ERROR", $"{problem}: {ex.Message}");
            MessageBox.Show(this,
                $"{problem}.\n\n{recovery}\n\nDetails were written to the log.",
                title,
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }

        private void TestDatabaseConnectionDirect()
        {
            try
            {
                if (databaseService == null)
                {
                    throw new InvalidOperationException("Database service is not initialized");
                }

                LogMessage("DATABASE", "Testing database connection...");
                databaseService.TestConnection();
                LogMessage("DATABASE", "Database connection test successful");
            }
            catch (Exception ex)
            {
                LogMessage("ERROR", $"Database connection test failed: {ex.Message}");
                throw new Exception($"Database connection test failed: {ex.Message}", ex);
            }
        }

        private void CheckUserPermissions()
        {
            string role = LoginFrm.CurrentRole;
            string username = LoginFrm.CurrentUsername;
            string[] adminRoles = AppSettings.GetArray("AdminRoles", new[] { "Admin", "Administrator" });
            isAdminUser = adminRoles.Any(adminRole => role.Equals(adminRole, StringComparison.OrdinalIgnoreCase));
            isGuestUser = role.Equals(AppSettings.Get("GuestRole", "Guest"), StringComparison.OrdinalIgnoreCase);

            LogMessage("USER", $"User logged in: {username} (Role: {role}, IsAdmin: {isAdminUser}, IsGuest: {isGuestUser})");
        }

        private void SetupProgressBar()
        {
            toolStripProgressBar1.Visible = true;
            toolStripProgressBar1.Style = ProgressBarStyle.Continuous;
            toolStripProgressBar1.Minimum = 0;
            toolStripProgressBar1.Maximum = 100;
            toolStripProgressBar1.Value = 0;
            statusStrip1.Height = 30;
            statusStrip1.AutoSize = false;
        }

        private void ViewFrm_Load(object sender, EventArgs e)
        {
            CenterToScreen();
            SetupProgressBar();

            if (dataLoadingService == null || databaseService == null || authService == null)
            {
                ShowErrorState("Service initialization failed - application cannot continue");
                MessageBox.Show("Critical services failed to initialize. The application will now close.",
                               "Initialization Error",
                               MessageBoxButtons.OK,
                               MessageBoxIcon.Error);
                this.Close();
                return;
            }

            ShowLoadingState("Validating configuration...", 5);
            if (!ValidateConfiguration())
            {
                ShowErrorState("Configuration validation failed");
                return;
            }

            ShowLoadingState("Initializing application...", 10);
            LoadUserInfo();

            ShowLoadingState("Loading supplies data...", 60);
            LoadSuppliesData();

            ShowCompletedState("Application ready", 100);
            UpdateDateDisplay();
            UpdateEditModeUI();
        }

        private void ShowLoadingState(string message, int progress)
        {
            if (InvokeRequired)
            {
                Invoke(new Action<string, int>(ShowLoadingState), message, progress);
                return;
            }

            toolStripStatusLabel1.Text = message;
            toolStripProgressBar1.Value = Math.Min(progress, 100);
            toolStripProgressBar1.Visible = true;
            toolStripProgressBar1.Style = ProgressBarStyle.Continuous;
            toolStripProgressBar1.ForeColor = Color.FromArgb(0, 120, 215);

            statusStrip1.Refresh();
            Application.DoEvents();
            System.Threading.Thread.Sleep(100);

            LogMessage("STATUS", message);
        }

        private void ShowCompletedState(string message, int progress)
        {
            if (InvokeRequired)
            {
                Invoke(new Action<string, int>(ShowCompletedState), message, progress);
                return;
            }

            toolStripStatusLabel1.Text = message;
            toolStripProgressBar1.Value = Math.Min(progress, 100);
            toolStripProgressBar1.Visible = false;

            statusStrip1.Refresh();
            Application.DoEvents();

            LogMessage("SUCCESS", message);
        }

        private void ShowErrorState(string message)
        {
            if (InvokeRequired)
            {
                Invoke(new Action<string>(ShowErrorState), message);
                return;
            }

            toolStripStatusLabel1.Text = message;
            toolStripProgressBar1.ForeColor = Color.Red;
            toolStripProgressBar1.Style = ProgressBarStyle.Continuous;

            statusStrip1.Refresh();
            Application.DoEvents();

            LogMessage("ERROR", message);
        }

        private void UpdateDateDisplay()
        {
            dateLbl.Text = "Date: " + DateTime.Now.ToString(AppSettings.Get("DateDisplayFormat", "MM/dd/yyyy"));
        }

        private void LoadUserInfo()
        {
            ShowLoadingState("Loading user information...", 30);

            string username = LoginFrm.CurrentUsername;
            string role = LoginFrm.CurrentRole;

            userToolStripMenuItem.Text = string.Format(AppSettings.Get("WelcomeFormat", "Welcome, {0}"), username);

            bool isGuest = role.Equals(AppSettings.Get("GuestRole", "Guest"), StringComparison.OrdinalIgnoreCase);
            if (editSuppliesToolStripMenuItem != null)
                editSuppliesToolStripMenuItem.Enabled = !isGuest && isAdminUser;
            if (editAssetsToolStripMenuItem != null)
                editAssetsToolStripMenuItem.Enabled = !isGuest && isAdminUser;
            if (editAccountsToolStripMenuItem != null)
                editAccountsToolStripMenuItem.Enabled = isAdminUser;

            if (isGuest)
            {
                roleHint = "Read-only (Guest)";
            }
            else if (isAdminUser)
            {
                roleHint = "Administrator";
            }
            else
            {
                roleHint = role;
            }

            if (addButton != null)
            {
                addButton.Visible = isAdminUser;
            }

            if (backupButton != null)
            {
                backupButton.Visible = isAdminUser;
                restoreButton.Visible = isAdminUser;
            }

            UpdateFormTitle();
            LogMessage("USER", $"User interface configured for {username} (Role: {role})");
        }

        private void LoadSuppliesData()
        {
            if (dataLoadingService == null)
            {
                ShowErrorState("Data loading service not available");
                LogMessage("ERROR", "Cannot load supplies - service not initialized");
                return;
            }

            LogMessage("DATA", "Loading supplies data...");
            LoadTableData(dataLoadingService.GetSuppliesTableName(), "Supplies");
        }

        private void LoadAssetsData()
        {
            if (dataLoadingService == null)
            {
                ShowErrorState("Data loading service not available");
                LogMessage("ERROR", "Cannot load assets - service not initialized");
                return;
            }

            LogMessage("DATA", "Loading assets data...");
            LoadTableData(dataLoadingService.GetAssetsTableName(), "Assets");
        }

        // Update the LoadAccountsData method in ViewFrm.cs
        private void LoadAccountsData()
        {
            if (dataLoadingService == null)
            {
                ShowErrorState("Data loading service not available");
                LogMessage("ERROR", "Cannot load accounts - service not initialized");
                return;
            }

            LogMessage("DATA", "Loading accounts data...");

            try
            {
                ShowLoadingState("Loading user accounts...", 30);

                // Load the Users table data
                dataTable = dataLoadingService.LoadTableData("Users", "Accounts", ShowLoadingState);
                originalDataTable = dataTable.Copy();

                // Use the specialized Users data adapter
                dataAdapter = dataLoadingService.CreateDataAdapter("Users");

                // Initialize edit service with the data
                editService.InitializeData(dataTable, dataAdapter);

                dataGridView1.DataSource = null;
                dataGridView1.AutoGenerateColumns = true;
                dataGridView1.DataSource = dataTable;
                dataGridView1.ReadOnly = !editService.IsEditMode;

                currentTable = "Accounts";
                UpdatePrintTitle();
                AdjustFormWidth();

                string successMessage = $"Accounts data loaded - {dataTable.Rows.Count} users";
                ShowCompletedState(successMessage, 100);

                LogMessage("DATA", $"Accounts data loaded successfully - {dataTable.Rows.Count} users");
            }
            catch (Exception ex)
            {
                string errorMessage = $"Error loading accounts data: {ex.Message}";
                ShowErrorState($"Error loading accounts data");
                LogMessage("ERROR", errorMessage);
                MessageBox.Show(errorMessage, "Data Load Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
        private void LoadTableData(string tableName, string tableType)
        {
            if (dataLoadingService == null)
            {
                ShowErrorState("Data loading service not available");
                MessageBox.Show("Cannot load data - service not initialized",
                               "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            try
            {
                dataTable = dataLoadingService.LoadTableData(tableName, tableType, ShowLoadingState);
                originalDataTable = dataTable.Copy();
                dataAdapter = dataLoadingService.CreateDataAdapter(tableName);

                editService.InitializeData(dataTable, dataAdapter);

                gridBindingSource.Filter = string.Empty;
                dataGridView1.DataSource = null;
                dataGridView1.AutoGenerateColumns = true;
                gridBindingSource.DataSource = dataTable;
                dataGridView1.DataSource = gridBindingSource;
                ConfigureAuditColumns();
                dataGridView1.ReadOnly = true;
                UpdateEmptyState();
                ResetPagination();
                dataGridView1.BackgroundColor = Color.White;
                dataGridView1.GridColor = Color.FromArgb(235, 238, 243);
                dataGridView1.BorderStyle = System.Windows.Forms.BorderStyle.None;
                dataGridView1.EnableHeadersVisualStyles = false;
                dataGridView1.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(247, 249, 252);
                dataGridView1.ColumnHeadersDefaultCellStyle.ForeColor = Color.FromArgb(51, 65, 85);
                dataGridView1.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
                dataGridView1.DefaultCellStyle.Font = new Font("Segoe UI", 9F);
                dataGridView1.DefaultCellStyle.ForeColor = Color.FromArgb(30, 41, 59);
                dataGridView1.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(250, 251, 253);

                currentTable = tableType;
                SyncTableSwitch();
                UpdatePrintTitle();
                UpdateDashboard();
                AdjustFormWidth();

                string successMessage = $"{tableType} data loaded - {dataTable.Rows.Count} records";
                ShowCompletedState(successMessage, 100);
            }
            catch (Exception ex)
            {
                ShowErrorState($"Error loading {tableType} data");
                ShowUserError("Data Load Error", $"The {tableType} table could not be loaded",
                    "Check the database connection and try Refresh.", ex);
            }
        }

        private void AdjustFormWidth()
        {
            if (dataGridView1.Columns.Count == 0) return;

            int totalWidth = dataGridView1.RowHeadersWidth;
            foreach (DataGridViewColumn column in dataGridView1.Columns)
            {
                totalWidth += column.Width;
            }

            totalWidth += SystemInformation.VerticalScrollBarWidth + 20;
            int maxWidth = Screen.PrimaryScreen.WorkingArea.Width - 40;
            this.Width = Math.Min(Math.Max(totalWidth, 800), maxWidth);
            CenterToScreen();
        }

        private void EnableEditMode()
        {
            if (editService.EnableEditMode())
            {
                UpdateEditModeUI();
            }
        }

        private void DisableEditMode()
        {
            editService.DisableEditMode();
            UpdateEditModeUI();
        }

        private void UpdateEditModeUI()
        {
            bool isEditMode = editService.IsEditMode;

            addNewToolStripMenuItem.Enabled = isAdminUser && isEditMode;
            editSelectedToolStripMenuItem.Enabled = isAdminUser && isEditMode;
            deleteSelectedToolStripMenuItem.Enabled = isAdminUser && isEditMode;
            saveChangesToolStripMenuItem.Enabled = isAdminUser && isEditMode;
            cancelChangesToolStripMenuItem.Enabled = isAdminUser && isEditMode;
            searchToolStripTextBox.Enabled = !isEditMode;
            searchToolStripTextBox.ToolTipText = isEditMode
                ? "Search is unavailable while editing. Save or cancel changes first."
                : "Search all columns. Press Enter to search now, Esc to clear.";

            if (modernSearch != null)
            {
                modernSearch.Enabled = !isEditMode;
            }

            if (editButton != null)
            {
                editButton.Text = isEditMode ? "Finish" : "Edit";
                editButton.Enabled = isAdminUser;
                string tip;
                if (!isAdminUser)
                {
                    tip = "Administrator role required to edit data";
                }
                else if (isEditMode)
                {
                    tip = "Finish editing and choose whether to save changes";
                }
                else
                {
                    tip = "Enable edit mode";
                }

                buttonToolTip.SetToolTip(editButton, tip);
            }

            editSuppliesToolStripMenuItem.Enabled = isAdminUser;
            editAssetsToolStripMenuItem.Enabled = isAdminUser;
            editAccountsToolStripMenuItem.Enabled = isAdminUser;

            ApplyPagination();
            UpdateFormTitle();
        }

        private void UpdateFormTitle()
        {
            string applicationName = AppSettings.Get("ApplicationName", "Inventory Management System");
            string suffix = string.IsNullOrEmpty(roleHint) ? string.Empty : " — " + roleHint;
            bool isEditMode = editService != null && editService.IsEditMode;
            bool unsaved = editService != null && editService.HasUnsavedChanges();

            if (unsaved)
            {
                suffix += " — Unsaved changes";
            }

            this.Text = isEditMode
                ? $"{applicationName} - EDIT MODE ({currentTable}){suffix}"
                : $"{applicationName}{suffix}";
        }

        private bool SaveChangesToDatabase()
        {
            return editService.SaveChangesToDatabase();
        }

        private void DiscardChanges()
        {
            editService.DiscardChanges();
        }

        private void AddNewRecord()
        {
            editService.AddNewRecord();
        }

        private void DeleteSelectedRecord()
        {
            editService.DeleteSelectedRecord();
        }

        private void PerformSearch(string searchText)
        {
            if (originalDataTable == null)
            {
                return;
            }

            if (string.IsNullOrWhiteSpace(searchText) || searchText == SearchPlaceholder)
            {
                ShowAllRecords();
                return;
            }

            if (editService != null && editService.IsEditMode)
            {
                return;
            }

            try
            {
                string escaped = searchText.Trim().Replace("'", "''").ToLowerInvariant();
                var expressions = new List<string>();

                foreach (DataColumn column in originalDataTable.Columns)
                {
                    string name = "[" + column.ColumnName.Replace("]", "]]") + "]";
                    string value = column.DataType == typeof(string)
                        ? name
                        : $"Convert({name}, System.String)";
                    expressions.Add($"{value} LIKE '%{escaped}%'");
                }

                if (expressions.Count == 0)
                {
                    return;
                }

                gridBindingSource.Filter = string.Join(" OR ", expressions);
                isSearchActive = true;
                toolStripStatusLabel1.Text = $"Found {gridBindingSource.Count} records matching '{searchText}'";
                UpdatePrintTitle();
                UpdateEmptyState();
                ResetPagination();
                LogMessage("SEARCH", $"Search performed: '{searchText}' - {gridBindingSource.Count} results found");
            }
            catch (Exception ex)
            {
                ShowUserError("Search Error", "The search could not be completed",
                    "Try a shorter search term or refresh the table.", ex);
            }
        }

        private void ShowAllRecords()
        {
            gridBindingSource.Filter = string.Empty;
            isSearchActive = false;
            toolStripStatusLabel1.Text = $"Displaying all {gridBindingSource.Count} records";
            UpdatePrintTitle();
            UpdateEmptyState();
            ResetPagination();
        }

        private void ClearSearch()
        {
            searchDebounceTimer?.Stop();
            if (modernSearch != null && modernSearch.Text.Length > 0)
            {
                modernSearch.Text = string.Empty;
            }

            searchToolStripTextBox.Text = SearchPlaceholder;
            searchToolStripTextBox.ForeColor = Color.Gray;

            if (originalDataTable != null)
            {
                ShowAllRecords();
            }
        }

        // ========== EVENT HANDLERS ==========

        private void logoutToolStripMenuItem_Click(object sender, EventArgs e)
        {
            LogMessage("USER", "Logout initiated");
            if (editService.CheckForUnsavedChanges())
            {
                LogMessage("USER", "Logout cancelled due to unsaved changes");
                return;
            }

            // Log user logout
            authService?.LogUserLogout(LoginFrm.CurrentUsername);

            LogMessage("USER", "User logged out successfully");
            LogoutRequested?.Invoke();
        }

        private void exitToolStripMenuItem_Click(object sender, EventArgs e)
        {
            LogMessage("SYSTEM", "Application exit initiated");
            if (editService.CheckForUnsavedChanges())
            {
                LogMessage("SYSTEM", "Application exit cancelled due to unsaved changes");
                return;
            }
            LogMessage("SYSTEM", "Application exiting");
            Application.Exit();
        }

        private void displaySuppliesTableToolStripMenuItem_Click(object sender, EventArgs e)
        {
            LogMessage("NAVIGATION", "Switching to supplies table view");
            if (editService.CheckForUnsavedChanges()) return;

            ShowLoadingState("Loading supplies table...", 10);
            DisableEditMode();
            ClearSearch();
            LoadSuppliesData();
        }

        private void displayAssetsTableToolStripMenuItem_Click(object sender, EventArgs e)
        {
            LogMessage("NAVIGATION", "Switching to assets table view");
            if (editService.CheckForUnsavedChanges()) return;

            ShowLoadingState("Loading assets table...", 10);
            DisableEditMode();
            ClearSearch();
            LoadAssetsData();
        }

        private void displayAccountsToolStripMenuItem_Click(object sender, EventArgs e)
        {
            LogMessage("NAVIGATION", "Switching to accounts table view");
            if (editService.CheckForUnsavedChanges()) return;

            ShowLoadingState("Loading accounts table...", 10);
            DisableEditMode();
            ClearSearch();
            LoadAccountsData();
        }

        private void editSuppliesToolStripMenuItem_Click(object sender, EventArgs e)
        {
            LogMessage("EDIT", "Edit supplies mode requested");
            if (currentTable != "Supplies")
            {
                if (editService.CheckForUnsavedChanges()) return;
                ClearSearch();
                LoadSuppliesData();
            }
            EnableEditMode();
        }

        private void editAssetsToolStripMenuItem_Click(object sender, EventArgs e)
        {
            LogMessage("EDIT", "Edit assets mode requested");
            if (currentTable != "Assets")
            {
                if (editService.CheckForUnsavedChanges()) return;
                ClearSearch();
                LoadAssetsData();
            }
            EnableEditMode();
        }

        private void editAccountsToolStripMenuItem_Click(object sender, EventArgs e)
        {
            LogMessage("EDIT", "Edit accounts mode requested");
            if (currentTable != "Accounts")
            {
                if (editService.CheckForUnsavedChanges()) return;
                ClearSearch();
                LoadAccountsData();
            }
            EnableEditMode();
        }

        private void refreshToolStripMenuItem_Click(object sender, EventArgs e)
        {
            if (dataLoadingService == null)
            {
                MessageBox.Show("Data service is not available", "Error",
                               MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            LogMessage("DATA", "Manual refresh requested");
            if (editService.CheckForUnsavedChanges()) return;

            ShowLoadingState("Refreshing data...", 10);
            ClearSearch();

            try
            {
                dataLoadingService.RefreshData(currentTable,
                    dataLoadingService.GetSuppliesTableName(),
                    dataLoadingService.GetAssetsTableName(),
                    ShowLoadingState);

                if (currentTable == "Supplies")
                {
                    LoadSuppliesData();
                }
                else if (currentTable == "Assets")
                {
                    LoadAssetsData();
                }
                else if (currentTable == "Accounts")
                {
                    LoadAccountsData();
                }
            }
            catch (Exception ex)
            {
                ShowErrorState("Refresh failed");
                ShowUserError("Refresh Error", "The inventory could not be refreshed",
                    "Check the database connection and try again.", ex);
            }
        }

        private void changePasswordToolStripMenuItem_Click(object sender, EventArgs e)
        {
            ShowChangePasswordDialog();
        }

        private void ShowChangePasswordDialog()
        {
            try
            {
                LogMessage("USER", "Change password dialog opened");

                using (ChangePasswordDialog dialog = new ChangePasswordDialog())
                {
                    dialog.StartPosition = FormStartPosition.CenterParent;

                    if (dialog.ShowDialog(this) == DialogResult.OK)
                    {
                        string username = dialog.Username;
                        string currentPassword = dialog.CurrentPassword;
                        string newPassword = dialog.NewPassword;

                        if (string.IsNullOrWhiteSpace(username) ||
                            string.IsNullOrWhiteSpace(currentPassword) ||
                            string.IsNullOrWhiteSpace(newPassword))
                        {
                            MessageBox.Show("Please fill in all fields.", "Validation Error",
                                MessageBoxButtons.OK, MessageBoxIcon.Error);
                            return;
                        }

                        ShowLoadingState("Changing password...", 50);

                        // Use AuthService for password change with improved error handling
                        bool passwordChanged = authService.ChangeUserPassword(username, currentPassword, newPassword);

                        if (passwordChanged)
                        {
                            ShowCompletedState("Password changed successfully", 100);
                            MessageBox.Show("Password changed successfully!", "Success",
                                MessageBoxButtons.OK, MessageBoxIcon.Information);
                            LogMessage("USER", $"Password changed successfully for user: {username}");
                        }
                        else
                        {
                            ShowErrorState("Password change failed");
                            MessageBox.Show("Failed to change password. Please check your current password and try again.",
                                "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                            LogMessage("ERROR", $"Password change failed for user: {username}");
                        }
                    }
                }
            }
            catch (SqlException sqlEx)
            {
                LogMessage("ERROR", $"Database error during password change: {sqlEx.Message}");
                ShowErrorState("Database error during password change");
                MessageBox.Show($"A database error occurred: {sqlEx.Message}\n\nPlease try again.",
                    "Database Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            catch (InvalidOperationException ioEx) when (ioEx.Message.Contains("connection"))
            {
                LogMessage("ERROR", $"Connection error during password change: {ioEx.Message}");
                ShowErrorState("Connection error during password change");
                MessageBox.Show($"A connection error occurred: {ioEx.Message}\n\nPlease check your database connection and try again.",
                    "Connection Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            catch (Exception ex)
            {
                LogMessage("ERROR", $"Change password error: {ex.Message}");
                ShowErrorState("Password change error");
                MessageBox.Show($"An unexpected error occurred while changing password: {ex.Message}",
                    "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        // ========== DATA GRID VIEW EVENT HANDLERS ==========

        private void dataGridView1_CellContentClick(object sender, DataGridViewCellEventArgs e)
        {
            // No cell-content buttons are used; edit actions come from the context menu.
        }

        private void dataGridView1_DataError(object sender, DataGridViewDataErrorEventArgs e)
        {
            ShowUserError("Data Error", "The value could not be saved in the grid",
                "Check the value and try again; the details are in the log.", e.Exception);
            e.ThrowException = false;
        }

        private void contextMenuStrip1_Opening(object sender, CancelEventArgs e)
        {
            bool hasSelection = dataGridView1.SelectedRows.Count > 0;
            editSelectedToolStripMenuItem.Enabled = hasSelection && isAdminUser && editService.IsEditMode;
            deleteSelectedToolStripMenuItem.Enabled = hasSelection && isAdminUser && editService.IsEditMode;
        }

        private void addNewToolStripMenuItem_Click(object sender, EventArgs e)
        {
            AddNewRecord();
        }

        private void deleteSelectedToolStripMenuItem_Click(object sender, EventArgs e)
        {
            DeleteSelectedRecord();
        }

        private void saveChangesToolStripMenuItem_Click(object sender, EventArgs e)
        {
            if (SaveChangesToDatabase())
            {
                ShowCompletedState("Changes saved successfully", 100);
                ClearSearch();
            }
        }

        private void cancelChangesToolStripMenuItem_Click(object sender, EventArgs e)
        {
            DiscardChanges();
            ClearSearch();
        }

        private void ViewFrm_FormClosing(object sender, FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing && editService.CheckForUnsavedChanges())
            {
                e.Cancel = true;
                return;
            }

            LogMessage("SYSTEM", "Application closing");
            databaseService?.Dispose();
            printExportService?.Dispose();
            loggingService?.Dispose();
        }

        private void searchToolStripTextBox_Enter(object sender, EventArgs e)
        {
            if (searchToolStripTextBox.Text == SearchPlaceholder)
            {
                searchToolStripTextBox.Text = "";
                searchToolStripTextBox.ForeColor = Color.Black;
            }
        }

        private void searchToolStripTextBox_Leave(object sender, EventArgs e)
        {
            if (string.IsNullOrWhiteSpace(searchToolStripTextBox.Text))
            {
                searchToolStripTextBox.Text = SearchPlaceholder;
                searchToolStripTextBox.ForeColor = Color.Gray;
            }
        }

        private void searchToolStripTextBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                searchDebounceTimer?.Stop();
                PerformSearch(searchToolStripTextBox.Text);
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
            else if (e.KeyCode == Keys.Escape)
            {
                ClearSearch();
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
        }

        private void searchToolStripTextBox_TextChanged(object sender, EventArgs e)
        {
            if (searchDebounceTimer == null)
            {
                return;
            }

            searchDebounceTimer.Stop();

            if (editService != null && editService.IsEditMode)
            {
                return;
            }

            string text = searchToolStripTextBox.Text;
            if (text == SearchPlaceholder || string.IsNullOrWhiteSpace(text))
            {
                ShowAllRecords();
            }
            else
            {
                searchDebounceTimer.Start();
            }
        }

        private void SearchDebounceTimer_Tick(object sender, EventArgs e)
        {
            searchDebounceTimer.Stop();
            PerformSearch(searchToolStripTextBox.Text);
        }
    }

    // Enhanced Change Password Dialog with better validation
    public class ChangePasswordDialog : Form
    {
        private TextBox txtUsername;
        private TextBox txtCurrentPassword;
        private TextBox txtNewPassword;
        private TextBox txtConfirmPassword;
        private System.Windows.Forms.Button btnConfirm;
        private System.Windows.Forms.Button btnCancel;
        private System.Windows.Forms.Label lblUsername;
        private System.Windows.Forms.Label lblCurrentPassword;
        private System.Windows.Forms.Label lblNewPassword;
        private System.Windows.Forms.Label lblConfirmPassword;

        public string Username => txtUsername.Text.Trim();
        public string CurrentPassword => txtCurrentPassword.Text;
        public string NewPassword => txtNewPassword.Text;

        public ChangePasswordDialog()
        {
            InitializeComponent();
        }

        private void InitializeComponent()
        {
            this.Size = new Size(350, 300);
            this.Text = "Change Password";
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.StartPosition = FormStartPosition.CenterParent;

            lblUsername = new System.Windows.Forms.Label { Text = "Username:", Location = new Point(20, 20), Size = new Size(100, 20) };
            txtUsername = new TextBox { Location = new Point(120, 20), Size = new Size(180, 20) };

            lblCurrentPassword = new System.Windows.Forms.Label { Text = "Current Password:", Location = new Point(20, 60), Size = new Size(100, 20) };
            txtCurrentPassword = new TextBox { Location = new Point(120, 60), Size = new Size(180, 20), UseSystemPasswordChar = true };

            lblNewPassword = new System.Windows.Forms.Label { Text = "New Password:", Location = new Point(20, 100), Size = new Size(100, 20) };
            txtNewPassword = new TextBox { Location = new Point(120, 100), Size = new Size(180, 20), UseSystemPasswordChar = true };

            lblConfirmPassword = new System.Windows.Forms.Label { Text = "Confirm Password:", Location = new Point(20, 140), Size = new Size(100, 20) };
            txtConfirmPassword = new TextBox { Location = new Point(120, 140), Size = new Size(180, 20), UseSystemPasswordChar = true };

            btnConfirm = new System.Windows.Forms.Button { Text = "Confirm", Location = new Point(120, 190), Size = new Size(80, 30) };
            btnCancel = new System.Windows.Forms.Button { Text = "Cancel", Location = new Point(220, 190), Size = new Size(80, 30) };

            btnConfirm.Click += (s, e) => ValidateAndConfirm();
            btnCancel.Click += (s, e) => { this.DialogResult = DialogResult.Cancel; this.Close(); };

            this.Controls.AddRange(new Control[] {
                lblUsername, txtUsername,
                lblCurrentPassword, txtCurrentPassword,
                lblNewPassword, txtNewPassword,
                lblConfirmPassword, txtConfirmPassword,
                btnConfirm, btnCancel
            });

            // Auto-populate username if available
            if (!string.IsNullOrEmpty(LoginFrm.CurrentUsername))
            {
                txtUsername.Text = LoginFrm.CurrentUsername;
                txtUsername.ReadOnly = true;
                txtUsername.BackColor = SystemColors.Control;
            }
        }

        private void ValidateAndConfirm()
        {
            if (string.IsNullOrWhiteSpace(txtUsername.Text))
            {
                MessageBox.Show("Please enter your username.", "Validation Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                txtUsername.Focus();
                return;
            }

            if (string.IsNullOrWhiteSpace(txtCurrentPassword.Text))
            {
                MessageBox.Show("Please enter your current password.", "Validation Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                txtCurrentPassword.Focus();
                return;
            }

            if (string.IsNullOrWhiteSpace(txtNewPassword.Text))
            {
                MessageBox.Show("Please enter a new password.", "Validation Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                txtNewPassword.Focus();
                return;
            }

            if (txtNewPassword.Text.Length < 6)
            {
                MessageBox.Show("New password must be at least 6 characters long.", "Validation Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                txtNewPassword.Focus();
                return;
            }

            if (txtNewPassword.Text != txtConfirmPassword.Text)
            {
                MessageBox.Show("New password and confirmation password do not match.", "Validation Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                txtConfirmPassword.Focus();
                txtConfirmPassword.SelectAll();
                return;
            }

            if (txtNewPassword.Text == txtCurrentPassword.Text)
            {
                MessageBox.Show("New password must be different from current password.", "Validation Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                txtNewPassword.Focus();
                txtNewPassword.SelectAll();
                return;
            }

            this.DialogResult = DialogResult.OK;
            this.Close();
        }
    }
}