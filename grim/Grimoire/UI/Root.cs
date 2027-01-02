using Grimoire.Game;
using Grimoire.Networking;
using Grimoire.Tools;
using Grimoire.Tools.AutoAttackRules;
using Grimoire.Tools.FlashBridge;
using System;
using System.ComponentModel;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Grimoire.Botting;
using Grimoire.Game.Data;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using System.Drawing;
using DarkUI.Controls;
using System.Reflection;
using System.Linq;
using Grimoire.Utils;
using DarkUI.Renderers;
using DarkUI.Config;

namespace Grimoire.UI
{
    public class Root : Form
    {
        private IContainer components;

        private NotifyIcon nTray;
        private ToolStripMenuItem startToolStripMenuItem;
        private ToolStripMenuItem stopToolStripMenuItem;
        private Button btnMax;
        private Button btnExit;
        private Button btnMin;
        private ToolStripMenuItem managerToolStripMenuItem;
        private ToolStripMenuItem loadBotToolStripMenuItem;
        private Panel panel1;
        private Panel pnlMenuControls;
        private List<Form> _visibleFormsBeforeHide = new List<Form>();
        public MenuStrip MenuMain;
        private DarkComboBox cbAutoAttackMode;
        private DarkComboBox cbPads;
        private DarkComboBox cbCells;
        private DarkButton btnBank;
        internal DarkCheckBox chkAutoAttack;
        public DarkCheckBox chkStartBot;
        private DarkButton btnGetCell;
        public SplitContainer splitContainer1;
        public DarkMenuStrip darkMenuStrip1;
        private ToolStripMenuItem botToolStripMenuItem;
        private ToolStripMenuItem toolsToolStripMenuItem;
        private ToolStripMenuItem fastTravelsToolStripMenuItem;
        private ToolStripMenuItem loadersgrabbersToolStripMenuItem;
        private ToolStripMenuItem hotkeysToolStripMenuItem;
        private ToolStripMenuItem pluginManagerToolStripMenuItem;
        private ToolStripMenuItem cosmeticsToolStripMenuItem;
        private ToolStripMenuItem bankToolStripMenuItem;
        private ToolStripMenuItem setsToolStripMenuItem;
        private ToolStripMenuItem eyeDropperToolStripMenuItem;
        private ToolStripMenuItem logsToolStripMenuItem1;
        private ToolStripMenuItem notepadToolStripMenuItem1;
        private ToolStripMenuItem changeServerMenuItem;
        public ToolStripComboBox changeServerList;
        private ToolStripMenuItem DPSMeterToolStripMenuItem;
        private ToolStripMenuItem packetsToolStripMenuItem;
        private ToolStripMenuItem snifferToolStripMenuItem;
        private ToolStripMenuItem spammerToolStripMenuItem;
        private ToolStripMenuItem tampererToolStripMenuItem;
        public ToolStripMenuItem optionsToolStripMenuItem;
        public ToolStripMenuItem infRangeToolStripMenuItem;
        public ToolStripMenuItem provokeToolStripMenuItem1;
        public ToolStripMenuItem enemyMagnetToolStripMenuItem;
        public ToolStripMenuItem lagKillerToolStripMenuItem;
        public ToolStripMenuItem lowResourceModeToolStripMenuItem;
        public ToolStripMenuItem hidePlayersToolStripMenuItem;
        public ToolStripMenuItem skipCutscenesToolStripMenuItem;
        public ToolStripMenuItem disableAnimationsToolStripMenuItem;
        private SkuaForm _skua;
        private readonly ToolStripMenuItem _skuaMenu = new ToolStripMenuItem("Skua") { Name = "skuaScriptsMenu" };
        internal void SetSkuaActive(bool active)
        {
            if (IsDisposed || Disposing || _skuaMenu.IsDisposed) return;
            _skuaMenu.Checked = active;
            _skuaMenu.Invalidate();
        }
        internal void RefreshMaidActive()
        {
            if (IsDisposed || Disposing || maidStrip == null || maidStrip.IsDisposed) return;
            Action update = () =>
            {
                if (IsDisposed || Disposing || maidStrip == null || maidStrip.IsDisposed) return;
                bool active = Maid.MaidRemake.IsPluginEnabled || Maid.MaidCodexForm.IsAnyWorkerRunning;
                if (maidStrip.Checked != active)
                {
                    maidStrip.Checked = active;
                    maidStrip.Invalidate();
                    darkMenuStrip1?.Invalidate();
                }
            };
            if (InvokeRequired && IsHandleCreated)
            {
                try { BeginInvoke(update); } catch { }
            }
            else
            {
                update();
            }
        }
        internal volatile string SkuaTarget;
        public ToolStripMenuItem pluginsStrip;
        private ToolStripMenuItem aboutToolStripMenuItem;
        private ToolStripMenuItem pvptoolStripMenuItem1;
        private Panel gameContainer;
        private SuperLagKillerOverlay _superLagKillerOverlay;
        private volatile bool _isWindowMinimized;
        private System.Windows.Forms.Timer _menuAutoCloseTimer;
        private System.Windows.Forms.Timer _prewarmTimer;
        private int _prewarmStep;
        private int _deferredStartupTriggered;
        private bool _fetchingCells;
        private int _cellFetchGen;
        private ToolStripMenuItem _activeMenuDropDownItem;
        private int _menuOutsideStartTick;

        public static Root Instance
        {
            get;
            private set;
        }

        public IFlashBridge FlashBridge { get; private set; }
        private ToolStripMenuItem toolStripMenuItem1;
        public ToolStripMenuItem enableOptionsToolStripMenuItem;
        private ToolStripMenuItem menuCharSelect;
        public ToolStripMenuItem maidStrip;
        private ToolStripMenuItem maidRemakeMenuItem;
        private ToolStripMenuItem maidCodexMenuItem;
        public ToolStripMenuItem codexStrip;
        private ToolStripMenuItem dropUiToolStripMenuItem;
        private System.Windows.Forms.ToolStripMenuItem voiceChatMenuItem;
        private System.Windows.Forms.ToolStripMenuItem skillMomentMenuItem;
        private System.Windows.Forms.ToolStripMenuItem loopEnrageMenuItem;
        private System.Windows.Forms.ToolStripMenuItem bypassMapMenuItem;
        private System.Windows.Forms.ToolStripMenuItem questPinnerMenuItem;
        private System.Windows.Forms.ToolStripMenuItem alchemistMenuItem;
        private System.Windows.Forms.ToolStripMenuItem appDetailMenuItem;
        private System.Windows.Forms.ToolStripMenuItem updateAppMenuItem;
        private System.Windows.Forms.ToolStripMenuItem syncScriptMenuItem;
        private System.Windows.Forms.ToolStripMenuItem uiSkinsMenuItem;

        //public AxShockwaveFlash Client => flashPlayer;



        private string title = $"GrimCodex Ruffle v{CodexBankManager.CURRENT_APP_VERSION}";

        public Root()
        {
            UISkinManager.Init();
            this.DoubleBuffered = true;
            this.BackColor = UISkinManager.BaseColor;
            InitializeComponent();
            Instance = this;
            _ = LogForm.Instance;
            _ = DropUi.instance;
            InitializeMenuHoverAutoClose();
            this.Text = title;
            if (GrimDarkForm.AppLogoIcon != null)
            {
                this.ShowIcon = true;
                this.Icon = GrimDarkForm.AppLogoIcon;
            }
            this.SuspendLayout();
            try
            {
                UISkinManager.ApplyThemeToControl(this);
                LayoutToolbarControls();
                ApplyInitialWindowSize();
            }
            finally
            {
                this.ResumeLayout(true);
            }
            this.WindowState = FormWindowState.Normal;
            this.CenterToScreen();
        }

        private void ApplyInitialWindowSize()
        {
            try
            {
                Rectangle work = this.IsHandleCreated
                    ? Screen.FromHandle(this.Handle).WorkingArea
                    : Screen.PrimaryScreen.WorkingArea;
                float dpi = CodexThemeEngine.GetDpiScale(this);
                int barH = splitContainer1 != null ? splitContainer1.Height : (int)Math.Round(30f * dpi);

                // Measure top-level menu items using Available (Visible is false before Show())
                int leftMenuW = (int)Math.Round(10f * dpi);
                if (darkMenuStrip1 != null)
                {
                    foreach (ToolStripItem item in darkMenuStrip1.Items)
                    {
                        if (item.Available)
                            leftMenuW += item.GetPreferredSize(Size.Empty).Width;
                    }
                }
                int rightCtrlW = pnlMenuControls != null ? pnlMenuControls.Width : (int)Math.Round(380f * dpi);
                int minToolbarW = leftMenuW + rightCtrlW + (int)Math.Round(14f * dpi);

                // Compact windowed default: 960px at 100% DPI, gently scaled at high DPI without filling the screen
                int desiredW = (int)Math.Round(960f * Math.Min(dpi, 1.12f));
                int maxW = Math.Max(640, (int)Math.Round(work.Width * 0.72));
                int clientW = Math.Min(maxW, Math.Max(desiredW, minToolbarW));

                // Preserve AQW's native 960:550 stage ratio + top bar height, clamped to comfortable screen height
                int gameH = (int)Math.Round(clientW * (550.0 / 960.0));
                int maxH = Math.Max(420, (int)Math.Round(work.Height * 0.74));
                int clientH = barH + gameH;
                if (clientH > maxH)
                {
                    clientH = maxH;
                    int adjustedGameH = Math.Max(240, clientH - barH);
                    clientW = Math.Min(maxW, Math.Max(minToolbarW, (int)Math.Round(adjustedGameH * (960.0 / 550.0))));
                }

                this.ClientSize = new Size(clientW, clientH);
            }
            catch { }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            this.MaximizedBounds = Screen.FromHandle(this.Handle).WorkingArea;
            CodexThemeEngine.ApplyWindowChrome(this);
        }

        protected override void OnDpiChanged(DpiChangedEventArgs e)
        {
            CodexThemeEngine.InvalidateDpiCache(this);
            base.OnDpiChanged(e);
            if (this.IsHandleCreated)
                this.MaximizedBounds = Screen.FromHandle(this.Handle).WorkingArea;
            LayoutToolbarControls();
            if (gameContainer != null && !gameContainer.IsDisposed && FlashBridge != null)
            {
                FlashBridge.Resize(gameContainer.ClientSize.Width, gameContainer.ClientSize.Height);
            }
        }

        private void UpdateWindowMinimizedState()
        {
            bool minimized = (this.WindowState == FormWindowState.Minimized || !this.Visible);
            if (_isWindowMinimized == minimized)
                return;
            _isWindowMinimized = minimized;
            _superLagKillerOverlay?.SetWindowPaused(minimized);
            FlashBridge?.SetMinimized(minimized);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            UpdateWindowMinimizedState();
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            UpdateWindowMinimizedState();
        }

        public void LayoutToolbarControls()
        {
            if (splitContainer1 == null || pnlMenuControls == null || chkStartBot == null)
                return;

            try
            {
                float dpi = CodexThemeEngine.GetDpiScale(this);

                // Match buttons to the real Win32 ComboBox height so every control aligns pixel-for-pixel vertically
                int comboH = cbAutoAttackMode.Height;
                if (comboH < 18) comboH = (int)Math.Round(21f * dpi);

                int barH = Math.Max(comboH + (int)Math.Round(8f * dpi), (int)Math.Round(30f * dpi));
                int ctrlY = (barH - comboH) / 2;
                int gap = Math.Max(2, (int)Math.Round(3f * dpi));
                int tightGap = Math.Max(2, (int)Math.Round(2f * dpi));

                splitContainer1.Height = barH;
                pnlMenuControls.Height = barH;

                // Match toolbar pill toggles (Start Bot & Auto Attack) to the exact vertical height of the adjacent ComboBoxes/Buttons
                float pillH = Math.Max(12f, comboH - 1.5f);
                int pillW = (int)Math.Ceiling(Math.Max((float)Math.Round(pillH * 1.70f), (float)Math.Round(26f * dpi)));
                int textW = TextRenderer.MeasureText(chkStartBot.Text, chkStartBot.Font, new Size(int.MaxValue, comboH),
                    TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding).Width;
                int startBotW = pillW + (int)Math.Round(6f * dpi) + textW + (int)Math.Round(3f * dpi);
                int sectionGap = Math.Max(4, (int)Math.Round(6f * dpi));

                int x = gap;
                chkStartBot.Tag = "codex-toolbar-switch";
                chkStartBot.SetBounds(x, ctrlY, startBotW, comboH);
                x = chkStartBot.Right + sectionGap;

                int aaSwitchW = pillW + 2;
                chkAutoAttack.Tag = "codex-toolbar-switch";
                chkAutoAttack.SetBounds(x, ctrlY, aaSwitchW, comboH);
                x = chkAutoAttack.Right + tightGap;

                int aaTextW = Math.Max(
                    TextRenderer.MeasureText("Auto and Pot", cbAutoAttackMode.Font, new Size(int.MaxValue, comboH),
                        TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding).Width,
                    TextRenderer.MeasureText("Set Config..", cbAutoAttackMode.Font, new Size(int.MaxValue, comboH),
                        TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding).Width);
                int aaW = Math.Max((int)Math.Round(78f * dpi), aaTextW + (int)Math.Round(18f * dpi));
                cbAutoAttackMode.SetBounds(x, ctrlY, aaW, comboH);
                x = cbAutoAttackMode.Right + tightGap;

                int padW = (int)Math.Round(50f * dpi);
                cbPads.SetBounds(x, ctrlY, padW, comboH);
                x = cbPads.Right + tightGap;

                int cellW = (int)Math.Round(50f * dpi);
                cbCells.SetBounds(x, ctrlY, cellW, comboH);
                x = cbCells.Right + tightGap;

                // Exact same height and top Y as the ComboBoxes for razor-clean horizontal alignment
                btnGetCell.SetBounds(x, ctrlY, comboH, comboH);
                x = btnGetCell.Right + tightGap;

                int bankTextW = TextRenderer.MeasureText(btnBank.Text, btnBank.Font, new Size(int.MaxValue, comboH),
                    TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding).Width;
                int bankW = Math.Max((int)Math.Round(36f * dpi), bankTextW + (int)Math.Round(10f * dpi));
                btnBank.SetBounds(x, ctrlY, bankW, comboH);
                x = btnBank.Right + gap;

                pnlMenuControls.Width = x;
                if (darkMenuStrip1 != null)
                {
                    int vPad = Math.Max(2, (barH - comboH) / 2);
                    darkMenuStrip1.Padding = new Padding((int)Math.Round(3f * dpi), vPad, 2, vPad);
                    int itemHPad = Math.Max(2, (int)Math.Round(2f * dpi));
                    foreach (ToolStripItem item in darkMenuStrip1.Items)
                    {
                        item.Padding = new Padding(itemHPad, 0, itemHPad, 0);
                    }
                }
            }
            catch { }
        }

        private void Root_Load(object sender, EventArgs e)
        {
            LayoutToolbarControls();
            //Task.Factory.StartNew(Proxy.Instance.Start, TaskCreationOptions.LongRunning);
            Flash.FlashError += (flashCtrl, ex, func, args) => {
                try
                {
                    LogForm.Instance.AppendDebug($"[FlashError] Function: {func}, Error: {ex.Message}", true, true);
                }
                catch {}
            };
            LoadCharSelect();

            // Defer engine bootstrap until after the first dark paint frame so the window appears
            // immediately without white unpainted blocks. Keep startup lean: avoid eagerly constructing
            // BotManager (~300KB designer) and defer plugins/hotkeys so the UI thread stays free while
            // the embedded Ruffle surface attaches and presents its first frame.
            this.BeginInvoke(new Action(() =>
            {
                if (this.IsDisposed) return;
                InitFlashMovie(ClientConfig.GetValue(ClientConfig.C_FLASH));
                enableOptionsToolStripMenuItem.Checked = true;
                OptionsManager.Start();
                Grimoire.Tools.CodexInterface.CodexInterfaceManager.Start();

                // Prepare Codex driver SWF on a background thread so disk I/O never stalls the startup splash.
                Task.Run(() =>
                {
                    try { Grimoire.Tools.CodexInterface.CodexInterfacePayload.EnsureDriverSwfAndOverride(); } catch { }
                });

                // Defer plugin loading, hotkeys, and WinForms prewarming until after the startup splash
                // hands off to Ruffle so the GDI+ splash animation stays smooth on the UI thread.
                if (FlashBridge is RuffleFlashBridge ruffleBridge)
                {
                    ruffleBridge.EngineReady += () =>
                    {
                        Task.Delay(350).ContinueWith(_ => TriggerDeferredStartup(), TaskScheduler.Default);
                    };
                }
                Task.Delay(5500).ContinueWith(_ => TriggerDeferredStartup(), TaskScheduler.Default);
            }));
            //auraClearer();

            // Leave full collections and working-set trimming to explicit requests.
            Task.Run(async () =>
            {
                while (!IsDisposed)
                {
                    await Task.Delay(TimeSpan.FromMinutes(3));
                    if (IsDisposed) break;
                    if (!_isWindowMinimized) continue;
                    try { FlashBridge?.FreeMemory(thorough: false); }
                    catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex); }
                }
            });

            // Highlight About & Update App / Sync Update Script in yellow when updates are available
            CodexBankManager.Instance.UpdateAvailabilityChanged += isAvail =>
            {
                SetUpdateNotification(isAvail);
            };
            CodexBankManager.Instance.ScriptUpdateAvailabilityChanged += isScriptAvail =>
            {
                SetScriptUpdateNotification(isScriptAvail);
            };

            // The previous updater only transfers the EXE and engine.
            _ = Task.Run(async () =>
            {
                await Task.Delay(4000);
                if (!IsDisposed) await SkuaRuntime.WarmupAsync();
            });

            // Startup one-shot asset sync (locations CSV + emojis) + periodic app update check (every 30m)
            Task.Run(async () =>
            {
                await Task.Delay(4000);
                try
                {
                    await CodexBankManager.Instance.SyncLocationsCsvAsync();
                }
                catch { }
                try
                {
                    await CodexBankManager.Instance.SyncEmojisAsync();
                }
                catch { }

                while (!this.IsDisposed)
                {
                    try
                    {
                        var manifest = await CodexBankManager.Instance.FetchManifestAsync();
                        if (!_startupUpdatePromptShown && manifest != null && CodexBankManager.Instance.IsAppUpdateAvailable(manifest))
                        {
                            _startupUpdatePromptShown = true;
                            if (!this.IsDisposed && this.IsHandleCreated)
                            {
                                this.BeginInvoke(new Action(() =>
                                {
                                    if (!this.IsDisposed)
                                        CodexBankManager.Instance.ShowUpdatePrompt(manifest, this);
                                }));
                            }
                        }
                    }
                    catch { }
                    await Task.Delay(TimeSpan.FromMinutes(30));
                }
            });
        }

        private bool _startupUpdatePromptShown = false;
        public bool IsAppUpdateAvailable { get; private set; } = false;
        public bool IsScriptUpdateAvailable { get; private set; } = false;

        public void SetUpdateNotification(bool available)
        {
            IsAppUpdateAvailable = available;
            ApplyUpdateNotificationColors();
        }

        public void SetScriptUpdateNotification(bool available)
        {
            IsScriptUpdateAvailable = available;
            ApplyUpdateNotificationColors();
        }

        private void ApplyUpdateNotificationColors()
        {
            if (this.IsDisposed) return;

            if (this.InvokeRequired)
            {
                try
                {
                    this.BeginInvoke(new Action(ApplyUpdateNotificationColors));
                }
                catch { }
                return;
            }

            Color highlight = Color.Gold;
            Color defaultColor = UISkinManager.TextColor;

            aboutToolStripMenuItem.ForeColor = (IsAppUpdateAvailable || IsScriptUpdateAvailable) ? highlight : defaultColor;
            updateAppMenuItem.ForeColor = IsAppUpdateAvailable ? highlight : defaultColor;
            syncScriptMenuItem.ForeColor = IsScriptUpdateAvailable ? highlight : defaultColor;
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            base.OnFormClosing(e);
        }

        private void LoadPlugins()
        {
            if (Directory.Exists(Program.PluginsPath))
                Program.PluginsManager.LoadRange(Directory.GetFiles(Program.PluginsPath, "*.dll"));
        }

        class CharInfo
        {
            public string Username;
            public string Password;
        }

        private List<CharInfo> chars = new List<CharInfo>();
        public void LoadCharSelect()
        {
            if (this.InvokeRequired && this.IsHandleCreated && !this.IsDisposed)
            {
                this.BeginInvoke(new Action(LoadCharSelect));
                return;
            }
            menuCharSelect.Visible = true;
            if (chars.Count > 0) return;
            Config config = Config.Load(Application.StartupPath + "\\CharSelect.cfg");
            for (int i = 0; ; i++)
            {
                string data;
                try
                {
                    data = config.Get(i.ToString());
                }
                catch
                {
                    break;
                }

                if (data == null)
                    break;

                string[] parts = data.Split(',');
                if (parts.Length < 2 || string.IsNullOrWhiteSpace(parts[0]))
                    continue;

                CharInfo charInfo = new CharInfo
                {
                    Username = parts[0],
                    Password = parts[1]
                };
                chars.Add(charInfo);
                ToolStripItem added = menuCharSelect.DropDownItems.Add(charInfo.Username);
                added.Click -= new EventHandler(menuCharSelectItem_Click);
                added.Click += new EventHandler(menuCharSelectItem_Click);
            }
        }

        public void HideCharSelect()
        {
            if (this.InvokeRequired && this.IsHandleCreated && !this.IsDisposed)
            {
                this.BeginInvoke(new Action(HideCharSelect));
                return;
            }
            menuCharSelect.Visible = false;
        }

        private void menuCharSelectItem_Click(object sender, EventArgs e)
        {
            var menuItem = sender as ToolStripItem;
            var menuText = menuItem.Text;
            foreach (var item in chars)
            {
                if (item.Username == menuText)
                    AutoRelogin.Login(item.Username, item.Password);
            }
        }

        private void Root_FormClosing(object sender, FormClosingEventArgs e)
        {
            _skua?.StopScript();
            try { Grimoire.Tools.CodexInterface.CodexInterfaceManager.Stop(); } catch { }
            try { Maid.MaidCodexForm.ShutdownAllWorkers(); } catch { }

            try
            {
                if (VoiceChatManager.Instance.isRunning)
                {
                    VoiceChatManager.Instance.StopVoice();
                }
            }
            catch {}

            try
            {
                _superLagKillerOverlay?.Deactivate();
            }
            catch { }

            try
            {
                FlashBridge?.Dispose();
                FlashBridge = null;
                Flash.Bridge = null;
            }
            catch { }

            Hotkeys.InstalledHotkeys.ForEach(delegate (Hotkey h)
            {
                h.Uninstall();
            });
            SaveRecentMapItemMerged("MapItemLog.txt");
            KeyboardHook.DisposeIfCreated();
            Proxy.Instance.Stop(appClosing: true);
            CommandColorForm.Instance.Dispose();
            nTray.Visible = false;
            nTray.Icon.Dispose();
            nTray.Dispose();
        }

        private static void EnsureBundledLoaderSwf(string exeDir, string targetSwfPath)
        {
            try
            {
                using (Stream res = typeof(Root).Assembly.GetManifestResourceStream("grimoire.swf"))
                {
                    if (res == null) return;
                    byte[] embedded;
                    using (var ms = new MemoryStream((int)res.Length))
                    {
                        res.CopyTo(ms);
                        embedded = ms.ToArray();
                    }

                    bool needsWrite = !File.Exists(targetSwfPath);
                    if (!needsWrite)
                    {
                        try
                        {
                            byte[] existing = File.ReadAllBytes(targetSwfPath);
                            needsWrite = existing.Length != embedded.Length || !existing.SequenceEqual(embedded);
                        }
                        catch
                        {
                            needsWrite = true;
                        }
                    }

                    if (needsWrite)
                    {
                        string dir = Path.GetDirectoryName(targetSwfPath);
                        if (!string.IsNullOrEmpty(dir))
                            Directory.CreateDirectory(dir);
                        string tmp = targetSwfPath + ".tmp";
                        File.WriteAllBytes(tmp, embedded);
                        if (File.Exists(targetSwfPath))
                            File.Replace(tmp, targetSwfPath, null);
                        else
                            File.Move(tmp, targetSwfPath);
                    }
                }

                string legacyDriver = Path.Combine(exeDir, "Mods", "grim_scene_skip_v1.swf");
                if (File.Exists(legacyDriver))
                {
                    try { File.Delete(legacyDriver); } catch { }
                }
            }
            catch { }
        }

        public void InitFlashMovie(string gameSwf)
        {
            string exeDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
            string defaultLoaderPath = Path.Combine(exeDir, "Loader", "grimoire.swf");
            string swfPath = null;
            bool isDefaultLoader = string.IsNullOrEmpty(gameSwf);
            if (!string.IsNullOrEmpty(gameSwf))
            {
                try
                {
                    string rel = gameSwf.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar);
                    swfPath = Path.Combine(exeDir, rel);
                    isDefaultLoader = string.Equals(
                        Path.GetFullPath(swfPath),
                        Path.GetFullPath(defaultLoaderPath),
                        StringComparison.OrdinalIgnoreCase);
                }
                catch { swfPath = null; }
            }
            else
            {
                gameSwf = @"Loader\grimoire.swf";
                swfPath = defaultLoaderPath;
            }

            if (isDefaultLoader && !string.IsNullOrEmpty(swfPath))
            {
                EnsureBundledLoaderSwf(exeDir, swfPath);
            }

            if (string.IsNullOrEmpty(gameSwf) || string.IsNullOrEmpty(swfPath) || !File.Exists(swfPath))
            {
                try
                {
                    LogForm.Instance.AppendDebug("InitFlashMovie: flash path is not configured (null or empty). Showing placeholder.\r\n");
                }
                catch
                {
                }

                // Clear any existing controls and show a friendly message in the game container
                gameContainer.Controls.Clear();
                Label msg = new Label();
                msg.AutoSize = false;
                msg.Dock = DockStyle.Fill;
                msg.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
                msg.ForeColor = System.Drawing.Color.LightGray;
                msg.BackColor = System.Drawing.Color.FromArgb(30, 30, 36);
                msg.Text = "Game SWF not configured.\n\nPlace your game SWF at 'Loader\\grimoire.swf' relative to the exe,\nor add 'flash=Loader\\grimoire.swf' to ClientConfig.cfg.";
                msg.Font = new System.Drawing.Font(msg.Font.FontFamily, 12f);
                msg.Padding = new Padding(20);

                // Add a button allowing the user to pick a SWF now
                FlowLayoutPanel fl = new FlowLayoutPanel();
                fl.Dock = DockStyle.Fill;
                fl.FlowDirection = FlowDirection.TopDown;
                fl.WrapContents = false;
                fl.AutoScroll = true;
                fl.Padding = new Padding(20);
                fl.BackColor = gameContainer.BackColor;

                Button chooseBtn = new Button();
                chooseBtn.Text = "Choose SWF...";
                chooseBtn.AutoSize = true;
                chooseBtn.Padding = new Padding(8);
                chooseBtn.Anchor = AnchorStyles.None;

                chooseBtn.Click += (s, ev) =>
                {
                    using (OpenFileDialog ofd = new OpenFileDialog())
                    {
                        ofd.Filter = "Flash files (*.swf)|*.swf|All files (*.*)|*.*";
                        ofd.Title = "Select Game SWF";
                        if (ofd.ShowDialog() == DialogResult.OK)
                        {
                            try
                            {
                                string exeDirLocal = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
                                string loaderDir = Path.Combine(exeDirLocal, "Loader");
                                Directory.CreateDirectory(loaderDir);
                                string dest = Path.Combine(loaderDir, "grimoire.swf");
                                File.Copy(ofd.FileName, dest, true);
                                ClientConfig.SetValue(ClientConfig.C_FLASH, "Loader\\grimoire.swf");
                                // Reload using the newly set path
                                InitFlashMovie("Loader\\grimoire.swf");
                            }
                            catch (Exception ex)
                            {
                                try
                                {
                                    LogForm.Instance.AppendDebug("InitFlashMovie: failed to set SWF: " + ex.Message + "\r\n");
                                }
                                catch { }
                                MessageBox.Show("Failed to set SWF: " + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                            }
                        }
                    }
                };

                fl.Controls.Add(msg);
                fl.SetFlowBreak(msg, true);
                fl.Controls.Add(chooseBtn);

                gameContainer.Controls.Add(fl);

                return;
            }
            try
            {
                _superLagKillerOverlay?.Deactivate();
            }
            catch { }

            try
            {
                FlashBridge?.Dispose();
                FlashBridge = null;
                Flash.Bridge = null;
            }
            catch { }

            if (!AppUpdateDialog.EnsureEngineDllInstalled(this))
            {
                return;
            }

            Flash.SwfLoadProgress -= OnLoadProgress;
            Flash.SwfLoadProgress += OnLoadProgress;

            // Publish the manager on the UI thread before Flash starts delivering events.
            _ = BotManager.Instance;
            IFlashBridge bridge = new RuffleFlashBridge();
            bridge.ExternalCallReceived += Flash.HandleExternalCall;
            Flash.Bridge = bridge;
            FlashBridge = bridge;

            try
            {
                bridge.LoadSwf(swfPath, gameContainer);
            }
            catch (Exception ex)
            {
                try
                {
                    LogForm.Instance.AppendDebug($"[Ruffle] Failed to start engine: {ex.Message}\r\n");
                }
                catch { }
                MessageBox.Show(
                    $"Failed to start GrimCodex Ruffle engine:\n\n{ex.Message}",
                    "GrimCodex Ruffle",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
                return;
            }

            try
            {
                string quality = ClientConfig.GetValue(ClientConfig.C_QUALITY);
                if (string.IsNullOrEmpty(quality))
                {
                    quality = "High";
                    ClientConfig.SetValue(ClientConfig.C_QUALITY, quality);
                }
                bridge.SetQuality(quality);
            }
            catch (Exception ex)
            {
                try
                {
                    LogForm.Instance.AppendDebug($"[Quality] Failed to set rendering quality ({ClientConfig.GetValue(ClientConfig.C_QUALITY)}): {ex.Message}\r\n");
                }
                catch { }
            }
        }

        private void OnLoadProgress(int progress)
        {
            if (progress < 100) return;
            Flash.SwfLoadProgress -= OnLoadProgress;
        }

        public BotManager botManager => BotManager.Instance;

        private void botToolStripMenuItem_Click(object sender, EventArgs e)
        {
            this.ShowForm(() => BotManager.Instance);
        }

        private void fastTravelsToolStripMenuItem_Click(object sender, EventArgs e)
        {
            ShowForm(() => Travel.Instance);
        }

        private void loadersgrabbersToolStripMenuItem_Click(object sender, EventArgs e)
        {
            ShowForm(() => Loaders.Instance);
        }

        private void hotkeysToolStripMenuItem_Click(object sender, EventArgs e)
        {
            ShowForm(() => Hotkeys.Instance);
        }

        private void pluginManagerToolStripMenuItem_Click(object sender, EventArgs e)
        {
            ShowForm(() => PluginManager.Instance);
        }

        private void snifferToolStripMenuItem_Click(object sender, EventArgs e)
        {
            ShowForm(() => PacketLogger.Instance);
        }

        private void spammerToolStripMenuItem_Click(object sender, EventArgs e)
        {
            ShowForm(() => PacketSpammer.Instance);
        }

        private void tampererToolStripMenuItem_Click(object sender, EventArgs e)
        {
            ShowForm(() => PacketTamperer.Instance);
        }

        private void TriggerDeferredStartup()
        {
            if (Interlocked.Exchange(ref _deferredStartupTriggered, 1) != 0)
                return;
            if (this.IsDisposed || !this.IsHandleCreated)
                return;
            try
            {
                this.BeginInvoke(new Action(() =>
                {
                    if (this.IsDisposed) return;
                    try { Hotkeys.Instance.LoadHotkeys(); } catch { }
                    try { LoadPlugins(); } catch { }
                    StartStaggeredPrewarm();
                }));
            }
            catch { }
        }

        private void StartStaggeredPrewarm()
        {
            if (IsDisposed || _prewarmTimer != null)
                return;

            Func<Form>[] targets = new Func<Form>[]
            {
                () => BankForm.Instance,
                () => AutoAttackConfigForm.Instance,
                () => Travel.Instance,
                () => Loaders.Instance,
                () => AlchemistForm.Instance,
                () => CodexSkillForm.Instance,
                () => CodexEnrageForm.Instance,
                () => CodexForm.Instance,
                () => CosmeticForm.Instance,
                () => BotManager.Instance
            };

            _prewarmStep = 0;
            _prewarmTimer = new System.Windows.Forms.Timer { Interval = 180 };
            _prewarmTimer.Tick += (s, e) =>
            {
                // Never start another hidden form in a modal loop or during user interaction.
                // Unused tools can still initialize normally on the first request.
                if (IsDisposed || _prewarmStep >= targets.Length || !Enabled || !Visible ||
                    WindowState == FormWindowState.Minimized || _activeMenuDropDownItem != null ||
                    (Form.ActiveForm != null && Form.ActiveForm != this))
                {
                    if (_prewarmTimer != null)
                    {
                        _prewarmTimer.Stop();
                        _prewarmTimer.Dispose();
                        _prewarmTimer = null;
                    }
                    return;
                }

                try
                {
                    Form f = targets[_prewarmStep++]();
                    if (f != null && !f.IsDisposed)
                    {
                        UISkinManager.ApplyThemeIfNeeded(f);
                    }
                }
                catch { }
            };
            _prewarmTimer.Start();
        }

        private void CloseActiveMenuBeforeShow()
        {
            ToolStripMenuItem active = _activeMenuDropDownItem;
            if (active != null)
            {
                _activeMenuDropDownItem = null;
                _menuOutsideStartTick = 0;
                _menuAutoCloseTimer?.Stop();
                if (active.DropDown != null && active.DropDown.Visible)
                {
                    active.DropDown.Close(ToolStripDropDownCloseReason.ItemClicked);
                }
                darkMenuStrip1?.Update();
            }
        }

        public void ShowForm(Func<Form> formFactory)
        {
            if (formFactory == null)
                return;

            CloseActiveMenuBeforeShow();
            Form form = formFactory();
            ShowPreparedForm(form);
        }

        public void ShowForm(Form form)
        {
            if (form == null || form.IsDisposed)
                return;

            CloseActiveMenuBeforeShow();
            ShowPreparedForm(form);
        }

        private void ShowPreparedForm(Form form)
        {
            if (form == null || form.IsDisposed) return;
            if (form == this)
            {
                if (this.Visible)
                {
                    _visibleFormsBeforeHide.Clear();
                    List<Form> toHide = new List<Form>();
                    foreach (Form f in Application.OpenForms)
                    {
                        if (f != this && f.Visible)
                        {
                            toHide.Add(f);
                        }
                    }
                    foreach (Form f in toHide)
                    {
                        f.Hide();
                        _visibleFormsBeforeHide.Add(f);
                    }
                    this.Hide();
                }
                else
                {
                    this.Show();
                    this.WindowState = FormWindowState.Normal;
                    this.Activate();
                    foreach (Form f in _visibleFormsBeforeHide)
                    {
                        if (f != null && !f.IsDisposed)
                        {
                            f.Show();
                            f.BringToFront();
                        }
                    }
                    _visibleFormsBeforeHide.Clear();
                }
                return;
            }

            if (form.WindowState == FormWindowState.Minimized)
            {
                UISkinManager.ApplyThemeIfNeeded(form);
                // Show before restoring WindowState so WinForms clears the Win32 WS_MINIMIZE flag
                // even when the form was hidden while minimized (e.g. closed from the taskbar).
                form.Show();
                form.WindowState = FormWindowState.Normal;
                form.Activate();
                return;
            }
            else if (form.Visible)
            {
                form.Hide();
                return;
            }

            UISkinManager.ApplyThemeIfNeeded(form);
            form.Show();
            if (form.WindowState == FormWindowState.Minimized)
                form.WindowState = FormWindowState.Normal;
            if (!form.Focused)
                form.Activate();
        }

        private void cbCells_DropDown(object sender, EventArgs e) =>
            _ = Grimoire.UI.UiTasks.Observe(cbCells_DropDownAsync(sender, e), nameof(cbCells_DropDown));

        private async System.Threading.Tasks.Task cbCells_DropDownAsync(object sender, EventArgs e)
        {
            if (_fetchingCells || !Player.IsLoggedIn) return;
            _fetchingCells = true;
            int gen = Interlocked.Increment(ref _cellFetchGen);
            try
            {
                var snap = await Task.Run(() =>
                {
                    string mapBefore = string.Empty;
                    string[] c = null;
                    string mapAfter = string.Empty;
                    try { mapBefore = Player.Map ?? string.Empty; } catch { }
                    try { c = World.Cells; } catch { }
                    try { mapAfter = Player.Map ?? string.Empty; } catch { }
                    return new { Cells = c, MapBefore = mapBefore, MapAfter = mapAfter };
                });
                if (IsDisposed || snap.Cells == null || Volatile.Read(ref _cellFetchGen) != gen) return;
                if (!string.IsNullOrEmpty(snap.MapBefore) && !string.IsNullOrEmpty(snap.MapAfter) &&
                    !string.Equals(snap.MapBefore, snap.MapAfter, StringComparison.OrdinalIgnoreCase))
                    return;

                bool same = cbCells.Items.Count == snap.Cells.Length;
                if (same)
                {
                    for (int i = 0; i < snap.Cells.Length; i++)
                    {
                        if (!string.Equals(cbCells.Items[i] as string, snap.Cells[i], StringComparison.Ordinal))
                        {
                            same = false;
                            break;
                        }
                    }
                }
                if (same) return;

                string prev = cbCells.SelectedItem as string;
                cbCells.SelectedIndexChanged -= cbCells_SelectedIndexChanged;
                cbCells.BeginUpdate();
                try
                {
                    cbCells.Items.Clear();
                    cbCells.Items.AddRange(snap.Cells);
                    if (!string.IsNullOrEmpty(prev))
                        cbCells.SelectedItem = prev;
                }
                finally
                {
                    cbCells.EndUpdate();
                    cbCells.SelectedIndexChanged += cbCells_SelectedIndexChanged;
                }
            }
            finally
            {
                _fetchingCells = false;
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_prewarmTimer != null)
                {
                    _prewarmTimer.Stop();
                    _prewarmTimer.Dispose();
                    _prewarmTimer = null;
                }
                if (_menuAutoCloseTimer != null)
                {
                    _menuAutoCloseTimer.Stop();
                    _menuAutoCloseTimer.Dispose();
                    _menuAutoCloseTimer = null;
                }
                if (components != null)
                {
                    components.Dispose();
                }
            }
            base.Dispose(disposing);
        }

        private void InitializeComponent()
        {
            this.components = new System.ComponentModel.Container();
            System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(Root));
            this.nTray = new System.Windows.Forms.NotifyIcon(this.components);
            this.startToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.stopToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.managerToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.loadBotToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.btnMax = new System.Windows.Forms.Button();
            this.btnExit = new System.Windows.Forms.Button();
            this.btnMin = new System.Windows.Forms.Button();
            this.panel1 = new System.Windows.Forms.Panel();
            this.pnlMenuControls = new System.Windows.Forms.Panel();
            this.MenuMain = new System.Windows.Forms.MenuStrip();
            this.gameContainer = new System.Windows.Forms.Panel();
            this.splitContainer1 = new System.Windows.Forms.SplitContainer();
            this.btnGetCell = new DarkUI.Controls.DarkButton();
            this.chkStartBot = new DarkUI.Controls.DarkCheckBox();
            this.chkAutoAttack = new DarkUI.Controls.DarkCheckBox();
            this.cbAutoAttackMode = new DarkUI.Controls.DarkComboBox();
            this.btnBank = new DarkUI.Controls.DarkButton();
            this.cbCells = new DarkUI.Controls.DarkComboBox();
            this.cbPads = new DarkUI.Controls.DarkComboBox();
            this.darkMenuStrip1 = new DarkUI.Controls.DarkMenuStrip();
            this.botToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.toolsToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.fastTravelsToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.loadersgrabbersToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.hotkeysToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.pluginManagerToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.cosmeticsToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.bankToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.setsToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.eyeDropperToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.logsToolStripMenuItem1 = new System.Windows.Forms.ToolStripMenuItem();
            this.notepadToolStripMenuItem1 = new System.Windows.Forms.ToolStripMenuItem();
            this.changeServerMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.changeServerList = new System.Windows.Forms.ToolStripComboBox();
            this.DPSMeterToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.pvptoolStripMenuItem1 = new System.Windows.Forms.ToolStripMenuItem();
            this.dropUiToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.packetsToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.snifferToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.spammerToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.tampererToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.toolStripMenuItem1 = new System.Windows.Forms.ToolStripMenuItem();
            this.optionsToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.infRangeToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.provokeToolStripMenuItem1 = new System.Windows.Forms.ToolStripMenuItem();
            this.enemyMagnetToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.lagKillerToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.lowResourceModeToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.hidePlayersToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.skipCutscenesToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.disableAnimationsToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.enableOptionsToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.uiSkinsMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.maidStrip = new System.Windows.Forms.ToolStripMenuItem();
            this.codexStrip = new System.Windows.Forms.ToolStripMenuItem();
            this.pluginsStrip = new System.Windows.Forms.ToolStripMenuItem();
            this.aboutToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.menuCharSelect = new System.Windows.Forms.ToolStripMenuItem();
            ((System.ComponentModel.ISupportInitialize)(this.splitContainer1)).BeginInit();
            this.splitContainer1.Panel1.SuspendLayout();
            this.splitContainer1.SuspendLayout();
            this.darkMenuStrip1.SuspendLayout();
            this.SuspendLayout();
            // 
            // nTray
            // 
            this.nTray.Icon = ((System.Drawing.Icon)(resources.GetObject("nTray.Icon")));
            this.nTray.Text = "GrimLite";
            this.nTray.Visible = true;
            this.nTray.MouseClick += new System.Windows.Forms.MouseEventHandler(this.nTray_MouseClick);
            // 
            // startToolStripMenuItem
            // 
            this.startToolStripMenuItem.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(60)))), ((int)(((byte)(63)))), ((int)(((byte)(65)))));
            this.startToolStripMenuItem.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(220)))), ((int)(((byte)(220)))), ((int)(((byte)(220)))));
            this.startToolStripMenuItem.Name = "startToolStripMenuItem";
            this.startToolStripMenuItem.Size = new System.Drawing.Size(180, 22);
            this.startToolStripMenuItem.Text = "Start";
            this.startToolStripMenuItem.Click += new System.EventHandler(this.startToolStripMenuItem_Click);
            // 
            // stopToolStripMenuItem
            // 
            this.stopToolStripMenuItem.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Text;
            this.stopToolStripMenuItem.Enabled = false;
            this.stopToolStripMenuItem.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(153)))), ((int)(((byte)(153)))), ((int)(((byte)(153)))));
            this.stopToolStripMenuItem.Name = "stopToolStripMenuItem";
            this.stopToolStripMenuItem.Size = new System.Drawing.Size(180, 22);
            this.stopToolStripMenuItem.Text = "Stop";
            this.stopToolStripMenuItem.Click += new System.EventHandler(this.stopToolStripMenuItem_Click);
            // 
            // managerToolStripMenuItem
            // 
            this.managerToolStripMenuItem.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(60)))), ((int)(((byte)(63)))), ((int)(((byte)(65)))));
            this.managerToolStripMenuItem.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(220)))), ((int)(((byte)(220)))), ((int)(((byte)(220)))));
            this.managerToolStripMenuItem.Name = "managerToolStripMenuItem";
            this.managerToolStripMenuItem.Size = new System.Drawing.Size(180, 22);
            this.managerToolStripMenuItem.Text = "Manager";
            this.managerToolStripMenuItem.Click += new System.EventHandler(this.managerToolStripMenuItem_Click);
            // 
            // loadBotToolStripMenuItem
            // 
            this.loadBotToolStripMenuItem.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(60)))), ((int)(((byte)(63)))), ((int)(((byte)(65)))));
            this.loadBotToolStripMenuItem.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(220)))), ((int)(((byte)(220)))), ((int)(((byte)(220)))));
            this.loadBotToolStripMenuItem.Name = "loadBotToolStripMenuItem";
            this.loadBotToolStripMenuItem.Size = new System.Drawing.Size(180, 22);
            this.loadBotToolStripMenuItem.Text = "Load bot";
            this.loadBotToolStripMenuItem.Click += new System.EventHandler(this.loadBotToolStripMenuItem_Click);
            // 
            // btnMax
            // 
            this.btnMax.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(245)))), ((int)(((byte)(32)))), ((int)(((byte)(71)))));
            this.btnMax.Dock = System.Windows.Forms.DockStyle.Fill;
            this.btnMax.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.btnMax.ForeColor = System.Drawing.Color.Black;
            this.btnMax.Location = new System.Drawing.Point(49, 0);
            this.btnMax.Name = "btnMax";
            this.btnMax.Size = new System.Drawing.Size(37, 27);
            this.btnMax.TabIndex = 32;
            this.btnMax.Text = "🗖";
            this.btnMax.UseVisualStyleBackColor = true;
            this.btnMax.Click += new System.EventHandler(this.btnMax_Click);
            // 
            // btnExit
            // 
            this.btnExit.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(245)))), ((int)(((byte)(32)))), ((int)(((byte)(71)))));
            this.btnExit.Dock = System.Windows.Forms.DockStyle.Right;
            this.btnExit.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.btnExit.Font = new System.Drawing.Font("Microsoft Sans Serif", 9.75F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.btnExit.ForeColor = System.Drawing.Color.Black;
            this.btnExit.Location = new System.Drawing.Point(86, 0);
            this.btnExit.Name = "btnExit";
            this.btnExit.Size = new System.Drawing.Size(49, 27);
            this.btnExit.TabIndex = 33;
            this.btnExit.Text = "×";
            this.btnExit.UseVisualStyleBackColor = true;
            this.btnExit.Click += new System.EventHandler(this.btnExit_Click);
            // 
            // btnMin
            // 
            this.btnMin.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(245)))), ((int)(((byte)(32)))), ((int)(((byte)(71)))));
            this.btnMin.Dock = System.Windows.Forms.DockStyle.Left;
            this.btnMin.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.btnMin.ForeColor = System.Drawing.Color.Black;
            this.btnMin.Location = new System.Drawing.Point(0, 0);
            this.btnMin.Name = "btnMin";
            this.btnMin.Size = new System.Drawing.Size(49, 27);
            this.btnMin.TabIndex = 34;
            this.btnMin.Text = "🗕";
            this.btnMin.UseVisualStyleBackColor = true;
            this.btnMin.Click += new System.EventHandler(this.btnMin_Click);
            // 
            // panel1
            // 
            this.panel1.ImeMode = System.Windows.Forms.ImeMode.On;
            this.panel1.Location = new System.Drawing.Point(0, 0);
            this.panel1.Name = "panel1";
            this.panel1.Size = new System.Drawing.Size(200, 100);
            this.panel1.TabIndex = 0;
            // 
            // MenuMain
            // 
            this.MenuMain.Dock = System.Windows.Forms.DockStyle.None;
            this.MenuMain.ImageScalingSize = new System.Drawing.Size(24, 24);
            this.MenuMain.Location = new System.Drawing.Point(0, 0);
            this.MenuMain.Name = "MenuMain";
            this.MenuMain.Padding = new System.Windows.Forms.Padding(4, 1, 0, 1);
            this.MenuMain.Size = new System.Drawing.Size(202, 24);
            this.MenuMain.TabIndex = 37;
            this.MenuMain.Text = "pluginHolder";
            this.MenuMain.Visible = false;
            this.MenuMain.ItemAdded += new System.Windows.Forms.ToolStripItemEventHandler(this.pluginAdded);
            this.MenuMain.ItemRemoved += new System.Windows.Forms.ToolStripItemEventHandler(this.pluginRemoved);
            // 
            // gameContainer
            // 
            this.gameContainer.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(24)))), ((int)(((byte)(24)))), ((int)(((byte)(28)))));
            this.gameContainer.Dock = System.Windows.Forms.DockStyle.Fill;
            this.gameContainer.Location = new System.Drawing.Point(0, 32);
            this.gameContainer.Name = "gameContainer";
            this.gameContainer.Size = new System.Drawing.Size(962, 547);
            this.gameContainer.TabIndex = 40;
            // 
            // splitContainer1
            // 
            this.splitContainer1.Dock = System.Windows.Forms.DockStyle.Top;
            this.splitContainer1.FixedPanel = System.Windows.Forms.FixedPanel.Panel2;
            this.splitContainer1.IsSplitterFixed = true;
            this.splitContainer1.Location = new System.Drawing.Point(0, 0);
            this.splitContainer1.Name = "splitContainer1";
            // 
            // splitContainer1.Panel1
            // 
            this.pnlMenuControls.Dock = System.Windows.Forms.DockStyle.Right;
            this.pnlMenuControls.Size = new System.Drawing.Size(422, 32);
            this.pnlMenuControls.BackColor = System.Drawing.Color.FromArgb(28, 28, 30);
            this.pnlMenuControls.Controls.Add(this.btnBank);
            this.pnlMenuControls.Controls.Add(this.btnGetCell);
            this.pnlMenuControls.Controls.Add(this.cbCells);
            this.pnlMenuControls.Controls.Add(this.cbPads);
            this.pnlMenuControls.Controls.Add(this.cbAutoAttackMode);
            this.pnlMenuControls.Controls.Add(this.chkAutoAttack);
            this.pnlMenuControls.Controls.Add(this.chkStartBot);
            this.splitContainer1.Panel1.Controls.Add(this.pnlMenuControls);
            this.splitContainer1.Panel1.Controls.Add(this.darkMenuStrip1);
            this.splitContainer1.Panel1.ImeMode = System.Windows.Forms.ImeMode.On;
            // 
            // splitContainer1.Panel2
            // 
            this.splitContainer1.Panel2.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(28)))), ((int)(((byte)(32)))), ((int)(((byte)(40)))));
            this.splitContainer1.Panel2Collapsed = true;
            this.splitContainer1.Size = new System.Drawing.Size(962, 32);
            this.splitContainer1.SplitterDistance = 824;
            this.splitContainer1.SplitterWidth = 1;
            this.splitContainer1.TabIndex = 38;
            // 
            // btnGetCell
            // 
            this.btnGetCell.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left)));
            this.btnGetCell.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(44)))), ((int)(((byte)(44)))), ((int)(((byte)(46)))));
            this.btnGetCell.Checked = false;
            this.btnGetCell.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(245)))), ((int)(((byte)(245)))), ((int)(((byte)(247)))));
            this.btnGetCell.Location = new System.Drawing.Point(354, 5);
            this.btnGetCell.Name = "btnGetCell";
            this.btnGetCell.Size = new System.Drawing.Size(22, 22);
            this.btnGetCell.TabIndex = 39;
            this.btnGetCell.Text = "x";
            this.btnGetCell.Click += new System.EventHandler(this.btnGetCell_Click);
            // 
            // chkStartBot
            // 
            this.chkStartBot.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left)));
            this.chkStartBot.AutoSize = false;
            this.chkStartBot.BackColor = System.Drawing.Color.Transparent;
            this.chkStartBot.Location = new System.Drawing.Point(2, 7);
            this.chkStartBot.Name = "chkStartBot";
            this.chkStartBot.Size = new System.Drawing.Size(84, 18);
            this.chkStartBot.TabIndex = 38;
            this.chkStartBot.Text = "Start Bot";
            this.chkStartBot.CheckedChanged += new System.EventHandler(this.chkStartBot_CheckedChanged);
            // 
            // chkAutoAttack
            // 
            this.chkAutoAttack.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left)));
            this.chkAutoAttack.AutoSize = false;
            this.chkAutoAttack.BackColor = System.Drawing.Color.Transparent;
            this.chkAutoAttack.Location = new System.Drawing.Point(90, 8);
            this.chkAutoAttack.Name = "chkAutoAttack";
            this.chkAutoAttack.Size = new System.Drawing.Size(15, 16);
            this.chkAutoAttack.TabIndex = 37;
            this.chkAutoAttack.Text = "";
            this.chkAutoAttack.CheckedChanged += new System.EventHandler(this.chkAutoAttack_CheckedChanged);
            // 
            // cbAutoAttackMode
            // 
            this.cbAutoAttackMode.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left)));
            this.cbAutoAttackMode.FormattingEnabled = true;
            this.cbAutoAttackMode.Items.AddRange(new object[] {
            "Auto Attack",
            "Auto and Pot",
            "Set Config.."});
            this.cbAutoAttackMode.Location = new System.Drawing.Point(108, 5);
            this.cbAutoAttackMode.Name = "cbAutoAttackMode";
            this.cbAutoAttackMode.Size = new System.Drawing.Size(94, 22);
            this.cbAutoAttackMode.TabIndex = 40;
            this.cbAutoAttackMode.SelectedIndex = 0;
            this.cbAutoAttackMode.SelectedIndexChanged += new System.EventHandler(this.cbAutoAttackMode_SelectedIndexChanged);
            // 
            // btnBank
            // 
            this.btnBank.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left)));
            this.btnBank.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(44)))), ((int)(((byte)(44)))), ((int)(((byte)(46)))));
            this.btnBank.Checked = false;
            this.btnBank.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(245)))), ((int)(((byte)(245)))), ((int)(((byte)(247)))));
            this.btnBank.Location = new System.Drawing.Point(380, 5);
            this.btnBank.Name = "btnBank";
            this.btnBank.Size = new System.Drawing.Size(40, 22);
            this.btnBank.TabIndex = 36;
            this.btnBank.Text = "Bank";
            this.btnBank.Click += new System.EventHandler(this.btnBank_Click_1);
            // 
            // cbCells
            // 
            this.cbCells.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left)));
            this.cbCells.FormattingEnabled = true;
            this.cbCells.Location = new System.Drawing.Point(280, 5);
            this.cbCells.MaxDropDownItems = 50;
            this.cbCells.Name = "cbCells";
            this.cbCells.Size = new System.Drawing.Size(70, 22);
            this.cbCells.TabIndex = 18;
            this.cbCells.TabStop = false;
            this.cbCells.SelectedIndexChanged += new System.EventHandler(this.cbCells_SelectedIndexChanged);
            this.cbCells.DropDown += new System.EventHandler(this.cbCells_DropDown);
            this.cbCells.KeyDown += new System.Windows.Forms.KeyEventHandler(this.ToolbarCombo_BlockKeyboard);
            this.cbCells.KeyPress += new System.Windows.Forms.KeyPressEventHandler(this.ToolbarCombo_BlockKeyPress);
            this.cbCells.DropDownClosed += new System.EventHandler(this.ToolbarCombo_DropDownClosed);
            // 
            // cbPads
            // 
            this.cbPads.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left)));
            this.cbPads.FormattingEnabled = true;
            this.cbPads.Items.AddRange(new object[] {
            "Center",
            "Spawn",
            "Left",
            "Right",
            "Top",
            "Bottom",
            "Up",
            "Down"});
            this.cbPads.Location = new System.Drawing.Point(206, 5);
            this.cbPads.MaxDropDownItems = 50;
            this.cbPads.Name = "cbPads";
            this.cbPads.Size = new System.Drawing.Size(70, 22);
            this.cbPads.TabIndex = 17;
            this.cbPads.TabStop = false;
            this.cbPads.SelectedIndexChanged += new System.EventHandler(this.cbPads_SelectedIndexChanged);
            this.cbPads.KeyDown += new System.Windows.Forms.KeyEventHandler(this.ToolbarCombo_BlockKeyboard);
            this.cbPads.KeyPress += new System.Windows.Forms.KeyPressEventHandler(this.ToolbarCombo_BlockKeyPress);
            this.cbPads.DropDownClosed += new System.EventHandler(this.ToolbarCombo_DropDownClosed);
            // 
            // darkMenuStrip1
            // 
            this.darkMenuStrip1.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(36)))), ((int)(((byte)(36)))), ((int)(((byte)(46)))));
            this.darkMenuStrip1.Dock = System.Windows.Forms.DockStyle.Fill;
            this.darkMenuStrip1.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(220)))), ((int)(((byte)(220)))), ((int)(((byte)(220)))));
            this.darkMenuStrip1.GripMargin = new System.Windows.Forms.Padding(0);
            this.darkMenuStrip1.ImageScalingSize = new System.Drawing.Size(24, 24);
            this.darkMenuStrip1.ImeMode = System.Windows.Forms.ImeMode.NoControl;
            //AWAS LU KLO KERUBAH SENDIRI NJING
            this.darkMenuStrip1.Renderer = new CustomDarkMenuRenderer();
            this.darkMenuStrip1.Items.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.botToolStripMenuItem,
            this.toolsToolStripMenuItem,
            this.packetsToolStripMenuItem,
            this.optionsToolStripMenuItem,
            this.maidStrip,
            this.codexStrip,
            this._skuaMenu,
            this.pluginsStrip,
            this.aboutToolStripMenuItem,
            this.menuCharSelect});
            this.darkMenuStrip1.Location = new System.Drawing.Point(0, 0);
            this.darkMenuStrip1.Name = "darkMenuStrip1";
            this.darkMenuStrip1.Padding = new System.Windows.Forms.Padding(6, 4, 2, 4);
            this.darkMenuStrip1.Size = new System.Drawing.Size(962, 32);
            this.darkMenuStrip1.Stretch = false;
            this.darkMenuStrip1.TabIndex = 35;
            this.darkMenuStrip1.Text = "darkMenuStrip1";
            this.darkMenuStrip1.MouseDown += new System.Windows.Forms.MouseEventHandler(this.MenuMain_MouseDown);
            // 
            // botToolStripMenuItem
            // 
            this.botToolStripMenuItem.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(36)))), ((int)(((byte)(36)))), ((int)(((byte)(46)))));
            this.botToolStripMenuItem.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(220)))), ((int)(((byte)(220)))), ((int)(((byte)(220)))));
            this.botToolStripMenuItem.Name = "botToolStripMenuItem";
            this.botToolStripMenuItem.Size = new System.Drawing.Size(37, 23);
            this.botToolStripMenuItem.Text = "Bot";
            this.botToolStripMenuItem.Click += new System.EventHandler(this.botToolStripMenuItem_Click);
            // 
            // toolsToolStripMenuItem
            // 
            this.toolsToolStripMenuItem.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(36)))), ((int)(((byte)(36)))), ((int)(((byte)(46)))));
            this.toolsToolStripMenuItem.DropDownItems.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.fastTravelsToolStripMenuItem,
            this.loadersgrabbersToolStripMenuItem,
            this.hotkeysToolStripMenuItem,
            this.pluginManagerToolStripMenuItem,
            this.cosmeticsToolStripMenuItem,
            this.setsToolStripMenuItem,
            this.eyeDropperToolStripMenuItem,
            this.logsToolStripMenuItem1,
            this.notepadToolStripMenuItem1,
            this.changeServerMenuItem,
            this.DPSMeterToolStripMenuItem,
            this.pvptoolStripMenuItem1,
            this.dropUiToolStripMenuItem});
            this.toolsToolStripMenuItem.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(220)))), ((int)(((byte)(220)))), ((int)(((byte)(220)))));
            this.toolsToolStripMenuItem.Name = "toolsToolStripMenuItem";
            this.toolsToolStripMenuItem.Size = new System.Drawing.Size(46, 23);
            this.toolsToolStripMenuItem.Text = "Tools";
            // 
            // fastTravelsToolStripMenuItem
            // 
            this.fastTravelsToolStripMenuItem.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(36)))), ((int)(((byte)(36)))), ((int)(((byte)(46)))));
            this.fastTravelsToolStripMenuItem.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(220)))), ((int)(((byte)(220)))), ((int)(((byte)(220)))));
            this.fastTravelsToolStripMenuItem.Name = "fastTravelsToolStripMenuItem";
            this.fastTravelsToolStripMenuItem.Size = new System.Drawing.Size(187, 22);
            this.fastTravelsToolStripMenuItem.Text = "Fast travels";
            this.fastTravelsToolStripMenuItem.Click += new System.EventHandler(this.fastTravelsToolStripMenuItem_Click);
            // 
            // loadersgrabbersToolStripMenuItem
            // 
            this.loadersgrabbersToolStripMenuItem.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(36)))), ((int)(((byte)(36)))), ((int)(((byte)(46)))));
            this.loadersgrabbersToolStripMenuItem.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(220)))), ((int)(((byte)(220)))), ((int)(((byte)(220)))));
            this.loadersgrabbersToolStripMenuItem.Name = "loadersgrabbersToolStripMenuItem";
            this.loadersgrabbersToolStripMenuItem.Size = new System.Drawing.Size(187, 22);
            this.loadersgrabbersToolStripMenuItem.Text = "Loaders/grabbers";
            this.loadersgrabbersToolStripMenuItem.Click += new System.EventHandler(this.loadersgrabbersToolStripMenuItem_Click);
            // 
            // hotkeysToolStripMenuItem
            // 
            this.hotkeysToolStripMenuItem.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(36)))), ((int)(((byte)(36)))), ((int)(((byte)(46)))));
            this.hotkeysToolStripMenuItem.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(220)))), ((int)(((byte)(220)))), ((int)(((byte)(220)))));
            this.hotkeysToolStripMenuItem.Name = "hotkeysToolStripMenuItem";
            this.hotkeysToolStripMenuItem.Size = new System.Drawing.Size(187, 22);
            this.hotkeysToolStripMenuItem.Text = "Hotkeys";
            this.hotkeysToolStripMenuItem.Click += new System.EventHandler(this.hotkeysToolStripMenuItem_Click);
            // 
            // pluginManagerToolStripMenuItem
            // 
            this.pluginManagerToolStripMenuItem.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(36)))), ((int)(((byte)(36)))), ((int)(((byte)(46)))));
            this.pluginManagerToolStripMenuItem.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(220)))), ((int)(((byte)(220)))), ((int)(((byte)(220)))));
            this.pluginManagerToolStripMenuItem.Name = "pluginManagerToolStripMenuItem";
            this.pluginManagerToolStripMenuItem.Size = new System.Drawing.Size(187, 22);
            this.pluginManagerToolStripMenuItem.Text = "Plugin manager";
            this.pluginManagerToolStripMenuItem.Click += new System.EventHandler(this.pluginManagerToolStripMenuItem_Click);
            // 
            // 
            // cosmeticsToolStripMenuItem
            // 
            this.cosmeticsToolStripMenuItem.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(36)))), ((int)(((byte)(36)))), ((int)(((byte)(46)))));
            this.cosmeticsToolStripMenuItem.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(220)))), ((int)(((byte)(220)))), ((int)(((byte)(220)))));
            this.cosmeticsToolStripMenuItem.Name = "cosmeticsToolStripMenuItem";
            this.cosmeticsToolStripMenuItem.Size = new System.Drawing.Size(187, 22);
            this.cosmeticsToolStripMenuItem.Text = "Cosmetics";
            this.cosmeticsToolStripMenuItem.Click += new System.EventHandler(this.cosmeticsToolStripMenuItem_Click);
            // 
            // bankToolStripMenuItem
            // 
            this.bankToolStripMenuItem.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(36)))), ((int)(((byte)(36)))), ((int)(((byte)(46)))));
            this.bankToolStripMenuItem.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(220)))), ((int)(((byte)(220)))), ((int)(((byte)(220)))));
            this.bankToolStripMenuItem.Name = "bankToolStripMenuItem";
            this.bankToolStripMenuItem.Size = new System.Drawing.Size(180, 22);
            this.bankToolStripMenuItem.Text = "Bank";
            this.bankToolStripMenuItem.Click += new System.EventHandler(this.bankToolStripMenuItem_Click);
            // 
            // setsToolStripMenuItem
            // 
            this.setsToolStripMenuItem.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(36)))), ((int)(((byte)(36)))), ((int)(((byte)(46)))));
            this.setsToolStripMenuItem.Enabled = false;
            this.setsToolStripMenuItem.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(153)))), ((int)(((byte)(153)))), ((int)(((byte)(153)))));
            this.setsToolStripMenuItem.Name = "setsToolStripMenuItem";
            this.setsToolStripMenuItem.Size = new System.Drawing.Size(187, 22);
            this.setsToolStripMenuItem.Text = "Sets";
            this.setsToolStripMenuItem.Visible = false;
            this.setsToolStripMenuItem.Click += new System.EventHandler(this.setsToolStripMenuItem_Click);
            // 
            // eyeDropperToolStripMenuItem
            // 
            this.eyeDropperToolStripMenuItem.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(36)))), ((int)(((byte)(36)))), ((int)(((byte)(46)))));
            this.eyeDropperToolStripMenuItem.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(220)))), ((int)(((byte)(220)))), ((int)(((byte)(220)))));
            this.eyeDropperToolStripMenuItem.Name = "eyeDropperToolStripMenuItem";
            this.eyeDropperToolStripMenuItem.Size = new System.Drawing.Size(187, 22);
            this.eyeDropperToolStripMenuItem.Text = "Eye Dropper";
            this.eyeDropperToolStripMenuItem.Click += new System.EventHandler(this.eyeDropperToolStripMenuItem_Click_1);
            // 
            // logsToolStripMenuItem1
            // 
            this.logsToolStripMenuItem1.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(36)))), ((int)(((byte)(36)))), ((int)(((byte)(46)))));
            this.logsToolStripMenuItem1.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(220)))), ((int)(((byte)(220)))), ((int)(((byte)(220)))));
            this.logsToolStripMenuItem1.Name = "logsToolStripMenuItem1";
            this.logsToolStripMenuItem1.Size = new System.Drawing.Size(187, 22);
            this.logsToolStripMenuItem1.Text = "Logs";
            this.logsToolStripMenuItem1.Click += new System.EventHandler(this.logsToolStripMenuItem1_Click);
            // 
            // notepadToolStripMenuItem1
            // 
            this.notepadToolStripMenuItem1.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(36)))), ((int)(((byte)(36)))), ((int)(((byte)(46)))));
            this.notepadToolStripMenuItem1.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(220)))), ((int)(((byte)(220)))), ((int)(((byte)(220)))));
            this.notepadToolStripMenuItem1.Name = "notepadToolStripMenuItem1";
            this.notepadToolStripMenuItem1.Size = new System.Drawing.Size(187, 22);
            this.notepadToolStripMenuItem1.Text = "Notepad";
            this.notepadToolStripMenuItem1.Click += new System.EventHandler(this.notepadToolStripMenuItem1_Click);
            // 
            // changeServerMenuItem
            // 
            this.changeServerMenuItem.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(36)))), ((int)(((byte)(36)))), ((int)(((byte)(46)))));
            this.changeServerMenuItem.DropDownItems.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.changeServerList});
            this.changeServerMenuItem.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(220)))), ((int)(((byte)(220)))), ((int)(((byte)(220)))));
            this.changeServerMenuItem.Name = "changeServerMenuItem";
            this.changeServerMenuItem.Size = new System.Drawing.Size(187, 22);
            this.changeServerMenuItem.Text = "Change Server";
            this.changeServerMenuItem.Visible = false;
            // 
            // changeServerList
            // 
            this.changeServerList.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(60)))), ((int)(((byte)(63)))), ((int)(((byte)(65)))));
            this.changeServerList.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            this.changeServerList.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(220)))), ((int)(((byte)(220)))), ((int)(((byte)(220)))));
            this.changeServerList.Name = "changeServerList";
            this.changeServerList.Size = new System.Drawing.Size(180, 23);
            this.changeServerList.SelectedIndexChanged += new System.EventHandler(this.changeServerList_SelectedIndexChanged);
            // 
            // DPSMeterToolStripMenuItem
            // 
            this.DPSMeterToolStripMenuItem.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(36)))), ((int)(((byte)(36)))), ((int)(((byte)(46)))));
            this.DPSMeterToolStripMenuItem.Enabled = false;
            this.DPSMeterToolStripMenuItem.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(153)))), ((int)(((byte)(153)))), ((int)(((byte)(153)))));
            this.DPSMeterToolStripMenuItem.Name = "DPSMeterToolStripMenuItem";
            this.DPSMeterToolStripMenuItem.Size = new System.Drawing.Size(187, 22);
            this.DPSMeterToolStripMenuItem.Text = "DPS Meter";
            this.DPSMeterToolStripMenuItem.Visible = false;
            this.DPSMeterToolStripMenuItem.Click += new System.EventHandler(this.dPSMeterToolStripMenuItem_Click);
            // 
            // pvptoolStripMenuItem1
            // 
            this.pvptoolStripMenuItem1.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(36)))), ((int)(((byte)(36)))), ((int)(((byte)(46)))));
            this.pvptoolStripMenuItem1.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(220)))), ((int)(((byte)(220)))), ((int)(((byte)(220)))));
            this.pvptoolStripMenuItem1.Name = "pvptoolStripMenuItem1";
            this.pvptoolStripMenuItem1.Size = new System.Drawing.Size(187, 22);
            this.pvptoolStripMenuItem1.Text = "PvP";
            this.pvptoolStripMenuItem1.Visible = false;
            this.pvptoolStripMenuItem1.Click += new System.EventHandler(this.pvptoolStripMenuItem1_Click);
            // 
            // dropUiToolStripMenuItem
            // 
            this.dropUiToolStripMenuItem.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(36)))), ((int)(((byte)(36)))), ((int)(((byte)(46)))));
            this.dropUiToolStripMenuItem.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(220)))), ((int)(((byte)(220)))), ((int)(((byte)(220)))));
            this.dropUiToolStripMenuItem.Name = "dropUiToolStripMenuItem";
            this.dropUiToolStripMenuItem.Size = new System.Drawing.Size(187, 22);
            this.dropUiToolStripMenuItem.Text = "Drop UI";
            this.dropUiToolStripMenuItem.Click += new System.EventHandler(this.dropUiToolStripMenuItem_Click);
            // 
            // packetsToolStripMenuItem
            // 
            this.packetsToolStripMenuItem.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(36)))), ((int)(((byte)(36)))), ((int)(((byte)(46)))));
            this.packetsToolStripMenuItem.DropDownItems.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.snifferToolStripMenuItem,
            this.spammerToolStripMenuItem,
            this.tampererToolStripMenuItem,
            this.toolStripMenuItem1});
            this.packetsToolStripMenuItem.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(220)))), ((int)(((byte)(220)))), ((int)(((byte)(220)))));
            this.packetsToolStripMenuItem.Name = "packetsToolStripMenuItem";
            this.packetsToolStripMenuItem.Size = new System.Drawing.Size(59, 23);
            this.packetsToolStripMenuItem.Text = "Packets";
            // 
            // snifferToolStripMenuItem
            // 
            this.snifferToolStripMenuItem.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(36)))), ((int)(((byte)(36)))), ((int)(((byte)(46)))));
            this.snifferToolStripMenuItem.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(220)))), ((int)(((byte)(220)))), ((int)(((byte)(220)))));
            this.snifferToolStripMenuItem.Name = "snifferToolStripMenuItem";
            this.snifferToolStripMenuItem.Size = new System.Drawing.Size(132, 22);
            this.snifferToolStripMenuItem.Text = "Sniffer";
            this.snifferToolStripMenuItem.Click += new System.EventHandler(this.snifferToolStripMenuItem_Click);
            // 
            // spammerToolStripMenuItem
            // 
            this.spammerToolStripMenuItem.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(36)))), ((int)(((byte)(36)))), ((int)(((byte)(46)))));
            this.spammerToolStripMenuItem.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(220)))), ((int)(((byte)(220)))), ((int)(((byte)(220)))));
            this.spammerToolStripMenuItem.Name = "spammerToolStripMenuItem";
            this.spammerToolStripMenuItem.Size = new System.Drawing.Size(132, 22);
            this.spammerToolStripMenuItem.Text = "Spammer";
            this.spammerToolStripMenuItem.Click += new System.EventHandler(this.spammerToolStripMenuItem_Click);
            // 
            // tampererToolStripMenuItem
            // 
            this.tampererToolStripMenuItem.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(36)))), ((int)(((byte)(36)))), ((int)(((byte)(46)))));
            this.tampererToolStripMenuItem.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(220)))), ((int)(((byte)(220)))), ((int)(((byte)(220)))));
            this.tampererToolStripMenuItem.Name = "tampererToolStripMenuItem";
            this.tampererToolStripMenuItem.Size = new System.Drawing.Size(132, 22);
            this.tampererToolStripMenuItem.Text = "Tamperer";
            this.tampererToolStripMenuItem.Click += new System.EventHandler(this.tampererToolStripMenuItem_Click);
            // 
            // toolStripMenuItem1
            // 
            this.toolStripMenuItem1.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(36)))), ((int)(((byte)(36)))), ((int)(((byte)(46)))));
            this.toolStripMenuItem1.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(220)))), ((int)(((byte)(220)))), ((int)(((byte)(220)))));
            this.toolStripMenuItem1.Name = "toolStripMenuItem1";
            this.toolStripMenuItem1.Size = new System.Drawing.Size(132, 22);
            this.toolStripMenuItem1.Text = "Interceptor";
            this.toolStripMenuItem1.Visible = false;
            this.toolStripMenuItem1.Click += new System.EventHandler(this.toolStripMenuItem1_Click);
            // 
            // optionsToolStripMenuItem
            // 
            this.optionsToolStripMenuItem.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(36)))), ((int)(((byte)(36)))), ((int)(((byte)(46)))));
            this.optionsToolStripMenuItem.DropDownItems.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.infRangeToolStripMenuItem,
            this.provokeToolStripMenuItem1,
            this.enemyMagnetToolStripMenuItem,
            this.lagKillerToolStripMenuItem,
            this.lowResourceModeToolStripMenuItem,
            this.hidePlayersToolStripMenuItem,
            this.skipCutscenesToolStripMenuItem,
            this.disableAnimationsToolStripMenuItem,
            this.enableOptionsToolStripMenuItem});
            this.optionsToolStripMenuItem.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(220)))), ((int)(((byte)(220)))), ((int)(((byte)(220)))));
            this.optionsToolStripMenuItem.Name = "optionsToolStripMenuItem";
            this.optionsToolStripMenuItem.Size = new System.Drawing.Size(61, 23);
            this.optionsToolStripMenuItem.Text = "Options";
            // 
            // infRangeToolStripMenuItem
            // 
            this.infRangeToolStripMenuItem.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(36)))), ((int)(((byte)(36)))), ((int)(((byte)(46)))));
            this.infRangeToolStripMenuItem.CheckOnClick = true;
            this.infRangeToolStripMenuItem.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(220)))), ((int)(((byte)(220)))), ((int)(((byte)(220)))));
            this.infRangeToolStripMenuItem.ImageScaling = System.Windows.Forms.ToolStripItemImageScaling.None;
            this.infRangeToolStripMenuItem.Margin = new System.Windows.Forms.Padding(0, 1, 0, 0);
            this.infRangeToolStripMenuItem.Name = "infRangeToolStripMenuItem";
            this.infRangeToolStripMenuItem.Size = new System.Drawing.Size(176, 22);
            this.infRangeToolStripMenuItem.Text = "Infinite Range";
            this.infRangeToolStripMenuItem.Click += new System.EventHandler(this.infRangeToolStripMenuItem_Click);
            // 
            // provokeToolStripMenuItem1
            // 
            this.provokeToolStripMenuItem1.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(36)))), ((int)(((byte)(36)))), ((int)(((byte)(46)))));
            this.provokeToolStripMenuItem1.CheckOnClick = true;
            this.provokeToolStripMenuItem1.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(220)))), ((int)(((byte)(220)))), ((int)(((byte)(220)))));
            this.provokeToolStripMenuItem1.ImageScaling = System.Windows.Forms.ToolStripItemImageScaling.None;
            this.provokeToolStripMenuItem1.Margin = new System.Windows.Forms.Padding(0, 1, 0, 0);
            this.provokeToolStripMenuItem1.Name = "provokeToolStripMenuItem1";
            this.provokeToolStripMenuItem1.Size = new System.Drawing.Size(176, 22);
            this.provokeToolStripMenuItem1.Text = "Provoke";
            this.provokeToolStripMenuItem1.Click += new System.EventHandler(this.provokeToolStripMenuItem1_Click);
            // 
            // enemyMagnetToolStripMenuItem
            // 
            this.enemyMagnetToolStripMenuItem.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(36)))), ((int)(((byte)(36)))), ((int)(((byte)(46)))));
            this.enemyMagnetToolStripMenuItem.CheckOnClick = true;
            this.enemyMagnetToolStripMenuItem.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(220)))), ((int)(((byte)(220)))), ((int)(((byte)(220)))));
            this.enemyMagnetToolStripMenuItem.ImageScaling = System.Windows.Forms.ToolStripItemImageScaling.None;
            this.enemyMagnetToolStripMenuItem.Margin = new System.Windows.Forms.Padding(0, 1, 0, 0);
            this.enemyMagnetToolStripMenuItem.Name = "enemyMagnetToolStripMenuItem";
            this.enemyMagnetToolStripMenuItem.Size = new System.Drawing.Size(176, 22);
            this.enemyMagnetToolStripMenuItem.Text = "Enemy Magnet";
            this.enemyMagnetToolStripMenuItem.Click += new System.EventHandler(this.enemyMagnetToolStripMenuItem_Click);
            // 
            // lagKillerToolStripMenuItem
            // 
            this.lagKillerToolStripMenuItem.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(36)))), ((int)(((byte)(36)))), ((int)(((byte)(46)))));
            this.lagKillerToolStripMenuItem.CheckOnClick = true;
            this.lagKillerToolStripMenuItem.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(220)))), ((int)(((byte)(220)))), ((int)(((byte)(220)))));
            this.lagKillerToolStripMenuItem.ImageScaling = System.Windows.Forms.ToolStripItemImageScaling.None;
            this.lagKillerToolStripMenuItem.Margin = new System.Windows.Forms.Padding(0, 1, 0, 0);
            this.lagKillerToolStripMenuItem.Name = "lagKillerToolStripMenuItem";
            this.lagKillerToolStripMenuItem.Size = new System.Drawing.Size(176, 22);
            this.lagKillerToolStripMenuItem.Text = "Lag Killer";
            this.lagKillerToolStripMenuItem.Click += new System.EventHandler(this.lagKillerToolStripMenuItem_Click);
            // 
            // lowResourceModeToolStripMenuItem
            // 
            this.lowResourceModeToolStripMenuItem.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(36)))), ((int)(((byte)(36)))), ((int)(((byte)(46)))));
            this.lowResourceModeToolStripMenuItem.CheckOnClick = true;
            this.lowResourceModeToolStripMenuItem.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(220)))), ((int)(((byte)(220)))), ((int)(((byte)(220)))));
            this.lowResourceModeToolStripMenuItem.ImageScaling = System.Windows.Forms.ToolStripItemImageScaling.None;
            this.lowResourceModeToolStripMenuItem.Margin = new System.Windows.Forms.Padding(0, 1, 0, 0);
            this.lowResourceModeToolStripMenuItem.Name = "lowResourceModeToolStripMenuItem";
            this.lowResourceModeToolStripMenuItem.Size = new System.Drawing.Size(176, 22);
            this.lowResourceModeToolStripMenuItem.Text = "Super Lag Killer";
            this.lowResourceModeToolStripMenuItem.Click += new System.EventHandler(this.lowResourceModeToolStripMenuItem_Click);
            // 
            // hidePlayersToolStripMenuItem
            // 
            this.hidePlayersToolStripMenuItem.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(36)))), ((int)(((byte)(36)))), ((int)(((byte)(46)))));
            this.hidePlayersToolStripMenuItem.CheckOnClick = true;
            this.hidePlayersToolStripMenuItem.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(220)))), ((int)(((byte)(220)))), ((int)(((byte)(220)))));
            this.hidePlayersToolStripMenuItem.ImageScaling = System.Windows.Forms.ToolStripItemImageScaling.None;
            this.hidePlayersToolStripMenuItem.Margin = new System.Windows.Forms.Padding(0, 1, 0, 0);
            this.hidePlayersToolStripMenuItem.Name = "hidePlayersToolStripMenuItem";
            this.hidePlayersToolStripMenuItem.Size = new System.Drawing.Size(176, 22);
            this.hidePlayersToolStripMenuItem.Text = "Hide Players";
            this.hidePlayersToolStripMenuItem.Click += new System.EventHandler(this.hidePlayersToolStripMenuItem_Click);
            // 
            // skipCutscenesToolStripMenuItem
            // 
            this.skipCutscenesToolStripMenuItem.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(36)))), ((int)(((byte)(36)))), ((int)(((byte)(46)))));
            this.skipCutscenesToolStripMenuItem.CheckOnClick = true;
            this.skipCutscenesToolStripMenuItem.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(220)))), ((int)(((byte)(220)))), ((int)(((byte)(220)))));
            this.skipCutscenesToolStripMenuItem.ImageScaling = System.Windows.Forms.ToolStripItemImageScaling.None;
            this.skipCutscenesToolStripMenuItem.Margin = new System.Windows.Forms.Padding(0, 1, 0, 0);
            this.skipCutscenesToolStripMenuItem.Name = "skipCutscenesToolStripMenuItem";
            this.skipCutscenesToolStripMenuItem.Size = new System.Drawing.Size(176, 22);
            this.skipCutscenesToolStripMenuItem.Text = "Skip Cutscenes";
            this.skipCutscenesToolStripMenuItem.Click += new System.EventHandler(this.skipCutscenesToolStripMenuItem_Click);
            // 
            // disableAnimationsToolStripMenuItem
            // 
            this.disableAnimationsToolStripMenuItem.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(36)))), ((int)(((byte)(36)))), ((int)(((byte)(46)))));
            this.disableAnimationsToolStripMenuItem.CheckOnClick = true;
            this.disableAnimationsToolStripMenuItem.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(220)))), ((int)(((byte)(220)))), ((int)(((byte)(220)))));
            this.disableAnimationsToolStripMenuItem.ImageScaling = System.Windows.Forms.ToolStripItemImageScaling.None;
            this.disableAnimationsToolStripMenuItem.Margin = new System.Windows.Forms.Padding(0, 1, 0, 0);
            this.disableAnimationsToolStripMenuItem.Name = "disableAnimationsToolStripMenuItem";
            this.disableAnimationsToolStripMenuItem.Size = new System.Drawing.Size(176, 22);
            this.disableAnimationsToolStripMenuItem.Text = "Disable Animations";
            this.disableAnimationsToolStripMenuItem.Visible = false;
            this.disableAnimationsToolStripMenuItem.Click += new System.EventHandler(this.disableAnimationsToolStripMenuItem_Click);
            // 
            // enableOptionsToolStripMenuItem
            // 
            this.enableOptionsToolStripMenuItem.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(36)))), ((int)(((byte)(36)))), ((int)(((byte)(46)))));
            this.enableOptionsToolStripMenuItem.CheckOnClick = true;
            this.enableOptionsToolStripMenuItem.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(220)))), ((int)(((byte)(220)))), ((int)(((byte)(220)))));
            this.enableOptionsToolStripMenuItem.ImageScaling = System.Windows.Forms.ToolStripItemImageScaling.None;
            this.enableOptionsToolStripMenuItem.Margin = new System.Windows.Forms.Padding(0, 1, 0, 0);
            this.enableOptionsToolStripMenuItem.Name = "enableOptionsToolStripMenuItem";
            this.enableOptionsToolStripMenuItem.Size = new System.Drawing.Size(176, 22);
            this.enableOptionsToolStripMenuItem.Text = "Enable Options";
            this.enableOptionsToolStripMenuItem.Visible = false;
            this.enableOptionsToolStripMenuItem.Click += new System.EventHandler(this.enableOptionsToolStripMenuItem_Click);
            // 
            // uiSkinsMenuItem
            // 
            this.uiSkinsMenuItem.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(36)))), ((int)(((byte)(36)))), ((int)(((byte)(46)))));
            this.uiSkinsMenuItem.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(220)))), ((int)(((byte)(220)))), ((int)(((byte)(220)))));
            this.uiSkinsMenuItem.Name = "uiSkinsMenuItem";
            this.uiSkinsMenuItem.Size = new System.Drawing.Size(180, 22);
            this.uiSkinsMenuItem.Text = "UI Skins";
            this.uiSkinsMenuItem.Click += new System.EventHandler(this.uiSkinsMenuItem_Click);
            // 
            // maidStrip
            // 
            this.maidStrip.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(36)))), ((int)(((byte)(36)))), ((int)(((byte)(46)))));
            this.maidStrip.Font = new System.Drawing.Font("Segoe UI", 9F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.maidStrip.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(220)))), ((int)(((byte)(220)))), ((int)(((byte)(220)))));
            this.maidStrip.Name = "maidStrip";
            this.maidStrip.Size = new System.Drawing.Size(46, 23);
            this.maidStrip.Text = "Maid";

            // 
            // maidRemakeMenuItem
            // 
            this.maidRemakeMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.maidRemakeMenuItem.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(36)))), ((int)(((byte)(36)))), ((int)(((byte)(46)))));
            this.maidRemakeMenuItem.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(220)))), ((int)(((byte)(220)))), ((int)(((byte)(220)))));
            this.maidRemakeMenuItem.Name = "maidRemakeMenuItem";
            this.maidRemakeMenuItem.Size = new System.Drawing.Size(160, 22);
            this.maidRemakeMenuItem.Text = "Maid Remake";
            this.maidRemakeMenuItem.Click += new System.EventHandler(this.maidRemakeMenuItem_Click);

            // 
            // maidCodexMenuItem
            // 
            this.maidCodexMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.maidCodexMenuItem.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(36)))), ((int)(((byte)(36)))), ((int)(((byte)(46)))));
            this.maidCodexMenuItem.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(220)))), ((int)(((byte)(220)))), ((int)(((byte)(220)))));
            this.maidCodexMenuItem.Name = "maidCodexMenuItem";
            this.maidCodexMenuItem.Size = new System.Drawing.Size(160, 22);
            this.maidCodexMenuItem.Text = "Maid Codex";
            this.maidCodexMenuItem.Click += new System.EventHandler(this.maidCodexMenuItem_Click);

            this.maidStrip.DropDownItems.AddRange(new System.Windows.Forms.ToolStripItem[] {
                this.maidRemakeMenuItem,
                this.maidCodexMenuItem
            });
            // 
            // codexStrip
            // 
            this.codexStrip.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(36)))), ((int)(((byte)(36)))), ((int)(((byte)(46)))));
            this.codexStrip.Font = new System.Drawing.Font("Segoe UI", 9F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.codexStrip.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(220)))), ((int)(((byte)(220)))), ((int)(((byte)(220)))));
            this.codexStrip.Name = "codexStrip";
            this.codexStrip.Size = new System.Drawing.Size(58, 23);
            this.codexStrip.Text = "Codex";
            
            // 
            // voiceChatMenuItem
            // 
            this.voiceChatMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.voiceChatMenuItem.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(36)))), ((int)(((byte)(36)))), ((int)(((byte)(46)))));
            this.voiceChatMenuItem.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(220)))), ((int)(((byte)(220)))), ((int)(((byte)(220)))));
            this.voiceChatMenuItem.Name = "voiceChatMenuItem";
            this.voiceChatMenuItem.Size = new System.Drawing.Size(180, 22);
            this.voiceChatMenuItem.Text = "Voice Chat";
            this.voiceChatMenuItem.Click += new System.EventHandler(this.voiceChatMenuItem_Click);
            
            // 
            // skillMomentMenuItem
            // 
            this.skillMomentMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.skillMomentMenuItem.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(36)))), ((int)(((byte)(36)))), ((int)(((byte)(46)))));
            this.skillMomentMenuItem.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(220)))), ((int)(((byte)(220)))), ((int)(((byte)(220)))));
            this.skillMomentMenuItem.Name = "skillMomentMenuItem";
            this.skillMomentMenuItem.Size = new System.Drawing.Size(180, 22);
            this.skillMomentMenuItem.Text = "Skill Moment";
            this.skillMomentMenuItem.Click += new System.EventHandler(this.skillMomentMenuItem_Click);

            // 
            // loopEnrageMenuItem
            // 
            this.loopEnrageMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.loopEnrageMenuItem.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(36)))), ((int)(((byte)(36)))), ((int)(((byte)(46)))));
            this.loopEnrageMenuItem.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(220)))), ((int)(((byte)(220)))), ((int)(((byte)(220)))));
            this.loopEnrageMenuItem.Name = "loopEnrageMenuItem";
            this.loopEnrageMenuItem.Size = new System.Drawing.Size(180, 22);
            this.loopEnrageMenuItem.Text = "Loop Taunt";
            this.loopEnrageMenuItem.Click += new System.EventHandler(this.loopEnrageMenuItem_Click);

            // 
            // bypassMapMenuItem
            // 
            this.bypassMapMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.bypassMapMenuItem.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(36)))), ((int)(((byte)(36)))), ((int)(((byte)(46)))));
            this.bypassMapMenuItem.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(220)))), ((int)(((byte)(220)))), ((int)(((byte)(220)))));
            this.bypassMapMenuItem.Name = "bypassMapMenuItem";
            this.bypassMapMenuItem.Size = new System.Drawing.Size(180, 22);
            this.bypassMapMenuItem.Text = "Bypass Story";
            this.bypassMapMenuItem.Click += new System.EventHandler(this.bypassMapMenuItem_Click);

            // 
            // questPinnerMenuItem
            // 
            this.questPinnerMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.questPinnerMenuItem.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(36)))), ((int)(((byte)(36)))), ((int)(((byte)(46)))));
            this.questPinnerMenuItem.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(220)))), ((int)(((byte)(220)))), ((int)(((byte)(220)))));
            this.questPinnerMenuItem.Name = "questPinnerMenuItem";
            this.questPinnerMenuItem.Size = new System.Drawing.Size(180, 22);
            this.questPinnerMenuItem.Text = "Quest Pinner";
            this.questPinnerMenuItem.Click += new System.EventHandler(this.questPinnerMenuItem_Click);
            
            // 
            // 
            // alchemistMenuItem
            // 
            this.alchemistMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.alchemistMenuItem.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(36)))), ((int)(((byte)(36)))), ((int)(((byte)(46)))));
            this.alchemistMenuItem.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(220)))), ((int)(((byte)(220)))), ((int)(((byte)(220)))));
            this.alchemistMenuItem.Name = "alchemistMenuItem";
            this.alchemistMenuItem.Size = new System.Drawing.Size(180, 22);
            this.alchemistMenuItem.Text = "Alchemist";
            this.alchemistMenuItem.Click += new System.EventHandler(this.alchemistMenuItem_Click);
            
            this.codexStrip.DropDownItems.AddRange(new System.Windows.Forms.ToolStripItem[] {
                this.voiceChatMenuItem,
                this.skillMomentMenuItem,
                this.loopEnrageMenuItem,
                this.bypassMapMenuItem,
                this.questPinnerMenuItem,
                this.alchemistMenuItem,
                this.bankToolStripMenuItem,
                this.uiSkinsMenuItem
            });
            // 
            // pluginsStrip
            // 
            this.pluginsStrip.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(36)))), ((int)(((byte)(36)))), ((int)(((byte)(46)))));
            this.pluginsStrip.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(220)))), ((int)(((byte)(220)))), ((int)(((byte)(220)))));
            this.pluginsStrip.Name = "pluginsStrip";
            this.pluginsStrip.Size = new System.Drawing.Size(58, 23);
            this.pluginsStrip.Text = "Plugins";
            _skuaMenu.Click += (s, e) => ShowForm(() =>
            {
                if (_skua == null || _skua.IsDisposed)
                    _skua = new SkuaForm(this);
                return _skua;
            });
            // 
            // appDetailMenuItem
            // 
            this.appDetailMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.appDetailMenuItem.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(36)))), ((int)(((byte)(36)))), ((int)(((byte)(46)))));
            this.appDetailMenuItem.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(220)))), ((int)(((byte)(220)))), ((int)(((byte)(220)))));
            this.appDetailMenuItem.Name = "appDetailMenuItem";
            this.appDetailMenuItem.Size = new System.Drawing.Size(180, 22);
            this.appDetailMenuItem.Text = "App Detail";
            this.appDetailMenuItem.Click += new System.EventHandler(this.appDetailMenuItem_Click);
            // 
            // updateAppMenuItem
            // 
            this.updateAppMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.updateAppMenuItem.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(36)))), ((int)(((byte)(36)))), ((int)(((byte)(46)))));
            this.updateAppMenuItem.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(220)))), ((int)(((byte)(220)))), ((int)(((byte)(220)))));
            this.updateAppMenuItem.Name = "updateAppMenuItem";
            this.updateAppMenuItem.Size = new System.Drawing.Size(180, 22);
            this.updateAppMenuItem.Text = "Update App";
            this.updateAppMenuItem.Click += new System.EventHandler(this.updateAppMenuItem_Click);
            // 
            // syncScriptMenuItem
            // 
            this.syncScriptMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.syncScriptMenuItem.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(36)))), ((int)(((byte)(36)))), ((int)(((byte)(46)))));
            this.syncScriptMenuItem.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(220)))), ((int)(((byte)(220)))), ((int)(((byte)(220)))));
            this.syncScriptMenuItem.Name = "syncScriptMenuItem";
            this.syncScriptMenuItem.Size = new System.Drawing.Size(180, 22);
            this.syncScriptMenuItem.Text = "Sync Update Script";
            this.syncScriptMenuItem.Click += new System.EventHandler(this.syncScriptMenuItem_Click);
            // 
            // aboutToolStripMenuItem
            // 
            this.aboutToolStripMenuItem.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(36)))), ((int)(((byte)(36)))), ((int)(((byte)(46)))));
            this.aboutToolStripMenuItem.DropDownItems.AddRange(new System.Windows.Forms.ToolStripItem[] {
                this.appDetailMenuItem,
                this.updateAppMenuItem,
                this.syncScriptMenuItem
            });
            this.aboutToolStripMenuItem.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(220)))), ((int)(((byte)(220)))), ((int)(((byte)(220)))));
            this.aboutToolStripMenuItem.Name = "aboutToolStripMenuItem";
            this.aboutToolStripMenuItem.Size = new System.Drawing.Size(52, 23);
            this.aboutToolStripMenuItem.Text = "About";
            // 
            // menuCharSelect
            // 
            this.menuCharSelect.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(36)))), ((int)(((byte)(36)))), ((int)(((byte)(46)))));
            this.menuCharSelect.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(220)))), ((int)(((byte)(220)))), ((int)(((byte)(220)))));
            this.menuCharSelect.Name = "menuCharSelect";
            this.menuCharSelect.Size = new System.Drawing.Size(78, 23);
            this.menuCharSelect.Text = "Char Select";
            // 
            // Root
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 13F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.None;
            this.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(36)))), ((int)(((byte)(36)))), ((int)(((byte)(46)))));
            this.ClientSize = new System.Drawing.Size(962, 579);
            this.Controls.Add(this.gameContainer);
            this.Controls.Add(this.splitContainer1);
            this.Controls.Add(this.MenuMain);
            this.ForeColor = System.Drawing.SystemColors.Window;
            this.Icon = ((System.Drawing.Icon)(resources.GetObject("$this.Icon")));
            this.KeyPreview = true;
            this.Name = "Root";
            this.StartPosition = System.Windows.Forms.FormStartPosition.CenterScreen;
            this.Text = "GrimCodex Ruffle";
            this.FormClosing += new System.Windows.Forms.FormClosingEventHandler(this.Root_FormClosing);
            this.Load += new System.EventHandler(this.Root_Load);
            this.KeyPress += new System.Windows.Forms.KeyPressEventHandler(this.Root_KeyPress);
            this.splitContainer1.Panel1.ResumeLayout(false);
            this.splitContainer1.Panel1.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)(this.splitContainer1)).EndInit();
            this.splitContainer1.ResumeLayout(false);
            this.darkMenuStrip1.ResumeLayout(false);
            this.darkMenuStrip1.PerformLayout();
            this.ResumeLayout(false);
            this.PerformLayout();

        }

        private void Instance_Click(object sender, EventArgs e)
        {
            throw new NotImplementedException();
        }

        private void logsToolStripMenuItem_Click(object sender, EventArgs e)
        {
            ShowForm(LogForm.Instance);
        }

        private void btnJump_Click(object sender, EventArgs e)
        {
            string Cell = (string)this.cbCells.SelectedItem;
            string Pad = (string)this.cbPads.SelectedItem;
            Player.MoveToCell(Cell ?? Player.Cell, Pad ?? Player.Pad);
        }

        private void cosmeticsToolStripMenuItem_Click(object sender, EventArgs e)
        {
            ShowForm(() => CosmeticForm.Instance);
        }

        private void bankToolStripMenuItem_Click(object sender, EventArgs e)
        {
            ShowForm(() => BankForm.Instance);
        }

        private void setsToolStripMenuItem_Click(object sender, EventArgs e)
        {
            ShowForm(() => Set.Instance);
        }

        private void grimoireSuggestionsToolStripMenuItem_Click(object sender, EventArgs e)
        {

        }

        public void BotStateChanged(bool IsRunning)
        {
            if (IsRunning)
            {
                _skua?.StopScript();
                if (chkAutoAttack != null && chkAutoAttack.Checked)
                    chkAutoAttack.Checked = false;
                startToolStripMenuItem.Enabled = false;
                stopToolStripMenuItem.Enabled = true;
            }
            else
            {
                startToolStripMenuItem.Enabled = true;
                stopToolStripMenuItem.Enabled = false;
            }
        }

        private void changeServerList_SelectedIndexChanged(object sender, EventArgs e) =>
            _ = Grimoire.UI.UiTasks.Observe(changeServerList_SelectedIndexChangedAsync(sender, e), nameof(changeServerList_SelectedIndexChanged));

        private async System.Threading.Tasks.Task changeServerList_SelectedIndexChangedAsync(object sender, EventArgs e)
        {
            if (!Player.IsLoggedIn) return;
            string server = changeServerList.Items[changeServerList.SelectedIndex].ToString();
            changeServerList.Visible = false;
            Player.Logout();
            await AutoRelogin.Login(new Server() { Name = server }, 3000, cts: new System.Threading.CancellationTokenSource(), ensureSuccess: false);
            changeServerList.Visible = true;
        }

        private void nTray_MouseClick(object sender, MouseEventArgs e)
        {
            ShowForm(this);
        }

        private void eyeDropperToolStripMenuItem_Click_1(object sender, EventArgs e)
        {
            ShowForm(() => EyeDropper.Instance);
        }

        private void logsToolStripMenuItem1_Click(object sender, EventArgs e)
        {
            ShowForm(() => LogForm.Instance);
        }

        private void notepadToolStripMenuItem1_Click(object sender, EventArgs e)
        {
            ShowForm(() => Notepad.Instance);
        }

        private void infRangeToolStripMenuItem_Click(object sender, EventArgs e)
        {
            bool check = infRangeToolStripMenuItem.Checked;
            OptionsManager.InfiniteRange = check;
            var bm = BotManager.ExistingInstance;
            if (bm != null && bm.chkInfiniteRange.Checked != check)
                bm.chkInfiniteRange.Checked = check;
        }

        private void provokeToolStripMenuItem1_Click(object sender, EventArgs e)
        {
            bool check = provokeToolStripMenuItem1.Checked;
            OptionsManager.ProvokeMonsters = check;
            var bm = BotManager.ExistingInstance;
            if (bm != null && bm.chkProvoke.Checked != check)
                bm.chkProvoke.Checked = check;
        }

        private void enemyMagnetToolStripMenuItem_Click(object sender, EventArgs e)
        {
            bool check = enemyMagnetToolStripMenuItem.Checked;
            OptionsManager.EnemyMagnet = check;
            var bm = BotManager.ExistingInstance;
            if (bm != null && bm.chkMagnet.Checked != check)
                bm.chkMagnet.Checked = check;
        }

        private void lagKillerToolStripMenuItem_Click(object sender, EventArgs e)
        {
            bool check = lagKillerToolStripMenuItem.Checked;
            OptionsManager.LagKiller = check;
            OptionsManager.SetLagKiller(check);
            var bm = BotManager.ExistingInstance;
            if (bm != null && bm.chkLag.Checked != check)
                bm.chkLag.Checked = check;
        }

        private void lowResourceModeToolStripMenuItem_Click(object sender, EventArgs e)
        {
            bool enabled = lowResourceModeToolStripMenuItem.Checked;
            SetSuperLagKillerOverlay(enabled);
            FlashBridge?.SetLowResourceMode(enabled);
        }

        public void SetWorkerLowResourceMode(bool enabled)
        {
            if (IsDisposed) return;
            if (InvokeRequired && IsHandleCreated)
            {
                try { BeginInvoke(new Action(() => SetWorkerLowResourceMode(enabled))); } catch { }
                return;
            }
            if (lowResourceModeToolStripMenuItem != null)
                lowResourceModeToolStripMenuItem.Checked = enabled;
            FlashBridge?.SetLowResourceMode(enabled);
        }

        private void SetSuperLagKillerOverlay(bool enabled)
        {
            if (gameContainer == null || gameContainer.IsDisposed)
                return;

            if (enabled)
            {
                if (_superLagKillerOverlay == null || _superLagKillerOverlay.IsDisposed)
                {
                    _superLagKillerOverlay = new SuperLagKillerOverlay();
                    _superLagKillerOverlay.DisableRequested += (s, ev) =>
                    {
                        lowResourceModeToolStripMenuItem.Checked = false;
                        SetSuperLagKillerOverlay(false);
                        FlashBridge?.SetLowResourceMode(false);
                    };
                }

                if (!gameContainer.Controls.Contains(_superLagKillerOverlay))
                {
                    gameContainer.Controls.Add(_superLagKillerOverlay);
                }

                _superLagKillerOverlay.SetWindowPaused(_isWindowMinimized);
                _superLagKillerOverlay.Activate();
            }
            else
            {
                _superLagKillerOverlay?.Deactivate();
            }
        }

        private void hidePlayersToolStripMenuItem_Click(object sender, EventArgs e)
        {
            bool check = hidePlayersToolStripMenuItem.Checked;
            OptionsManager.HidePlayers = check;
            var bm = BotManager.ExistingInstance;
            if (bm != null && bm.chkHidePlayers.Checked != check)
                bm.chkHidePlayers.Checked = check;
        }

        private void skipCutscenesToolStripMenuItem_Click(object sender, EventArgs e)
        {
            bool check = skipCutscenesToolStripMenuItem.Checked;
            OptionsManager.SkipCutscenes = check;
            var bm = BotManager.ExistingInstance;
            if (bm != null && bm.chkSkipCutscenes.Checked != check)
                bm.chkSkipCutscenes.Checked = check;
        }

        private void disableAnimationsToolStripMenuItem_Click(object sender, EventArgs e)
        {
            bool check = disableAnimationsToolStripMenuItem.Checked;
            OptionsManager.DisableAnimations = check;
            var bm = BotManager.ExistingInstance;
            if (bm != null && bm.chkDisableAnims.Checked != check)
                bm.chkDisableAnims.Checked = check;
        }

        private void enableOptionsToolStripMenuItem_Click(object sender, EventArgs e)
        {
            bool check = enableOptionsToolStripMenuItem.Checked;
            var bm = BotManager.ExistingInstance;
            if (bm != null && bm.chkEnableSettings.Checked != check)
                bm.chkEnableSettings.Checked = check;
            if (check)
                OptionsManager.Start();
            else
                OptionsManager.Stop();
        }

        private void uiSkinsMenuItem_Click(object sender, EventArgs e)
        {
            ShowForm(() => UISkinForm.Instance);
        }

        [DllImportAttribute("user32.dll")]
        public static extern IntPtr SendMessage(IntPtr hWnd, int Msg, IntPtr wParam, IntPtr lParam);
        [DllImportAttribute("user32.dll")]
        public static extern bool ReleaseCapture();

        public const int WM_NCLBUTTONDOWN = 0xA1;
        public const int HT_CAPTION = 0x2;

        private void MenuMain_MouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                ReleaseCapture();
                SendMessage(Handle, WM_NCLBUTTONDOWN, new IntPtr(HT_CAPTION), IntPtr.Zero);
                //Message.Create(Handle, WM_NCLBUTTONDOWN, (IntPtr)HT_CAPTION, IntPtr.Zero);
            }
        }

        private Rectangle _lastMaximizedWorkingArea;

        protected override void WndProc(ref System.Windows.Forms.Message m)
        {
            const int WM_GETMINMAXINFO = 0x0024;
            const int WM_ENTERMENULOOP = 0x0211;
            const int WM_EXITMENULOOP = 0x0212;
            const int WM_ENTERSIZEMOVE = 0x0231;
            const int WM_EXITSIZEMOVE = 0x0232;

            if (m.Msg == WM_ENTERSIZEMOVE)
            {
                CrashWatchdog.SetSizeMoveActive(true);
            }
            else if (m.Msg == WM_EXITSIZEMOVE)
            {
                CrashWatchdog.SetSizeMoveActive(false);
            }
            else if (m.Msg == WM_ENTERMENULOOP)
            {
                CrashWatchdog.SetMenuLoopActive(true);
            }
            else if (m.Msg == WM_EXITMENULOOP)
            {
                CrashWatchdog.SetMenuLoopActive(false);
            }
            else if (m.Msg == WM_GETMINMAXINFO && this.IsHandleCreated)
            {
                try
                {
                    Rectangle workingArea = Screen.FromControl(this).WorkingArea;
                    if (workingArea != _lastMaximizedWorkingArea)
                    {
                        _lastMaximizedWorkingArea = workingArea;
                        this.MaximizedBounds = new Rectangle(0, 0, workingArea.Width, workingArea.Height);
                    }
                }
                catch { }
            }

            base.WndProc(ref m);
        }

        private void startToolStripMenuItem_Click(object sender, EventArgs e)
        {
            if (Player.IsAlive && Player.IsLoggedIn && BotManager.Instance.lstCommands.Items.Count > 0)
            {
                BotManager.Instance.MultiMode();
                BotManager.Instance.ActiveBotEngine.IsRunningChanged += BotManager.Instance.OnIsRunningChanged;
                BotManager.Instance.ActiveBotEngine.IndexChanged += BotManager.Instance.OnIndexChanged;
                BotManager.Instance.ActiveBotEngine.ConfigurationChanged += BotManager.Instance.OnConfigurationChanged;
                BotManager.Instance.ActiveBotEngine.Start(BotManager.Instance.GenerateConfiguration());
                BotManager.Instance.BotStateChanged(IsRunning: true);
                this.BotStateChanged(IsRunning: true);
            }
        }

        private void stopToolStripMenuItem_Click(object sender, EventArgs e) =>
            _ = Grimoire.UI.UiTasks.Observe(stopToolStripMenuItem_ClickAsync(sender, e), nameof(stopToolStripMenuItem_Click));

        private async System.Threading.Tasks.Task stopToolStripMenuItem_ClickAsync(object sender, EventArgs e)
        {
            if (Configuration.Instance.Items != null && Configuration.Instance.BankOnStop)
            {
                foreach (InventoryItem item in Player.Inventory.Items)
                {
                    if (!item.IsEquipped && item.IsAcItem && item.Category != "Class" && item.Name.ToLower() != "treasure potion" && Configuration.Instance.Items.Contains(item.Name))
                    {
                        Player.Bank.TransferToBank(item.Name);
                        await Task.Delay(70);
                        LogForm.Instance.AppendDebug("Transferred to Bank: " + item.Name + "\r\n");
                    }
                }
                LogForm.Instance.AppendDebug("Banked all AC Items in Items list \r\n");
            }
            BotManager.Instance.ActiveBotEngine.Stop();
            this.stopToolStripMenuItem.Enabled = false;
            BotManager.Instance.MultiMode();
            await Task.Delay(2000);
            BotManager.Instance.BotStateChanged(IsRunning: false);
            this.BotStateChanged(IsRunning: false);
        }

        private void btnExit_Click(object sender, EventArgs e)
        {
            this.Close();
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                {
                    cp.Style |= 0x20000 | 0x80000 | 0x40000; //WS_MINIMIZEBOX | WS_SYSMENU | WS_SIZEBOX;
                }
                return cp;
            }
        }

        private void btnMax_Click(object sender, EventArgs e)
        {
            this.WindowState = this.WindowState == FormWindowState.Maximized ? FormWindowState.Normal : FormWindowState.Maximized;
        }

        private void btnMin_Click(object sender, EventArgs e)
        {
            this.WindowState = FormWindowState.Minimized;
        }

        private void pluginAdded(object sender, ToolStripItemEventArgs e)
        {
            if (e.Item != null)
            {
                UISkinManager.ApplyThemeToMenuItem(e.Item);
            }
            pluginsStrip.DropDownItems.Add(e.Item);
        }

        private void pluginRemoved(object sender, ToolStripItemEventArgs e)
        {
            pluginsStrip.DropDownItems.Remove(e.Item);
        }

        private void managerToolStripMenuItem_Click(object sender, EventArgs e)
        {
            ShowForm(botManager);
        }

        private void Root_KeyPress(object sender, KeyPressEventArgs e)
        {

        }

        private void dPSMeterToolStripMenuItem_Click(object sender, EventArgs e)
        {
            ShowForm(DPSForm.Instance);
        }

        private void loadBotToolStripMenuItem_Click(object sender, EventArgs e)
        {
            botManager.btnLoad_Click(sender, e);
        }

        private void btnBank_Click_1(object sender, EventArgs e)
        {
            Player.Bank.Show();
        }

        private void ToolbarCombo_BlockKeyboard(object sender, KeyEventArgs e)
        {
            e.Handled = true;
            e.SuppressKeyPress = true;
            ReturnFocusToGame();
        }

        private void ToolbarCombo_BlockKeyPress(object sender, KeyPressEventArgs e)
        {
            e.Handled = true;
            ReturnFocusToGame();
        }

        private void ToolbarCombo_DropDownClosed(object sender, EventArgs e)
        {
            BeginInvoke((MethodInvoker)ReturnFocusToGame);
        }

        private void ReturnFocusToGame()
        {
            try
            {
                this.ActiveControl = null;
                if (gameContainer != null && gameContainer.Controls.Count > 0)
                    gameContainer.Controls[0].Focus();
                else
                    gameContainer?.Focus();
            }
            catch { }
        }

        private void cbCells_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (!Player.IsLoggedIn) return;
            string cell = (string)this.cbCells.SelectedItem;
            if (cell != null)
            {
                string pad = (string)this.cbPads.SelectedItem;
                Interlocked.Increment(ref _manualCellJumpSeq);
                Player.MoveToCell(cell, pad ?? "Spawn");
            }
            ReturnFocusToGame();
        }
        private void cbPads_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (!Player.IsLoggedIn) return;
            string pad = (string)cbPads.SelectedItem;
            if (pad != null)
            {
                string cell = (string)this.cbCells.SelectedItem;
                Interlocked.Increment(ref _manualCellJumpSeq);
                Player.MoveToCell(cell ?? Player.Cell, pad);
            }
            ReturnFocusToGame();
        }

        public List<Skill> GetSkillPresetForCurrentClass()
        {
            return getSkillPreset();
        }

        public Task<bool> TrySpecialClassComboAsync(CancellationToken ct = default)
        {
            return SpecialClassCombo(ct);
        }

        private List<Skill> getSkillPreset()
        {
            List<Skill> listSkill = new List<Skill>();
            try
            {
                string playerClass = Player.EquippedClass;
                if (string.IsNullOrWhiteSpace(playerClass))
                    return listSkill;

                string skillPreset = ClientConfig.GetSkillPreset(playerClass);
                if (!string.IsNullOrWhiteSpace(skillPreset))
                {
                    AutoAttackConfigForm.ParsePreset(skillPreset, out List<AutoAttackConfigForm.PresetSkillItem> parsed, out bool wait);
                    foreach (var entry in parsed)
                    {
                        listSkill.Add(entry.ToRuntimeSkill(wait));
                    }
                }
            }
            catch
            {
                LogForm.Instance.AppendDebug("Error while loading skill preset for " + Player.EquippedClass + "\r\n");
            }
            return listSkill;
        }

        private List<Skill> BuildAutoAttackSkills(bool usePotion)
        {
            List<Skill> listSkill = getSkillPreset();
            if (listSkill.Count <= 0)
            {
                listSkill = new List<Skill>
                {
                    new Skill { Type = Skill.SkillType.Normal, Index = "1" },
                    new Skill { Type = Skill.SkillType.Normal, Index = "2" },
                    new Skill { Type = Skill.SkillType.Normal, Index = "3" },
                    new Skill { Type = Skill.SkillType.Normal, Index = "4" }
                };
                if (usePotion)
                {
                    listSkill.Add(new Skill { Type = Skill.SkillType.Normal, Index = "5" });
                }
            }
            else if (usePotion && !listSkill.Any(s => s.Index == "5"))
            {
                listSkill.Add(new Skill { Type = Skill.SkillType.Normal, Index = "5" });
            }
            return listSkill;
        }

        private CancellationTokenSource _autoAttackCts;
        private int _manualCellJumpSeq;
        private int _skillPresetSeq;
        private int _lastAutoAttackModeIndex = 0;
        private bool _suppressAutoAttackModeChanged;
        private volatile bool _aaCounterActive;
        private long _aaCounterUntilMs;
        private int _aaCounterGen;
        private int _aaCounterHooked;

        private void ResetAutoAttackCounterState()
        {
            Interlocked.Increment(ref _aaCounterGen);
            _aaCounterActive = false;
            Interlocked.Exchange(ref _aaCounterUntilMs, 0);
        }

        public void NotifyAntiCounterSettingChanged(bool enabled)
        {
            if (!enabled)
                ResetAutoAttackCounterState();
        }

        private bool IsAutoAttackCounterActive()
        {
            if (!ClientConfig.AutoAttackAntiCounter)
                return false;
            if (!_aaCounterActive)
                return false;
            long untilMs = Interlocked.Read(ref _aaCounterUntilMs);
            if (untilMs > 0 && DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() >= untilMs)
            {
                _aaCounterActive = false;
                Interlocked.Exchange(ref _aaCounterUntilMs, 0);
                return false;
            }
            return true;
        }

        private void OnAutoAttackFlashPacket(string function, params object[] args)
        {
            if (function != "packetFromServer" || args == null || args.Length == 0)
                return;
            if (!ClientConfig.AutoAttackAntiCounter)
                return;
            string raw = args[0] as string;
            if (string.IsNullOrEmpty(raw))
                return;

            try
            {
                if (raw.IndexOf("prepares a counter attack", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    var cts = _autoAttackCts;
                    if (cts == null || cts.IsCancellationRequested)
                        return;
                    CancellationToken ct = cts.Token;
                    int gen = Interlocked.Increment(ref _aaCounterGen);
                    Task.Run(async () =>
                    {
                        try
                        {
                            await Task.Delay(1500, ct).ConfigureAwait(false);
                            if (ct.IsCancellationRequested || gen != Volatile.Read(ref _aaCounterGen))
                                return;
                            _aaCounterActive = true;
                            Interlocked.Exchange(ref _aaCounterUntilMs, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() + 6000);
                            Player.CancelAutoAttack();
                            Player.CancelTarget();
                            LogForm.Instance.AppendDebug("[AutoAttack] Anti Counter active: pausing attacks.\r\n");

                            await Task.Delay(6000, ct).ConfigureAwait(false);
                            if (gen == Volatile.Read(ref _aaCounterGen) && _aaCounterActive)
                            {
                                _aaCounterActive = false;
                                Interlocked.Exchange(ref _aaCounterUntilMs, 0);
                                LogForm.Instance.AppendDebug("[AutoAttack] Anti Counter ended (timeout): resuming attacks.\r\n");
                            }
                        }
                        catch (OperationCanceledException)
                        {
                        }
                        catch
                        {
                        }
                    }, ct);
                    return;
                }

                if (raw.IndexOf("Counter Attack", StringComparison.OrdinalIgnoreCase) >= 0 &&
                    raw.IndexOf("aura--", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    bool wasActive = _aaCounterActive;
                    Interlocked.Increment(ref _aaCounterGen);
                    _aaCounterActive = false;
                    Interlocked.Exchange(ref _aaCounterUntilMs, 0);
                    if (wasActive)
                        LogForm.Instance.AppendDebug("[AutoAttack] Anti Counter ended: resuming attacks.\r\n");
                }
            }
            catch
            {
            }
        }

        public void NotifySkillPresetChanged()
        {
            Interlocked.Increment(ref _skillPresetSeq);
        }

        private void cbAutoAttackMode_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (_suppressAutoAttackModeChanged || cbAutoAttackMode == null)
                return;

            int idx = cbAutoAttackMode.SelectedIndex;
            if (idx == 2)
            {
                _suppressAutoAttackModeChanged = true;
                try
                {
                    cbAutoAttackMode.SelectedIndex = (_lastAutoAttackModeIndex == 1) ? 1 : 0;
                }
                finally
                {
                    _suppressAutoAttackModeChanged = false;
                }

                ShowForm(() => AutoAttackConfigForm.Instance);
                return;
            }

            if (idx == 0 || idx == 1)
            {
                _lastAutoAttackModeIndex = idx;
            }
        }

        private void chkAutoAttack_CheckedChanged(object sender, EventArgs e) =>
            _ = Grimoire.UI.UiTasks.Observe(chkAutoAttack_CheckedChangedAsync(sender, e), nameof(chkAutoAttack_CheckedChanged));

        private async System.Threading.Tasks.Task chkAutoAttack_CheckedChangedAsync(object sender, EventArgs e)
        {
            if (!chkAutoAttack.Checked)
            {
                _autoAttackCts?.Cancel();
                if (cbAutoAttackMode != null)
                    cbAutoAttackMode.Enabled = true;
                return;
            }

            if (!Player.IsLoggedIn || chkStartBot.Checked || BotManager.ExistingInstance?.ActiveBotEngine?.IsRunning == true)
            {
                chkAutoAttack.Checked = false;
                return;
            }

            bool usePotion = cbAutoAttackMode != null && cbAutoAttackMode.SelectedIndex == 1;
            if (cbAutoAttackMode != null)
                cbAutoAttackMode.Enabled = false;

            _autoAttackCts?.Cancel();
            var cts = new CancellationTokenSource();
            _autoAttackCts = cts;
            CancellationToken ct = cts.Token;
            ResetAutoAttackCounterState();
            if (Interlocked.Exchange(ref _aaCounterHooked, 1) == 0)
                Flash.FlashCall2 += OnAutoAttackFlashPacket;

            try
            {
                await Task.Run(async () =>
                {
                    int lastPresetSeq = Volatile.Read(ref _skillPresetSeq);
                    List<Skill> listSkill = BuildAutoAttackSkills(usePotion);
                    RuleEngine ruleEngine = null;
                    LiveRuntimeSnapshotProvider ruleProvider = null;
                    AutoAttackRulePreset activeRulePreset = null;
                    string lastRuleClass = string.Empty;
                    string lastLoggedPhase = string.Empty;
                    string lastLoggedHold = string.Empty;
                    TryLoadRuleEngine(ref ruleEngine, ref ruleProvider, ref activeRulePreset, ref lastRuleClass);
                    int i = 0;
                    BotData.BotState = BotData.State.Combat;

                    string lastCell = "";
                    string lastPad = "Spawn";
                    bool wasDead = false;
                    bool pendingRespawnReturn = false;
                    bool respawnGraceActive = false;
                    int respawnGraceUntilTick = 0;
                    int respawnReturnRetries = 0;
                    int lastRespawnSeq = Flash.RespawnSeq;
                    int lastAreaSeq = Flash.AreaChangeSeq;
                    int lastManualJumpSeq = Volatile.Read(ref _manualCellJumpSeq);
                    int lastCellCheckTick = 0;

                    while (!ct.IsCancellationRequested && Player.IsLoggedIn && BotManager.ExistingInstance?.ActiveBotEngine?.IsRunning != true)
                    {
                        int curPresetSeq = Volatile.Read(ref _skillPresetSeq);
                        string curEquippedClass = Player.EquippedClass ?? string.Empty;
                        if (curPresetSeq != lastPresetSeq || !string.Equals(curEquippedClass, lastRuleClass, StringComparison.OrdinalIgnoreCase))
                        {
                            lastPresetSeq = curPresetSeq;
                            listSkill = BuildAutoAttackSkills(usePotion);
                            TryLoadRuleEngine(ref ruleEngine, ref ruleProvider, ref activeRulePreset, ref lastRuleClass);
                            lastLoggedPhase = string.Empty;
                            lastLoggedHold = string.Empty;
                            i = 0;
                        }

                        int curAreaSeq = Flash.AreaChangeSeq;
                        if (curAreaSeq != lastAreaSeq)
                        {
                            lastAreaSeq = curAreaSeq;
                            lastCell = "";
                            lastPad = "Spawn";
                            wasDead = false;
                            pendingRespawnReturn = false;
                            respawnGraceActive = false;
                            respawnReturnRetries = 0;
                            lastCellCheckTick = 0;
                            ResetAutoAttackCounterState();
                        }

                        int curManualJumpSeq = Volatile.Read(ref _manualCellJumpSeq);
                        if (curManualJumpSeq != lastManualJumpSeq)
                        {
                            lastManualJumpSeq = curManualJumpSeq;
                            pendingRespawnReturn = false;
                            respawnGraceActive = false;
                            respawnReturnRetries = 0;
                            lastCellCheckTick = 0;
                        }

                        int curRespawnSeq = Flash.RespawnSeq;
                        if (curRespawnSeq != lastRespawnSeq)
                        {
                            lastRespawnSeq = curRespawnSeq;
                            if (!string.IsNullOrEmpty(lastCell) && lastCell != "null")
                            {
                                pendingRespawnReturn = true;
                                respawnGraceActive = true;
                                respawnGraceUntilTick = unchecked(Environment.TickCount + 3000);
                                respawnReturnRetries = 0;
                            }
                        }

                        if (!Player.IsAlive)
                        {
                            ResetAutoAttackCounterState();
                            wasDead = true;
                            if (!string.IsNullOrEmpty(lastCell) && lastCell != "null")
                            {
                                pendingRespawnReturn = true;
                                respawnReturnRetries = 0;
                            }
                            await Task.Delay(500, ct).ConfigureAwait(false);
                            continue;
                        }

                        if (pendingRespawnReturn)
                        {
                            if (wasDead)
                            {
                                wasDead = false;
                                respawnGraceActive = true;
                                respawnGraceUntilTick = unchecked(Environment.TickCount + 3000);
                                await Task.Delay(600, ct).ConfigureAwait(false);
                                if (!Player.IsAlive ||
                                    Flash.AreaChangeSeq != lastAreaSeq ||
                                    Volatile.Read(ref _manualCellJumpSeq) != lastManualJumpSeq ||
                                    BotManager.ExistingInstance?.ActiveBotEngine?.IsRunning == true)
                                    continue;
                            }

                            if (string.IsNullOrEmpty(lastCell) || lastCell == "null")
                            {
                                pendingRespawnReturn = false;
                                respawnGraceActive = false;
                                respawnReturnRetries = 0;
                            }
                            else
                            {
                                string currentCell = Player.Cell;
                                if (string.Equals(currentCell, lastCell, StringComparison.OrdinalIgnoreCase))
                                {
                                    Player.SetSpawnPoint();
                                    pendingRespawnReturn = false;
                                    respawnReturnRetries = 0;
                                    lastCellCheckTick = Environment.TickCount;
                                }
                                else if (respawnReturnRetries < 8)
                                {
                                    respawnReturnRetries++;
                                    LogForm.Instance.AppendDebug($"[AutoAttack] Respawning back to cell: {lastCell}, pad: {lastPad} (try {respawnReturnRetries})\r\n");
                                    Player.MoveToCell(lastCell, lastPad);
                                    respawnGraceActive = true;
                                    respawnGraceUntilTick = unchecked(Environment.TickCount + 3000);
                                    await Task.Delay(1000, ct).ConfigureAwait(false);
                                    continue;
                                }
                                else
                                {
                                    LogForm.Instance.AppendDebug($"[AutoAttack] Could not return to cell: {lastCell}, adapting to current cell.\r\n");
                                    pendingRespawnReturn = false;
                                    respawnGraceActive = false;
                                    respawnReturnRetries = 0;
                                    lastCellCheckTick = 0;
                                }
                            }
                        }

                        int nowTick = Environment.TickCount;
                        if (lastCellCheckTick == 0 || unchecked(nowTick - lastCellCheckTick) >= 1000)
                        {
                            lastCellCheckTick = nowTick;
                            string currentCell = Player.Cell;
                            string currentPad = Player.Pad;
                            if (!string.IsNullOrEmpty(currentCell) && currentCell != "null")
                            {
                                string normalizedPad = !string.IsNullOrEmpty(currentPad) && currentPad != "null" ? currentPad : "Spawn";
                                bool inGrace = respawnGraceActive && unchecked(respawnGraceUntilTick - nowTick) > 0;

                                if (inGrace && !string.IsNullOrEmpty(lastCell) &&
                                    !string.Equals(currentCell, lastCell, StringComparison.OrdinalIgnoreCase))
                                {
                                    pendingRespawnReturn = true;
                                    respawnReturnRetries = 0;
                                    continue;
                                }

                                if (!inGrace)
                                    respawnGraceActive = false;

                                if (!string.Equals(currentCell, lastCell, StringComparison.OrdinalIgnoreCase) ||
                                    !string.Equals(normalizedPad, lastPad, StringComparison.OrdinalIgnoreCase))
                                {
                                    lastCell = currentCell;
                                    lastPad = normalizedPad;
                                    Player.SetSpawnPoint();
                                }
                            }
                        }

                        if (BotData.BotState == BotData.State.Combat)
                        {
                            // Default-on Anti Counter for standalone Auto Attack and Auto and Pot
                            if (IsAutoAttackCounterActive())
                            {
                                Player.CancelAutoAttack();
                                Player.CancelTarget();
                                if (ruleEngine != null)
                                    AutoAttackConfigForm.UpdateLiveRuleStatus("Anti Counter", "-", "Boss Counter Attack active; attacks paused.", string.Empty);
                                await Task.Delay(150, ct).ConfigureAwait(false);
                                continue;
                            }

                            if (CodexSkillForm.IsCastingPrioritySkill || CodexEnrageForm.IsCastingPrioritySkill)
                            {
                                await Task.Delay(50, ct).ConfigureAwait(false);
                                continue;
                            }

                            await Task.Delay(150, ct).ConfigureAwait(false);
                            if (CodexSkillForm.IsCastingPrioritySkill || CodexEnrageForm.IsCastingPrioritySkill)
                                continue;

                            bool hasTarget = Player.HasTarget;
                            if (!hasTarget)
                            {
                                Player.AttackMonster(SkuaTarget ?? "*");
                                hasTarget = Player.HasTarget;
                            }
                            if (!hasTarget)
                                continue;
                            if (ruleEngine != null && ruleProvider != null)
                            {
                                long nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                                RuntimeSnapshot snap = ruleProvider.Capture(nowMs);
                                StepDecision dec = ruleEngine.Step(snap, ruleProvider);

                                AutoAttackConfigForm.UpdateLiveRuleStatus(dec.ActivePhase, dec.SelectedRule, dec.HoldReason, dec.ActiveLock);

                                foreach (var line in dec.Logs)
                                    LogForm.Instance.AppendDebug($"[AutoRules] {line}\r\n");

                                if (!string.Equals(dec.ActivePhase, lastLoggedPhase, StringComparison.Ordinal))
                                {
                                    lastLoggedPhase = dec.ActivePhase;
                                    LogForm.Instance.AppendDebug($"[AutoRules] Fase aktif: {dec.ActivePhase}\r\n");
                                }
                                if (!string.IsNullOrEmpty(dec.HoldReason) && !string.Equals(dec.HoldReason, lastLoggedHold, StringComparison.Ordinal))
                                {
                                    lastLoggedHold = dec.HoldReason;
                                    LogForm.Instance.AppendDebug($"[AutoRules] Ditahan: {dec.HoldReason}\r\n");
                                }

                                int tickDelay = dec.SuggestedDelayMs ?? Math.Max(50, activeRulePreset?.RuntimeOptions?.TickMs ?? 150);
                                await Task.Delay(tickDelay, ct).ConfigureAwait(false);
                                continue;
                            }

                            // Respect explicit user presets (SS. / SSR.): only fall back to hardcoded
                            // SpecialClassCombo when the equipped class has no custom SS. preset.
                            bool comboUsed = listSkill.Count == 0 && await SpecialClassCombo(ct).ConfigureAwait(false);
                            if (!comboUsed && listSkill.Count > 0)
                            {
                                if (listSkill[i].waitCd)
                                {
                                    int cd = Player.SkillAvailable(listSkill[i].Index);
                                    if (cd > 0)
                                    {
                                        int waitUntil = unchecked(Environment.TickCount + cd);
                                        while (!ct.IsCancellationRequested && unchecked(waitUntil - Environment.TickCount) > 0)
                                        {
                                            if (!Player.IsAlive ||
                                                IsAutoAttackCounterActive() ||
                                                Flash.RespawnSeq != lastRespawnSeq ||
                                                Flash.AreaChangeSeq != lastAreaSeq ||
                                                BotManager.ExistingInstance?.ActiveBotEngine?.IsRunning == true)
                                                break;

                                            int remaining = unchecked(waitUntil - Environment.TickCount);
                                            if (remaining <= 0)
                                                break;
                                            await Task.Delay(remaining > 250 ? 250 : remaining, ct).ConfigureAwait(false);
                                        }
                                        if (!Player.IsAlive ||
                                            IsAutoAttackCounterActive() ||
                                            Flash.RespawnSeq != lastRespawnSeq ||
                                            Flash.AreaChangeSeq != lastAreaSeq ||
                                            BotManager.ExistingInstance?.ActiveBotEngine?.IsRunning == true)
                                            continue;
                                    }
                                }
                                if (listSkill[i].Type != Skill.SkillType.Label && Player.HasTarget && !IsAutoAttackCounterActive())
                                    listSkill[i].ExecuteSkill();
                                i++;
                                if (i >= listSkill.Count) i = 0;
                            }
                        }
                        else
                        {
                            await Task.Delay(5000, ct).ConfigureAwait(false);
                            BotData.BotState = BotData.State.Combat;
                        }
                    }
                }, ct);
            }
            catch (OperationCanceledException)
            {
            }
            finally
            {
                if (ReferenceEquals(_autoAttackCts, cts))
                {
                    ResetAutoAttackCounterState();
                    if (Interlocked.Exchange(ref _aaCounterHooked, 0) == 1)
                        Flash.FlashCall2 -= OnAutoAttackFlashPacket;
                    _autoAttackCts = null;
                    if (!IsDisposed)
                    {
                        if (chkAutoAttack.Checked)
                            chkAutoAttack.Checked = false;
                        if (cbAutoAttackMode != null)
                            cbAutoAttackMode.Enabled = true;
                    }
                }
                cts.Dispose();
            }
        }
        static string playerClass;
        private void TryLoadRuleEngine(
            ref RuleEngine engine,
            ref LiveRuntimeSnapshotProvider provider,
            ref AutoAttackRulePreset preset,
            ref string loadedClass)
        {
            engine = null;
            provider = null;
            preset = null;
            loadedClass = Player.EquippedClass ?? string.Empty;
            if (string.IsNullOrWhiteSpace(loadedClass))
                return;

            try
            {
                if (!ClientConfig.TryGetSkillRulePresetPath(loadedClass, out _, out string path) || !System.IO.File.Exists(path))
                    return;

                string json = System.IO.File.ReadAllText(path);
                ValidationResult vr = RuleParserValidator.ParseAndValidate(json);
                if (!vr.IsValid || vr.Preset == null)
                {
                    LogForm.Instance.AppendDebug($"[AutoRules] Preset aturan untuk {loadedClass} tidak valid; kembali ke preset lama.\r\n");
                    return;
                }

                preset = vr.Preset;
                provider = new LiveRuntimeSnapshotProvider(preset.RuntimeOptions);
                engine = new RuleEngine(preset);
                var startDec = engine.Start(provider.Capture(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()));
                foreach (var line in startDec.Logs)
                    LogForm.Instance.AppendDebug($"[AutoRules] {line}\r\n");
                foreach (var w in vr.Issues.Where(x => x.Severity == ValidationSeverity.UnsupportedByRuntime))
                    LogForm.Instance.AppendDebug($"[AutoRules] {w}\r\n");
                AutoAttackConfigForm.UpdateLiveRuleStatus(startDec.ActivePhase, "(siap)", string.Empty, startDec.ActiveLock);
            }
            catch (Exception ex)
            {
                LogForm.Instance.AppendDebug($"[AutoRules] Gagal memuat aturan untuk {loadedClass}: {ex.Message}\r\n");
            }
        }

        private async Task<bool> SpecialClassCombo(CancellationToken ct = default)
        {
            playerClass = Player.EquippedClass?.ToLower() ?? "";
            if (playerClass.Contains("chrono shadow"))
            {
                if (Player.GetAuras(true, "Rounds Empty") == 1 || Player.Mana < 15)
                {
                    await useSkill("4", ct).ConfigureAwait(false);
                    await useSkill("1", ct).ConfigureAwait(false);
                    await Task.Delay(200, ct).ConfigureAwait(false);
                    return true;
                }
            }
            else if (playerClass.Equals("arcana invoker"))
            {
                if (Player.GetAuras(true, "XX - Judgement") == 1 ||
                    Player.GetAuras(true, "End of the world") >= 15 ||
                    Player.GetAuras(true, "XXI - The World") == 0 && 
                    Player.GetAuras(true, "0 - The Fool") == 0 )
                {
                    await useSkill("1", ct).ConfigureAwait(false);
                    return true;
                }
            }
            else if (playerClass.Equals("archmage"))
            {
                if (Player.GetAuras(true, "Arcane Flux") == 1 &&
                    Player.GetAuras(true, "Corporeal Ascension") == 0 ||
                    Player.GetAuras(true, "Arcane Sigil") == 0)
                {
                    await useSkill("4", ct).ConfigureAwait(false);
                    await Task.Delay(200, ct).ConfigureAwait(false);
                    return true;
                }
            }
            return false;
        }

        private async Task useSkill(string skillIndex, CancellationToken ct = default)
        {
            //await Task.Delay(150);
            int cd = Player.SkillAvailable(skillIndex);
            if (cd > 0)
                await Task.Delay(cd, ct).ConfigureAwait(false);
            if (playerClass.Contains("chrono shadow"))
                Player.ForceUseSkill(skillIndex);
            else Player.UseSkill(skillIndex);
        }

        private void chkStartBot_CheckedChanged(object sender, EventArgs e)
        {
            var bm = BotManager.ExistingInstance;
            if (chkStartBot.Checked && (bm == null || bm.lstCommands.Items.Count <= 0 || !Player.IsLoggedIn))
            {
                chkStartBot.Checked = false;
                return;
            }

            if (bm == null)
                return;

            if (chkStartBot.Checked)
            {
                if (!bm.chkEnable.Checked)
                    bm.chkEnable.Checked = true;
            }
            else
            {
                if (bm.chkEnable.Checked)
                    bm.chkEnable.Checked = false;
            }
        }

        private void appDetailMenuItem_Click(object sender, EventArgs e)
        {
            ShowForm(() => AboutForm.Instance);
        }

        private void updateAppMenuItem_Click(object sender, EventArgs e) =>
            _ = Grimoire.UI.UiTasks.Observe(updateAppMenuItem_ClickAsync(sender, e), nameof(updateAppMenuItem_Click));

        private async System.Threading.Tasks.Task updateAppMenuItem_ClickAsync(object sender, EventArgs e)
        {
            await CodexBankManager.Instance.CheckAppUpdatePromptAsync();
        }

        private void syncScriptMenuItem_Click(object sender, EventArgs e)
        {
            ShowForm(() => CodexBankForm.Instance);
        }

        public void ResetBattle()
        {
            if (this.IsDisposed) return;
            if (this.InvokeRequired && this.IsHandleCreated)
            {
                try { this.BeginInvoke(new Action(ResetBattle)); } catch { }
                return;
            }
            btnGetCell_Click(btnGetCell, EventArgs.Empty);
        }

        private void btnGetCell_Click(object sender, EventArgs e) =>
            _ = Grimoire.UI.UiTasks.Observe(btnGetCell_ClickAsync(sender, e), nameof(btnGetCell_Click));

        private async System.Threading.Tasks.Task btnGetCell_ClickAsync(object sender, EventArgs e)
        {
            if (_fetchingCells || !Player.IsLoggedIn || World.IsMapLoading) return;
            _fetchingCells = true;
            int gen = Interlocked.Increment(ref _cellFetchGen);
            try
            {
                var snap = await Task.Run(() =>
                {
                    string mapBefore = string.Empty;
                    string[] c = null;
                    string p = null;
                    string cur = null;
                    string mapAfter = string.Empty;
                    try { mapBefore = Player.Map ?? string.Empty; } catch { }
                    try { c = World.Cells; } catch { }
                    try { p = Player.Pad; } catch { }
                    try { cur = Player.Cell; } catch { }
                    try { mapAfter = Player.Map ?? string.Empty; } catch { }
                    return new { Cells = c, Pad = p, Cell = cur, MapBefore = mapBefore, MapAfter = mapAfter };
                });

                if (IsDisposed || Volatile.Read(ref _cellFetchGen) != gen) return;
                if (!string.IsNullOrEmpty(snap.MapBefore) && !string.IsNullOrEmpty(snap.MapAfter) &&
                    !string.Equals(snap.MapBefore, snap.MapAfter, StringComparison.OrdinalIgnoreCase))
                    return;

                cbPads.SelectedIndexChanged -= cbPads_SelectedIndexChanged;
                cbCells.SelectedIndexChanged -= cbCells_SelectedIndexChanged;
                try
                {
                    if (snap.Cells != null)
                    {
                        bool same = cbCells.Items.Count == snap.Cells.Length;
                        if (same)
                        {
                            for (int i = 0; i < snap.Cells.Length; i++)
                            {
                                if (!string.Equals(cbCells.Items[i] as string, snap.Cells[i], StringComparison.Ordinal))
                                {
                                    same = false;
                                    break;
                                }
                            }
                        }

                        if (!same)
                        {
                            cbCells.BeginUpdate();
                            try
                            {
                                cbCells.Items.Clear();
                                cbCells.Items.AddRange(snap.Cells);
                            }
                            finally
                            {
                                cbCells.EndUpdate();
                            }
                        }
                    }

                    if (snap.Pad != null)
                        cbPads.SelectedItem = snap.Pad;
                    if (snap.Cell != null)
                        cbCells.SelectedItem = snap.Cell;

                    if (!string.IsNullOrEmpty(snap.Cell) && !string.IsNullOrEmpty(snap.Pad))
                        Player.MoveToCell(snap.Cell, snap.Pad);
                }
                finally
                {
                    cbPads.SelectedIndexChanged += cbPads_SelectedIndexChanged;
                    cbCells.SelectedIndexChanged += cbCells_SelectedIndexChanged;
                }
            }
            finally
            {
                _fetchingCells = false;
            }
        }

        private void btnReloadBank_Click(object sender, EventArgs e)
        {
            _ = Proxy.Instance.SendToServer($"%xt%zm%loadBank%{World.RoomId}%All%");
        }

        private void pvptoolStripMenuItem1_Click(object sender, EventArgs e)
        {
            ShowForm(PvP.Instance);
        }

        private void toolStripMenuItem1_Click(object sender, EventArgs e)
        {
            ShowForm(PacketInterceptor.Instance);
        }

        public void ToggleLauncherSkin()
        {
            if (this.Text == title)
            {
                this.Text = "AQWorlds";
                this.Icon = global::Properties.Resources.Artix;
                this.nTray.Icon = global::Properties.Resources.Artix;
                this.splitContainer1.Visible = false;
                this.Height -= this.splitContainer1.Height;
            }
            else
            {
                this.Text = title;
                var appIcon = GrimDarkForm.AppLogoIcon ?? global::Properties.Resources.GrimoireIcon;
                this.ShowIcon = true;
                this.Icon = appIcon;
                this.nTray.Icon = appIcon;
                this.splitContainer1.Visible = true;
                this.Height += this.splitContainer1.Height;
            }
        }

        private void InitializeMenuHoverAutoClose()
        {
            _menuAutoCloseTimer = new System.Windows.Forms.Timer();
            _menuAutoCloseTimer.Interval = 50;
            _menuAutoCloseTimer.Tick += MenuAutoCloseTimer_Tick;

            if (codexStrip != null)
            {
                codexStrip.DropDownOpening += codexStrip_DropDownOpening;
            }

            if (maidStrip != null)
            {
                maidStrip.DropDownOpening += maidStrip_DropDownOpening;
            }

            if (darkMenuStrip1 != null)
            {
                foreach (ToolStripItem item in darkMenuStrip1.Items)
                {
                    if (item is ToolStripMenuItem menuItem)
                    {
                        menuItem.DropDownOpened += TopMenu_DropDownOpened;
                        menuItem.DropDownClosed += TopMenu_DropDownClosed;
                    }
                }
            }
        }

        private void TopMenu_DropDownOpened(object sender, EventArgs e)
        {
            if (sender is ToolStripMenuItem menuItem)
            {
                _activeMenuDropDownItem = menuItem;
                _menuOutsideStartTick = 0;
                _menuAutoCloseTimer?.Start();
            }
        }

        private void TopMenu_DropDownClosed(object sender, EventArgs e)
        {
            if (ReferenceEquals(_activeMenuDropDownItem, sender))
            {
                _activeMenuDropDownItem = null;
                _menuOutsideStartTick = 0;
                _menuAutoCloseTimer?.Stop();
                darkMenuStrip1?.Invalidate();
            }
        }

        private static bool IsCursorInsideDropDownTree(ToolStripDropDown dropDown, Point cursorScreen)
        {
            if (dropDown == null || !dropDown.Visible)
                return false;

            Rectangle bounds = dropDown.Bounds;
            bounds.Inflate(6, 6);
            if (bounds.Contains(cursorScreen))
                return true;

            foreach (ToolStripItem subItem in dropDown.Items)
            {
                if (subItem is ToolStripMenuItem subMenu && subMenu.HasDropDownItems && subMenu.DropDown.Visible)
                {
                    if (IsCursorInsideDropDownTree(subMenu.DropDown, cursorScreen))
                        return true;
                }
            }

            return false;
        }

        private void MenuAutoCloseTimer_Tick(object sender, EventArgs e)
        {
            ToolStripMenuItem active = _activeMenuDropDownItem;
            if (active == null || active.DropDown == null || !active.DropDown.Visible)
            {
                _activeMenuDropDownItem = null;
                _menuOutsideStartTick = 0;
                _menuAutoCloseTimer?.Stop();
                return;
            }

            // Keep open while user is interacting with Change Server combobox
            if (changeServerList != null && (changeServerList.Focused || changeServerList.DroppedDown))
            {
                _menuOutsideStartTick = 0;
                return;
            }

            Point cursor = Cursor.Position;
            bool insideMenuHeader = false;
            if (darkMenuStrip1 != null && darkMenuStrip1.IsHandleCreated && !darkMenuStrip1.IsDisposed)
            {
                Rectangle headerScreenRect = darkMenuStrip1.RectangleToScreen(active.Bounds);
                headerScreenRect.Inflate(6, 6);
                insideMenuHeader = headerScreenRect.Contains(cursor);
            }

            bool insideDropDown = IsCursorInsideDropDownTree(active.DropDown, cursor);
            if (insideMenuHeader || insideDropDown)
            {
                _menuOutsideStartTick = 0;
                return;
            }

            int now = Environment.TickCount;
            if (_menuOutsideStartTick == 0)
            {
                _menuOutsideStartTick = now;
                return;
            }

            if (unchecked(now - _menuOutsideStartTick) >= 160)
            {
                _menuOutsideStartTick = 0;
                _menuAutoCloseTimer?.Stop();
                active.DropDown.Close(ToolStripDropDownCloseReason.AppClicked);
                darkMenuStrip1?.Invalidate();
            }
        }

        public void UpdateCodexMenuChecks()
        {
            if (IsDisposed)
                return;

            if (voiceChatMenuItem != null)
                voiceChatMenuItem.Checked = VoiceChatManager.Instance.voiceEnabled || VoiceChatManager.Instance.isRunning;
            if (skillMomentMenuItem != null)
                skillMomentMenuItem.Checked = CodexSkillForm.IsActive;
            if (loopEnrageMenuItem != null)
                loopEnrageMenuItem.Checked = CodexEnrageForm.IsActive;
            if (bypassMapMenuItem != null)
                bypassMapMenuItem.Checked = BypassMapForm.IsActive;
            if (questPinnerMenuItem != null)
                questPinnerMenuItem.Checked = QuestPinnerForm.IsActive;
            if (alchemistMenuItem != null)
                alchemistMenuItem.Checked = AlchemistForm.IsActive;
        }

        private void codexStrip_DropDownOpening(object sender, EventArgs e)
        {
            UpdateCodexMenuChecks();
        }

        private void maidStrip_DropDownOpening(object sender, EventArgs e)
        {
            if (IsDisposed) return;
            if (maidRemakeMenuItem != null)
            {
                maidRemakeMenuItem.Checked = Maid.MaidRemake.IsPluginEnabled;
            }
            if (maidCodexMenuItem != null)
            {
                maidCodexMenuItem.Checked = Maid.MaidCodexForm.IsAnyWorkerRunning;
            }
            RefreshMaidActive();
        }

        private void maidRemakeMenuItem_Click(object sender, EventArgs e)
        {
            ShowForm(() => Maid.MaidRemake.Instance);
        }

        private bool _openingMaidCodex;
        private void maidCodexMenuItem_Click(object sender, EventArgs e) =>
            _ = Grimoire.UI.UiTasks.Observe(maidCodexMenuItem_ClickAsync(sender, e), nameof(maidCodexMenuItem_Click));

        private async System.Threading.Tasks.Task maidCodexMenuItem_ClickAsync(object sender, EventArgs e)
        {
            if (_openingMaidCodex) return;
            _openingMaidCodex = true;
            try
            {
                CloseActiveMenuBeforeShow();
                var form = await Maid.MaidCodexForm.OpenAsync();
                if (!IsDisposed && !Disposing) ShowPreparedForm(form);
            }
            catch (Exception ex)
            {
                if (!IsDisposed && !Disposing) MessageBox.Show(this, ex.Message, "Maid Codex");
            }
            finally { _openingMaidCodex = false; }
        }

        private void voiceChatMenuItem_Click(object sender, EventArgs e)
        {
            ShowForm(() => CodexForm.Instance);
        }

        private void skillMomentMenuItem_Click(object sender, EventArgs e)
        {
            ShowForm(() => CodexSkillForm.Instance);
        }

        private void loopEnrageMenuItem_Click(object sender, EventArgs e)
        {
            ShowForm(() => CodexEnrageForm.Instance);
        }

        private void bypassMapMenuItem_Click(object sender, EventArgs e)
        {
            ShowForm(() => BypassMapForm.Instance);
        }

        private void questPinnerMenuItem_Click(object sender, EventArgs e)
        {
            ShowForm(() => QuestPinnerForm.Instance);
        }

        private void alchemistMenuItem_Click(object sender, EventArgs e)
        {
            ShowForm(() => AlchemistForm.Instance);
        }


        private void dropUiToolStripMenuItem_Click(object sender, EventArgs e)
        {
            ShowForm(() => DropUi.instance);
        }
		
		private const string Separator = " = ";
        public static void SaveRecentMapItemMerged(string filePath)
        {
			if (Player.recentMapItem.Count == 0)
				return;
			
            HashSet<string> merged = new HashSet<string>();
            filePath = Path.Combine(Application.StartupPath, filePath);

            // Load file lama
            if (File.Exists(filePath))
            {
                foreach (var line in File.ReadAllLines(filePath))
                {
                    if (!string.IsNullOrWhiteSpace(line))
                        merged.Add(line.Trim());
                }
            }
        
            // Tambah data baru
            foreach (var kv in Player.recentMapItem)
            {
                merged.Add($"{kv.Key}{Separator}{kv.Value}");
            }
        
            // Sort by key lalu value
            var sorted = merged
                .Select(x =>
                {
                    var p = x.Split(new[] { Separator }, StringSplitOptions.None);
                    return new
                    {
                        Key = int.TryParse(p[0], out int k) ? k : int.MaxValue,
                        Value = p.Length > 1 ? p[1] : ""
                    };
                })
                .OrderBy(x => x.Key)
                .ThenBy(x => x.Value)
                .Select(x => $"{x.Key}{Separator}{x.Value}")
                .ToList();
        
            File.WriteAllLines(filePath, sorted);
        }
    }
}
public class CustomDarkMenuRenderer : DarkMenuRenderer
{
    protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
    {
        Color bg = e.ToolStrip.IsDropDown
            ? (Grimoire.UI.UISkinManager.CodexStyleEnabled
                ? Grimoire.UI.CodexThemeEngine.GetCardSurfaceColor()
                : Grimoire.UI.UISkinManager.BaseColor)
            : Grimoire.UI.UISkinManager.BaseColor;

        using (SolidBrush brush = new SolidBrush(bg))
        {
            e.Graphics.FillRectangle(brush, e.AffectedBounds);
        }

        // Subtle Codex hairline divider under the top toolbar
        if (!e.ToolStrip.IsDropDown && Grimoire.UI.UISkinManager.CodexStyleEnabled)
        {
            Color divider = Grimoire.UI.CodexThemeEngine.GetSoftBorderColor(0.38f);
            using (Pen pen = new Pen(divider, 1f))
            {
                e.Graphics.DrawLine(pen, 0, e.ToolStrip.Height - 1, e.ToolStrip.Width, e.ToolStrip.Height - 1);
            }
        }
    }

    protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
    {
        if (e.ToolStrip.IsDropDown)
        {
            Color border = Grimoire.UI.UISkinManager.CodexStyleEnabled
                ? Grimoire.UI.CodexThemeEngine.GetSoftBorderColor(0.60f)
                : Grimoire.UI.UISkinManager.BorderColor;
            using (Pen pen = new Pen(border, 1f))
            {
                Rectangle r = new Rectangle(0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
                e.Graphics.DrawRectangle(pen, r);
            }
        }
    }

    private static bool IsActiveToolbarPill(ToolStripItem item) =>
        item is ToolStripMenuItem menu && menu.Checked &&
        (menu.Name == "skuaScriptsMenu" || menu.Name == "maidStrip");

    protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
    {
        Graphics g = e.Graphics;
        bool isActive = e.Item.Selected || (e.Item is ToolStripMenuItem mi && mi.DropDown.Visible);

        bool activePill = IsActiveToolbarPill(e.Item);
        if (!isActive && !activePill)
        {
            return;
        }

        Color fill = activePill ? Grimoire.UI.CodexThemeEngine.GetEffectiveAccent()
            : Grimoire.UI.UISkinManager.CodexStyleEnabled
            ? (e.ToolStrip.IsDropDown
                ? Grimoire.UI.CodexThemeEngine.GetEffectiveAccent()
                : Grimoire.UI.CodexThemeEngine.Blend(Grimoire.UI.UISkinManager.BaseColor, Grimoire.UI.UISkinManager.HoverColor, 0.78f))
            : Grimoire.UI.UISkinManager.HoverColor;

        if (Grimoire.UI.UISkinManager.CodexStyleEnabled)
        {
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            RectangleF pillRect = e.ToolStrip.IsDropDown
                ? new RectangleF(4f, 1.5f, Math.Max(4f, e.Item.Width - 8f), Math.Max(4f, e.Item.Height - 3f))
                : new RectangleF(1.5f, 1.5f, Math.Max(4f, e.Item.Width - 3f), Math.Max(4f, e.Item.Height - 3f));

            using (System.Drawing.Drawing2D.GraphicsPath path = Grimoire.UI.CodexThemeEngine.CreateRoundedRectPath(pillRect, 6f))
            using (SolidBrush brush = new SolidBrush(fill))
            {
                g.FillPath(brush, path);
            }
        }
        else
        {
            Rectangle rect = new Rectangle(2, 0, e.Item.Width - 2, e.Item.Height);
            using (SolidBrush brush = new SolidBrush(fill))
            {
                g.FillRectangle(brush, rect);
            }
        }
    }

    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        bool isActive = e.Item.Selected || (e.Item is ToolStripMenuItem mi && mi.DropDown.Visible);
        if (!e.Item.Enabled)
        {
            e.TextColor = Grimoire.UI.UISkinManager.SecondaryTextColor;
        }
        else if (IsActiveToolbarPill(e.Item) || (Grimoire.UI.UISkinManager.CodexStyleEnabled && isActive && e.ToolStrip.IsDropDown))
        {
            e.TextColor = Grimoire.UI.CodexThemeEngine.GetContrastingTextColor(Grimoire.UI.CodexThemeEngine.GetEffectiveAccent());
        }
        else if (e.Item.ForeColor == Color.Gold)
        {
            e.TextColor = Color.Gold;
        }
        else
        {
            e.TextColor = Grimoire.UI.UISkinManager.TextColor;
        }

        e.Graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        base.OnRenderItemText(e);
    }

    protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
    {
        if (!Grimoire.UI.UISkinManager.CodexStyleEnabled)
        {
            base.OnRenderItemCheck(e);
            return;
        }

        Graphics g = e.Graphics;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        Rectangle r = e.ImageRectangle;
        bool isSelected = e.Item != null && e.Item.Selected;
        Color checkColor = isSelected
            ? Grimoire.UI.CodexThemeEngine.GetContrastingTextColor(Grimoire.UI.CodexThemeEngine.GetEffectiveAccent())
            : Grimoire.UI.CodexThemeEngine.GetEffectiveAccent();

        using (Pen pen = new Pen(checkColor, 1.8f))
        {
            pen.StartCap = System.Drawing.Drawing2D.LineCap.Round;
            pen.EndCap = System.Drawing.Drawing2D.LineCap.Round;
            pen.LineJoin = System.Drawing.Drawing2D.LineJoin.Round;
            float x = r.X + 2f;
            float y = r.Y + 2f;
            float w = Math.Max(10f, r.Width - 4f);
            float h = Math.Max(10f, r.Height - 4f);
            g.DrawLines(pen, new[]
            {
                new PointF(x + w * 0.16f, y + h * 0.52f),
                new PointF(x + w * 0.42f, y + h * 0.78f),
                new PointF(x + w * 0.85f, y + h * 0.24f)
            });
        }
    }

    protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
    {
        Color line = Grimoire.UI.CodexThemeEngine.GetSoftBorderColor(0.38f);
        int y = e.Item.Height / 2;
        using (Pen pen = new Pen(line, 1f))
        {
            e.Graphics.DrawLine(pen, 10, y, e.Item.Width - 10, y);
        }
    }

    protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
    {
        if (!Grimoire.UI.UISkinManager.CodexStyleEnabled)
        {
            base.OnRenderArrow(e);
            return;
        }

        Graphics g = e.Graphics;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        bool isSelected = e.Item != null && e.Item.Selected;
        Color arrowColor = isSelected
            ? Grimoire.UI.CodexThemeEngine.GetContrastingTextColor(Grimoire.UI.CodexThemeEngine.GetEffectiveAccent())
            : Grimoire.UI.UISkinManager.SecondaryTextColor;

        Rectangle r = e.ArrowRectangle;
        float cx = r.Left + r.Width / 2f;
        float cy = r.Top + r.Height / 2f;
        using (Pen pen = new Pen(arrowColor, 1.5f))
        {
            pen.StartCap = System.Drawing.Drawing2D.LineCap.Round;
            pen.EndCap = System.Drawing.Drawing2D.LineCap.Round;
            pen.LineJoin = System.Drawing.Drawing2D.LineJoin.Round;
            g.DrawLines(pen, new[]
            {
                new PointF(cx - 2f, cy - 3.5f),
                new PointF(cx + 2f, cy),
                new PointF(cx - 2f, cy + 3.5f)
            });
        }
    }
}