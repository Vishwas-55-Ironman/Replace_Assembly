using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using ReplaceAssy.Models;
using ReplaceAssy.Services;

namespace ReplaceAssy
{
    public sealed class MainForm : Form
    {
        private readonly PdmVaultService _pdmVaultService = new PdmVaultService();
        private readonly SolidWorksAssemblyService _solidWorksService = new SolidWorksAssemblyService();

        private readonly ComboBox _vaultComboBox = new ComboBox();
        private readonly TextBox _currentAssemblyTextBox = new TextBox();
        private readonly TextBox _replacementAssemblyTextBox = new TextBox();
        private readonly CheckBox _replaceAllCheckBox = new CheckBox();
        private readonly Button _loadVaultsButton = new Button();
        private readonly Button _loadComponentsButton = new Button();
        private readonly Button _checkOutButton = new Button();
        private readonly Button _checkInButton = new Button();
        private readonly Button _replaceButton = new Button();
        private readonly ListBox _componentListBox = new ListBox();
        private readonly TextBox _statusTextBox = new TextBox();
        private bool _hasActiveAssemblyPdmState;
        private bool _activeAssemblyCheckedOut;

        public MainForm()
        {
            BuildUi();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            LoadVaults();
        }

        private void BuildUi()
        {
            Text = "Replace Component from SOLIDWORKS PDM";
            StartPosition = FormStartPosition.CenterScreen;
            MinimumSize = new Size(900, 620);
            Size = new Size(980, 680);

            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(16),
                ColumnCount = 1,
                RowCount = 4
            };
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 55));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 45));

            var title = new Label
            {
                AutoSize = true,
                Text = "Replace assembly/part in active SOLIDWORKS assembly",
                Font = new Font(Font.FontFamily, 15, FontStyle.Bold),
                Margin = new Padding(0, 0, 0, 12)
            };

            root.Controls.Add(title, 0, 0);
            root.Controls.Add(CreateInputPanel(), 0, 1);
            root.Controls.Add(CreateComponentPanel(), 0, 2);
            root.Controls.Add(CreateStatusPanel(), 0, 3);

            Controls.Add(root);
        }

        private Control CreateInputPanel()
        {
            var panel = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                ColumnCount = 4,
                Margin = new Padding(0, 0, 0, 12)
            };
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 170));
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 145));
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 155));

            _vaultComboBox.Dock = DockStyle.Fill;
            _vaultComboBox.DropDownStyle = ComboBoxStyle.DropDownList;
            _vaultComboBox.SelectedIndexChanged += delegate { RefreshActiveAssemblyPdmStateIfPossible(); };

            _currentAssemblyTextBox.Dock = DockStyle.Fill;
            _replacementAssemblyTextBox.Dock = DockStyle.Fill;

            _replaceAllCheckBox.Text = "Replace all instances";
            _replaceAllCheckBox.Checked = true;
            _replaceAllCheckBox.AutoSize = true;

            _loadVaultsButton.Text = "Refresh vaults";
            _loadVaultsButton.Dock = DockStyle.Fill;
            _loadVaultsButton.Click += delegate { LoadVaults(); };

            _replaceButton.Text = "Search and replace";
            _replaceButton.Dock = DockStyle.Fill;
            _replaceButton.Click += delegate { ReplaceAssembly(); };

            AddRow(panel, 0, "PDM vault", _vaultComboBox);
            panel.Controls.Add(_loadVaultsButton, 2, 0);
            panel.Controls.Add(_replaceButton, 3, 0);

            AddRow(panel, 1, "Search In Assembly", _currentAssemblyTextBox);
            AddRow(panel, 2, "Replace with", _replacementAssemblyTextBox);
            panel.Controls.Add(_replaceAllCheckBox, 1, 3);
            panel.SetColumnSpan(_replaceAllCheckBox, 3);

            return panel;
        }

        private Control CreateComponentPanel()
        {
            var panel = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                Margin = new Padding(0, 0, 0, 12)
            };
            panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            var topBar = new FlowLayoutPanel
            {
                AutoSize = true,
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false
            };

            var label = new Label
            {
                AutoSize = true,
                Text = "Top-level components in active assembly",
                Font = new Font(Font.FontFamily, 10, FontStyle.Bold),
                Margin = new Padding(0, 7, 14, 0)
            };

            _loadComponentsButton.Text = "Read active assembly";
            _loadComponentsButton.AutoSize = true;
            _loadComponentsButton.Click += delegate { LoadComponents(); };

            ConfigureActionButton(_loadComponentsButton, Color.FromArgb(245, 247, 250), Color.FromArgb(32, 40, 52));

            _checkOutButton.Text = "Check out";
            _checkOutButton.AutoSize = true;
            _checkOutButton.Click += delegate { CheckOutActiveAssembly(); };
            ConfigureActionButton(_checkOutButton, Color.FromArgb(37, 99, 235), Color.White);

            _checkInButton.Text = "Check in";
            _checkInButton.AutoSize = true;
            _checkInButton.Click += delegate { CheckInActiveAssembly(); };
            ConfigureActionButton(_checkInButton, Color.FromArgb(22, 163, 74), Color.White);

            _componentListBox.Dock = DockStyle.Fill;
            _componentListBox.HorizontalScrollbar = true;
            _componentListBox.DoubleClick += delegate { FillCurrentAssemblyFromSelection(); };

            topBar.Controls.Add(label);
            topBar.Controls.Add(_loadComponentsButton);
            topBar.Controls.Add(_checkOutButton);
            topBar.Controls.Add(_checkInButton);
            ApplyCheckoutButtonsState();

            panel.Controls.Add(topBar, 0, 0);
            panel.Controls.Add(_componentListBox, 0, 1);

            return panel;
        }

        private Control CreateStatusPanel()
        {
            var panel = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2
            };
            panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            var label = new Label
            {
                AutoSize = true,
                Text = "Status",
                Font = new Font(Font.FontFamily, 10, FontStyle.Bold),
                Margin = new Padding(0, 0, 0, 6)
            };

            _statusTextBox.Dock = DockStyle.Fill;
            _statusTextBox.Multiline = true;
            _statusTextBox.ReadOnly = true;
            _statusTextBox.ScrollBars = ScrollBars.Vertical;

            panel.Controls.Add(label, 0, 0);
            panel.Controls.Add(_statusTextBox, 0, 1);

            return panel;
        }

        private static void AddRow(TableLayoutPanel panel, int row, string labelText, Control control)
        {
            panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            panel.Controls.Add(new Label
            {
                AutoSize = true,
                Text = labelText,
                Anchor = AnchorStyles.Left,
                Margin = new Padding(0, 7, 8, 7)
            }, 0, row);

            control.Margin = new Padding(0, 3, 8, 3);
            panel.Controls.Add(control, 1, row);
        }

        private static void ConfigureActionButton(Button button, Color backColor, Color foreColor)
        {
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderSize = 0;
            button.BackColor = backColor;
            button.ForeColor = foreColor;
            button.Padding = new Padding(12, 5, 12, 5);
            button.Margin = new Padding(0, 0, 8, 8);
        }

        private void LoadVaults()
        {
            RunWithStatus("Reading PDM vault views...", delegate
            {
                IReadOnlyList<PdmVaultView> vaults = _pdmVaultService.GetVaultViews();
                _vaultComboBox.Items.Clear();
                foreach (PdmVaultView vault in vaults)
                {
                    _vaultComboBox.Items.Add(vault);
                }

                if (_vaultComboBox.Items.Count > 0)
                {
                    _vaultComboBox.SelectedIndex = 0;
                }

                Log(vaults.Count == 0
                    ? "No PDM vault views found on this workstation."
                    : "Loaded " + vaults.Count + " vault view(s).");

                RefreshActiveAssemblyPdmStateIfPossible();
            });
        }

        private void LoadComponents()
        {
            RunWithStatus("Reading active SOLIDWORKS assembly...", delegate
            {
                IReadOnlyList<AssemblyComponentInfo> components = _solidWorksService.GetTopLevelComponents();
                _componentListBox.Items.Clear();
                foreach (AssemblyComponentInfo component in components)
                {
                    _componentListBox.Items.Add(component);
                }

                Log("Loaded " + components.Count + " top-level component(s).");
                RefreshActiveAssemblyPdmState();
            });
        }

        private void CheckOutActiveAssembly()
        {
            if (!ValidateVault(out PdmVaultView vault))
            {
                return;
            }

            RunWithStatus("Checking out active assembly...", delegate
            {
                string activeAssemblyPath = _solidWorksService.GetActiveAssemblyPath();
                _pdmVaultService.CheckOutFile(vault.Name, activeAssemblyPath, Handle);
                Log("Checked out: " + Path.GetFileName(activeAssemblyPath));
                RefreshActiveAssemblyPdmState();
            });
        }

        private void CheckInActiveAssembly()
        {
            if (!ValidateVault(out PdmVaultView vault))
            {
                return;
            }

            RunWithStatus("Checking in active assembly...", delegate
            {
                string activeAssemblyPath = _solidWorksService.GetActiveAssemblyPath();
                _pdmVaultService.CheckInFile(vault.Name, activeAssemblyPath, Handle);
                Log("Checked in: " + Path.GetFileName(activeAssemblyPath));
                RefreshActiveAssemblyPdmState();
            });
        }

        private void ReplaceAssembly()
        {
            if (!ValidateInputs(out PdmVaultView vault, out string currentAssembly, out string replacementAssembly))
            {
                return;
            }

            RunWithStatus("Searching and replacing component...", delegate
            {
                Log("Searching vault '" + vault.Name + "' for '" + replacementAssembly + "'...");
                string replacementPath = _pdmVaultService.FindComponentInVault(vault.Name, replacementAssembly, Handle);
                Log("Replacement file found: " + replacementPath);

                _solidWorksService.ReplaceTopLevelComponent(currentAssembly, replacementPath, _replaceAllCheckBox.Checked);
                Log("Replacement completed. Rebuild and check mates in SOLIDWORKS before saving.");

                LoadComponents();
            });
        }

        private bool ValidateInputs(out PdmVaultView vault, out string currentAssembly, out string replacementAssembly)
        {
            ValidateVault(out vault);
            currentAssembly = _currentAssemblyTextBox.Text.Trim();
            replacementAssembly = _replacementAssemblyTextBox.Text.Trim();

            if (vault == null)
            {
                return false;
            }

            if (string.IsNullOrWhiteSpace(currentAssembly) || string.IsNullOrWhiteSpace(replacementAssembly))
            {
                MessageBox.Show(this, "Enter current component number and replacement component number.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }

            return true;
        }

        private bool ValidateVault(out PdmVaultView vault)
        {
            vault = _vaultComboBox.SelectedItem as PdmVaultView;
            if (vault == null)
            {
                MessageBox.Show(this, "Select a PDM vault.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }

            return true;
        }

        private void FillCurrentAssemblyFromSelection()
        {
            var component = _componentListBox.SelectedItem as AssemblyComponentInfo;
            if (component == null)
            {
                return;
            }

            string number = Path.GetFileNameWithoutExtension(component.FilePath);
            _currentAssemblyTextBox.Text = string.IsNullOrWhiteSpace(number) ? component.Name : number;
        }

        private void RunWithStatus(string startMessage, Action action)
        {
            try
            {
                SetBusy(true);
                Log(startMessage);
                action();
            }
            catch (Exception ex)
            {
                Log("ERROR: " + ex.Message);
                MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                SetBusy(false);
            }
        }

        private void SetBusy(bool busy)
        {
            _loadVaultsButton.Enabled = !busy;
            _loadComponentsButton.Enabled = !busy;
            _replaceButton.Enabled = !busy;
            if (busy)
            {
                _checkOutButton.Enabled = false;
                _checkInButton.Enabled = false;
            }
            else
            {
                ApplyCheckoutButtonsState();
            }

            Cursor = busy ? Cursors.WaitCursor : Cursors.Default;
        }

        private void RefreshActiveAssemblyPdmStateIfPossible()
        {
            if (_vaultComboBox.SelectedItem == null)
            {
                ResetActiveAssemblyPdmState();
                return;
            }

            try
            {
                RefreshActiveAssemblyPdmState();
            }
            catch
            {
                ResetActiveAssemblyPdmState();
            }
        }

        private void RefreshActiveAssemblyPdmState()
        {
            if (!ValidateVault(out PdmVaultView vault))
            {
                ResetActiveAssemblyPdmState();
                return;
            }

            string activeAssemblyPath = _solidWorksService.GetActiveAssemblyPath();
            _activeAssemblyCheckedOut = _pdmVaultService.IsFileCheckedOut(vault.Name, activeAssemblyPath, Handle);
            _hasActiveAssemblyPdmState = true;
            Log("Active assembly is " + (_activeAssemblyCheckedOut ? "checked out" : "checked in") + ": " + Path.GetFileName(activeAssemblyPath));
            ApplyCheckoutButtonsState();
        }

        private void ResetActiveAssemblyPdmState()
        {
            _hasActiveAssemblyPdmState = false;
            _activeAssemblyCheckedOut = false;
            ApplyCheckoutButtonsState();
        }

        private void ApplyCheckoutButtonsState()
        {
            _checkOutButton.Enabled = _hasActiveAssemblyPdmState && !_activeAssemblyCheckedOut;
            _checkInButton.Enabled = _hasActiveAssemblyPdmState && _activeAssemblyCheckedOut;
        }

        private void Log(string message)
        {
            _statusTextBox.AppendText("[" + DateTime.Now.ToString("HH:mm:ss") + "] " + message + Environment.NewLine);
        }
    }
}
