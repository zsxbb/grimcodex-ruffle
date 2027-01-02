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

        // Only the menu initiates background I/O. All controls stay on the UI thread.
        internal static async Task<MaidCodexForm> OpenAsync()
        {
            if (_instance != null && !_instance.IsDisposed) return _instance;
            var saved = await Task.Run(() => MaidCodexStore.Load());
            if (_instance == null || _instance.IsDisposed) _instance = new MaidCodexForm(saved);
            return _instance;
        }

        private MaidCodexForm() : this(MaidCodexStore.Load()) { }

        private MaidCodexForm(List<MaidCodexAccountConfig> saved)
        {
            InitializeLayout();
            LoadSavedAccounts(saved);
            _tabAccounts.SelectedIndexChanged += (s,e) =>
            {
                if (_loaded && !_suppressSave && !Disposing && !IsDisposed) EnsureSelectedPane();
            };
        }

        private void InitializeLayout()
        {
            this.SuspendLayout();

            this.AutoScaleDimensions = new SizeF(96F, 96F);
            this.AutoScaleMode = AutoScaleMode.Dpi;
            this.Text = "Maid Codex";
            this.ClientSize = new Size(525, 460);
            this.MinimumSize = new Size(505, 432);
            this.StartPosition = FormStartPosition.CenterScreen;
            this.FormBorderStyle = FormBorderStyle.Sizable;
            this.MaximizeBox = false;
            this.TopMost = true;
            this.FormClosing += MaidCodexForm_FormClosing;
            _saveTimer.Tick += (s, e) => SaveAccounts();
            Disposed += (s, e) => _saveTimer.Dispose();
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
            _topBar.SuspendLayout();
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
            _topBar.ResumeLayout(true);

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

        private bool _loaded;
        private int _serverDetectSeq;

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            // Let WinForms finish sizing the shell first. All tabs, including the
            // initial account, then follow the same one-time DPI and theme path.
            _loaded = true;
            EnsureSelectedPane();
            if (Visible) RefreshDetectedServersAsync();
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (!_loaded) return;
            if (Visible) RefreshDetectedServersAsync();
            else System.Threading.Interlocked.Increment(ref _serverDetectSeq);
        }

        private bool _detectionScheduled;
        private void RefreshDetectedServersAsync()
        {
            if (IsDisposed || _panes.Count == 0)
                return;

            bool anyEligible = false;
            foreach (var pane in _panes)
            {
                if (pane.CanAutoDetectServer)
                {
                    anyEligible = true;
                    break;
                }
            }
            if (!anyEligible)
                return;

            if (_detectionScheduled) return;
            _detectionScheduled = true;
            BeginInvoke(new Action(() =>
            {
                _detectionScheduled = false;
                if (!IsDisposed && Visible) DetectServer();
            }));
        }

        private void DetectServer()
        {
            int seq = System.Threading.Interlocked.Increment(ref _serverDetectSeq);
            Task.Run(() =>
            {
                if (System.Threading.Volatile.Read(ref _serverDetectSeq) != seq)
                    return;

                string detected = null;
                try
                {
                    if (Player.IsLoggedIn)
                        detected = (Flash.GetGameObject("objServerInfo.sName") ?? "").Trim('"').Trim();
                }
                catch { }

                if (detected == null || IsDisposed || !IsHandleCreated)
                    return;
                if (System.Threading.Volatile.Read(ref _serverDetectSeq) != seq)
                    return;

                try
                {
                    BeginInvoke(new Action(() =>
                    {
                        if (IsDisposed || System.Threading.Volatile.Read(ref _serverDetectSeq) != seq)
                            return;
                        if (string.IsNullOrWhiteSpace(detected) || detected == "null")
                            detected = ResolveMainServerName(assumeLoggedIn: true, readGame: false);
                        foreach (var pane in _panes)
                            pane.ApplyDetectedServer(detected);
                    }));
                }
                catch { }
            });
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

        private void LoadSavedAccounts(List<MaidCodexAccountConfig> saved)
        {
            _suppressSave = true;
            _tabAccounts.SuspendLayout();
            try
            {
                foreach (var cfg in saved) AddAccountTabInternal(cfg, false);
                if (_panes.Count > 0) _tabAccounts.SelectedIndex = 0;
            }
            finally
            {
                _tabAccounts.ResumeLayout(true);
                _suppressSave = false;
            }
        }

        private void EnsureSelectedPane()
        {
            int i = _tabAccounts.SelectedIndex;
            if (i >= 0 && i < _panes.Count && _panes[i].HostPage == _tabAccounts.SelectedTab)
                EnsurePane(_panes[i]);
        }

        private void EnsurePane(MaidCodexAccountPane pane)
        {
            if (pane.Initialized || pane.IsDisposed || pane.HostPage.IsDisposed) return;
            bool previous = _suppressSave;
            _suppressSave = true;
            var page = pane.HostPage;
            page.SuspendLayout();
            try
            {
                pane.InitializeControls();
                float scale = CodexThemeEngine.GetDpiScale(this);
                if (scale > 1.02f) pane.Scale(new SizeF(scale, scale));
                // The existing themed page applies its theme via ControlAdded.
                page.Controls.Add(pane);
                pane.ApplyPostThemeTweaks();
            }
            finally
            {
                _suppressSave = previous;
                page.ResumeLayout(true);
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

            var pane = new MaidCodexAccountPane(config, page, idx, ScheduleSave, ResolveMainServerName);
            _panes.Add(pane);
            if (_loaded) UISkinManager.ApplyThemeToControl(page);
            _tabAccounts.TabPages.Add(page);
            if (select)
            {
                _tabAccounts.SelectedTab = page;
                EnsureSelectedPane();
            }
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
            _suppressSave = true;
            try
            {
                _panes.RemoveAt(idx);
                _tabAccounts.TabPages.Remove(page);
            }
            finally { _suppressSave = false; }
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
                EnsureSelectedPane();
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
                    if (IsDisposed || Disposing) return;
                    if (pane.IsDisposed || pane.HostPage.IsDisposed) continue;
                    EnsurePane(pane);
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

        private readonly System.Windows.Forms.Timer _saveTimer = new System.Windows.Forms.Timer { Interval = 350 };

        private void ScheduleSave()
        {
            if (_suppressSave || IsDisposed || Disposing) return;
            if (InvokeRequired) { BeginInvoke((Action)ScheduleSave); return; }
            _saveTimer.Stop();
            _saveTimer.Start();
        }

        private void SaveAccounts()
        {
            _saveTimer.Stop();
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
            return ResolveMainServerName(assumeLoggedIn: false);
        }

        private static string ResolveMainServerName(bool assumeLoggedIn, bool readGame = true)
        {
            try
            {
                if (assumeLoggedIn || Player.IsLoggedIn)
                {
                    string raw = readGame ? Flash.GetGameObject("objServerInfo.sName") : null;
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
            private ComboBox _cmbClass;
        private readonly List<string> _detectedClasses = new List<string>();
        private bool _suppressClassFilter;
            private DarkButton _btnDetectClass;
            private DarkCheckBox _chkAntiCounter;
            private DarkCheckBox _chkUseHeal;
            private DarkTextBox _txtHealSkills;
            private DarkNumericUpDown _numHealPercent;
            private TableLayoutPanel _healPctRow;
            private DarkCheckBox _chkAttackPriority;
            private DarkTextBox _txtAttackPriority;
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
            private string _detectedServer;
            private bool _isDetectingClasses;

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
                _userPickedServer = !MaidCodexAccountConfig.IsWithMasterServer(config.ServerName);

                this.Dock = DockStyle.Fill;
                this.Padding = Padding.Empty;
            }

            internal bool Initialized { get; private set; }

            internal void InitializeControls()
            {
                if (Initialized) return;
                SuspendLayout();
                try
                {
                    BuildControls();
                    BindConfigValues();
                    Initialized = true;
                }
                finally { ResumeLayout(true); }
            }

            private void BuildControls()
            {
                _rootLayout = new TableLayoutPanel
                {
                    Dock = DockStyle.Fill,
                    ColumnCount = 1,
                    RowCount = 4,
                    Padding = new Padding(10, 8, 10, 8),
                    Margin = Padding.Empty
                };
                _rootLayout.SuspendLayout();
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
                _formColumns.SuspendLayout();
                _formColumns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
                _formColumns.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 200F));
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
                _fieldsGrid.SuspendLayout();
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

                // Row 2: Class (editable single dark searchable dropdown populated by Detect button)
                var lblClass = CreateFieldLabel("Class");
                _cmbClass = new ComboBox
                {
                    Dock = DockStyle.Fill,
                    DropDownStyle = ComboBoxStyle.DropDown,
                    FlatStyle = FlatStyle.Flat,
                    BackColor = Color.FromArgb(46, 46, 56),
                    ForeColor = Color.FromArgb(220, 220, 220),
                    AutoCompleteMode = AutoCompleteMode.None,
                    AutoCompleteSource = AutoCompleteSource.None,
                    IntegralHeight = false,
                    MaxDropDownItems = 12,
                    Margin = new Padding(0, 3, 6, 4)
                };
                _cmbClass.TextChanged += (s, e) =>
                {
                    Config.ClassName = _cmbClass.Text.Trim();
                    _onConfigChanged?.Invoke();
                    if (_suppressClassFilter || _detectedClasses.Count == 0)
                        return;
                    FilterDetectedClassDropdown(_cmbClass.Text);
                };
                _cmbClass.SelectionChangeCommitted += (s, e) =>
                {
                    string picked = _cmbClass.SelectedItem as string;
                    if (string.IsNullOrEmpty(picked))
                        return;
                    _suppressClassFilter = true;
                    try
                    {
                        _cmbClass.BeginUpdate();
                        try
                        {
                            _cmbClass.Items.Clear();
                            foreach (string cls in _detectedClasses)
                                _cmbClass.Items.Add(cls);
                        }
                        finally
                        {
                            _cmbClass.EndUpdate();
                        }
                        _cmbClass.Text = picked;
                        _cmbClass.SelectionStart = picked.Length;
                        _cmbClass.SelectionLength = 0;
                        Config.ClassName = picked.Trim();
                        _onConfigChanged?.Invoke();
                    }
                    finally
                    {
                        _suppressClassFilter = false;
                    }
                };
                _cmbClass.DropDown += (s, e) =>
                {
                    if (_suppressClassFilter || _detectedClasses.Count == 0)
                        return;
                    if (_cmbClass.Items.Count < _detectedClasses.Count && string.IsNullOrWhiteSpace(_cmbClass.Text))
                        RestoreAllDetectedClasses();
                };
                _cmbClass.KeyDown += (s, e) =>
                {
                    if (e.KeyCode == Keys.Escape && _cmbClass.DroppedDown)
                    {
                        _cmbClass.DroppedDown = false;
                        e.Handled = true;
                        e.SuppressKeyPress = true;
                    }
                    else if (e.KeyCode == Keys.Enter && _cmbClass.DroppedDown)
                    {
                        if (_cmbClass.SelectedIndex < 0 && _cmbClass.Items.Count > 0)
                        {
                            string first = _cmbClass.Items[0] as string;
                            if (!string.IsNullOrEmpty(first))
                            {
                                _suppressClassFilter = true;
                                try
                                {
                                    _cmbClass.Text = first;
                                    _cmbClass.SelectionStart = first.Length;
                                    _cmbClass.SelectionLength = 0;
                                    Config.ClassName = first.Trim();
                                    _onConfigChanged?.Invoke();
                                }
                                finally
                                {
                                    _suppressClassFilter = false;
                                }
                            }
                        }
                        _cmbClass.DroppedDown = false;
                        e.Handled = true;
                        e.SuppressKeyPress = true;
                    }
                };

                _btnDetectClass = CreateCompactButton("Detect", 52);
                _btnDetectClass.Margin = new Padding(0, 2, 0, 3);
                _btnDetectClass.Click += async (s, e) => await DetectClassesAsync();

                _fieldsGrid.Controls.Add(lblClass, 0, 2);
                _fieldsGrid.Controls.Add(_cmbClass, 1, 2);
                _fieldsGrid.Controls.Add(_btnDetectClass, 2, 2);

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
                    _detectedServer = null;
                    Config.ServerName = _cmbServer.SelectedItem?.ToString() ?? "";
                    _userPickedServer = !MaidCodexAccountConfig.IsWithMasterServer(Config.ServerName);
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
                            ApplyDetectedServer(detected);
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
                    AutoSize = true,
                    AutoSizeMode = AutoSizeMode.GrowAndShrink,
                    Margin = new Padding(8, 2, 0, 2),
                    Padding = new Padding(7, 16, 7, 10)
                };

                var optionsStack = new TableLayoutPanel
                {
                    Dock = DockStyle.Top,
                    AutoSize = true,
                    AutoSizeMode = AutoSizeMode.GrowAndShrink,
                    ColumnCount = 1,
                    RowCount = 7,
                    Margin = Padding.Empty,
                    Padding = new Padding(0, 2, 0, 2)
                };
                optionsStack.SuspendLayout();
                optionsStack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
                for (int r = 0; r < 7; r++)
                    optionsStack.RowStyles.Add(new RowStyle(SizeType.AutoSize));

                _chkAntiCounter = new DarkCheckBox
                {
                    Text = "Anti Counter",
                    AutoSize = true,
                    Anchor = AnchorStyles.Left,
                    Margin = new Padding(2, 2, 2, 5)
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
                    Margin = new Padding(2, 2, 2, 5)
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
                    Margin = new Padding(2, 2, 2, 6)
                };
                _chkCopyWalk.CheckedChanged += (s, e) =>
                {
                    Config.CopyWalk = _chkCopyWalk.Checked;
                    _onConfigChanged?.Invoke();
                    MaidCodexSocketClient client;
                    lock (_clientLock) client = _client;
                    client?.SetCombatAndFollowOptions(Config.AntiCounter, Config.CopyWalk);
                };

                // Conditional heal/skills row 1: [ ] Use Skills  [x,y,z]
                var healSkillsRow = new TableLayoutPanel
                {
                    Dock = DockStyle.Top,
                    AutoSize = true,
                    AutoSizeMode = AutoSizeMode.GrowAndShrink,
                    ColumnCount = 2,
                    RowCount = 1,
                    Margin = new Padding(0, 2, 0, 3),
                    Padding = Padding.Empty
                };
                healSkillsRow.SuspendLayout();
                healSkillsRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
                healSkillsRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
                healSkillsRow.RowStyles.Add(new RowStyle(SizeType.AutoSize));

                _chkUseHeal = new DarkCheckBox
                {
                    Text = "Use Skills",
                    AutoSize = true,
                    Anchor = AnchorStyles.Left,
                    Margin = new Padding(2, 0, 6, 0)
                };
                _chkUseHeal.CheckedChanged += (s, e) =>
                {
                    Config.UseHeal = _chkUseHeal.Checked;
                    PushHealAndPriorityLive();
                    _onConfigChanged?.Invoke();
                };

                _txtHealSkills = new DarkTextBox
                {
                    Anchor = AnchorStyles.Left | AnchorStyles.Right,
                    Font = new Font("Consolas", 8.25f),
                    Margin = new Padding(0, 0, 2, 0)
                };
                _txtHealSkills.HandleCreated += (s, e) =>
                {
                    try { SendMessage(_txtHealSkills.Handle, EM_SETCUEBANNER, (IntPtr)1, "x,y,z"); } catch { }
                };
                _txtHealSkills.TextChanged += (s, e) =>
                {
                    Config.HealSkills = _txtHealSkills.Text.Trim();
                    PushHealAndPriorityLive();
                    _onConfigChanged?.Invoke();
                };

                healSkillsRow.Controls.Add(_chkUseHeal, 0, 0);
                healSkillsRow.Controls.Add(_txtHealSkills, 1, 0);

                // Conditional heal/skills row 2:     if health < [60] %
                _healPctRow = new TableLayoutPanel
                {
                    Dock = DockStyle.Top,
                    AutoSize = true,
                    AutoSizeMode = AutoSizeMode.GrowAndShrink,
                    ColumnCount = 4,
                    RowCount = 1,
                    Margin = new Padding(22, 0, 0, 6),
                    Padding = Padding.Empty
                };
                _healPctRow.SuspendLayout();
                _healPctRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
                _healPctRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 62F));
                _healPctRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
                _healPctRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
                _healPctRow.RowStyles.Add(new RowStyle(SizeType.AutoSize));

                var lblIfHealth = new DarkLabel
                {
                    Text = "if health <",
                    AutoSize = true,
                    Anchor = AnchorStyles.Left,
                    Margin = new Padding(0, 0, 6, 0)
                };

                _numHealPercent = new DarkNumericUpDown
                {
                    Anchor = AnchorStyles.Left | AnchorStyles.Right,
                    Minimum = 1,
                    Maximum = 99,
                    Value = MaidCodexAccountConfig.DefaultHealHealthPercent,
                    Margin = new Padding(0, 0, 4, 0)
                };
                _numHealPercent.ValueChanged += (s, e) =>
                {
                    Config.HealHealthPercent = (int)_numHealPercent.Value;
                    PushHealAndPriorityLive();
                    _onConfigChanged?.Invoke();
                };

                var lblPct = new DarkLabel
                {
                    Text = "%",
                    AutoSize = true,
                    Anchor = AnchorStyles.Left,
                    Margin = new Padding(0, 0, 0, 0)
                };

                _healPctRow.Controls.Add(lblIfHealth, 0, 0);
                _healPctRow.Controls.Add(_numHealPercent, 1, 0);
                _healPctRow.Controls.Add(lblPct, 2, 0);

                // Attack Priority: [ ] Attack Priority  /  [name,name]
                _chkAttackPriority = new DarkCheckBox
                {
                    Text = "Attack Priority",
                    AutoSize = true,
                    Anchor = AnchorStyles.Left,
                    Margin = new Padding(2, 2, 2, 3)
                };
                _chkAttackPriority.CheckedChanged += (s, e) =>
                {
                    Config.AttackPriorityEnabled = _chkAttackPriority.Checked;
                    PushHealAndPriorityLive();
                    _onConfigChanged?.Invoke();
                };

                _txtAttackPriority = new DarkTextBox
                {
                    Anchor = AnchorStyles.Left | AnchorStyles.Right,
                    Font = new Font("Consolas", 8.25f),
                    Margin = new Padding(2, 0, 2, 2)
                };
                _txtAttackPriority.HandleCreated += (s, e) =>
                {
                    try { SendMessage(_txtAttackPriority.Handle, EM_SETCUEBANNER, (IntPtr)1, "name,name"); } catch { }
                };
                _txtAttackPriority.TextChanged += (s, e) =>
                {
                    Config.AttackPriority = _txtAttackPriority.Text.Trim();
                    PushHealAndPriorityLive();
                    _onConfigChanged?.Invoke();
                };

                optionsStack.Controls.Add(_chkAntiCounter, 0, 0);
                optionsStack.Controls.Add(_chkWaitSkill, 0, 1);
                optionsStack.Controls.Add(_chkCopyWalk, 0, 2);
                optionsStack.Controls.Add(healSkillsRow, 0, 3);
                optionsStack.Controls.Add(_healPctRow, 0, 4);
                optionsStack.Controls.Add(_chkAttackPriority, 0, 5);
                optionsStack.Controls.Add(_txtAttackPriority, 0, 6);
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
                _actionBar.SuspendLayout();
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
                    ApplyLiveConfig();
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
                _statusBar.SuspendLayout();
                _statusBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
                _statusBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
                _statusBar.RowStyles.Add(new RowStyle(SizeType.AutoSize));

                _lblStatus = new DarkLabel
                {
                    Text = "Offline",
                    ForeColor = Color.Silver,
                    AutoSize = false,
                    AutoEllipsis = true,
                    TextAlign = ContentAlignment.MiddleLeft,
                    Dock = DockStyle.Fill,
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
                _statusBar.ResumeLayout(true);
                _actionBar.ResumeLayout(true);
                _healPctRow.ResumeLayout(true);
                healSkillsRow.ResumeLayout(true);
                optionsStack.ResumeLayout(true);
                _fieldsGrid.ResumeLayout(true);
                _formColumns.ResumeLayout(true);
                _rootLayout.ResumeLayout(true);
            }

            public void ApplyPostThemeTweaks()
            {
                try
                {
                    float dpi = CodexThemeEngine.GetDpiScale(this);
                    // A long map or server name must not push down the activity log.
                    _statusBar.RowStyles[0] = new RowStyle(SizeType.Absolute,
                        Math.Max(_lblStatus.Font.Height, _lblClearLogs.Font.Height) + (int)Math.Ceiling(3 * dpi));
                    if (_formColumns != null && _formColumns.ColumnStyles.Count > 1 && _chkAttackPriority != null)
                    {
                        int textW = TextRenderer.MeasureText("Attack Priority", _chkAttackPriority.Font).Width;
                        float colW = Math.Max(200f * dpi, textW + (96f * dpi));
                        _formColumns.ColumnStyles[1] = new ColumnStyle(SizeType.Absolute, colW);
                        if (_grpOptions != null)
                            _grpOptions.Padding = new Padding((int)Math.Round(7f * dpi), (int)Math.Round(16f * dpi), (int)Math.Round(7f * dpi), (int)Math.Round(10f * dpi));
                    }
                    if (_healPctRow != null && _healPctRow.ColumnStyles.Count > 1)
                    {
                        int numW = (int)Math.Round(62f * dpi);
                        _healPctRow.ColumnStyles[1] = new ColumnStyle(SizeType.Absolute, numW);
                        _healPctRow.Margin = new Padding((int)Math.Round(22f * dpi), 0, 0, (int)Math.Round(6f * dpi));
                    }
                    if (_cmbClass != null && !_cmbClass.IsDisposed)
                    {
                        _cmbClass.BackColor = Color.FromArgb(46, 46, 56);
                        _cmbClass.ForeColor = Color.FromArgb(220, 220, 220);
                        _cmbClass.FlatStyle = FlatStyle.Flat;
                    }
                    ApplyPillSwitchSizing(_chkAutoGoto, dpi);
                    ApplyPillSwitchSizing(_chkAutoAttack, dpi);

                    if (_txtLog != null && !_txtLog.IsDisposed)
                    {
                        _txtLog.BackColor = Color.FromArgb(22, 22, 28);
                        _txtLog.ForeColor = Color.FromArgb(198, 204, 214);
                        _txtLog.Font = CodexThemeEngine.GetCachedFontByFamily("Consolas", 8.25f, FontStyle.Regular);
                    }

                    if (_lblClearLogs != null && !_lblClearLogs.IsDisposed)
                    {
                        _lblClearLogs.BackColor = Color.Transparent;
                        _lblClearLogs.ForeColor = Color.FromArgb(148, 156, 170);
                        _lblClearLogs.Font = CodexThemeEngine.GetCachedFontByFamily("Segoe UI", 7.75f, FontStyle.Regular);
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
                _cmbClass.Text = Config.ClassName ?? "";
                _txtMasterIgn.Text = Config.MasterIgn ?? "";
                _txtSkillCombo.Text = string.IsNullOrWhiteSpace(Config.SkillCombo)
                    ? MaidCodexAccountConfig.DefaultSkillCombo
                    : Config.SkillCombo;
                _chkWaitSkill.Checked = Config.WaitSkill;
                _chkAntiCounter.Checked = Config.AntiCounter;
                _chkCopyWalk.Checked = Config.CopyWalk;
                _chkUseHeal.Checked = Config.UseHeal;
                _txtHealSkills.Text = Config.HealSkills ?? MaidCodexAccountConfig.DefaultHealSkills;
                int pct = Config.HealHealthPercent;
                if (pct < (int)_numHealPercent.Minimum || pct > (int)_numHealPercent.Maximum)
                    pct = MaidCodexAccountConfig.DefaultHealHealthPercent;
                _numHealPercent.Value = pct;
                _chkAttackPriority.Checked = Config.AttackPriorityEnabled;
                _txtAttackPriority.Text = Config.AttackPriority ?? "";
                _txtJoinMap.Text = "";
                Config.StartHidden = true;

                // Keep automatic selection unresolved until the shared lookup returns.
                SelectServerInDropdown(MaidCodexAccountConfig.IsWithMasterServer(Config.ServerName)
                    ? (_detectedServer ?? MaidCodexAccountConfig.AutoServerOption) : Config.ServerName.Trim());
            }

            private void PushHealAndPriorityLive()
            {
                MaidCodexSocketClient client;
                lock (_clientLock) client = _client;
                client?.SetHealAndPriorityOptions(
                    Config.UseHeal,
                    Config.HealSkills,
                    Config.HealHealthPercent,
                    Config.AttackPriorityEnabled,
                    Config.AttackPriority);
            }

            private void RestoreAllDetectedClasses()
        {
            if (_cmbClass == null || _cmbClass.IsDisposed || _detectedClasses.Count == 0)
                return;
            string cur = _cmbClass.Text;
            int selStart = _cmbClass.SelectionStart;
            int selLen = _cmbClass.SelectionLength;
            _suppressClassFilter = true;
            try
            {
                _cmbClass.BeginUpdate();
                try
                {
                    _cmbClass.Items.Clear();
                    foreach (string cls in _detectedClasses)
                        _cmbClass.Items.Add(cls);
                }
                finally
                {
                    _cmbClass.EndUpdate();
                }
                _cmbClass.Text = cur;
                _cmbClass.SelectionStart = Math.Min(selStart, cur.Length);
                _cmbClass.SelectionLength = Math.Min(selLen, Math.Max(0, cur.Length - _cmbClass.SelectionStart));
            }
            finally
            {
                _suppressClassFilter = false;
            }
        }

        private void FilterDetectedClassDropdown(string query)
        {
            if (_cmbClass == null || _cmbClass.IsDisposed || _detectedClasses.Count == 0)
                return;
            string q = (query ?? string.Empty).Trim();
            int selStart = _cmbClass.SelectionStart;
            int selLen = _cmbClass.SelectionLength;

            List<string> matches;
            if (q.Length == 0)
            {
                matches = _detectedClasses;
            }
            else
            {
                var prefix = new List<string>();
                var contains = new List<string>();
                for (int i = 0; i < _detectedClasses.Count; i++)
                {
                    string c = _detectedClasses[i];
                    if (c.StartsWith(q, StringComparison.OrdinalIgnoreCase))
                        prefix.Add(c);
                    else if (c.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0)
                        contains.Add(c);
                }
                prefix.AddRange(contains);
                matches = prefix;
            }

            // Skip unnecessary list rebuild if items already match exactly
            bool same = matches.Count == _cmbClass.Items.Count;
            if (same)
            {
                for (int i = 0; i < matches.Count; i++)
                {
                    if (!string.Equals(matches[i], _cmbClass.Items[i] as string, StringComparison.Ordinal))
                    {
                        same = false;
                        break;
                    }
                }
            }

            _suppressClassFilter = true;
            try
            {
                if (!same)
                {
                    _cmbClass.BeginUpdate();
                    try
                    {
                        _cmbClass.Items.Clear();
                        for (int i = 0; i < matches.Count; i++)
                            _cmbClass.Items.Add(matches[i]);
                    }
                    finally
                    {
                        _cmbClass.EndUpdate();
                    }
                    string curText = query ?? string.Empty;
                    _cmbClass.Text = curText;
                    _cmbClass.SelectionStart = Math.Min(selStart, curText.Length);
                    _cmbClass.SelectionLength = Math.Min(selLen, Math.Max(0, curText.Length - _cmbClass.SelectionStart));
                }

                bool wantDrop = _cmbClass.Focused && matches.Count > 0;
                if (_cmbClass.DroppedDown != wantDrop)
                {
                    _cmbClass.DroppedDown = wantDrop;
                    if (wantDrop)
                        Cursor.Current = Cursors.Default;
                }
            }
            finally
            {
                _suppressClassFilter = false;
            }
        }

        private async Task DetectClassesAsync()
            {
                if (_isDetectingClasses)
                    return;

                MaidCodexSocketClient liveClient;
                lock (_clientLock) liveClient = _client;

                _isDetectingClasses = true;
                string prevBtnText = _btnDetectClass.Text;
                _btnDetectClass.Enabled = false;
                _btnDetectClass.Text = "...";

                try
                {
                    List<string> classes;
                    string err = null;

                    if (_isRunning && liveClient != null)
                    {
                        AppendLog("Detecting classes from active session...");
                        classes = await liveClient.WaitAndGetDetectedClassesAsync(2500, System.Threading.CancellationToken.None);
                    }
                    else
                    {
                        string user = Config.Username?.Trim() ?? "";
                        string pass = Config.Password ?? "";
                        if (string.IsNullOrWhiteSpace(user) || string.IsNullOrWhiteSpace(pass))
                        {
                            AppendLog("Enter Username and Password first to detect classes.");
                            return;
                        }

                        AppendLog($"Detecting classes headlessly for '{user}'...");
                        string srv = ResolveEffectiveServer();
                        var res = await MaidCodexSocketClient.DetectClassesHeadlessAsync(
                            user,
                            pass,
                            srv,
                            System.Threading.CancellationToken.None);
                        classes = res.Classes;
                        err = res.Error;
                    }

                    if (!string.IsNullOrWhiteSpace(err))
                    {
                        AppendLog($"Detect failed: {err}");
                        return;
                    }

                    if (classes == null || classes.Count == 0)
                    {
                        AppendLog("No classes detected in inventory/bank.");
                        return;
                    }

                    RunOnUi(() =>
                    {
                        if (_cmbClass == null || _cmbClass.IsDisposed) return;
                        _detectedClasses.Clear();
                        _detectedClasses.AddRange(classes);
                        string currentText = _cmbClass.Text;
                        _suppressClassFilter = true;
                        try
                        {
                            _cmbClass.BeginUpdate();
                            try
                            {
                                _cmbClass.Items.Clear();
                                foreach (string cls in _detectedClasses)
                                    _cmbClass.Items.Add(cls);
                            }
                            finally
                            {
                                _cmbClass.EndUpdate();
                            }
                            _cmbClass.Text = currentText;
                            _cmbClass.SelectionStart = currentText.Length;
                            _cmbClass.SelectionLength = 0;
                        }
                        finally
                        {
                            _suppressClassFilter = false;
                        }
                        _cmbClass.Focus();
                        _cmbClass.DroppedDown = true;
                        Cursor.Current = Cursors.Default;
                    });
                    AppendLog($"Detected {classes.Count} class(es).");
                }
                catch (Exception ex)
                {
                    AppendLog($"Detect error: {ex.Message}");
                }
                finally
                {
                    _isDetectingClasses = false;
                    RunOnUi(() =>
                    {
                        if (_btnDetectClass != null && !_btnDetectClass.IsDisposed)
                        {
                            _btnDetectClass.Text = prevBtnText;
                            _btnDetectClass.Enabled = true;
                        }
                    });
                }
            }

            public bool CanAutoDetectServer => !_isRunning && !_userPickedServer;

            public void ApplyDetectedServer(string detected)
            {
                if (_isRunning || _userPickedServer || string.IsNullOrWhiteSpace(detected))
                    return;

                // Auto-detected names belong to this session. Keep With Master on disk.
                _detectedServer = detected;
                Config.ServerName = "";
                if (Initialized) SelectServerInDropdown(detected);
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
                        ApplyDetectedServer(detected);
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
                    return _detectedServer ?? _resolveMainServer?.Invoke() ?? "Yorumi";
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
                Root.Instance?.RefreshMaidActive();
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
                    Config.CopyWalk,
                    Config.UseHeal,
                    Config.HealSkills,
                    Config.HealHealthPercent,
                    Config.AttackPriorityEnabled,
                    Config.AttackPriority);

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
                    Root.Instance?.RefreshMaidActive();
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
                Root.Instance?.RefreshMaidActive();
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
                Root.Instance?.RefreshMaidActive();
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

            public bool ApplyLiveConfig(string logPrefix = null)
            {
                if (!_isRunning) return false;
                MaidCodexSocketClient client;
                lock (_clientLock) client = _client;
                if (client == null) return false;
                client.UpdateLiveConfig(
                    Config.ClassName,
                    Config.MasterIgn,
                    ResolveEffectiveServer(),
                    Config.SkillCombo,
                    Config.WaitSkill,
                    Config.JoinMap,
                    Config.AntiCounter,
                    Config.CopyWalk,
                    Config.UseHeal,
                    Config.HealSkills,
                    Config.HealHealthPercent,
                    Config.AttackPriorityEnabled,
                    Config.AttackPriority);
                if (!string.IsNullOrEmpty(logPrefix))
                    AppendLog($"{logPrefix}Applied live config.");
                return true;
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
                    if (!IsHandleCreated || Disposing) return;
                    if (InvokeRequired)
                        BeginInvoke((Action)(() => { if (!IsDisposed && !Disposing) action(); }));
                    else action();
                }
                catch { }
            }
        }
    }
}
