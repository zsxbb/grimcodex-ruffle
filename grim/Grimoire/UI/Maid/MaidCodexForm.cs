using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using DarkUI.Controls;
using Grimoire.Game;
using Grimoire.Game.Data;
using Grimoire.Networking;
using Grimoire.Tools;
using Grimoire.Tools.Maid;

namespace Grimoire.UI.Maid
{
    public class MaidCodexForm : GrimDarkForm
    {
        private static MaidCodexForm _instance;
        public static MaidCodexForm Instance => (_instance == null || _instance.IsDisposed) ? (_instance = new MaidCodexForm()) : _instance;

        private readonly List<MaidCodexAccountPane> _panes = new List<MaidCodexAccountPane>();

        private TableLayoutPanel _topBar;
        private DarkButton _btnAddAccount;
        private DarkButton _btnRemoveAccount;
        private DarkButton _btnStartAll;
        private DarkButton _btnStopAll;
        private ThemedTabControl _tabAccounts;
        private bool _suppressSave;

        public static bool IsAnyWorkerRunning
        {
            get
            {
                try
                {
                    return _instance != null && !_instance.IsDisposed && _instance._panes.Any(p => p.IsRunning);
                }
                catch
                {
                    return false;
                }
            }
        }

        private MaidCodexForm()
        {
            InitializeLayout();
            LoadSavedAccounts();
        }

        private void InitializeLayout()
        {
            this.SuspendLayout();

            this.AutoScaleDimensions = new SizeF(96F, 96F);
            this.AutoScaleMode = AutoScaleMode.Dpi;
            this.Text = "Maid Codex";
            this.ClientSize = new Size(445, 425);
            this.MinimumSize = new Size(415, 390);
            this.StartPosition = FormStartPosition.CenterScreen;
            this.FormBorderStyle = FormBorderStyle.Sizable;
            this.MaximizeBox = false;
            this.TopMost = true;
            this.FormClosing += MaidCodexForm_FormClosing;
            ApplyAppLogoIcon();

            _topBar = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 5,
                RowCount = 1,
                Padding = new Padding(10, 8, 10, 6),
                Margin = Padding.Empty
            };
            _topBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            _topBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            _topBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            _topBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            _topBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            _topBar.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            _btnAddAccount = CreateCompactButton("+ Add", 66);
            _btnAddAccount.Margin = new Padding(0, 0, 6, 0);
            _btnAddAccount.Click += (s, e) => AddNewAccountTab();

            _btnRemoveAccount = CreateCompactButton("Remove", 72);
            _btnRemoveAccount.Margin = new Padding(0);
            _btnRemoveAccount.Click += (s, e) => RemoveSelectedAccountTab();

            _btnStartAll = CreateCompactButton("Start All", 74);
            _btnStartAll.Margin = new Padding(0, 0, 6, 0);
            _btnStartAll.Click += async (s, e) => await StartAllAsync();

            _btnStopAll = CreateCompactButton("Stop All", 72);
            _btnStopAll.Margin = new Padding(0);
            _btnStopAll.Click += (s, e) => StopAllWorkers();

            _topBar.Controls.Add(_btnAddAccount, 0, 0);
            _topBar.Controls.Add(_btnRemoveAccount, 1, 0);
            _topBar.Controls.Add(_btnStartAll, 3, 0);
            _topBar.Controls.Add(_btnStopAll, 4, 0);

            _tabAccounts = new ThemedTabControl
            {
                Dock = DockStyle.Fill,
                Padding = new Point(12, 4),
                Margin = Padding.Empty
            };

            this.Controls.Add(_tabAccounts);
            this.Controls.Add(_topBar);

            this.ResumeLayout(false);
            this.PerformLayout();
        }

        private static DarkButton CreateCompactButton(string text, int minWidth)
        {
            return new DarkButton
            {
                Text = text,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                MinimumSize = new Size(minWidth, 25),
                Padding = new Padding(8, 2, 8, 2),
                Anchor = AnchorStyles.Left | AnchorStyles.Right
            };
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            foreach (var pane in _panes)
            {
                pane.ApplyPostThemeTweaks();
                pane.RefreshDetectedServer();
            }
            _tabAccounts.SyncTabPages();
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (this.Visible)
            {
                if (_tabAccounts != null && !_tabAccounts.IsDisposed)
                    _tabAccounts.SyncTabPages();
                foreach (var pane in _panes)
                {
                    pane.RefreshDetectedServer();
                }
            }
        }

        private void MaidCodexForm_FormClosing(object sender, FormClosingEventArgs e)
        {
            // Closing from the Windows taskbar thumbnail sends WM_CLOSE directly, which
            // WinForms reports as CloseReason.TaskManagerClosing rather than UserClosing.
            if (e.CloseReason == CloseReason.UserClosing || e.CloseReason == CloseReason.TaskManagerClosing)
            {
                SaveAccounts();
                e.Cancel = true;
                this.Hide();
            }
        }

        private void LoadSavedAccounts()
        {
            _suppressSave = true;
            try
            {
                var saved = MaidCodexStore.Load();
                foreach (var cfg in saved)
                {
                    AddAccountTabInternal(cfg, select: false);
                }
                if (_tabAccounts.TabPages.Count > 0)
                    _tabAccounts.SelectedIndex = 0;
            }
            finally
            {
                _suppressSave = false;
            }
        }

        private void AddNewAccountTab()
        {
            var cfg = new MaidCodexAccountConfig
            {
                ServerName = ResolveMainServerName(),
                StartHidden = true
            };
            try
            {
                if (Player.IsLoggedIn && !string.IsNullOrWhiteSpace(Player.Username))
                    cfg.MasterIgn = Player.Username;
            }
            catch { }

            AddAccountTabInternal(cfg, select: true);
            SaveAccounts();
        }

        private void AddAccountTabInternal(MaidCodexAccountConfig config, bool select)
        {
            int idx = _panes.Count + 1;
            var page = new TabPage(config.GetDisplayTitle(idx))
            {
                BackColor = UISkinManager.BaseColor,
                Padding = Padding.Empty
            };

            var pane = new MaidCodexAccountPane(config, page, idx, SaveAccounts, ResolveMainServerName);
            page.Controls.Add(pane);

            _panes.Add(pane);
            _tabAccounts.TabPages.Add(page);

            if (this.IsHandleCreated)
            {
                UISkinManager.ApplyThemeToControl(page);
                pane.ApplyPostThemeTweaks();
            }

            if (select)
                _tabAccounts.SelectedTab = page;

            _tabAccounts.SyncTabPages();
        }

        private void RemoveSelectedAccountTab()
        {
            if (_tabAccounts.SelectedTab == null || _panes.Count == 0)
                return;

            int idx = _tabAccounts.SelectedIndex;
            if (idx < 0 || idx >= _panes.Count)
                return;

            var pane = _panes[idx];
            if (pane.IsRunning)
            {
                var res = MessageBox.Show(
                    $"Account '{pane.Config.GetDisplayTitle(idx + 1)}' is currently running. Stop and remove this tab?",
                    "Remove Account",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question);
                if (res != DialogResult.Yes)
                    return;
                pane.StopWorker(forceKillAfterTimeout: true);
            }

            TabPage page = pane.HostPage;
            _panes.RemoveAt(idx);
            _tabAccounts.TabPages.Remove(page);
            pane.Dispose();
            page.Dispose();

            if (_panes.Count == 0)
            {
                AddAccountTabInternal(new MaidCodexAccountConfig(), select: true);
            }
            else
            {
                for (int i = 0; i < _panes.Count; i++)
                    _panes[i].UpdateTabIndex(i + 1);
                _tabAccounts.SelectedIndex = Math.Min(idx, _tabAccounts.TabPages.Count - 1);
            }

            SaveAccounts();
        }

        private async Task StartAllAsync()
        {
            SaveAccounts();
            foreach (var pane in _panes.ToList())
            {
                if (!string.IsNullOrWhiteSpace(pane.Config.Username) &&
                    !string.IsNullOrWhiteSpace(pane.Config.Password))
                {
                    bool wasRunning = pane.IsRunning;
                    pane.TriggerEnableBoth();
                    if (!wasRunning && pane.IsRunning)
                        await Task.Delay(500);
                }
            }
        }

        private void StopAllWorkers()
        {
            foreach (var pane in _panes.ToList())
            {
                if (pane.IsRunning || pane.HasAnyModeEnabled)
                    pane.StopWorker(forceKillAfterTimeout: true);
            }
        }

        public static void ShutdownAllWorkers()
        {
            if (_instance == null)
                return;
            try
            {
                _instance.SaveAccounts();
                foreach (var pane in _instance._panes.ToList())
                {
                    pane.StopSync();
                }
            }
            catch { }
        }

        private void SaveAccounts()
        {
            if (_suppressSave)
                return;

            try
            {
                var configs = _panes.Select(p => p.Config).ToList();
                MaidCodexStore.Save(configs);
            }
            catch { }
        }

        private static string ResolveMainServerName()
        {
            try
            {
                if (Player.IsLoggedIn)
                {
                    string raw = Flash.GetGameObject("objServerInfo.sName");
                    if (!string.IsNullOrEmpty(raw) && raw != "null")
                    {
                        string cleaned = raw.Trim('"').Trim();
                        if (!string.IsNullOrEmpty(cleaned))
                            return cleaned;
                    }

                    string ip = Proxy.Instance?.ServerAddress;
                    if (!string.IsNullOrEmpty(ip) && Root.Instance?.changeServerList != null)
                    {
                        foreach (object item in Root.Instance.changeServerList.Items)
                        {
                            if (item is Server srv &&
                                !string.IsNullOrEmpty(srv.Ip) &&
                                srv.Ip.Equals(ip, StringComparison.OrdinalIgnoreCase) &&
                                !string.IsNullOrEmpty(srv.Name))
                            {
                                return srv.Name;
                            }
                        }
                    }

                    if (Root.Instance?.changeServerList?.SelectedItem is Server selSrv &&
                        !string.IsNullOrWhiteSpace(selSrv.Name))
                    {
                        return selSrv.Name.Trim();
                    }
                }
            }
            catch { }

            return "Yorumi";
        }

        private sealed class MaidCodexAccountPane : Panel
        {
            [DllImport("user32.dll", CharSet = CharSet.Unicode)]
            private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lParam);
            private const int EM_SETCUEBANNER = 0x1501;

            public MaidCodexAccountConfig Config { get; }
            public TabPage HostPage { get; }

            private int _tabIndex;
            private readonly Action _onConfigChanged;
            private readonly Func<string> _resolveMainServer;

            private TableLayoutPanel _rootLayout;
            private TableLayoutPanel _formColumns;
            private TableLayoutPanel _fieldsGrid;
            private DarkGroupBox _grpOptions;
            private TableLayoutPanel _actionBar;

            private DarkTextBox _txtUsername;
            private DarkTextBox _txtPassword;
            private DarkButton _btnTogglePassword;
            private DarkTextBox _txtClass;
            private DarkCheckBox _chkAntiCounter;
            private DarkTextBox _txtMasterIgn;
            private DarkButton _btnUseMainIgn;
            private DarkCheckBox _chkCopyWalk;
            private DarkComboBox _cmbServer;
            private DarkButton _btnUseMainServer;
            private DarkTextBox _txtSkillCombo;
            private DarkCheckBox _chkWaitSkill;
            private DarkTextBox _txtJoinMap;
            private DarkButton _btnJoinMap;

            private DarkCheckBox _chkAutoGoto;
            private DarkCheckBox _chkAutoAttack;
            private DarkButton _btnApplyLive;

            private TableLayoutPanel _statusBar;
            private DarkLabel _lblStatus;
            private Label _lblClearLogs;
            private TextBox _txtLog;
            private readonly Queue<string> _logLines = new Queue<string>();
            private const int MaxLogLines = 12;

            private readonly object _clientLock = new object();
            private MaidCodexSocketClient _client;
            private volatile bool _isRunning;
            private bool _suppressEnableEvent;
            private bool _suppressServerEvent;
            private bool _userPickedServer;

            public bool IsRunning => _isRunning;
            public bool HasAnyModeEnabled =>
                (_chkAutoGoto != null && !_chkAutoGoto.IsDisposed && _chkAutoGoto.Checked) ||
                (_chkAutoAttack != null && !_chkAutoAttack.IsDisposed && _chkAutoAttack.Checked);

            public MaidCodexAccountPane(
                MaidCodexAccountConfig config,
                TabPage hostPage,
                int tabIndex,
                Action onConfigChanged,
                Func<string> resolveMainServer)
            {
                Config = config;
                HostPage = hostPage;
                _tabIndex = tabIndex;
                _onConfigChanged = onConfigChanged;
                _resolveMainServer = resolveMainServer;

                this.Dock = DockStyle.Fill;
                this.Padding = Padding.Empty;

                BuildControls();
                BindConfigValues();
                RefreshTabTitle();
            }

            private void BuildControls()
            {
                this.SuspendLayout();

                _rootLayout = new TableLayoutPanel
                {
                    Dock = DockStyle.Fill,
                    ColumnCount = 1,
                    RowCount = 4,
                    Padding = new Padding(10, 8, 10, 8),
                    Margin = Padding.Empty
                };
                _rootLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
                _rootLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));       // Form fields
                _rootLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));       // Pill toggle & actions
                _rootLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));       // Compact status line
                _rootLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));  // Activity log

                // 1. Two-column form section: Left = all inputs & action buttons, Right = Options card
                _formColumns = new TableLayoutPanel
                {
                    Dock = DockStyle.Top,
                    AutoSize = true,
                    AutoSizeMode = AutoSizeMode.GrowAndShrink,
                    ColumnCount = 2,
                    RowCount = 1,
                    Margin = Padding.Empty,
                    Padding = Padding.Empty
                };
                _formColumns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
                _formColumns.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 114F));
                _formColumns.RowStyles.Add(new RowStyle(SizeType.AutoSize));

                _fieldsGrid = new TableLayoutPanel
                {
                    Dock = DockStyle.Top,
                    AutoSize = true,
                    AutoSizeMode = AutoSizeMode.GrowAndShrink,
                    ColumnCount = 3,
                    RowCount = 7,
                    Margin = Padding.Empty,
                    Padding = Padding.Empty
                };
                _fieldsGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
                _fieldsGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
                _fieldsGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
                for (int r = 0; r < 7; r++)
                    _fieldsGrid.RowStyles.Add(new RowStyle(SizeType.AutoSize));

                // Row 0: Username
                var lblUser = CreateFieldLabel("Username");
                _txtUsername = new DarkTextBox
                {
                    Dock = DockStyle.Fill,
                    Margin = new Padding(0, 3, 0, 4)
                };
                _txtUsername.TextChanged += (s, e) =>
                {
                    Config.Username = _txtUsername.Text.Trim();
                    RefreshTabTitle();
                    _onConfigChanged?.Invoke();
                };
                _fieldsGrid.Controls.Add(lblUser, 0, 0);
                _fieldsGrid.Controls.Add(_txtUsername, 1, 0);
                _fieldsGrid.SetColumnSpan(_txtUsername, 2);

                // Row 1: Password + Show
                var lblPass = CreateFieldLabel("Password");
                _txtPassword = new DarkTextBox
                {
                    Dock = DockStyle.Fill,
                    UseSystemPasswordChar = true,
                    Margin = new Padding(0, 3, 6, 4)
                };
                _txtPassword.TextChanged += (s, e) =>
                {
                    Config.Password = _txtPassword.Text;
                    _onConfigChanged?.Invoke();
                };

                _btnTogglePassword = CreateCompactButton("Show", 52);
                _btnTogglePassword.Margin = new Padding(0, 2, 0, 3);
                _btnTogglePassword.Click += (s, e) =>
                {
                    _txtPassword.UseSystemPasswordChar = !_txtPassword.UseSystemPasswordChar;
                    _btnTogglePassword.Text = _txtPassword.UseSystemPasswordChar ? "Show" : "Hide";
                };
                _fieldsGrid.Controls.Add(lblPass, 0, 1);
                _fieldsGrid.Controls.Add(_txtPassword, 1, 1);
                _fieldsGrid.Controls.Add(_btnTogglePassword, 2, 1);

                // Row 2: Class (by name)
                var lblClass = CreateFieldLabel("Class");
                _txtClass = new DarkTextBox
                {
                    Dock = DockStyle.Fill,
                    Margin = new Padding(0, 3, 0, 4)
                };
                _txtClass.TextChanged += (s, e) =>
                {
                    Config.ClassName = _txtClass.Text.Trim();
                    _onConfigChanged?.Invoke();
                };

                _fieldsGrid.Controls.Add(lblClass, 0, 2);
                _fieldsGrid.Controls.Add(_txtClass, 1, 2);
                _fieldsGrid.SetColumnSpan(_txtClass, 2);

                // Row 3: Skill Combo (directly under Class)
                var lblCombo = CreateFieldLabel("Skill Combo");
                _txtSkillCombo = new DarkTextBox
                {
                    Dock = DockStyle.Fill,
                    Font = new Font("Consolas", 8.5f),
                    Margin = new Padding(0, 3, 0, 4)
                };
                _txtSkillCombo.TextChanged += (s, e) =>
                {
                    Config.SkillCombo = _txtSkillCombo.Text.Trim();
                    _onConfigChanged?.Invoke();
                };

                _fieldsGrid.Controls.Add(lblCombo, 0, 3);
                _fieldsGrid.Controls.Add(_txtSkillCombo, 1, 3);
                _fieldsGrid.SetColumnSpan(_txtSkillCombo, 2);

                // Row 4: Join Map (manual / locked zone, e.g. mapname-1945)
                var lblJoinMap = CreateFieldLabel("Join Map");
                _txtJoinMap = new DarkTextBox
                {
                    Dock = DockStyle.Fill,
                    Margin = new Padding(0, 3, 6, 4)
                };
                _txtJoinMap.HandleCreated += (s, e) =>
                {
                    try { SendMessage(_txtJoinMap.Handle, EM_SETCUEBANNER, (IntPtr)1, "mapname-1945"); } catch { }
                };

                _btnJoinMap = CreateCompactButton("Join", 52);
                _btnJoinMap.Enabled = false;
                _btnJoinMap.Margin = new Padding(0, 2, 0, 3);
                _btnJoinMap.Click += (s, e) =>
                {
                    if (!_isRunning) return;
                    string target = _txtJoinMap.Text.Trim();
                    if (string.IsNullOrWhiteSpace(target))
                    {
                        AppendLog("Enter map-room first (e.g. mapname-1945).");
                        return;
                    }
                    MaidCodexSocketClient client;
                    lock (_clientLock) client = _client;
                    client?.RequestManualJoin(target);
                };

                _fieldsGrid.Controls.Add(lblJoinMap, 0, 4);
                _fieldsGrid.Controls.Add(_txtJoinMap, 1, 4);
                _fieldsGrid.Controls.Add(_btnJoinMap, 2, 4);

                // Row 5: Master Name + Me
                var lblMaster = CreateFieldLabel("Master Name");
                _txtMasterIgn = new DarkTextBox
                {
                    Dock = DockStyle.Fill,
                    Margin = new Padding(0, 3, 6, 4)
                };
                _txtMasterIgn.TextChanged += (s, e) =>
                {
                    Config.MasterIgn = _txtMasterIgn.Text.Trim();
                    _onConfigChanged?.Invoke();
                };

                _btnUseMainIgn = CreateCompactButton("Me", 52);
                _btnUseMainIgn.Margin = new Padding(0, 2, 0, 3);
                _btnUseMainIgn.Click += (s, e) =>
                {
                    try
                    {
                        if (Player.IsLoggedIn && !string.IsNullOrWhiteSpace(Player.Username))
                        {
                            _txtMasterIgn.Text = Player.Username;
                            _userPickedServer = false;
                            RefreshDetectedServer(force: true);
                        }
                        else
                        {
                            AppendLog("Main account is not logged in.");
                        }
                    }
                    catch { }
                };

                _fieldsGrid.Controls.Add(lblMaster, 0, 5);
                _fieldsGrid.Controls.Add(_txtMasterIgn, 1, 5);
                _fieldsGrid.Controls.Add(_btnUseMainIgn, 2, 5);

                // Row 6: Server + Me (detects current server from Main client)
                var lblServer = CreateFieldLabel("Server");
                _cmbServer = new DarkComboBox
                {
                    Dock = DockStyle.Fill,
                    DropDownStyle = ComboBoxStyle.DropDownList,
                    Margin = new Padding(0, 3, 6, 4)
                };
                PopulateServerList();
                _cmbServer.SelectedIndexChanged += (s, e) =>
                {
                    if (_suppressServerEvent) return;
                    _userPickedServer = true;
                    Config.ServerName = _cmbServer.SelectedItem?.ToString() ?? (_resolveMainServer?.Invoke() ?? "Yorumi");
                    _onConfigChanged?.Invoke();
                };
                _btnUseMainServer = CreateCompactButton("Me", 52);
                _btnUseMainServer.Margin = new Padding(0, 2, 0, 3);
                _btnUseMainServer.Click += (s, e) =>
                {
                    if (_isRunning) return;
                    try
                    {
                        if (!Player.IsLoggedIn)
                        {
                            AppendLog("Main account is not logged in.");
                            return;
                        }
                        string detected = _resolveMainServer?.Invoke();
                        if (!string.IsNullOrWhiteSpace(detected))
                        {
                            _userPickedServer = false;
                            SelectServerInDropdown(detected);
                            Config.ServerName = detected;
                            _onConfigChanged?.Invoke();
                        }
                        else
                        {
                            AppendLog("Could not detect Main client server.");
                        }
                    }
                    catch { }
                };
                _fieldsGrid.Controls.Add(lblServer, 0, 6);
                _fieldsGrid.Controls.Add(_cmbServer, 1, 6);
                _fieldsGrid.Controls.Add(_btnUseMainServer, 2, 6);

                // Right column: dedicated Options groupbox for high-visibility checkboxes
                _grpOptions = new DarkGroupBox
                {
                    Text = "Options",
                    Dock = DockStyle.Fill,
                    AutoSize = false,
                    Margin = new Padding(8, 2, 0, 2),
                    Padding = new Padding(6, 16, 6, 6)
                };

                var optionsStack = new TableLayoutPanel
                {
                    Dock = DockStyle.Fill,
                    ColumnCount = 1,
                    RowCount = 4,
                    Margin = Padding.Empty,
                    Padding = new Padding(0, 4, 0, 0)
                };
                optionsStack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
                optionsStack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                optionsStack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                optionsStack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                optionsStack.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

                _chkAntiCounter = new DarkCheckBox
                {
                    Text = "Anti Counter",
                    AutoSize = true,
                    Anchor = AnchorStyles.Left,
                    Margin = new Padding(2, 4, 2, 8)
                };
                _chkAntiCounter.CheckedChanged += (s, e) =>
                {
                    Config.AntiCounter = _chkAntiCounter.Checked;
                    _onConfigChanged?.Invoke();
                    MaidCodexSocketClient client;
                    lock (_clientLock) client = _client;
                    client?.SetCombatAndFollowOptions(Config.AntiCounter, Config.CopyWalk);
                };

                _chkWaitSkill = new DarkCheckBox
                {
                    Text = "Wait Skill",
                    AutoSize = true,
                    Anchor = AnchorStyles.Left,
                    Margin = new Padding(2, 4, 2, 8)
                };
                _chkWaitSkill.CheckedChanged += (s, e) =>
                {
                    Config.WaitSkill = _chkWaitSkill.Checked;
                    _onConfigChanged?.Invoke();
                };

                _chkCopyWalk = new DarkCheckBox
                {
                    Text = "Copy Walk",
                    AutoSize = true,
                    Anchor = AnchorStyles.Left,
                    Margin = new Padding(2, 4, 2, 4)
                };
                _chkCopyWalk.CheckedChanged += (s, e) =>
                {
                    Config.CopyWalk = _chkCopyWalk.Checked;
                    _onConfigChanged?.Invoke();
                    MaidCodexSocketClient client;
                    lock (_clientLock) client = _client;
                    client?.SetCombatAndFollowOptions(Config.AntiCounter, Config.CopyWalk);
                };

                optionsStack.Controls.Add(_chkAntiCounter, 0, 0);
                optionsStack.Controls.Add(_chkWaitSkill, 0, 1);
                optionsStack.Controls.Add(_chkCopyWalk, 0, 2);
                _grpOptions.Controls.Add(optionsStack);

                _formColumns.Controls.Add(_fieldsGrid, 0, 0);
                _formColumns.Controls.Add(_grpOptions, 1, 0);

                // 2. Action bar: Auto Goto + Auto-Attack (2 side-by-side Codex Pill Switches) + Apply
                _actionBar = new TableLayoutPanel
                {
                    Dock = DockStyle.Top,
                    AutoSize = true,
                    AutoSizeMode = AutoSizeMode.GrowAndShrink,
                    ColumnCount = 4,
                    RowCount = 1,
                    Margin = new Padding(0, 10, 0, 6),
                    Padding = Padding.Empty
                };
                _actionBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
                _actionBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
                _actionBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
                _actionBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
                _actionBar.RowStyles.Add(new RowStyle(SizeType.AutoSize));

                _chkAutoGoto = new DarkCheckBox
                {
                    Name = "chkAutoGotoMaidCodex",
                    Tag = "codex-switch",
                    Text = "Auto Goto",
                    AutoSize = false,
                    Size = new Size(118, 25),
                    Margin = new Padding(0, 1, 10, 1),
                    Anchor = AnchorStyles.Left
                };
                _chkAutoGoto.CheckedChanged += ModeToggle_CheckedChanged;

                _chkAutoAttack = new DarkCheckBox
                {
                    Name = "chkAutoAttackMaidCodex",
                    Tag = "codex-switch",
                    Text = "Auto-Attack",
                    AutoSize = false,
                    Size = new Size(128, 25),
                    Margin = new Padding(0, 1, 8, 1),
                    Anchor = AnchorStyles.Left
                };
                _chkAutoAttack.CheckedChanged += ModeToggle_CheckedChanged;

                _btnApplyLive = CreateCompactButton("Apply", 64);
                _btnApplyLive.Enabled = false;
                _btnApplyLive.Margin = new Padding(0);
                _btnApplyLive.Click += (s, e) =>
                {
                    if (!_isRunning) return;
                    _onConfigChanged?.Invoke();
                    MaidCodexSocketClient client;
                    lock (_clientLock) client = _client;
                    client?.UpdateLiveConfig(
                        Config.ClassName,
                        Config.MasterIgn,
                        ResolveEffectiveServer(),
                        Config.SkillCombo,
                        Config.WaitSkill,
                        Config.JoinMap,
                        Config.AntiCounter,
                        Config.CopyWalk);
                };

                _actionBar.Controls.Add(_chkAutoGoto, 0, 0);
                _actionBar.Controls.Add(_chkAutoAttack, 1, 0);
                _actionBar.Controls.Add(_btnApplyLive, 3, 0);

                // 3. Compact status line + small top-right Clear Logs action
                _statusBar = new TableLayoutPanel
                {
                    Dock = DockStyle.Fill,
                    AutoSize = true,
                    AutoSizeMode = AutoSizeMode.GrowAndShrink,
                    ColumnCount = 2,
                    RowCount = 1,
                    Margin = new Padding(0, 2, 0, 4),
                    Padding = Padding.Empty
                };
                _statusBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
                _statusBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
                _statusBar.RowStyles.Add(new RowStyle(SizeType.AutoSize));

                _lblStatus = new DarkLabel
                {
                    Text = "Offline",
                    ForeColor = Color.Silver,
                    AutoSize = true,
                    Anchor = AnchorStyles.Left,
                    Margin = new Padding(2, 0, 6, 0)
                };

                _lblClearLogs = new Label
                {
                    Text = "Clear Logs",
                    AutoSize = true,
                    Anchor = AnchorStyles.Right,
                    Cursor = Cursors.Hand,
                    BackColor = Color.Transparent,
                    ForeColor = Color.FromArgb(148, 156, 170),
                    Font = new Font("Segoe UI", 7.75f, FontStyle.Regular),
                    Margin = new Padding(4, 1, 2, 0)
                };
                _lblClearLogs.MouseEnter += (s, e) => _lblClearLogs.ForeColor = Color.FromArgb(230, 234, 242);
                _lblClearLogs.MouseLeave += (s, e) => _lblClearLogs.ForeColor = Color.FromArgb(148, 156, 170);
                _lblClearLogs.Click += (s, e) =>
                {
                    _logLines.Clear();
                    if (_txtLog != null && !_txtLog.IsDisposed)
                        _txtLog.Clear();
                };

                _statusBar.Controls.Add(_lblStatus, 0, 0);
                _statusBar.Controls.Add(_lblClearLogs, 1, 0);

                // 4. Activity log
                _txtLog = new TextBox
                {
                    Dock = DockStyle.Fill,
                    Multiline = true,
                    ReadOnly = true,
                    ScrollBars = ScrollBars.Vertical,
                    BackColor = Color.FromArgb(22, 22, 28),
                    ForeColor = Color.FromArgb(198, 204, 214),
                    BorderStyle = BorderStyle.FixedSingle,
                    Font = new Font("Consolas", 8.25f),
                    Margin = Padding.Empty
                };

                _rootLayout.Controls.Add(_formColumns, 0, 0);
                _rootLayout.Controls.Add(_actionBar, 0, 1);
                _rootLayout.Controls.Add(_statusBar, 0, 2);
                _rootLayout.Controls.Add(_txtLog, 0, 3);

                this.Controls.Add(_rootLayout);
                this.ResumeLayout(false);
                this.PerformLayout();
            }

            public void ApplyPostThemeTweaks()
            {
                try
                {
                    float dpi = CodexThemeEngine.GetDpiScale(this);
                    if (_formColumns != null && _formColumns.ColumnStyles.Count > 1 && _chkAntiCounter != null)
                    {
                        int textW = TextRenderer.MeasureText("Anti Counter", _chkAntiCounter.Font).Width;
                        float colW = Math.Max(104f * dpi, textW + (36f * dpi));
                        _formColumns.ColumnStyles[1] = new ColumnStyle(SizeType.Absolute, colW);
                        if (_grpOptions != null)
                            _grpOptions.Padding = new Padding((int)Math.Round(6f * dpi), (int)Math.Round(16f * dpi), (int)Math.Round(6f * dpi), (int)Math.Round(6f * dpi));
                    }
                    ApplyPillSwitchSizing(_chkAutoGoto, dpi);
                    ApplyPillSwitchSizing(_chkAutoAttack, dpi);

                    if (_txtLog != null && !_txtLog.IsDisposed)
                    {
                        _txtLog.BackColor = Color.FromArgb(22, 22, 28);
                        _txtLog.ForeColor = Color.FromArgb(198, 204, 214);
                        _txtLog.Font = new Font("Consolas", 8.25f);
                    }

                    if (_lblClearLogs != null && !_lblClearLogs.IsDisposed)
                    {
                        _lblClearLogs.BackColor = Color.Transparent;
                        _lblClearLogs.ForeColor = Color.FromArgb(148, 156, 170);
                        _lblClearLogs.Font = new Font("Segoe UI", 7.75f, FontStyle.Regular);
                    }
                }
                catch { }
            }

            private static void ApplyPillSwitchSizing(DarkCheckBox chk, float dpi)
            {
                if (chk == null || chk.IsDisposed)
                    return;

                chk.Tag = "codex-switch";
                int h = Math.Max(24, (int)Math.Round(25f * dpi));
                int textW = TextRenderer.MeasureText(
                    chk.Text,
                    chk.Font,
                    new Size(int.MaxValue, h),
                    TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding).Width;
                int pillW = (int)Math.Round(34f * dpi);
                chk.Size = new Size(pillW + textW + (int)Math.Round(18f * dpi), h);
                chk.Invalidate();
            }

            private static DarkLabel CreateFieldLabel(string text)
            {
                return new DarkLabel
                {
                    Text = text,
                    AutoSize = true,
                    Anchor = AnchorStyles.Left,
                    Margin = new Padding(0, 6, 12, 4)
                };
            }

            private void PopulateServerList()
            {
                _cmbServer.Items.Clear();
                var added = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                foreach (string srv in MaidCodexStore.DefaultServers)
                {
                    if (added.Add(srv))
                        _cmbServer.Items.Add(srv);
                }

                try
                {
                    if (Root.Instance?.changeServerList != null)
                    {
                        foreach (object item in Root.Instance.changeServerList.Items)
                        {
                            string name = (item is Server s) ? s.Name : item?.ToString();
                            if (!string.IsNullOrWhiteSpace(name) && added.Add(name))
                                _cmbServer.Items.Add(name);
                        }
                    }
                }
                catch { }
            }

            private void BindConfigValues()
            {
                _txtUsername.Text = Config.Username ?? "";
                _txtPassword.Text = Config.Password ?? "";
                _txtClass.Text = Config.ClassName ?? "";
                _txtMasterIgn.Text = Config.MasterIgn ?? "";
                _txtSkillCombo.Text = string.IsNullOrWhiteSpace(Config.SkillCombo)
                    ? MaidCodexAccountConfig.DefaultSkillCombo
                    : Config.SkillCombo;
                _chkWaitSkill.Checked = Config.WaitSkill;
                _chkAntiCounter.Checked = Config.AntiCounter;
                _chkCopyWalk.Checked = Config.CopyWalk;
                _txtJoinMap.Text = "";
                Config.StartHidden = true;

                string srv = MaidCodexAccountConfig.IsWithMasterServer(Config.ServerName)
                    ? (_resolveMainServer?.Invoke() ?? "Yorumi")
                    : Config.ServerName.Trim();

                SelectServerInDropdown(srv);
            }

            public void RefreshDetectedServer(bool force = false)
            {
                if (_isRunning) return;
                if (!force && _userPickedServer) return;
                try
                {
                    if (!force && !Player.IsLoggedIn) return;
                    string detected = _resolveMainServer?.Invoke();
                    if (!string.IsNullOrWhiteSpace(detected))
                    {
                        SelectServerInDropdown(detected);
                        Config.ServerName = detected;
                    }
                }
                catch { }
            }

            private void SelectServerInDropdown(string serverName)
            {
                if (_cmbServer == null || _cmbServer.IsDisposed || string.IsNullOrWhiteSpace(serverName))
                    return;

                _suppressServerEvent = true;
                try
                {
                    int idx = _cmbServer.FindStringExact(serverName);
                    if (idx < 0)
                    {
                        _cmbServer.Items.Add(serverName);
                        idx = _cmbServer.Items.Count - 1;
                    }
                    _cmbServer.SelectedIndex = idx;
                }
                finally
                {
                    _suppressServerEvent = false;
                }
            }

            public void UpdateTabIndex(int newIndex)
            {
                _tabIndex = newIndex;
                RefreshTabTitle();
            }

            public void TriggerEnableBoth()
            {
                if (string.IsNullOrWhiteSpace(Config.Username) || string.IsNullOrWhiteSpace(Config.Password))
                    return;

                bool alreadyBoth = _chkAutoGoto.Checked && _chkAutoAttack.Checked;
                if (alreadyBoth && _isRunning)
                    return;

                SetModeChecksSilently(true, true);
                ApplyModeState();
            }

            private void RefreshTabTitle()
            {
                string title = Config.GetDisplayTitle(_tabIndex);
                string text = _isRunning ? $"● {title}" : title;
                RunOnUi(() =>
                {
                    if (!HostPage.IsDisposed)
                        HostPage.Text = text;
                });
            }

            private string ResolveEffectiveServer()
            {
                string selected = Config.ServerName;
                if (MaidCodexAccountConfig.IsWithMasterServer(selected))
                {
                    return _resolveMainServer?.Invoke() ?? "Yorumi";
                }
                return selected.Trim();
            }

            private void ModeToggle_CheckedChanged(object sender, EventArgs e)
            {
                if (_suppressEnableEvent)
                    return;

                ApplyModeState();
            }

            private void ApplyModeState()
            {
                bool autoGoto = _chkAutoGoto.Checked;
                bool autoAttack = _chkAutoAttack.Checked;
                bool wantRunning = autoGoto || autoAttack;

                if (wantRunning)
                {
                    if (string.IsNullOrWhiteSpace(Config.Username) || string.IsNullOrWhiteSpace(Config.Password))
                    {
                        MessageBox.Show(
                            "Please enter both Username and Password before enabling Maid Codex.",
                            "Maid Codex",
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Warning);
                        SetModeChecksSilently(false, false);
                        return;
                    }

                    _onConfigChanged?.Invoke();

                    if (!_isRunning)
                    {
                        StartWorker(autoGoto, autoAttack);
                    }
                    else
                    {
                        MaidCodexSocketClient client;
                        lock (_clientLock) client = _client;
                        client?.SetAutomationModes(autoGoto, autoAttack);
                    }
                }
                else
                {
                    StopWorker(forceKillAfterTimeout: true);
                }
            }

            private void StartWorker(bool autoGoto, bool autoAttack)
            {
                if (_isRunning)
                    return;

                _isRunning = true;
                SetControlsForRunning(true);
                RefreshTabTitle();
                UpdateStatus("Starting...", Color.Gold);

                string serverToUse = ResolveEffectiveServer();
                AppendLog($"Starting '{Config.Username}' on {serverToUse} (Master: {(string.IsNullOrWhiteSpace(Config.MasterIgn) ? "-" : Config.MasterIgn)}, Goto: {(autoGoto ? "ON" : "OFF")}, Attack: {(autoAttack ? "ON" : "OFF")}).");

                var client = new MaidCodexSocketClient(
                    Config.Username,
                    Config.Password,
                    Config.ClassName,
                    Config.MasterIgn,
                    serverToUse,
                    Config.SkillCombo,
                    Config.WaitSkill,
                    Config.JoinMap,
                    HandleWorkerStatus,
                    AppendLog,
                    autoGoto,
                    autoAttack,
                    Config.AntiCounter,
                    Config.CopyWalk);

                lock (_clientLock)
                {
                    _client = client;
                }

                client.Start();
            }

            private void HandleWorkerStatus(MaidCodexIpcStatus msg)
            {
                if (string.Equals(msg.Type, "log", StringComparison.OrdinalIgnoreCase))
                {
                    if (!string.IsNullOrWhiteSpace(msg.LogMessage))
                        AppendLog(msg.LogMessage);
                    return;
                }

                string st = msg.State ?? "";
                if (st.Equals("Offline", StringComparison.OrdinalIgnoreCase))
                {
                    _isRunning = false;
                    lock (_clientLock) _client = null;
                    SetModeChecksSilently(false, false);
                    SetControlsForRunning(false);
                    RefreshTabTitle();
                    UpdateStatus("Offline", Color.Silver);
                    return;
                }

                Color color = Color.Gold;
                if (st.Equals("Attacking", StringComparison.OrdinalIgnoreCase) ||
                    st.Equals("Following", StringComparison.OrdinalIgnoreCase) ||
                    st.Equals("Connected", StringComparison.OrdinalIgnoreCase))
                {
                    color = Color.LightGreen;
                }
                else if (st.IndexOf("Fail", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         st.IndexOf("Error", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    color = Color.LightCoral;
                }

                var parts = new List<string>();
                if (!string.IsNullOrWhiteSpace(st))
                    parts.Add(st);
                if (!string.IsNullOrWhiteSpace(msg.Server))
                    parts.Add(msg.Server);
                if (!string.IsNullOrWhiteSpace(msg.Map))
                    parts.Add(string.IsNullOrWhiteSpace(msg.Cell) ? msg.Map : $"{msg.Map} ({msg.Cell})");

                string lineText = parts.Count > 0 ? string.Join("  •  ", parts) : (msg.Detail ?? "Running");
                UpdateStatus(lineText, color);
            }

            public void StopSync()
            {
                MaidCodexSocketClient client;
                lock (_clientLock)
                {
                    client = _client;
                    _client = null;
                }
                _isRunning = false;
                try { client?.Dispose(); } catch { }
            }

            public void StopWorker(bool forceKillAfterTimeout)
            {
                MaidCodexSocketClient client;
                lock (_clientLock)
                {
                    client = _client;
                    _client = null;
                }

                if (!_isRunning && client == null)
                {
                    SetModeChecksSilently(false, false);
                    return;
                }

                _isRunning = false;
                UpdateStatus("Logging Out...", Color.Gold);
                AppendLog("Logging out & stopping...");

                SetModeChecksSilently(false, false);
                SetControlsForRunning(false);
                RefreshTabTitle();

                if (client != null)
                {
                    Task.Run(async () =>
                    {
                        try { await client.StopAsync().ConfigureAwait(false); } catch { }
                        try { client.Dispose(); } catch { }
                        UpdateStatus("Offline", Color.Silver);
                        AppendLog("Stopped.");
                    });
                }
                else
                {
                    UpdateStatus("Offline", Color.Silver);
                }
            }

            private void SetModeChecksSilently(bool autoGoto, bool autoAttack)
            {
                RunOnUi(() =>
                {
                    if ((_chkAutoGoto == null || _chkAutoGoto.IsDisposed) &&
                        (_chkAutoAttack == null || _chkAutoAttack.IsDisposed))
                        return;

                    _suppressEnableEvent = true;
                    try
                    {
                        if (_chkAutoGoto != null && !_chkAutoGoto.IsDisposed)
                            _chkAutoGoto.Checked = autoGoto;
                        if (_chkAutoAttack != null && !_chkAutoAttack.IsDisposed)
                            _chkAutoAttack.Checked = autoAttack;
                    }
                    finally
                    {
                        _suppressEnableEvent = false;
                    }
                });
            }

            private void SetControlsForRunning(bool running)
            {
                RunOnUi(() =>
                {
                    if (this.IsDisposed) return;
                    _txtUsername.Enabled = !running;
                    _txtPassword.Enabled = !running;
                    _cmbServer.Enabled = !running;
                    _btnUseMainServer.Enabled = !running;
                    _btnApplyLive.Enabled = running;
                    _btnJoinMap.Enabled = running;
                });
            }

            private void UpdateStatus(string text, Color color)
            {
                RunOnUi(() =>
                {
                    if (_lblStatus.IsDisposed) return;
                    _lblStatus.Text = text;
                    _lblStatus.ForeColor = color;
                });
            }

            private void AppendLog(string message)
            {
                string entry = $"[{DateTime.Now:HH:mm:ss}] {message}";
                RunOnUi(() =>
                {
                    if (_txtLog.IsDisposed) return;
                    _logLines.Enqueue(entry);
                    while (_logLines.Count > MaxLogLines)
                        _logLines.Dequeue();

                    _txtLog.Text = string.Join(Environment.NewLine, _logLines);
                    _txtLog.SelectionStart = _txtLog.TextLength;
                    _txtLog.ScrollToCaret();
                });
            }

            private void RunOnUi(Action action)
            {
                if (this.IsDisposed)
                    return;

                try
                {
                    if (this.IsHandleCreated && this.InvokeRequired)
                        this.BeginInvoke(action);
                    else if (!this.InvokeRequired)
                        action();
                }
                catch { }
            }
        }
    }
}
