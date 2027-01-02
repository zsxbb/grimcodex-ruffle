using Grimoire.Botting;
using Grimoire.Botting.Commands;
using Grimoire.Botting.Commands.Combat;
using Grimoire.Botting.Commands.Item;
using Grimoire.Botting.Commands.Map;
using Grimoire.Botting.Commands.Misc;
using Grimoire.Botting.Commands.Misc.Statements;
using Grimoire.Botting.Commands.Quest;
using Grimoire.Game;
using Grimoire.Game.Data;
using Grimoire.Networking;
using Grimoire.Tools;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Text.RegularExpressions;
using System.Drawing.Drawing2D;
using static Grimoire.Botting.Commands.Item.CmdWhitelist;
using DarkUI.Forms;
using DarkUI.Controls;
using Newtonsoft.Json.Linq;
using Extensions = Grimoire.Botting.Extensions;
using Properties;
using System.Diagnostics;
using System.Text;
using Grimoire.Networking.Handlers;
using Grimoire.Utils;
using System.Runtime.InteropServices;

namespace Grimoire.UI
{
    public partial class BotManager : GrimDarkForm
    {
        private IBotEngine _activeBotEngine = new Bot();

        private List<StatementCommand> _statementCommands;

        private Dictionary<string, string> _defaultControlText;

        // Global handlers used while the bot is running
        public IJsonMessageHandler SpecialJsonHandler;

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int SendMessage(IntPtr hWnd, int Msg, int wParam, string lParam);
        private const int EM_SETCUEBANNER = 0x1501;
        public IXtMessageHandler SpecialXtHandler;

        // Always-on handler to feed animation messages to Misc "Special Anims" statements
        private readonly IJsonMessageHandler _specialAnimsHandler = new HandlerSpecialAnims();

        private readonly JsonSerializerSettings _serializerSettings = new JsonSerializerSettings
        {
            DefaultValueHandling = DefaultValueHandling.Ignore,
            NullValueHandling = NullValueHandling.Ignore,
            TypeNameHandling = TypeNameHandling.All,
            SerializationBinder = GrimoireSerializationBinder.Instance
        };

        private readonly JsonSerializerSettings _saveSerializerSettings = new JsonSerializerSettings
        {
            DefaultValueHandling = DefaultValueHandling.Ignore,
            NullValueHandling = NullValueHandling.Ignore,
            TypeNameHandling = TypeNameHandling.All,
            SerializationBinder = GrimoireSerializationBinder.Instance
        };

        [ThreadStatic] private static BotManager _constructing;
        private static volatile BotManager _instance;
        public static BotManager Instance
        {
            get
            {
                if (_instance != null && !_instance.IsDisposed)
                    return _instance;

                if (_constructing != null) return _constructing;
                Root root = Root.Instance;
                if (root != null && !root.IsDisposed && root.IsHandleCreated && root.InvokeRequired)
                {
                    throw new InvalidOperationException("Create BotManager on the UI thread before starting workers.");
                }

                try { return _instance = new BotManager(); }
                finally { _constructing = null; }
            }
        }
        internal static volatile int QuestDelayMs = 1500;
        public static BotManager ExistingInstance => (_instance != null && !_instance.IsDisposed) ? _instance : null;

        public IBotEngine ActiveBotEngine
        {
            get
            {
                return _activeBotEngine;
            }
            set
            {
                if (_activeBotEngine.IsRunning)
                {
                    throw new InvalidOperationException("Cannot set a new bot engine while the current one is running");
                }

                _activeBotEngine = value ?? throw new ArgumentNullException("value");
            }
        }

        private ListBox SelectedList
        {
            get
            {
                switch (cbLists.SelectedIndex)
                {
                    case 1:
                        return lstSkills;

                    case 2:
                        return lstQuests;

                    case 3:
                        return lstDrops;

                    case 4:
                        return lstBoosts;

                    case 5:
                        return lstItems;

                    default:
                        return lstCommands;
                }
            }
        }

        public string CustomName
        {
            get => _customName;

            set
            {
                _customName = value;
                Flash.Call("ChangeName", _customName);
            }
        }

        public string CustomGuild
        {
            get => _customGuild;
            set
            {
                _customGuild = value;
                Flash.Call("ChangeGuild", txtGuild.Text);
            }
        }

        public static int SliderValue
        {
            get;
            set;
        }

        private DarkButton btnSetSpawn2;
        private DarkGroupBox darkGroupBox16;
        private DarkCheckBox chkAMStopBot;
        private DarkCheckBox chkAMLogout;
        private DarkCheckBox chkAntiMod;
        private DarkGroupBox darkGroupBox10;
        private DarkButton btnStop;
        private DarkButton btnRestart;
        private DarkCheckBox colorfulCommands;
        private DarkButton btnAddLabel;
        private DarkButton btnGotoLabel;
        private DarkTextBox txtLabel;
        private DarkTextBox txtAuthor;
        private DarkCheckBox chkForceSkill;
        public DarkCheckBox chkFollowOnly;
        public DarkTextBox tbFollowPlayer2;
        private DarkGroupBox darkGroupBox11;
        private DarkTextBox txtSavedDesc;
        // public PacketSpammer botPacketSpammer;

        private readonly ToolTip _hoverTip = new ToolTip();

        private BotManager()
        {
            _constructing = this;
            InitializeComponent();
            QuestDelayMs = Math.Max(1500, (int)numQuestDelay.Value);
            numQuestDelay.ValueChanged += (s, e) => QuestDelayMs = Math.Max(1500, (int)numQuestDelay.Value);
            ReloadCommandStyle();
            Disposed += (s, e) =>
            {
                _hoverTip.Dispose();
                _centeredText.Dispose();
                _blankFont?.Dispose();
                foreach (var brush in _commandBrushes.Values) brush.Dispose();
            };
            InitializeEditTab();
            RepairHighDpiTabAnchors();
            AttachVisualGroupBoxes();
            cbSafeType.SelectedIndex = 0;

            this.mainTabControl.SelectedIndex = 9; //Select bot tabs
            //botPacketSpammer = new PacketSpammer();
        }

        private sealed class VisualControlGroup
        {
            public readonly Control[] Controls;
            public readonly int PadX;
            public readonly int PadY;
            public readonly bool IsLShapeTop;
            public readonly Control[] LShapeCutout;

            public VisualControlGroup(Control[] controls, int padX = 2, int padY = 2, bool isLShapeTop = false, Control[] lShapeCutout = null)
            {
                Controls = controls;
                PadX = padX;
                PadY = padY;
                IsLShapeTop = isLShapeTop;
                LShapeCutout = lShapeCutout;
            }
        }

        /// <summary>
        /// Draws clean visual grouping boxes behind logically related inputs & buttons on each tab
        /// without re-parenting controls (zero layout/anchor/DPI breakage, automatic UI Skin support).
        /// </summary>
        private void AttachVisualGroupBoxes()
        {
            BindTabVisualGroups(tabCombat, new[]
            {
                new VisualControlGroup(new Control[] { txtMonster, btnKill, btnAttack }, 3, 3),
                new VisualControlGroup(new Control[] { chkSkillCD, chkAllSkillsCD, chkExitRest, chkExistQuest }, 3, 3)
            });

            BindTabVisualGroups(tabMap, new[]
            {
                new VisualControlGroup(new Control[] { txtJoin, txtJoinCell, txtJoinPad, cbJoinMapSwf, tbJoinMapSwf, darkLabel1, numJoinTry, darkLabel10, btnJoin }, 2, 3),
                new VisualControlGroup(new Control[] { button2, btnCellSwap }, 1, 3),
                new VisualControlGroup(new Control[] { txtCell, txtPad, btnCurrCell, btnJump, btnSetSpawn }, 3, 3),
                new VisualControlGroup(new Control[] { numWalkX, numWalkY, btnWalk, btnWalkCur, btnWalkRdm }, 3, 3)
            });

            BindTabVisualGroups(tabItem, new[]
            {
                new VisualControlGroup(new Control[] { cbItemCmds, txtItem, btnItem }, 2, 3),
                new VisualControlGroup(new Control[] { txtSwapBank, txtSwapInv, btnSwap }, 2, 3),
                new VisualControlGroup(new Control[] { txtWhitelist, btnWhitelist, btnUnbanklst, btnBoth }, 2, 3),
                new VisualControlGroup(new Control[] { cbBoosts, btnBoost }, 2, 3)
            });

            BindTabVisualGroups(tabMisc, new[]
            {
                // Packet (txtPacket + numSpamTimes on top row, btnPacket + btnClientPacket on right below) — L-shape avoids cbCategories
                new VisualControlGroup(
                    new Control[] { txtPacket, numSpamTimes, btnPacket, btnClientPacket },
                    2, 2,
                    isLShapeTop: true,
                    lShapeCutout: new Control[] { cbCategories }),
                new VisualControlGroup(new Control[] { cbCategories, cbStatement, txtStatement1, txtStatement2, btnStatementAdd }, 2, 2),
                new VisualControlGroup(new Control[] { btnDelay, numDelay }, 2, 1),
                new VisualControlGroup(new Control[] { btnBeep, numBeepTimes }, 2, 1),
                new VisualControlGroup(new Control[] { txtLabel, btnGotoLabel, btnAddLabel }, 2, 2)
            });

            BindTabVisualGroups(tabOptions, new[]
            {
                new VisualControlGroup(new Control[] { label9, lstSoundItems, txtSoundItem, btnSoundTest, btnSoundAdd, btnSoundDelete }, 2, 3),
                new VisualControlGroup(new Control[]
                {
                    chkInfiniteRange, chkProvoke, chkMagnet, chkLag, chkHidePlayers, chkSkipCutscenes,
                    chkWalkSpeed, numWalkSpeed, chkFollowOnly, tbFollowPlayer2, chkAntiCounter,
                    chkRespawnProvoke, chkDisableAnims, chkEnableSettings, numOptionsTimer, label6
                }, 3, 3)
            });

            BindTabVisualGroups(tabOptions2, new[]
            {
                new VisualControlGroup(new Control[] { btnSetSpawn2, btnReloadMap, btnHideLoading }, 3, 3),
                new VisualControlGroup(new Control[]
                {
                    txtUsername, btnchangeName, btnChangeNameCmd,
                    txtGuild, btnchangeGuild, btnChangeGuildCmd,
                    tbLevel, btnSetLevel, btnSetLevelCmd,
                    numSetFPS, darkLabel11, btnSetFPS, btnSetFPSCmd
                }, 3, 3),
                new VisualControlGroup(new Control[] { chkGender, chkCorrection, colorfulCommands }, 3, 3)
            });

            BindTabVisualGroups(tabHunt, new[]
            {
                new VisualControlGroup(new Control[] { tbMapF, btnGetMapF, tbCellF, tbPadF, cbBlankFirstF }, 3, 3),
                new VisualControlGroup(new Control[] { tbMonNameF, tbItemNameF, chkIsTempF, tbItemQtyF, chkAddToWhitelistF, btnAddCmdHunt }, 3, 3)
            });
        }

        private static void BindTabVisualGroups(TabPage tab, VisualControlGroup[] groups)
        {
            if (tab == null || groups == null || groups.Length == 0)
                return;

            // Register every grouped control so CodexThemeEngine paints rounded corners & labels seamlessly onto the card surface
            for (int i = 0; i < groups.Length; i++)
            {
                var controls = groups[i].Controls;
                if (controls == null) continue;
                for (int j = 0; j < controls.Length; j++)
                {
                    if (controls[j] != null)
                        CodexThemeEngine.RegisterVisualCardControl(controls[j]);
                }
            }

            tab.Paint += (s, e) =>
            {
                var g = e.Graphics;
                var prevMode = g.SmoothingMode;
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;

                float dpi = CodexThemeEngine.GetDpiScale(tab);
                float radius = 9f * dpi;
                Color cardBg = UISkinManager.CodexStyleEnabled
                    ? CodexThemeEngine.GetCardSurfaceColor()
                    : CodexThemeEngine.Blend(tab.BackColor, UISkinManager.NormalColor, 0.35f);
                Color softBorder = CodexThemeEngine.GetSoftBorderColor(0.35f);

                using (var fillBrush = new SolidBrush(cardBg))
                using (var borderPen = new Pen(softBorder, 1f))
                {
                    for (int i = 0; i < groups.Length; i++)
                    {
                        var grp = groups[i];
                        Rectangle bounds = ComputeGroupBounds(tab, grp.Controls, grp.PadX, grp.PadY);
                        if (bounds.Width <= 4 || bounds.Height <= 4)
                            continue;

                        if (grp.IsLShapeTop && grp.LShapeCutout != null)
                        {
                            Rectangle cut = ComputeGroupBounds(tab, grp.LShapeCutout, 2, 1);
                            if (cut.Width > 0 && cut.Height > 0 && cut.IntersectsWith(bounds))
                            {
                                int splitX = Math.Max(bounds.Left + 8, Math.Min(bounds.Right - 8, cut.Right + 2));
                                int splitY = Math.Max(bounds.Top + 8, Math.Min(bounds.Bottom - 8, cut.Top - 1));
                                RectangleF topBar = new RectangleF(bounds.Left + 0.5f, bounds.Top + 0.5f, bounds.Width - 1f, splitY - bounds.Top);
                                RectangleF rightCol = new RectangleF(splitX + 0.5f, bounds.Top + 0.5f, bounds.Right - splitX - 1f, bounds.Height - 1f);
                                using (var topPath = CodexThemeEngine.CreateRoundedRectPath(topBar, radius))
                                using (var rightPath = CodexThemeEngine.CreateRoundedRectPath(rightCol, radius))
                                {
                                    g.FillPath(fillBrush, topPath);
                                    g.FillPath(fillBrush, rightPath);
                                }
                                continue;
                            }
                        }

                        RectangleF cardRect = new RectangleF(bounds.X + 0.5f, bounds.Y + 0.5f, bounds.Width - 1f, bounds.Height - 1f);
                        using (var path = CodexThemeEngine.CreateRoundedRectPath(cardRect, radius))
                        {
                            g.FillPath(fillBrush, path);
                            g.DrawPath(borderPen, path);
                        }
                    }
                }

                g.SmoothingMode = prevMode;
            };
        }

        private static Rectangle ComputeGroupBounds(TabPage tab, Control[] controls, int padX, int padY)
        {
            int left = int.MaxValue;
            int top = int.MaxValue;
            int right = int.MinValue;
            int bottom = int.MinValue;
            for (int i = 0; i < controls.Length; i++)
            {
                Control c = controls[i];
                if (c == null || c.IsDisposed || c.Parent != tab || !c.Visible)
                    continue;
                if (c.Left < left) left = c.Left;
                if (c.Top < top) top = c.Top;
                if (c.Right > right) right = c.Right;
                if (c.Bottom > bottom) bottom = c.Bottom;
            }
            if (left == int.MaxValue)
                return Rectangle.Empty;

            int x = Math.Max(1, left - padX);
            int y = Math.Max(1, top - padY);
            int r = Math.Min(tab.ClientSize.Width - 2, right + padX);
            int b = Math.Min(tab.ClientSize.Height - 2, bottom + padY);
            return new Rectangle(x, y, Math.Max(0, r - x), Math.Max(0, b - y));
        }

        /// <summary>
        /// Guards against .NET Framework 4.7.2's buggy V1 AnchorLayout High-DPI pass corrupting
        /// anchored controls on AutoScaleMode.None TabPages during InitializeComponent()
        /// (e.g. if an older .exe.config without AnchorLayout.DisableHighDpiImprovements is present).
        /// </summary>
        private void RepairHighDpiTabAnchors()
        {
            bool misc2Broken = darkGroupBox9.Left < 0 || darkGroupBox9.Top < 0 ||
                               darkGroupBox9.Width != 298 || darkGroupBox9.Height != 292 ||
                               darkGroupBox13.Top < 184;
            if (misc2Broken)
            {
                tabMisc2.SuspendLayout();
                darkGroupBox9.SuspendLayout();
                try
                {
                    AnchorStyles gb9Anchor = darkGroupBox9.Anchor;
                    AnchorStyles gb13Anchor = darkGroupBox13.Anchor;
                    AnchorStyles mergeAnchor = chkMerge.Anchor;

                    darkGroupBox9.Anchor = AnchorStyles.Top | AnchorStyles.Left;
                    darkGroupBox13.Anchor = AnchorStyles.Top | AnchorStyles.Left;
                    chkMerge.Anchor = AnchorStyles.Top | AnchorStyles.Left;

                    tabMisc2.Size = new Size(544, 298);
                    darkGroupBox1.Bounds = new Rectangle(6, 6, 234, 105);
                    darkGroupBox21.Bounds = new Rectangle(6, 118, 234, 65);
                    darkGroupBox13.Bounds = new Rectangle(9, 186, 231, 111);
                    darkGroupBox9.Bounds = new Rectangle(246, 6, 298, 292);
                    splitContainer3.Bounds = new Rectangle(7, 19, 285, 22);
                    txtAuthor.Bounds = new Rectangle(7, 45, 285, 20);
                    txtDescription.Bounds = new Rectangle(7, 68, 285, 224);
                    chkMerge.Location = new Point(732, 56);

                    darkGroupBox9.Anchor = gb9Anchor;
                    darkGroupBox13.Anchor = gb13Anchor;
                    chkMerge.Anchor = mergeAnchor;
                }
                finally
                {
                    darkGroupBox9.ResumeLayout(false);
                    tabMisc2.ResumeLayout(false);
                }
            }

            bool botsBroken = lblSkills.Top < 200 || lblQuests.Top < 200 || lblDrops.Top < 200 ||
                              lblBoosts.Top < 200 || lblItems.Top < 200 || lblCommands.Top < 260;
            if (botsBroken)
            {
                tabBots.SuspendLayout();
                try
                {
                    var labels = new[]
                    {
                        new Tuple<Control, Point>(lblCommands, new Point(6, 269)),
                        new Tuple<Control, Point>(lblSkills, new Point(87, 282)),
                        new Tuple<Control, Point>(lblQuests, new Point(140, 282)),
                        new Tuple<Control, Point>(lblDrops, new Point(198, 282)),
                        new Tuple<Control, Point>(lblBoosts, new Point(254, 282)),
                        new Tuple<Control, Point>(lblItems, new Point(316, 282))
                    };
                    var saved = new AnchorStyles[labels.Length];
                    for (int i = 0; i < labels.Length; i++)
                    {
                        saved[i] = labels[i].Item1.Anchor;
                        labels[i].Item1.Anchor = AnchorStyles.Top | AnchorStyles.Left;
                        labels[i].Item1.Location = labels[i].Item2;
                    }
                    for (int i = 0; i < labels.Length; i++)
                    {
                        labels[i].Item1.Anchor = saved[i];
                    }
                }
                finally
                {
                    tabBots.ResumeLayout(false);
                }
            }
        }

        private void BotManager_Load(object sender, EventArgs e)
        {
            lstBoosts.DisplayMember = "Text";
            //lstQuests.DisplayMember = "Text";
            //lstSkills.DisplayMember = "Text";
            cbBoosts.DisplayMember = "Name";
            cbServers.DisplayMember = "Name";
            lstItems.DisplayMember = "Text";
            cbStatement.DisplayMember = "Text";
            cbLists.SelectedIndex = 0;
            _statementCommands = JsonConvert.DeserializeObject<List<StatementCommand>>(Resources.statementcmds, _serializerSettings);
            _defaultControlText = JsonConvert.DeserializeObject<Dictionary<string, string>>(Resources.defaulttext, _serializerSettings);
            OptionsManager.StateChanged += OnOptionsStateChanged;
            SyncOptionsFromState();
            Config c = Config.Load(Application.StartupPath + "\\config.cfg");
            string font = c.Get("font");
            //float fontSize = float.Parse(Config.Load(Application.StartupPath + "\\config.cfg").Get("fontSize") ?? "8.25", System.Globalization.CultureInfo.InvariantCulture.NumberFormat);
            if (font != null)
                this.Font = new Font(font, 8.25f, FontStyle.Regular, GraphicsUnit.Point, 0);
            CodexThemeEngine.EnsureFormDpiScaled(this);
            ApplyDpiScaling(null, c);
            if (font != null)
                UISkinManager.ApplyThemeToControl(this);
            else
                UISkinManager.ApplyThemeIfNeeded(this);
            try
            {
                SendMessage(txtSearchBot.Handle, EM_SETCUEBANNER, 1, "Search bot...");
            }
            catch { }
            ApplyEditTabCueBanners();
        }

        private void SyncOptionsFromState()
        {
            chkInfiniteRange.Checked = OptionsManager.InfiniteRange;
            chkProvoke.Checked = OptionsManager.ProvokeMonsters;
            chkMagnet.Checked = OptionsManager.EnemyMagnet;
            chkLag.Checked = OptionsManager.LagKiller;
            chkHidePlayers.Checked = OptionsManager.HidePlayers;
            chkSkipCutscenes.Checked = OptionsManager.SkipCutscenes;
            chkDisableAnims.Checked = OptionsManager.DisableAnimations;
            chkEnableSettings.Checked = OptionsManager.IsRunning;
        }

        public void ApplyDpiScaling(int? commandsSizeOverride = null, Config loadedConfig = null)
        {
            float scaleFactor = CodexThemeEngine.GetDpiScale(this);

            Config c = loadedConfig ?? Config.Load(Application.StartupPath + "\\config.cfg");
            string font = c.Get("font");
            int commandsSize = commandsSizeOverride ?? int.Parse(c.Get("CommandsSize") ?? "60");
            float baseFontSize = commandsSize / 4f - 6.5f;
            if (baseFontSize < 1f)
                baseFontSize = 8.25f;

            Font scaledListFont = CodexThemeEngine.GetReadableListFont(font, baseFontSize);

            // Apply font to all relevant list boxes
            lstCommands.Font = scaledListFont;
            lstDrops.Font = scaledListFont;
            lstBoosts.Font = scaledListFont;
            lstQuests.Font = scaledListFont;
            lstSkills.Font = scaledListFont;
            lstItems.Font = scaledListFont;

            // Apply scaled item height to OwnerDrawFixed lstCommands
            int itemHeight = (int)Math.Round((commandsSize / 4f) * scaleFactor);
            if (itemHeight < lstCommands.Font.Height)
                itemHeight = lstCommands.Font.Height + 2;
            lstCommands.ItemHeight = itemHeight;

            // Scale splitContainer1
            int baseSplitterHeight = 73;
            int scaledSplitterHeight = (int)Math.Round(baseSplitterHeight * scaleFactor);
            splitContainer1.Height = scaledSplitterHeight;
            splitContainer1.Top = panel1.Height - scaledSplitterHeight;

            // Adjust list boxes height to fill panel1 above splitContainer1
            int listboxesHeight = splitContainer1.Top - 1;
            if (listboxesHeight < 10)
                listboxesHeight = 10;

            lstCommands.Height = listboxesHeight;
            lstDrops.Height = listboxesHeight;
            lstBoosts.Height = listboxesHeight;
            lstQuests.Height = listboxesHeight;
            lstSkills.Height = listboxesHeight;
            lstItems.Height = listboxesHeight;

            // Position controls inside splitContainer1.Panel1 (left side bottom controls)
            int gap = (int)Math.Round(2 * scaleFactor);
            tableLayoutPanel1.Height = (int)Math.Round(21 * scaleFactor);

            btnClear.Top = tableLayoutPanel1.Bottom + gap;
            btnClear.Height = (int)Math.Round(21 * scaleFactor);

            chkAll.Top = tableLayoutPanel1.Bottom + gap;
            chkAll.Height = (int)Math.Round(20 * scaleFactor);

            cbLists.Top = Math.Max(btnClear.Bottom, chkAll.Bottom) + gap;
            cbLists.Height = (int)Math.Round(21 * scaleFactor);

            // Position controls inside splitContainer1.Panel2 / panel4 (right side bottom controls)
            panel4.Height = scaledSplitterHeight;

            tableLayoutPanel2.Height = (int)Math.Round(24 * scaleFactor);
            tableLayoutPanel2.ColumnStyles[1].Width = (int)Math.Round(40 * scaleFactor);

            btnRemove.Top = tableLayoutPanel2.Bottom + gap;
            btnRemove.Height = (int)Math.Round(20 * scaleFactor);

            chkEnable.Top = btnRemove.Bottom + gap;
            chkEnable.Height = (int)Math.Round(19 * scaleFactor);
        }

        private void TextboxEnter(object sender, EventArgs e)
        {
            TextBox t = (TextBox)sender;
            if (t.Text == _defaultControlText[t.Name])
                t.Clear();
        }
        private void clearTextbox(object sender, EventArgs e)
        {
            TextBox t = (TextBox)sender;
            t.Clear();
        }

        private void TextboxLeave(object sender, EventArgs e)
        {
            TextBox t = (TextBox)sender;
            if (string.IsNullOrEmpty(t.Text))
            {
                if (_defaultControlText.TryGetValue(t.Name, out string def))
                    t.Text = def;
            }
        }

        public void OnServersLoaded(Server[] servers)
        {
            if (servers == null || servers.Length == 0)
                return;

            if (this.IsHandleCreated && this.InvokeRequired)
            {
                try { this.BeginInvoke(new Action(() => OnServersLoaded(servers))); } catch { }
                return;
            }

            if (cbServers.Items.Count <= 1)
            {
                cbServers.Items.AddRange(servers);
                cbServers.SelectedIndex = 0;
                if (Root.Instance?.changeServerList != null && Root.Instance.changeServerList.Items.Count <= 1)
                {
                    Root.Instance.changeServerList.Items.AddRange(servers);
                    Root.Instance.changeServerList.SelectedIndex = 0;
                }
            }
        }

        private void MoveListItem(int direction)
        {
            if (SelectedList.SelectedItem != null && SelectedList.SelectedIndex >= 0)
            {
                int num = SelectedList.SelectedIndex + direction;
                if (num >= 0 && num < SelectedList.Items.Count)
                {
                    object selectedItem = SelectedList.SelectedItem;
                    SelectedList.Items.Remove(selectedItem);
                    SelectedList.Items.Insert(num, selectedItem);
                    SelectedList.SetSelected(num, value: true);
                }
            }
        }

        private void MoveListItemByKey(int direction)
        {
            if (SelectedList.SelectedItem == null || SelectedList.SelectedIndex < 0)
            {
                return;
            }
            int num = SelectedList.SelectedIndex + direction;
            if (num >= 0 && num < SelectedList.Items.Count)
            {
                object selectedItem = SelectedList.SelectedItem;
                SelectedList.Items.Remove(selectedItem);
                SelectedList.Items.Insert(num, selectedItem);
                if (direction == 1)
                {
                    SelectedList.SetSelected(num - 1, value: true);
                }
            }
        }

        public Configuration GenerateConfiguration()
        {
            return new Configuration
            {
                Author = txtAuthor.Text,
                Description = txtDescription.Text,
                Commands = lstCommands.Items.Cast<IBotCommand>().ToList(),
                Skills = lstSkills.Items.Cast<Skill>().ToList(),
                Quests = lstQuests.Items.Cast<Quest>().ToList(),
                Boosts = lstBoosts.Items.Cast<InventoryItem>().ToList(),
                Drops = lstDrops.Items.Cast<string>().ToList(),
                Items = lstItems.Items.Cast<string>().ToList(),
                SkillDelay = (int)numSkillD.Value,
                ExitCombatBeforeRest = chkExitRest.Checked,
                ExitCombatBeforeQuest = chkExistQuest.Checked,
                Server = (Server)cbServers.SelectedItem,
                AutoRelogin = chkRelog.Checked,
                RelogDelay = (int)numRelogDelay.Value,
                RelogRetryUponFailure = chkRelogRetry.Checked,
                BotDelay = (int)numBotDelay.Value,
                EnablePickup = chkPickup.Checked,
                EnableRejection = chkReject.Checked,
                EnablePickupAll = chkPickupAll.Checked,
                EnablePickupAcTagged = chkPickupAcTag.Checked,
                WaitForAllSkills = chkAllSkillsCD.Checked,
                WaitForSkill = chkSkillCD.Checked,
                SkipDelayIndexIf = chkSkip.Checked,
                InfiniteAttackRange = chkInfiniteRange.Checked,
                ProvokeMonsters = chkProvoke.Checked,
                EnemyMagnet = chkMagnet.Checked,
                LagKiller = chkLag.Checked,
                HidePlayers = chkHidePlayers.Checked,
                SkipCutscenes = chkSkipCutscenes.Checked,
                WalkSpeed = (int)numWalkSpeed.Value,
                NotifyUponDrop = lstSoundItems.Items.Cast<string>().ToList(),
                RestIfMp = chkMP.Checked,
                RestIfHp = chkHP.Checked,
                BankOnStop = chkBankOnStop.Checked,
                RestMp = (int)numRestMP.Value,
                RestHp = (int)numRest.Value,
                RestartUponDeath = chkRestartDeath.Checked,
                RestartOnAFK = chkRestartAFK.Checked,
                AFK = chkAFK.Checked,
                AntiCounter = chkAntiCounter.Checked,
                DisableAnimations = chkDisableAnims.Checked,
                FollowCheck = chkFollowOnly.Checked,
                FollowName = tbFollowPlayer2.Text,
				respawnProvoke = chkRespawnProvoke.Checked,
                AutoZone = cmbSpecials.SelectedItem != null ? cmbSpecials.SelectedItem.ToString() : string.Empty,
            };
        }

        public Configuration SaveConfiguration()
        {
            String author = txtAuthor.Text == "Author" ? "" : txtAuthor.Text;
            String desc = txtDescription.Text == "Description (Write in RTF)" ? "" : txtDescription.Text;

            var compressed = DocConvert.Zip<string>(desc);

            return new Configuration
            {
                Author = author,
                Description = compressed.Length > txtDescription.Text.Length ? txtDescription.Text : compressed,
                Commands = lstCommands.Items.Cast<IBotCommand>().ToList(),
                Skills = lstSkills.Items.Cast<Skill>().ToList(),
                Quests = lstQuests.Items.Cast<Quest>().ToList(),
                Boosts = lstBoosts.Items.Cast<InventoryItem>().ToList(),
                Drops = lstDrops.Items.Cast<string>().ToList(),
                Items = lstItems.Items.Cast<string>().ToList(),
                SkillDelay = (int)numSkillD.Value,
                ExitCombatBeforeRest = chkExitRest.Checked,
                ExitCombatBeforeQuest = chkExistQuest.Checked,
                Server = (Server)cbServers.SelectedItem,
                AutoRelogin = chkRelog.Checked,
                RelogDelay = (int)numRelogDelay.Value,
                RelogRetryUponFailure = chkRelogRetry.Checked,
                BotDelay = (int)numBotDelay.Value,
                EnablePickup = chkPickup.Checked,
                EnableRejection = chkReject.Checked,
                EnablePickupAll = chkPickupAll.Checked,
                EnablePickupAcTagged = chkPickupAcTag.Checked,
                WaitForAllSkills = chkAllSkillsCD.Checked,
                WaitForSkill = chkSkillCD.Checked,
                SkipDelayIndexIf = chkSkip.Checked,
                InfiniteAttackRange = chkInfiniteRange.Checked,
                ProvokeMonsters = chkProvoke.Checked,
                EnemyMagnet = chkMagnet.Checked,
                LagKiller = chkLag.Checked,
                HidePlayers = chkHidePlayers.Checked,
                SkipCutscenes = chkSkipCutscenes.Checked,
                WalkSpeed = (int)numWalkSpeed.Value,
                NotifyUponDrop = lstSoundItems.Items.Cast<string>().ToList(),
                RestIfMp = chkMP.Checked,
                RestIfHp = chkHP.Checked,
                BankOnStop = chkBankOnStop.Checked,
                RestMp = (int)numRestMP.Value,
                RestHp = (int)numRest.Value,
                RestartUponDeath = chkRestartDeath.Checked,
                RestartOnAFK = chkRestartAFK.Checked,
                AFK = chkAFK.Checked,
                AntiCounter = chkAntiCounter.Checked,
                DisableAnimations = chkDisableAnims.Checked,
                FollowCheck = chkFollowOnly.Checked,
                FollowName = tbFollowPlayer2.Text,
                optionDelay = (int)numOptionsTimer.Value,
				respawnProvoke = chkRespawnProvoke.Checked,
                AutoZone = cmbSpecials.SelectedItem != null ? cmbSpecials.SelectedItem.ToString() : string.Empty,
            };
        }

        public void ApplyConfiguration(Configuration config)
        {
            if (config != null)
            {
                if (!chkMerge.Checked || ActiveBotEngine.IsRunning)
                {
                    ClearUndoHistory();
                    lstCommands.Items.Clear();
                    lstBoosts.Items.Clear();
                    lstDrops.Items.Clear();
                    lstQuests.Items.Clear();
                    lstSkills.Items.Clear();
                    lstItems.Items.Clear();
                    lstSoundItems.Items.Clear();
                }
                string desc = DocConvert.IsBase64Encoded(config.Description) ? DocConvert.Unzip(config.Description) : config.Description ?? "Description";
                txtSavedDesc.Text = !string.IsNullOrWhiteSpace(config.Author)
                    ? $"Author: {config.Author}\r\n\r\n{desc}"
                    : desc;
                List<IBotCommand> commands = config.Commands;
                if (commands != null && commands.Count > 0)
                {
                    ListBox.ObjectCollection items = lstCommands.Items;
                    object[] array = config.Commands.ToArray();
                    items.AddRange(array);
                }
                List<Skill> skills = config.Skills;
                if (skills != null && skills.Count > 0)
                {
                    ListBox.ObjectCollection items = lstSkills.Items;
                    object[] array = config.Skills.ToArray();
                    items.AddRange(array);
                }
                List<Quest> quests = config.Quests;
                if (quests != null && quests.Count > 0)
                {
                    ListBox.ObjectCollection items = lstQuests.Items;
                    object[] array = config.Quests.ToArray();
                    items.AddRange(array);
                }
                List<InventoryItem> boosts = config.Boosts;
                if (boosts != null && boosts.Count > 0)
                {
                    ListBox.ObjectCollection items = lstBoosts.Items;
                    object[] array = config.Boosts.ToArray();
                    items.AddRange(array);
                }
                List<string> drops = config.Drops;
                if (drops != null && drops.Count > 0)
                {
                    ListBox.ObjectCollection items = lstDrops.Items;
                    object[] array = config.Drops.ToArray();
                    items.AddRange(array);
                }
                List<string> item = config.Items;
                if (item != null && item.Count > 0)
                {
                    ListBox.ObjectCollection items = lstItems.Items;
                    object[] array = config.Items.ToArray();
                    items.AddRange(array);
                }
                numSkillD.Value = config.SkillDelay;
                chkExitRest.Checked = config.ExitCombatBeforeRest;
                chkExistQuest.Checked = config.ExitCombatBeforeQuest;
                if (config.Server != null)
                {
                    cbServers.SelectedIndex = cbServers.Items.Cast<Server>().ToList().FindIndex((Server s) => s.Name == config.Server.Name);
                }
                chkRelog.Checked = config.AutoRelogin;
                numRelogDelay.Value = config.RelogDelay;
                chkRelogRetry.Checked = config.RelogRetryUponFailure;
                numBotDelay.Value = config.BotDelay;
                chkPickup.Checked = config.EnablePickup;
                chkReject.Checked = config.EnableRejection;
                chkPickupAll.Checked = config.EnablePickupAll;
                chkAllSkillsCD.Checked = config.WaitForAllSkills;
                chkSkillCD.Checked = config.WaitForSkill;
                chkSkip.Checked = config.SkipDelayIndexIf;
                chkInfiniteRange.Checked = config.InfiniteAttackRange;
                chkProvoke.Checked = config.ProvokeMonsters;
                chkLag.Checked = config.LagKiller;
                chkMagnet.Checked = config.EnemyMagnet;
                chkHidePlayers.Checked = config.HidePlayers;
                chkSkipCutscenes.Checked = config.SkipCutscenes;
                chkDisableAnims.Checked = config.DisableAnimations;
                numWalkSpeed.Value = (config.WalkSpeed <= 0) ? 8 : config.WalkSpeed;
                List<string> notifyUponDrop = config.NotifyUponDrop;
                if (notifyUponDrop != null && notifyUponDrop.Count > 0)
                {
                    ListBox.ObjectCollection items14 = lstSoundItems.Items;
                    object[] array = config.NotifyUponDrop.ToArray();
                    object[] items15 = array;
                    items14.AddRange(items15);
                }
                numRestMP.Value = config.RestMp;
                numRest.Value = config.RestHp;
                chkMP.Checked = config.RestIfMp;
                chkHP.Checked = config.RestIfHp;
                chkBankOnStop.Checked = config.BankOnStop;
                chkRestartDeath.Checked = config.RestartUponDeath;
                chkRestartAFK.Checked = config.RestartOnAFK;
                chkAFK.Checked = config.AFK;
                chkAntiCounter.Checked = config.AntiCounter;
                txtAuthor.Text = config.Author;
                string rawDesc = DocConvert.IsBase64Encoded(config.Description) ? DocConvert.Unzip(config.Description) : config.Description ?? "Description";
                txtDescription.Text = rawDesc;
                txtSavedDesc.Text = !string.IsNullOrWhiteSpace(config.Author)
                    ? $"Author: {config.Author}\r\n\r\n{rawDesc}"
                    : rawDesc;
                var description = rawDesc;
                if (description.StartsWith("{\\rtf") || description.StartsWith("{\rtf"))
                    rtbInfo.Rtf = description; //mainTabControl.SelectedTab = tabInfo;
                else
                    rtbInfo.Text = config.Description;
                chkFollowOnly.Checked = config.FollowCheck;
                chkRespawnProvoke.Checked = config.respawnProvoke;

                numOptionsTimer.Value = config.optionDelay;
                tbFollowPlayer2.Text = config.FollowName == null ? "Player" : config.FollowName;
                if (!string.IsNullOrEmpty(config.AutoZone))
                {
                    int index = cmbSpecials.FindStringExact(config.AutoZone);
                    cmbSpecials.SelectedIndex = index;
                }
                else
                {
                    cmbSpecials.SelectedIndex = -1;
                }
            }
        }

        internal void PostUi(Action action) => TryPostUi(action);

        private bool TryPostUi(Action action)
        {
            if (IsDisposed || Disposing) return false;
            void Apply()
            {
                if (IsDisposed || Disposing) return;
                try { action(); }
                catch (Exception ex) { UiTasks.Report(ex, action.Method.Name); }
            }
            if (Environment.CurrentManagedThreadId == _ownerThread) { Apply(); return true; }
            Control target = IsHandleCreated ? (Control)this : Root.Instance;
            if (target == null || !target.IsHandleCreated || target.IsDisposed) return false;
            try { target.BeginInvoke((Action)Apply); return true; }
            catch (InvalidOperationException ex) { System.Diagnostics.Debug.WriteLine(ex); return false; }
        }

        private readonly int _ownerThread = Environment.CurrentManagedThreadId;

        public void OnConfigurationChanged(Configuration config) => PostUi(() =>
        {
            if (ActiveBotEngine.Configuration == config) ApplyConfiguration(config);
        });

        private readonly LatestIndex _commandIndex = new LatestIndex();
        private readonly LatestIndex _skillIndex = new LatestIndex();

        // At most one outstanding UI post per list. Publishers only replace the pending value.
        internal sealed class LatestIndex
        {
            private int _latest;
            private bool _queued;
            internal void Publish(int index, Func<Action, bool> post, Action<int> apply)
            {
                lock (this)
                {
                    _latest = index;
                    if (_queued) return;
                    _queued = true;
                }
                if (!post(() =>
                {
                    int value;
                    lock (this) { value = _latest; _queued = false; }
                    apply(value);
                }))
                {
                    lock (this) _queued = false;
                }
            }
        }

        public void OnIndexChanged(int index) => _commandIndex.Publish(index, TryPostUi, value =>
        {
            if (value >= 0 && value < lstCommands.Items.Count && ActiveBotEngine.Index == value)
                lstCommands.SelectedIndex = value;
        });

        public void OnSkillIndexChanged(int index) => _skillIndex.Publish(index, TryPostUi, value =>
        {
            if (value >= 0 && value < lstSkills.Items.Count) lstSkills.SelectedIndex = value;
        });

        public void OnIsRunningChanged(bool isRunning) => PostUi(() =>
        {
            if (ActiveBotEngine.IsRunning != isRunning) return;
            if (!isRunning)
            {
                ActiveBotEngine.IsRunningChanged -= OnIsRunningChanged;
                ActiveBotEngine.IndexChanged -= OnIndexChanged;
                ActiveBotEngine.ConfigurationChanged -= OnConfigurationChanged;
                btnUp.Enabled = btnDown.Enabled = btnClear.Enabled = btnRemove.Enabled = true;
            }
            chkEnable.Checked = isRunning;
            Root.Instance.chkStartBot.Checked = isRunning;
            selectionMode(isRunning ? SelectionMode.One : SelectionMode.MultiExtended);
            BotStateChanged(isRunning);
        });

        private void lstSkills_DoubleClick(object sender, EventArgs e)
        {
            /*int index = lstSkills.SelectedIndex;
			if (index > -1)
			{
				object cmd = lstSkills.Items[index];
				string result = JsonConvert.SerializeObject(cmd, Formatting.Indented, _serializerSettings);
				string mod = RawCommandEditor.Show(result);

				if (mod != null)
				{
					try
					{
						Skill modifiedCmd = (Skill)JsonConvert.DeserializeObject(mod, cmd.GetType());
						lstSkills.Items.Remove(cmd);
						lstSkills.Items.Insert(index, modifiedCmd);
					}
					catch { }
				}
			}*/


            if (lstSkills.Items.Count <= 0)
            {
                using (OpenFileDialog openFileDialog = new OpenFileDialog())
                {
                    openFileDialog.Title = "Load bot";
                    openFileDialog.InitialDirectory = Path.Combine(Application.StartupPath, "Bots");
                    openFileDialog.Filter = "Grimoire bots|*.gbot";
                    openFileDialog.DefaultExt = ".gbot";
                    if (openFileDialog.ShowDialog() == DialogResult.OK && TryDeserialize(File.ReadAllText(openFileDialog.FileName), out Configuration config))
                    {
                        ApplyConfiguration(config);
                    }
                }
            }
            else if (lstSkills.SelectedIndex > -1)
            {
                int selectedIndex = lstSkills.SelectedIndex;
                object obj = lstSkills.Items[selectedIndex];
                string text = UserFriendlyCommandEditor.Show(obj);
                //string text = RawCommandEditor.Show(JsonConvert.SerializeObject(obj, Formatting.Indented, _serializerSettings));
                if (text != null)
                {
                    try
                    {
                        Skill item = (Skill)JsonConvert.DeserializeObject(text, obj.GetType());
                        lstSkills.Items.Remove(obj);
                        lstSkills.Items.Insert(selectedIndex, item);
                    }
                    catch
                    {

                    }
                }
            }
        }

        private void lstQuests_DoubleClick(object sender, EventArgs e)
        {
            if (lstQuests.Items.Count <= 0)
            {
                using (OpenFileDialog openFileDialog = new OpenFileDialog())
                {
                    openFileDialog.Title = "Load bot";
                    openFileDialog.InitialDirectory = Path.Combine(Application.StartupPath, "Bots");
                    openFileDialog.Filter = "Grimoire bots|*.gbot";
                    openFileDialog.DefaultExt = ".gbot";
                    if (openFileDialog.ShowDialog() == DialogResult.OK && TryDeserialize(File.ReadAllText(openFileDialog.FileName), out Configuration config))
                    {
                        ApplyConfiguration(config);
                    }
                }
            }
            else if (lstQuests.SelectedIndex > -1)
            {
                int selectedIndex = lstQuests.SelectedIndex;
                object obj = lstQuests.Items[selectedIndex];
                string text = UserFriendlyCommandEditor.Show(obj);
                //string text = RawCommandEditor.Show(JsonConvert.SerializeObject(obj, Formatting.Indented, _serializerSettings));
                if (text != null)
                {
                    try
                    {
                        Quest item = (Quest)JsonConvert.DeserializeObject(text, obj.GetType());
                        lstQuests.Items.Remove(obj);
                        lstQuests.Items.Insert(selectedIndex, item);
                    }
                    catch
                    {

                    }
                }
            }
        }

        private void lstCommands_DoubleClick(object sender, EventArgs e)
        {
            if (lstCommands.Items.Count <= 0)
            {
                using (OpenFileDialog openFileDialog = new OpenFileDialog())
                {
                    openFileDialog.Title = "Load bot";
                    openFileDialog.InitialDirectory = Path.Combine(Application.StartupPath, "Bots");
                    openFileDialog.Filter = "Grimoire bots|*.gbot";
                    openFileDialog.DefaultExt = ".gbot";
                    if (openFileDialog.ShowDialog() == DialogResult.OK && TryDeserialize(File.ReadAllText(openFileDialog.FileName), out Configuration config))
                    {
                        ApplyConfiguration(config);
                    }
                }
            }
            else if (lstCommands.SelectedIndex > -1)
            {
                showCmdEditor();
                // int Index = lstCommands.SelectedIndex;
                // object obj = lstCommands.Items[Index];
                // string text = UserFriendlyCommandEditor.Show(obj);
                // string text = RawCommandEditor.Show(JsonConvert.SerializeObject(obj, Formatting.Indented, _serializerSettings));
                // if (text != null)
                // {
                // try
                // {
                // IBotCommand item = (IBotCommand)JsonConvert.DeserializeObject(text, obj.GetType());
                // lstCommands.Items.Remove(obj);
                // lstCommands.Items.Insert(selectedIndex, item);
                // }
                // catch
                // {

                // }
                // }
            }
        }
        private void showCmdEditor()
        {
            int Index = lstCommands.SelectedIndex;
            object obj = lstCommands.Items[Index];
            string text = UserFriendlyCommandEditor.Show(obj);
            //string text = RawCommandEditor.Show(JsonConvert.SerializeObject(obj, Formatting.Indented, _serializerSettings));
            if (text != null)
            {
                try
                {
                    IBotCommand item = (IBotCommand)JsonConvert.DeserializeObject(text, obj.GetType());
                    PushUndoSnapshot();
                    lstCommands.Items.Remove(obj);
                    lstCommands.Items.Insert(Index, item);
                }
                catch
                {

                }
            }
        }

        private void btnRemove_Click(object sender, EventArgs e)
        {
            if (SelectedList.SelectedItem != null)
            {
                int selectedIndex = SelectedList.SelectedIndex;
                if (selectedIndex > -1)
                {
                    _RemoveListBoxItem();
                }
            }
            GetAllCommands<CmdLabel>(lbLabels);
        }

        private void btnDown_Click(object sender, EventArgs e)
        {
            _MoveListBoxDown();
        }

        private void btnUp_Click(object sender, EventArgs e)
        {
            _MoveListBoxUp();
        }

        private void _RemoveListBoxItem()
        {
            if (SelectedList == lstCommands && SelectedList.SelectedIndices.Count > 0)
                PushUndoSnapshot();
            SelectedList.BeginUpdate();
            for (int x = SelectedList.SelectedIndices.Count - 1; x >= 0; x--)
            {
                int idx = SelectedList.SelectedIndices[x];
                SelectedList.Items.RemoveAt(idx);
            }
            SelectedList.EndUpdate();
        }

        private void _MoveListBoxUp()
        {
            if (SelectedList == lstCommands && SelectedList.SelectedIndices.Count > 0)
                PushUndoSnapshot();
            //MoveListItem(-1);
            SelectedList.BeginUpdate();
            int numberOfSelectedItems = SelectedList.SelectedItems.Count;
            for (int i = 0; i < numberOfSelectedItems; i++)
            {
                // only if it's not the first item
                if (SelectedList.SelectedIndices[i] > 0)
                {
                    // the index of the item above the item that we wanna move up
                    int indexToInsertIn = SelectedList.SelectedIndices[i] - 1;
                    // insert UP the item that we want to move up
                    SelectedList.Items.Insert(indexToInsertIn, SelectedList.SelectedItems[i]);
                    // removing it from its old place
                    SelectedList.Items.RemoveAt(indexToInsertIn + 2);
                    // highlighting it in its new place
                    SelectedList.SelectedItem = SelectedList.Items[indexToInsertIn];
                }
            }
            SelectedList.EndUpdate();
        }

        private void _MoveListBoxDown()
        {
            if (SelectedList == lstCommands && SelectedList.SelectedIndices.Count > 0)
                PushUndoSnapshot();
            //MoveListItem(1);
            SelectedList.BeginUpdate();
            int numberOfSelectedItems = SelectedList.SelectedItems.Count;
            // when going down, instead of moving through the selected items from top to bottom
            // we'll go from bottom to top, it's easier to handle this way.
            for (int i = numberOfSelectedItems - 1; i >= 0; i--)
            {
                // only if it's not the last item
                if (SelectedList.SelectedIndices[i] < SelectedList.Items.Count - 1)
                {
                    // the index of the item that is currently below the selected item
                    int indexToInsertIn = SelectedList.SelectedIndices[i] + 2;
                    // insert DOWN the item that we want to move down
                    SelectedList.Items.Insert(indexToInsertIn, SelectedList.SelectedItems[i]);
                    // removing it from its old place
                    SelectedList.Items.RemoveAt(indexToInsertIn - 2);
                    // highlighting it in its new place
                    SelectedList.SelectedItem = SelectedList.Items[indexToInsertIn - 1];
                }
            }
            SelectedList.EndUpdate();
        }

        private void btnClear_Click(object sender, EventArgs e)
        {
            if ((chkAll.Checked || SelectedList == lstCommands) && lstCommands.Items.Count > 0)
                PushUndoSnapshot();
            if (chkAll.Checked)
            {
                lstBoosts.Items.Clear();
                lstCommands.Items.Clear();
                lstDrops.Items.Clear();
                lstItems.Items.Clear();
                lstQuests.Items.Clear();
                lstSkills.Items.Clear();
            }
            else
            {
                SelectedList.Items.Clear();
            }
        }

        private void cbLists_SelectedIndexChanged(object sender, EventArgs e)
        {
            lstBoosts.Visible = SelectedList == lstBoosts;
            lstCommands.Visible = SelectedList == lstCommands;
            lstDrops.Visible = SelectedList == lstDrops;
            lstItems.Visible = SelectedList == lstItems;
            lstQuests.Visible = SelectedList == lstQuests;
            lstSkills.Visible = SelectedList == lstSkills;
        }

        private void BotManager_FormClosing(object sender, FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing || e.CloseReason == CloseReason.TaskManagerClosing)
            {
                e.Cancel = true;
                Hide();
            }
        }

        private void btnKill_Click(object sender, EventArgs e)
        {
            string monster = string.IsNullOrEmpty(txtMonster.Text) ? "*" : txtMonster.Text;
            if (txtMonster.Text == "Monster (* = random)")
            {
                monster = "*";
            }
            AddCommand(new CmdKill
            {
                Monster = monster
            }, (ModifierKeys & Keys.Control) == Keys.Control);
        }

        private void btnKillF_Click(object sender, EventArgs e)
        {
            if (txtKillFItem.Text.Length > 0 && txtKillFQ.Text.Length > 0)
            {
                if (chkAddToWhiteList.Checked)
                {
                    if (txtKillFItem.Text.Length <= 0) return;
                    string[] items = txtKillFItem.Text.Split(new char[] {
                        ','
                    });

                    foreach (string _item in items)
                    {
                        if (!lstDrops.Items.Cast<string>().ToList().Any((string d) => d.Equals(_item, StringComparison.OrdinalIgnoreCase)))
                            lstDrops.Items.Add(_item);
                    }
                };

                string monster = string.IsNullOrEmpty(txtKillFMon.Text) || txtKillFMon.Text == "Monster (* = random)" ? "*" : txtKillFMon.Text;
                string itemName = txtKillFItem.Text;
                string itemQty = string.IsNullOrEmpty(txtKillFQ.Text) || txtKillFQ.Text == "Quantity (* = any)" ? "*" : txtKillFQ.Text;
                AddCommand(new CmdKillFor
                {
                    ItemType = (!rbItems.Checked) ? ItemType.TempItems : ItemType.Items,
                    Monster = monster,
                    ItemName = itemName.Trim(),
                    Quantity = itemQty.Trim()
                }, (ModifierKeys & Keys.Control) == Keys.Control);
            }
        }

        private void btnAddSkill_Click(object sender, EventArgs e)
        {
            string index = numSkill.Text;
            AddSkill(new Skill
            {
                Text = Skill.GetSkillName(index),
                Index = index,
                Type = Skill.SkillType.Normal,
                waitCd = (ModifierKeys & Keys.Alt) == Keys.Alt
            }, (ModifierKeys & Keys.Control) == Keys.Control);
        }

        private void btnAddSafe_Click(object sender, EventArgs e)
        {
            string index = numSkill.Text;
            int safe = (int)numSafe.Value;

            Skill.SafeType safeType = Skill.SafeType.LowerThan;
            if (cbSafeType.SelectedIndex == 0)
            {
                safeType = Skill.SafeType.LowerThan;
            }
            else if (cbSafeType.SelectedIndex == 1)
            {
                safeType = Skill.SafeType.GreaterThan;
            }
            lstSkills.Items.Add(new Skill
            {
                Text = Skill.GetSkillName(index),
                Index = index,
                SafeValue = safe,
                SType = safeType,
                Type = Skill.SkillType.Safe,
                IsSafeMp = chkSafeMp.Checked
            });
        }

        private void btnRest_Click(object sender, EventArgs e)
        {
            AddCommand(new CmdRest(), (ModifierKeys & Keys.Control) == Keys.Control);
        }

        private void btnRestF_Click(object sender, EventArgs e)
        {
            AddCommand(new CmdRest
            {
                Full = true
            }, (ModifierKeys & Keys.Control) == Keys.Control);
        }

        private void btnJoin_Click(object sender, EventArgs e)
        {
            string text = txtJoin.Text;
            string cell = string.IsNullOrEmpty(txtJoinCell.Text) ? "Enter" : txtJoinCell.Text;
            string pad = string.IsNullOrEmpty(txtJoinPad.Text) ? "Spawn" : txtJoinPad.Text;
            string swf = cbJoinMapSwf.Checked && !tbJoinMapSwf.Text.Contains("(.swf)") ? tbJoinMapSwf.Text : "";
            if (text.Length > 0)
            {
                AddCommand(new CmdJoin
                {
                    Map = txtJoin.Text,
                    Cell = cell,
                    Pad = pad,
                    Try = (int)numJoinTry.Value,
                    MapSwf = swf
                }, (ModifierKeys & Keys.Control) == Keys.Control);
            }
        }

        private void cbJoinMapSwf_CheckedChanged(object sender, EventArgs e)
        {
            tbJoinMapSwf.Enabled = cbJoinMapSwf.Checked;
        }

        private void btnCellSwap_Click(object sender, EventArgs e)
        {
            DarkButton s = sender as DarkButton;
            if (s.Text == "<")
            {
                txtJoin.Text = Player.Map + "-" + Flash.Call<string>("RoomNumber", new object[0]);
                txtJoinCell.Text = txtCell.Text;
                txtJoinPad.Text = txtPad.Text;
            }
            else if (s.Text == ">")
            {
                txtCell.Text = txtJoinCell.Text;
                txtPad.Text = txtJoinPad.Text;
            }
        }

        private void btnCurrCell_Click(object sender, EventArgs e)
        {
            if (altpressed)
            {
                txtCell.Text += $",{Player.Cell}";
                txtPad.Text += $",{Player.Pad}";
            }
            else
            {
                txtCell.Text = Player.Cell;
                txtPad.Text = Player.Pad;
            }
        }

        private void btnJump_Click(object sender, EventArgs e)
        {
            string cell = string.IsNullOrEmpty(txtCell.Text) ? "Enter" : txtCell.Text;
            string pad = string.IsNullOrEmpty(txtPad.Text) ? "Spawn" : txtPad.Text;
            if (altpressed)
                AddCommand(new CmdMoveToCell2
                {
                    Cell = cell,
                    Pad = pad
                }, ctrlpressed);
            else
                AddCommand(new CmdMoveToCell
                {
                    Cell = cell,
                    Pad = pad
                }, ctrlpressed);
        }
        private bool altpressed => (ModifierKeys & Keys.Alt) == Keys.Alt;
        private bool ctrlpressed => (ModifierKeys & Keys.Control) == Keys.Control;
        private void btnWalk_Click(object sender, EventArgs e)
        {
            string x = numWalkX.Value.ToString();
            string y = numWalkY.Value.ToString();
            AddCommand(new CmdWalk
            {
                X = x,
                Y = y
            }, (ModifierKeys & Keys.Control) == Keys.Control);
        }

        private void btnWalkCur_Click(object sender, EventArgs e)
        {
            string[] position = Player.Position;
            numWalkX.Value = decimal.Parse(position[0]);
            numWalkY.Value = decimal.Parse(position[1]);
        }

        private void btnWalkRdm_Click(object sender, EventArgs e)
        {
            string x = numWalkX.Value.ToString();
            string y = numWalkY.Value.ToString();
            AddCommand(new CmdWalk
            {
                Type = "Random",
                X = x,
                Y = y
            }, (ModifierKeys & Keys.Control) == Keys.Control);
        }

        private void btnItem_Click(object sender, EventArgs e)
        {
            string text = txtItem.Text;
            if (text.Length > 0 && cbItemCmds.SelectedIndex > -1)
            {
                IBotCommand cmd;
                switch (cbItemCmds.SelectedIndex)
                {
                    case 0:
                        cmd = new CmdGetDrop
                        {
                            ItemName = text
                        };
                        break;

                    case 1:
                        cmd = new CmdSell
                        {
                            ItemName = text,
                            Qty = altpressed ? "0" : "1"
                        };
                        break;

                    case 2:
                        cmd = new CmdEquip
                        {
                            ItemName = text,
                            Safe = true
                        };
                        break;

                    case 3:
                        cmd = new CmdEquip
                        {
                            ItemName = text,
                            Safe = false
                        };
                        break;

                    case 4:
                        cmd = new CmdBankTransfer
                        {
                            ItemName = text,
                            TransferFromBank = false
                        };
                        break;

                    case 5:
                        cmd = new CmdBankTransfer
                        {
                            ItemName = text,
                            TransferFromBank = true
                        };
                        break;

                    case 6:
                        cmd = new CmdEquipSet
                        {
                            ItemName = text
                        };
                        break;

                    case 7:
                        cmd = new CmdWhitelist
                        {
                            ItemName = text,
                            state = State.Add
                        };
                        break;

                    case 8:
                        cmd = new CmdWhitelist
                        {
                            ItemName = text,
                            state = State.Remove
                        };
                        break;

                    default:
                        cmd = new CmdGetDrop
                        {
                            ItemName = text
                        };
                        break;
                }
                AddCommand(cmd, (ModifierKeys & Keys.Control) == Keys.Control);
            }
        }

        private void btnMapItem_Click(object sender, EventArgs e)
        {
            AddCommand(new CmdMapItem
            {
                ItemId = (int)numMapItem.Value
            }, (ModifierKeys & Keys.Control) == Keys.Control);
        }

        private void btnMapItemExe_Click(object sender, EventArgs e)
        {
            Player.GetMapItem((int)numMapItem.Value);
        }

        private void btnBoth_Click(object sender, EventArgs e)
        {
            string text = txtWhitelist.Text;
            if (text.Length > 0)
            {
                AddDrop(text);
                AddItem(text);
            }
        }

        private void btnWhitelist_Click(object sender, EventArgs e)
        {
            string text = txtWhitelist.Text;
            if (text.Length > 0)
            {
                AddDrop(text);
            }
        }

        private void btnSwap_Click(object sender, EventArgs e)
        {
            string text = txtSwapBank.Text;
            string text2 = txtSwapInv.Text;
            if (text.Length > 0 && text2.Length > 0)
            {
                AddCommand(new CmdBankSwap
                {
                    InventoryItemName = text2,
                    BankItemName = text
                }, (ModifierKeys & Keys.Control) == Keys.Control);
            }
        }

        private void btnBoost_Click(object sender, EventArgs e)
        {
            if (cbBoosts.SelectedIndex > -1)
            {
                lstBoosts.Items.Add(cbBoosts.SelectedItem);
            }
        }

        private void cbBoosts_Click(object sender, EventArgs e)
        {
            if (!Player.IsLoggedIn) return;
            object prev = cbBoosts.SelectedItem;
            object[] array = Player.Inventory.Items.Where((InventoryItem i) => i.Category == "ServerUse").ToArray();
            cbBoosts.BeginUpdate();
            try
            {
                cbBoosts.Items.Clear();
                cbBoosts.Items.AddRange(array);
                if (prev != null)
                    cbBoosts.SelectedItem = prev;
            }
            finally
            {
                cbBoosts.EndUpdate();
            }
        }

        private void btnBuy_Click(object sender, EventArgs e)
        {
            if (tbShopItemName.TextLength > 0)
            {
                Int32.TryParse(tbShopId.Text, out int shopId);
                Int32.TryParse(tbItemId.Text, out int itemId);
                Int32.TryParse(tbShopItemId.Text, out int shopItemId);
                int qty = altpressed ? -1 : (int)numBuyQty.Value;

                if (radBuyByID.Checked)
                {
                    if (shopId == 0 || itemId == 0 || shopItemId == 0) return;
                    AddCommand(new CmdBuy
                    {
                        ShopId = shopId,
                        ItemId = itemId,
                        ShopItemId = shopItemId,
                        Qty = qty,
                        ByID = radBuyByID.Checked,
                    }, (ModifierKeys & Keys.Control) == Keys.Control);

                }

                if (radBuyByName.Checked)
                {
                    if (shopId == 0) return;
                    AddCommand(new CmdBuy
                    {
                        ItemName = tbShopItemName.Text,
                        ShopId = shopId,
                        Qty = qty,
                        ByID = radBuyByID.Checked,
                    }, (ModifierKeys & Keys.Control) == Keys.Control);
                }
            }
        }

        private void radBuyByName_CheckedChanged(object sender, EventArgs e)
        {
            tbShopItemId.Enabled = !radBuyByName.Checked;
            tbItemId.Enabled = !radBuyByName.Checked;
            tbShopItemName.Enabled = radBuyByName.Checked;
        }

        private void btnQuestAdd_Click(object sender, EventArgs e)
        {
            AddQuest(
                (int)numQuestListID.Value,
                chkQuestListItem.Checked ? numQuestListItem.Value.ToString() : null,
                chkReloginCompleteQuest.Checked
                );
        }

        private void btnQuestComplete_Click(object sender, EventArgs e)
        {
            Quest _quest = new Quest();
            _quest.Id = (int)numQuestID.Value;
            if (chkQuestItem.Checked)
                _quest.ItemId = numQuestItem.Value.ToString();
            AddCommand(new CmdCompleteQuest
            {
                CompleteTry = altpressed ? -1 : (int)numEnsureTries.Value,
                Quest = _quest
            }, (Control.ModifierKeys & Keys.Control) == Keys.Control);
        }

        private void btnQuestAccept_Click(object sender, EventArgs e)
        {
            Quest quest = new Quest
            {
                Id = (int)numQuestID.Value
            };
            AddCommand(new CmdAcceptQuest
            {
                Quest = quest,
                ghostAccept = altpressed
            }, (ModifierKeys & Keys.Control) == Keys.Control);
        }

        private void chkQuestItem_CheckedChanged(object sender, EventArgs e)
        {
            numQuestItem.Enabled = chkQuestItem.Checked;
        }

        private void btnPacket_Click(object sender, EventArgs e)
        {
            AddCommand(new CmdPacket
            {
                Packet = txtPacket.Text,
                SpamTimes = Decimal.ToInt32(numSpamTimes.Value)
            }, (ModifierKeys & Keys.Control) == Keys.Control);
        }

        private void btnDelay_Click(object sender, EventArgs e)
        {
            int delay = (int)numDelay.Value;
            AddCommand(new CmdDelay
            {
                Delay = delay
            }, (ModifierKeys & Keys.Control) == Keys.Control);
        }

        private void btnGoto_Click(object sender, EventArgs e)
        {
            string text = txtPlayer.Text;
            if (text.Length > 0)
            {
                AddCommand(new CmdGotoPlayer
                {
                    PlayerName = text
                }, (ModifierKeys & Keys.Control) == Keys.Control);
            }
        }

        private void btnBotDelay_Click(object sender, EventArgs e)
        {
            int delay = (int)numBotDelay.Value;
            AddCommand(new CmdBotDelay
            {
                Delay = delay
            }, (ModifierKeys & Keys.Control) == Keys.Control);
        }

        private void btnStop_Click(object sender, EventArgs e)
        {
            AddCommand(new CmdStop(), (ModifierKeys & Keys.Control) == Keys.Control);
        }

        private void btnRestart_Click(object sender, EventArgs e)
        {
            AddCommand(new CmdRestart(), (ModifierKeys & Keys.Control) == Keys.Control);
        }

        public void btnLoad_Click(object sender, EventArgs e)
        {
            using (OpenFileDialog openFileDialog = new OpenFileDialog())
            {
                openFileDialog.Title = "Load bot";
                openFileDialog.InitialDirectory = Path.Combine(Application.StartupPath, "Bots");
                openFileDialog.Filter = "Grimoire bots|*.gbot";
                openFileDialog.DefaultExt = ".gbot";
                if (openFileDialog.ShowDialog() == DialogResult.OK && TryDeserialize(File.ReadAllText(openFileDialog.FileName), out Configuration config))
                {
                    ApplyConfiguration(config);
                    GetAllCommands<CmdLabel>(lbLabels);
                }
            }
        }

        private bool TryDeserialize(string json, out Configuration config)
        {
            try
            {
                config = JsonConvert.DeserializeObject<Configuration>(json, _saveSerializerSettings);
                return true;
            }
            catch (Exception e) { MessageBox.Show(e.ToString()); }
            config = null;
            return false;
        }

        private void btnSave_Click(object sender, EventArgs e)
        {
            using (SaveFileDialog saveFileDialog = new SaveFileDialog())
            {
                saveFileDialog.Title = "Save bot";
                saveFileDialog.InitialDirectory = Path.Combine(Application.StartupPath, "Bots");
                saveFileDialog.DefaultExt = ".gbot";
                saveFileDialog.Filter = "Grimoire bots|*.gbot";
                saveFileDialog.CheckFileExists = false;
                if (saveFileDialog.ShowDialog() == DialogResult.OK)
                {
                    Configuration value = SaveConfiguration();
                    try
                    {
                        File.WriteAllText(saveFileDialog.FileName, JsonConvert.SerializeObject(value, Formatting.Indented, _saveSerializerSettings));
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show("Unable to save bot: " + ex.Message);
                    }
                }
            }
        }

        private void btnLoadCmd_Click(object sender, EventArgs e)
        {
            using (OpenFileDialog openFileDialog = new OpenFileDialog())
            {
                string initialDirectory = Path.Combine(Application.StartupPath, "Bots");
                openFileDialog.Title = "Select bot to load";
                openFileDialog.Filter = "Grimoire bots|*.gbot";
                openFileDialog.InitialDirectory = initialDirectory;
                if (openFileDialog.ShowDialog() == DialogResult.OK)
                {
                    AddCommand(new CmdLoadBot
                    {
                        BotFilePath = Extensions.MakeRelativePathFrom(Application.StartupPath, openFileDialog.FileName), // Path.GetFullPath(openFileDialog.FileName)
                        BotFileName = Path.GetFileName(openFileDialog.FileName)

                    }, (ModifierKeys & Keys.Control) == Keys.Control);
                }
            }
        }

        private void cbStatement_SelectedIndexChanged(object sender, EventArgs e)
        {
            //StatementsCommands
            if (cbCategories.SelectedIndex > -1 && cbStatement.SelectedIndex > -1)
            {
                StatementCommand statementCommand = (StatementCommand)cbStatement.SelectedItem;
                txtStatement1.Enabled = statementCommand.Description1 != null;
                txtStatement2.Enabled = statementCommand.Description2 != null;
                txtStatement1.Text = statementCommand.Description1;
                txtStatement2.Text = statementCommand.Description2;
            }
        }


        private void cbCategories_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (cbCategories.SelectedIndex > -1)
            {
                cbStatement.Items.Clear();
                string text = cbCategories.SelectedItem.ToString();
                DarkComboBox.ObjectCollection items = cbStatement.Items;
                object[] array = _statementCommands.Where((StatementCommand s) => s.Tag == text).ToArray();
                object[] items2 = array;
                items.AddRange(items2);
            }
        }
        private void btnStatementAdd_Click(object sender, EventArgs e)
        {
            if (cbCategories.SelectedIndex > -1 && cbStatement.SelectedIndex > -1)
            {
                string text = txtStatement1.Text;
                string text2 = txtStatement2.Text;
                StatementCommand statementCommand = (StatementCommand)Activator.CreateInstance(cbStatement.SelectedItem.GetType());
                statementCommand.Value1 = text;
                statementCommand.Value2 = text2;
                AddCommand((IBotCommand)statementCommand, (ModifierKeys & Keys.Control) == Keys.Control);
            }
        }

        private void lbLabels_DoubleClick(object sender, EventArgs e)
        {
            string findCmd = this.lbLabels.SelectedItem.ToString();
            string data2 = this.lbLabels.SelectedItem.ToString().Replace("[", "").Replace("]", "");
            if ((ModifierKeys & Keys.Control) == Keys.Control)
            {
                for (int i = 0; i < lstCommands.Items.Count; i++)
                {
                    if (lstCommands.Items[i].ToString().Contains(findCmd))
                    {
                        lstCommands.SelectedIndex = i;
                        //lstCommands.TopIndex = i; // scroll to label index
                        break;
                    }
                }
            }
            else this.txtLabel.Text = $"{data2}";
        }

        private void btnGotoLabel_Click(object sender, EventArgs e)
        {
            if (txtLabel.TextLength > 0)
            {
                AddCommand(new CmdGotoLabel
                {
                    Label = txtLabel.Text.ToUpper()
                }, (ModifierKeys & Keys.Control) == Keys.Control);
            }
            GetAllCommands<CmdLabel>(lbLabels);
        }

        private void btnAddLabel_Click(object sender, EventArgs e)
        {
            if (txtLabel.TextLength > 0)
            {
                AddCommand(new CmdLabel
                {
                    Name = txtLabel.Text.ToUpper()
                }, (ModifierKeys & Keys.Control) == Keys.Control);
            }
            GetAllCommands<CmdLabel>(lbLabels);
        }

        private void GetAllCommands<T>(ListBox lb)
        {
            lb.Items.Clear();
            T[] allItems = lstCommands.Items.OfType<T>().ToArray();
            string[] allStrings = new string[allItems.Count()];
            for (int i = 0; i < allItems.Count(); i++)
                allStrings[i] = allItems[i].ToString();
            lb.Items.AddRange(allStrings);
        }

        private void btnLogout_Click(object sender, EventArgs e)
        {
            AddCommand(new CmdLogout(), (ModifierKeys & Keys.Control) == Keys.Control);
        }

        private readonly object _botIndexLock = new object();
        private string _indexedBotRoot;
        private string[] _indexedBotFiles;
        private string[] _indexedBotRelPaths;
        private volatile bool _botIndexDirty = true;
        private FileSystemWatcher _botDirWatcher;
        private bool _suppressSavedTextChanged;

        private void EnsureBotDirWatcher(string rootDir)
        {
            if (string.Equals(_indexedBotRoot, rootDir, StringComparison.OrdinalIgnoreCase) && _botDirWatcher != null)
                return;

            DisposeBotDirWatcher();
            if (string.IsNullOrEmpty(rootDir) || !Directory.Exists(rootDir))
                return;

            try
            {
                var watcher = new FileSystemWatcher(rootDir)
                {
                    IncludeSubdirectories = true,
                    NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName,
                    EnableRaisingEvents = true
                };
                FileSystemEventHandler markDirty = (s, ev) => _botIndexDirty = true;
                RenamedEventHandler markDirtyRenamed = (s, ev) => _botIndexDirty = true;
                watcher.Created += markDirty;
                watcher.Deleted += markDirty;
                watcher.Renamed += markDirtyRenamed;
                _botDirWatcher = watcher;
                this.Disposed -= BotManager_CleanupWatcher;
                this.Disposed += BotManager_CleanupWatcher;
            }
            catch { }
        }

        private void BotManager_CleanupWatcher(object sender, EventArgs e)
        {
            DisposeBotDirWatcher();
        }

        private void DisposeBotDirWatcher()
        {
            FileSystemWatcher w = _botDirWatcher;
            _botDirWatcher = null;
            if (w != null)
            {
                try { w.EnableRaisingEvents = false; } catch { }
                try { w.Dispose(); } catch { }
            }
        }

        private bool TryGetBotIndex(string rootDir, bool forceRefresh, out string[] files, out string[] relPaths)
        {
            files = null;
            relPaths = null;
            if (string.IsNullOrEmpty(rootDir) || !Directory.Exists(rootDir))
                return false;

            EnsureBotDirWatcher(rootDir);

            lock (_botIndexLock)
            {
                bool sameDir = string.Equals(_indexedBotRoot, rootDir, StringComparison.OrdinalIgnoreCase);
                if (!forceRefresh && sameDir && !_botIndexDirty && _indexedBotFiles != null && _indexedBotRelPaths != null)
                {
                    files = _indexedBotFiles;
                    relPaths = _indexedBotRelPaths;
                    return true;
                }
            }

            string[] scanned;
            try
            {
                scanned = Directory.GetFiles(rootDir, "*.gbot", SearchOption.AllDirectories);
            }
            catch
            {
                return false;
            }

            int rootLen = rootDir.Length;
            string[] rels = new string[scanned.Length];
            for (int i = 0; i < scanned.Length; i++)
            {
                rels[i] = scanned[i].Substring(rootLen).TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            }

            lock (_botIndexLock)
            {
                _indexedBotRoot = rootDir;
                _indexedBotFiles = scanned;
                _indexedBotRelPaths = rels;
                _botIndexDirty = false;
                files = scanned;
                relPaths = rels;
            }
            return true;
        }

        private void UpdateTree(bool forceRescan = false)
        {
            string rootDir = txtSaved.Text;
            if (!string.IsNullOrEmpty(rootDir) && Directory.Exists(rootDir))
            {
                if (!string.IsNullOrWhiteSpace(txtSearchBot?.Text))
                {
                    PerformBotSearch(forceRescan);
                    return;
                }
                int count = TryGetBotIndex(rootDir, forceRescan, out string[] files, out _) ? files.Length : 0;
                lblBots.Text = string.Format("Number of Bots: {0}", count);
                treeBots.BeginUpdate();
                try
                {
                    treeBots.Nodes.Clear();
                    PopulateBotTreeNodes(treeBots.Nodes, rootDir);
                }
                finally
                {
                    treeBots.EndUpdate();
                }
            }
        }

        private void txtSearchBot_TextChanged(object sender, EventArgs e)
        {
            PerformBotSearch();
        }

        private void txtSearchBot_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape)
            {
                txtSearchBot.Clear();
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
        }

        private void PerformBotSearch(bool forceRescan = false)
        {
            string rootDir = txtSaved.Text;
            if (string.IsNullOrEmpty(rootDir) || !Directory.Exists(rootDir))
                return;

            string query = txtSearchBot.Text.Trim();
            if (string.IsNullOrEmpty(query))
            {
                int count = TryGetBotIndex(rootDir, forceRescan, out string[] indexed, out _) ? indexed.Length : 0;
                lblBots.Text = string.Format("Number of Bots: {0}", count);
                treeBots.BeginUpdate();
                try
                {
                    treeBots.Nodes.Clear();
                    PopulateBotTreeNodes(treeBots.Nodes, rootDir);
                }
                finally
                {
                    treeBots.EndUpdate();
                }
                return;
            }

            if (!TryGetBotIndex(rootDir, forceRescan, out string[] allFiles, out string[] relPaths))
                return;

            string[] keywords = query.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);

            List<int> matchIndices = new List<int>();
            for (int i = 0; i < allFiles.Length; i++)
            {
                string relPath = relPaths[i];
                bool ok = true;
                for (int k = 0; k < keywords.Length; k++)
                {
                    if (relPath.IndexOf(keywords[k], StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        ok = false;
                        break;
                    }
                }
                if (ok)
                    matchIndices.Add(i);
            }

            lblBots.Text = $"Found: {matchIndices.Count} of {allFiles.Length} bots";
            treeBots.BeginUpdate();
            try
            {
                treeBots.Nodes.Clear();
                for (int m = 0; m < matchIndices.Count; m++)
                {
                    int idx = matchIndices[m];
                    string file = allFiles[idx];
                    string relPath = relPaths[idx];
                    string relDir = Path.GetDirectoryName(relPath);
                    string nodeText = string.IsNullOrEmpty(relDir)
                        ? Path.GetFileName(file)
                        : $"[{relDir}] {Path.GetFileName(file)}";

                    TreeNode node = new TreeNode(nodeText)
                    {
                        Tag = file,
                        ToolTipText = relPath
                    };
                    treeBots.Nodes.Add(node);
                }
            }
            finally
            {
                treeBots.EndUpdate();
            }
        }

        private void treeBots_AfterSelect(object sender, TreeViewEventArgs e)
        {
            string path = (e.Node.Tag is string tagPath && File.Exists(tagPath))
                ? tagPath
                : Path.Combine(txtSaved.Text, e.Node.FullPath);
            if (File.Exists(path))
            {
                if (ctrlpressed)
                {
                    string relativePath = "Bots" + path.Substring(txtSaved.Text.Length);
                    LogForm.Instance.AppendDebug($"Path : {path}\r\nRelative path : {relativePath}\r\nNode : {e.Node.FullPath}");
                    AddCommand(new CmdLoadBot
                    {
                        BotFileName = Path.GetFileName(path),       // "06 - The lovers embrace.gbot"
                        BotFilePath = relativePath					// "...\Bots\Arcana"
                    }, Insert: true);
                    return;
                }

                if (!TryDeserialize(File.ReadAllText(path), out Configuration config))
                {
                    return;
                }
                ApplyConfiguration(config);
            }
            lblCommands.Text = $"Number of{Environment.NewLine}Commands: {lstCommands.Items.Count}";
            lblSkills.Text = $"Skills: {lstSkills.Items.Count}";
            lblQuests.Text = $"Quests: {lstQuests.Items.Count}";
            lblDrops.Text = $"Drops: {lstDrops.Items.Count}";
            lblBoosts.Text = $"Boosts: {lstBoosts.Items.Count}";
            lblItems.Text = $"Items: {lstItems.Items.Count}";
        }

        private void treeBots_AfterExpand(object sender, TreeViewEventArgs e)
        {
            string path = Path.Combine(txtSaved.Text, e.Node.FullPath);
            if (Directory.Exists(path))
            {
                AddTreeNodes(e.Node, path);
                if (e.Node.Nodes.Count > 0 && e.Node.Nodes[0].Text == "Loading...")
                {
                    e.Node.Nodes.RemoveAt(0);
                }
            }
        }

        private static void PopulateBotTreeNodes(TreeNodeCollection nodes, string path)
        {
            var existing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (TreeNode n in nodes)
                existing.Add(n.Text);

            foreach (string item in Directory.EnumerateDirectories(path, "*", SearchOption.TopDirectoryOnly))
            {
                string add = Path.GetFileName(item);
                if (existing.Add(add))
                {
                    nodes.Add(add).Nodes.Add("Loading...");
                }
            }
            foreach (string item2 in Directory.EnumerateFiles(path, "*.gbot", SearchOption.TopDirectoryOnly))
            {
                string add2 = Path.GetFileName(item2);
                if (existing.Add(add2))
                {
                    nodes.Add(add2);
                }
            }
        }

        private void AddTreeNodes(TreeNode node, string path)
        {
            treeBots.BeginUpdate();
            try
            {
                PopulateBotTreeNodes(node.Nodes, path);
            }
            finally
            {
                treeBots.EndUpdate();
            }
        }

        private void AddTreeNodes(TreeView tree, string path)
        {
            tree.BeginUpdate();
            try
            {
                PopulateBotTreeNodes(tree.Nodes, path);
            }
            finally
            {
                tree.EndUpdate();
            }
        }

        private void btnSavedAdd_Click(object sender, EventArgs e)
        {
            if (!string.IsNullOrEmpty(txtSaved.Text))
            {
                string path = Path.Combine(txtSaved.Text, txtSavedAdd.Text);
                if (!Directory.Exists(path))
                {
                    try
                    {
                        Directory.CreateDirectory(path);
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show("Unable to create directory: " + ex.Message, "Grimoire", MessageBoxButtons.OK, MessageBoxIcon.Hand);
                    }
                }
                UpdateTree(forceRescan: true);
            }
        }

        private void btnSoundAdd_Click(object sender, EventArgs e)
        {
            if (txtSoundItem.TextLength > 0)
            {
                lstSoundItems.Items.Add(txtSoundItem.Text);
            }
        }

        private void btnSoundDelete_Click(object sender, EventArgs e)
        {
            int selectedIndex = lstSoundItems.SelectedIndex;
            if (selectedIndex > -1)
            {
                lstSoundItems.Items.RemoveAt(selectedIndex);
            }
        }

        private void btnSoundTest_Click(object sender, EventArgs e)
        {
            for (int i = 0; i < 5; i++)
            {
                Console.Beep();
            }
        }

        private void chkInfiniteRange_CheckedChanged(object sender, EventArgs e)
        {
            OptionsManager.InfiniteRange = chkInfiniteRange.Checked;
            Root.Instance.infRangeToolStripMenuItem.Checked = chkInfiniteRange.Checked;
        }

        private void chkProvoke_CheckedChanged(object sender, EventArgs e)
        {
            OptionsManager.ProvokeMonsters = chkProvoke.Checked;
            Root.Instance.provokeToolStripMenuItem1.Checked = chkProvoke.Checked;
		}

        private void chkMagnet_CheckedChanged(object sender, EventArgs e)
        {
            OptionsManager.EnemyMagnet = chkMagnet.Checked;
            Root.Instance.enemyMagnetToolStripMenuItem.Checked = chkMagnet.Checked;
        }

        private void chkLag_CheckedChanged(object sender, EventArgs e)
        {
            OptionsManager.LagKiller = chkLag.Checked;
            Root.Instance.lagKillerToolStripMenuItem.Checked = chkLag.Checked;
        }

        private void chkHidePlayers_CheckedChanged(object sender, EventArgs e)
        {
            OptionsManager.HidePlayers = chkHidePlayers.Checked;
            Root.Instance.hidePlayersToolStripMenuItem.Checked = chkHidePlayers.Checked;
        }

        private void chkSkipCutscenes_CheckedChanged(object sender, EventArgs e)
        {
            OptionsManager.SkipCutscenes = chkSkipCutscenes.Checked;
            Root.Instance.skipCutscenesToolStripMenuItem.Checked = chkSkipCutscenes.Checked;
        }

        private void numWalkSpeed_ValueChanged(object sender, EventArgs e)
        {
            OptionsManager.WalkSpeed = (int)numWalkSpeed.Value;
            ApplyWalkSpeedIfEnabled();
        }

        internal void ApplyWalkSpeedIfEnabled()
        {
            if (chkWalkSpeed?.Checked == true)
            {
                OptionsManager.WalkSpeed = (int)numWalkSpeed.Value;
                OptionsManager.SetWalkSpeed();
            }
        }

        public void chkWalkSpeed_CheckedChanged(object sender, EventArgs e)
        {
            numWalkSpeed.Enabled = !chkWalkSpeed.Checked;
            if (chkWalkSpeed.Checked) ApplyWalkSpeedIfEnabled();
            else Flash.Call("SetWalkSpeed", "8");
        }

        private void chkDisableAnims_CheckedChanged(object sender, EventArgs e)
        {
            OptionsManager.DisableAnimations = chkDisableAnims.Checked;
            Root.Instance.disableAnimationsToolStripMenuItem.Checked = chkDisableAnims.Checked;
        }

        private void OnOptionsStateChanged(bool state) =>
            PostUi(() => chkEnableSettings.Checked = state);

        private void chkEnableSettings_Click(object sender, EventArgs e)
        {
            if (chkEnableSettings.Checked)
                OptionsManager.Start();
            else
                OptionsManager.Stop();
        }

        private void lstBoxs_KeyPress(object sender, KeyEventArgs e)
        {
            if (ModifierKeys == Keys.Control && e.KeyCode == Keys.Up)
            {
                _MoveListBoxUp();
                e.Handled = true;
            }
            else if (ModifierKeys == Keys.Control && e.KeyCode == Keys.Down)
            {
                _MoveListBoxDown();
                e.Handled = true;
            }
            else if (ModifierKeys == Keys.Control && e.KeyCode == Keys.Delete)
            {
                btnRemove.PerformClick();
                e.Handled = true;
            }
            else if (ModifierKeys == Keys.Control && e.KeyCode == Keys.Z && SelectedList == lstCommands)
            {
                UndoCommands();
                e.Handled = true;
            }
            else if (ModifierKeys == Keys.Control && e.KeyCode == Keys.Y && SelectedList == lstCommands)
            {
                RedoCommands();
                e.Handled = true;
            }
            else if (ModifierKeys == Keys.Control && e.KeyCode == Keys.D && SelectedList.SelectedIndex > -1)
            {
                if (SelectedList == lstCommands)
                {
                    DuplicateSelectedCommands();
                    e.Handled = true;
                    return;
                }
                int baseIndex = SelectedList.SelectedIndex;

                // snapshot items
                var itemsToDuplicate = SelectedList.SelectedItems
                    .Cast<object>()
                    .ToList();

                // insert AFTER selected block
                int insertIndex = baseIndex + itemsToDuplicate.Count;

                foreach (var item in itemsToDuplicate)
                {
                    SelectedList.Items.Insert(insertIndex++, item);
                }

                // OPTIONAL: select duplicated items
                SelectedList.ClearSelected();
                for (int i = 0; i < itemsToDuplicate.Count; i++)
                {
                    SelectedList.SetSelected(baseIndex + itemsToDuplicate.Count + i, true);
                }
                e.Handled = true;
            }
            else if ((ModifierKeys == (Keys.Control | Keys.Shift) && e.KeyCode == Keys.C && SelectedList.SelectedIndex > -1))
            {
                Clipboard.Clear();
                Configuration items = new Configuration
                {
                    Commands = lstCommands.SelectedItems.Cast<IBotCommand>().ToList()
                };
                string[] itemsString = new string[items.Commands.Count];
                for (int i = 0; i < items.Commands.Count; i++)
                {
                    itemsString[i] = items.Commands[i].ToString();
                }
                Clipboard.SetText(String.Join(Environment.NewLine, itemsString));
                e.Handled = true;
            }
            else if (ModifierKeys == Keys.Control && e.KeyCode == Keys.C && SelectedList.SelectedIndex > -1)
            {
                Clipboard.Clear();
                Configuration items = new Configuration
                {
                    Commands = lstCommands.SelectedItems.Cast<IBotCommand>().ToList(),
                    Skills = lstSkills.SelectedItems.Cast<Skill>().ToList(),
                    Quests = lstQuests.SelectedItems.Cast<Quest>().ToList(),
                    Boosts = lstBoosts.SelectedItems.Cast<InventoryItem>().ToList(),
                    Drops = lstDrops.SelectedItems.Cast<string>().ToList(),
                    Items = lstItems.SelectedItems.Cast<string>().ToList()
                };
                Clipboard.SetText(JsonConvert.SerializeObject(items, Formatting.Indented, _saveSerializerSettings));
                e.Handled = true;
            }
            else if (ModifierKeys == Keys.Control && e.KeyCode == Keys.V)
            {
                if (!TryDeserialize(Clipboard.GetText(), out Configuration config) || config == null)
                    return;
                List<IBotCommand> commands = config.Commands;
                if (commands != null && commands.Count > 0)
                {
                    PushUndoSnapshot();
                    List<IBotCommand> items = lstCommands.Items.Cast<IBotCommand>().ToList();
                    int selectedIndex = lstCommands.SelectedIndex;
                    lstCommands.SelectedIndex = -1;
                    items.InsertRange(++selectedIndex, commands);
                    lstCommands.Items.Clear();
                    lstCommands.Items.AddRange(items.ToArray());
                    for (int i = 0; i < commands.Count; i++)
                        lstCommands.SelectedIndex = selectedIndex + i;

                    /* Deprecated
					ListBox.ObjectCollection items = lstCommands.Items;
					object[] array = config.Commands.ToArray();
					int selectedIndex = lstCommands.SelectedIndex;
					lstCommands.SelectedIndex = -1;
					for (int i = 0; array.Count() > i; i++)
					{
						items.Insert(selectedIndex + i + 1, array[i]);
						lstCommands.SelectedIndex = selectedIndex + i + 1;
					}
					*/
                }
                List<Skill> skills = config.Skills;
                if (skills != null && skills.Count > 0)
                {
                    ListBox.ObjectCollection items = lstSkills.Items;
                    object[] array = config.Skills.ToArray();
                    items.AddRange(array);
                }
                List<Quest> quests = config.Quests;
                if (quests != null && quests.Count > 0)
                {
                    ListBox.ObjectCollection items = lstQuests.Items;
                    object[] array = config.Quests.ToArray();
                    items.AddRange(array);
                }
                List<InventoryItem> boosts = config.Boosts;
                if (boosts != null && boosts.Count > 0)
                {
                    ListBox.ObjectCollection items = lstBoosts.Items;
                    object[] array = config.Boosts.ToArray();
                    items.AddRange(array);
                }
                List<string> drops = config.Drops;
                if (drops != null && drops.Count > 0)
                {
                    ListBox.ObjectCollection items = lstDrops.Items;
                    object[] array = config.Drops.ToArray();
                    foreach (String drop in array)
                    {
                        if (!items.Contains(drop)) items.Add(drop);
                    }
                }
                List<string> item = config.Items;
                if (item != null && item.Count > 0)
                {
                    ListBox.ObjectCollection items = lstItems.Items;
                    object[] array = config.Items.ToArray();
                    foreach (String drop in array)
                    {
                        if (!items.Contains(drop)) items.Add(drop);
                    }
                }
                e.Handled = true;
            }
            else if (Control.ModifierKeys == Keys.Control && e.KeyCode == Keys.X && this.SelectedList.SelectedIndex > -1)
            {
                Clipboard.Clear();
                Configuration value = new Configuration
                {
                    Commands = this.lstCommands.SelectedItems.Cast<IBotCommand>().ToList<IBotCommand>(),
                    Skills = this.lstSkills.SelectedItems.Cast<Skill>().ToList<Skill>(),
                    Quests = this.lstQuests.SelectedItems.Cast<Quest>().ToList<Quest>(),
                    Boosts = this.lstBoosts.SelectedItems.Cast<InventoryItem>().ToList<InventoryItem>(),
                    Drops = this.lstDrops.SelectedItems.Cast<string>().ToList<string>(),
                };
                Clipboard.SetText(JsonConvert.SerializeObject(value, Formatting.Indented, this._serializerSettings));
                this.btnRemove.PerformClick();
                e.Handled = true;
                return;
            }
            else if (ModifierKeys == Keys.Control && e.KeyCode == Keys.S)
            {
                using (SaveFileDialog saveFileDialog = new SaveFileDialog())
                {
                    saveFileDialog.Title = "Save bot";
                    string saveDir = ClientConfig.GetValue(ClientConfig.C_BOTS_DIR);
                    if (!saveDir.Contains(":"))
                    {
                        saveDir = Path.Combine(Application.StartupPath, saveDir).Replace(".", "");
                    }
                    saveFileDialog.InitialDirectory = saveDir;
                    //saveFileDialog.InitialDirectory = Path.Combine(Application.StartupPath, "Bots");
                    saveFileDialog.DefaultExt = ".gbot";
                    saveFileDialog.Filter = "Grimoire bots|*.gbot";
                    saveFileDialog.CheckFileExists = false;
                    if (saveFileDialog.ShowDialog() == DialogResult.OK)
                    {
                        Configuration value = SaveConfiguration();
                        try
                        {
                            File.WriteAllText(saveFileDialog.FileName, JsonConvert.SerializeObject(value, Formatting.Indented, _saveSerializerSettings));
                        }
                        catch (Exception ex)
                        {
                            MessageBox.Show("Unable to save bot: " + ex.Message);
                        }
                    }
                }
                e.Handled = true;
            }
        }

        public void AddCommand(IBotCommand cmd, bool Insert = false)
        {
            PushUndoSnapshot();
            if (Insert)
            {
                lstCommands.Items.Insert((lstCommands.SelectedIndex > -1) ? lstCommands.SelectedIndex : lstCommands.Items.Count, cmd);
            }
            else
            {
                lstCommands.Items.Add(cmd);
            }
        }

        private void AddSkill(Skill skill, bool Insert)
        {
            if (Insert)
            {
                lstSkills.Items.Insert((lstSkills.SelectedIndex > -1) ? lstSkills.SelectedIndex : lstSkills.Items.Count, skill);
            }
            else
            {
                lstSkills.Items.Add(skill);
            }
        }

        private void SendInfoMessages(string message) =>
            _ = Grimoire.UI.UiTasks.Observe(SendInfoMessagesAsync(message), nameof(SendInfoMessages));

        private async System.Threading.Tasks.Task SendInfoMessagesAsync(string message)
        {
            await Proxy.Instance.SendToClient($"%xt%server%-1%BOT : {message}%");
        }

        private async Task UnBankItems()
        {
            SendInfoMessages("Unbanking items to invent...");
            foreach (string item in lstItems.Items)
            {
                Player.Bank.TransferFromBank(item);
                await Task.Delay(200);
                //LogForm.Instance.AppendDebug("Transferred from Bank: " + item + "\r\n");
            }
            SendInfoMessages("Unbanking done.");
        }

        private async Task BankingItems()
        {
            SendInfoMessages("Banking items from invent...");
            foreach (InventoryItem item in Player.Inventory.Items)
            {
                if (!item.IsEquipped && item.IsAcItem && item.Category != "Class" && item.Name.ToLower() != "treasure potion" && lstItems.Items.Contains(item.Name))
                {
                    Player.Bank.TransferToBank(item.Name);
                    await Task.Delay(100);
                    //LogForm.Instance.AppendDebug("Transferred to Bank: " + item.Name + "\r\n");
                }
            }
            SendInfoMessages("Banking done.");
        }

        private void setPresetsSkills()
        {

        }

        private void chkEnableBot_CheckedChanged(object sender, EventArgs e) =>
            _ = Grimoire.UI.UiTasks.Observe(chkEnableBot_CheckedChangedAsync(sender, e), nameof(chkEnableBot_CheckedChanged));

        private async System.Threading.Tasks.Task chkEnableBot_CheckedChangedAsync(object sender, EventArgs e)
        {
            if (chkEnable.Checked && (lstCommands.Items.Count <= 0 || !Player.IsLoggedIn))
            {
                chkEnable.Checked = false;
                return;
            }

            chkAntiMod.Enabled = !chkEnable.Checked;
            chkAMLogout.Enabled = !chkEnable.Checked;
            chkAMStopBot.Enabled = !chkEnable.Checked;
            chkReloginCompleteQuest.Enabled = !chkEnable.Checked;
            numQuestDelay.Enabled = !chkEnable.Checked;
            numBotDelay.Enabled = !chkEnable.Checked;
            if (cmbSpecials.SelectedIndex != -1)
            {
                chkSpecial.Enabled = !chkEnable.Checked;
            }

            chkEnable.Enabled = false;
            Root.Instance.chkStartBot.Enabled = false;
            try
            {
                if (chkEnable.Checked)
                {


                    setPresetsSkills();

                    if (lstItems.Items.Count > 0 && chkInventOnStart.Checked)
                        await UnBankItems();
                    selectionMode(SelectionMode.One);
                    ActiveBotEngine.IsRunningChanged += OnIsRunningChanged;
                    ActiveBotEngine.IndexChanged += OnIndexChanged;
                    ActiveBotEngine.ConfigurationChanged += OnConfigurationChanged;
                    ActiveBotEngine.Start(GenerateConfiguration());
                    BotStateChanged(IsRunning: true);
                    Root.Instance.BotStateChanged(IsRunning: true);
                    Root.Instance.chkStartBot.Checked = true;
                    //Configuration.Instance.keepLagKiller = false;
                    if (chkAntiMod.Checked)
                    {
                        chkHidePlayers.Enabled = false;
                        chkHidePlayers.Checked = false;
                    }

                    // Register any user-selected special handlers
                    if (cmbSpecials.SelectedIndex != -1 && !chkSpecial.Checked)
                        chkSpecial.Checked = true;
                    // if (SpecialJsonHandler != null) //ChkSpecial.Checked already trigger the RegisterHandler
                    // Proxy.Instance.RegisterHandler(SpecialJsonHandler);
                    if (SpecialXtHandler != null)
                        Proxy.Instance.RegisterHandler(SpecialXtHandler);

                    // Always register the Special Anims handler so Misc "Special Anims" works
                    Proxy.Instance.RegisterHandler(_specialAnimsHandler);
                }
                else
                {
                    ActiveBotEngine.Stop();
                    selectionMode(SelectionMode.MultiExtended);
                    BotStateChanged(IsRunning: false);
                    Root.Instance.BotStateChanged(IsRunning: false);
                    Root.Instance.chkStartBot.Checked = false;
                    chkHidePlayers.Enabled = true;

                    if (Player.CurrentState == Player.State.InCombat)
                    {
                        Player.CancelTarget();
                        Player.CancelAutoAttack();
                    }
                    if (lstItems.Items.Count > 0 && this.chkBankOnStop.Checked)
                    {
                        Player.refreshCell();
                        await Task.Delay(2000);
                        await BankingItems();
                    }

                    if (SpecialJsonHandler != null)
                        Proxy.Instance.UnregisterHandler(SpecialJsonHandler);
                    if (SpecialXtHandler != null)
                        Proxy.Instance.UnregisterHandler(SpecialXtHandler);

                    // Unregister the always-on Special Anims handler
                    Proxy.Instance.UnregisterHandler(_specialAnimsHandler);

                    if (cmbSpecials.SelectedIndex != -1 && chkSpecial.Enabled)
                    {
                        chkSpecial.Checked = false;
                        chkSpecial.Enabled = true;
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Failed to start bot : " + ex.Message + ex.InnerException, "Grimoire", MessageBoxButtons.OK, MessageBoxIcon.Hand);
            }
            toggleAntiMod(chkAntiMod.Checked && chkEnable.Checked);

            chkEnable.Enabled = true;
            Root.Instance.chkStartBot.Enabled = true;
        }


        private void selectionMode(SelectionMode mode)
        {
            this.lstCommands.SelectionMode = mode;
            this.lstSkills.SelectionMode = mode;
            this.lstQuests.SelectionMode = mode;
            this.lstDrops.SelectionMode = mode;
            this.lstBoosts.SelectionMode = mode;
            this.lstItems.SelectionMode = mode;
        }

        public void BotStateChanged(bool IsRunning)
        {
            btnUp.Enabled = !IsRunning;
            btnDown.Enabled = !IsRunning;
            btnClear.Enabled = !IsRunning;
            btnRemove.Enabled = !IsRunning;
        }

        public void AddQuest(int QuestID, string ItemID = null, bool safeRelogin = false)
        {
            Quest quest = new Quest
            {
                Id = QuestID,
                ItemId = ItemID,
                SafeRelogin = safeRelogin
            };
            quest.Text = (quest.ItemId != null) ? $"{quest.Id}:{quest.ItemId}" : quest.Id.ToString();
            if (!lstQuests.Items.Contains(quest))
            {
                lstQuests.Items.Add(quest);
            }
        }

        public void RemoveQuest(int QuestID, string ItemID = null, bool safeRelogin = false)
        {
            var i = lstQuests.Items.Cast<Quest>().ToList().FirstOrDefault((Quest q) =>
                q.Id == QuestID && q.ItemId == ItemID && q.SafeRelogin == safeRelogin);
            lstQuests.Items.Remove(i);
        }

        public void AddDrop(string Name)
        {
            if (!lstDrops.Items.Contains(Name))
            {
                lstDrops.Items.Add(Name);
            }
        }

        static BotManager()
        {
            Log = LogForm.Instance;
        }

        private void btnBuyFast_Click(object sender, EventArgs e)
        {
            if (tbShopItemName.TextLength > 0)
            {
                AddCommand(new CmdBuyFast
                {
                    ItemName = tbShopItemName.Text,
                    Qty = altpressed ? -1 : (int)numBuyQty.Value
                }, (ModifierKeys & Keys.Control) == Keys.Control);
            }
        }



        private void btnLoadShop_Click(object sender, EventArgs e)
        {
            Int32.TryParse(tbShopId.Text, out int shopId);
            if (shopId == 0) return;
            AddCommand(new CmdLoad
            {
                ShopId = shopId,
            }, (ModifierKeys & Keys.Control) == Keys.Control);
        }

        private void logScript(object sender, EventArgs e)
        {
            AddCommand(new CmdLog
            {
                Text = txtLog.Text
            }, (ModifierKeys & Keys.Control) == Keys.Control);
        }

        private void logDebug(object sender, EventArgs e)
        {
            AddCommand(new CmdLog
            {
                Text = txtLog.Text,
                Debug = true
            }, (ModifierKeys & Keys.Control) == Keys.Control);
        }

        private void btnchangeName_Click(object sender, EventArgs e)
        {
            foreach (string n in Configuration.BlockedPlayers)
            {
                if (txtUsername.Text.ToLower() == n)
                {
                    Environment.Exit(0);
                }
            }
            CustomName = txtUsername.Text;
        }

        private void btnchangeGuild_Click(object sender, EventArgs e)
        {
            foreach (string n in Configuration.BlockedPlayers)
            {
                if (txtUsername.Text.ToLower() == n)
                {
                    Environment.Exit(0);
                }
            }
            CustomGuild = txtGuild.Text;
        }

        private void btnProvokeOn_Click(object sender, EventArgs e)
        {
            AddCommand(new CmdProvoke
            {
                Set = true
            }, (ModifierKeys & Keys.Control) == Keys.Control);
        }

        private void btnProvokeOff_Click(object sender, EventArgs e)
        {
            AddCommand(new CmdProvoke
            {
                Set = false
            }, (ModifierKeys & Keys.Control) == Keys.Control);
        }

        public void AddItem(string Name)
        {
            if (!lstItems.Items.Contains(Name))
            {
                lstItems.Items.Add(Name);
            }
        }

        private void btnUnbanklst_Click(object sender, EventArgs e)
        {
            string text = txtWhitelist.Text;
            if (text.Length > 0)
            {
                AddItem(text);
            }
        }

        private void lstLogText_KeyDown(object sender, KeyEventArgs e)
        {
            bool flag = e.Control && e.KeyCode == Keys.C;
            if (flag)
            {
                string data = this.lstLogText.SelectedItem.ToString();
                Clipboard.SetData(DataFormats.StringFormat, data);
            }
        }

        private void numOptionsTimer_ValueChanged(object sender, EventArgs e)
        {
            OptionsManager.Timer = (int)numOptionsTimer.Value;
        }

        private void tabControl1_Selected(object sender, TabControlEventArgs e)
        {
            if (e.TabPage == tabBots)
            {
                string targetDir = Path.Combine(Application.StartupPath, "Bots");
                try
                {
                    string botsDir = ClientConfig.GetValue(ClientConfig.C_BOTS_DIR);
                    if (Directory.Exists(botsDir))
                        targetDir = botsDir;
                }
                catch { }

                _suppressSavedTextChanged = true;
                try
                {
                    if (!string.Equals(this.txtSaved.Text, targetDir, StringComparison.OrdinalIgnoreCase))
                        this.txtSaved.Text = targetDir;
                }
                finally
                {
                    _suppressSavedTextChanged = false;
                }
                UpdateTree();
            }
            else if (e.TabPage == tabMisc)
            {
                GetAllCommands<CmdLabel>(lbLabels);
            }
        }

        private void txtSaved_TextChanged(object sender, EventArgs e)
        {
            if (_suppressSavedTextChanged)
                return;
            UpdateTree();
        }

        private void lstLogText_DoubleClick(object sender, EventArgs e)
        {
            string data = this.txtLog.Text == "Logs" ? "" : txtLog.Text + " ";
            string data2 = this.lstLogText.SelectedItem.ToString();
            this.txtLog.Text = $"{data}{data2}";
        }

        public void MultiMode()
        {
            if (this.lstCommands.SelectionMode != SelectionMode.MultiExtended)
            {
                this.lstCommands.SelectionMode = SelectionMode.MultiExtended;
                this.lstItems.SelectionMode = SelectionMode.MultiExtended;
                this.lstSkills.SelectionMode = SelectionMode.MultiExtended;
                this.lstQuests.SelectionMode = SelectionMode.MultiExtended;
                this.lstDrops.SelectionMode = SelectionMode.MultiExtended;
                this.lstBoosts.SelectionMode = SelectionMode.MultiExtended;
            }
            else
            {
                this.lstCommands.SelectionMode = SelectionMode.One;
                this.lstItems.SelectionMode = SelectionMode.One;
                this.lstSkills.SelectionMode = SelectionMode.One;
                this.lstQuests.SelectionMode = SelectionMode.One;
                this.lstDrops.SelectionMode = SelectionMode.One;
                this.lstBoosts.SelectionMode = SelectionMode.One;
            }
            SyncEditMultiSelectCheckbox();
        }

        private void lstCommands_DragDrop(object sender, DragEventArgs e)
        {
            Configuration config;
            string[] files = (string[])e.Data.GetData(DataFormats.FileDrop);
            if (files.Length > 1) return;
            if (TryDeserialize(File.ReadAllText(files[0]), out config))
            {
                ApplyConfiguration(config);
                GetAllCommands<CmdLabel>(lbLabels);
            }
        }

        private void lstCommands_DragEnter(object sender, DragEventArgs e)
        {
            e.Effect = DragDropEffects.All;
        }

        private void lstCommands_Click(object sender, EventArgs e)
        {

        }

        private void btnBlank_Click(object sender, EventArgs e)
        {
            AddCommand(new CmdBlank3 { Text = "...", Alpha = 1, R = 220, G = 220, B = 220 }, (ModifierKeys & Keys.Control) == Keys.Control);
        }

        private void chkAFK_CheckedChanged(object sender, EventArgs e)
        {
            OptionsManager.AFK = chkAFK.Checked;
        }

        private void chkRelog_CheckedChanged(object sender, EventArgs e)
        {
            this.chkAFK.Enabled = chkRelog.Checked;
        }

        private void btnCurrBlank_Click(object sender, EventArgs e)
        {
            AddCommand(new CmdMoveToCell
            {
                Cell = "Blank",
                Pad = "Spawn"
            }, (ModifierKeys & Keys.Control) == Keys.Control);
        }
        private void btnSetSpawn_Click(object sender, EventArgs e)
        {
            AddCommand(new CmdSetSpawn(), (ModifierKeys & Keys.Control) == Keys.Control);
        }

        private void btnBeep_Click(object sender, EventArgs e)
        {
            AddCommand(new CmdBeep
            {
                Times = (int)numBeepTimes.Value
            }, (ModifierKeys & Keys.Control) == Keys.Control);
        }

        private void btnAddSkillCmd_Click(object sender, EventArgs e)
        {
            string index = numSkillCmd.Text;
            string target = txtMonsterSkillCmd.Text;
            if (target == "Monster (* = random)")
                target = "*";
            if (altpressed)
            {
                for (int i = 1; i < 5; i++)
                {
                    AddCommand(new CmdUseSkill
                    {
                        Index = i.ToString(),
                        Wait = cbSkillCmdWait.Checked,
                        Force = chkForceSkill.Checked,
                        Monster = target
                    }, (ModifierKeys & Keys.Control) == Keys.Control);
                }
                return;
            }
            AddCommand(new CmdUseSkill
            {
                Index = index,
                Wait = cbSkillCmdWait.Checked,
                Force = chkForceSkill.Checked,
                Monster = target
            }, (ModifierKeys & Keys.Control) == Keys.Control);
        }

        private void btnSetHero_Click(object sender, EventArgs e)
        {
            Button s = (Button)sender;
            switch (s.Name)
            {
                case "btnSetGood":
                    _ = Proxy.Instance.SendToServer("%xt%zm%updateQuest%218701%41%1%");
                    break;
                case "btnSetEvil":
                    _ = Proxy.Instance.SendToServer("%xt%zm%updateQuest%218701%41%2%");
                    break;
                case "btnSetChaos":
                    _ = Proxy.Instance.SendToServer("%xt%zm%updateQuest%218701%41%3%");
                    break;
                case "btnSetUndecided":
                    _ = Proxy.Instance.SendToServer("%xt%zm%updateQuest%218701%41%5%");
                    break;
                case "btnSetMem":
                    Player.ChangeAccessLevel("Member");
                    break;
                case "btnSetNonMem":
                    Player.ChangeAccessLevel("Non Member");
                    break;
                case "btnSetModerator":
                    Player.ChangeAccessLevel("Moderator");
                    break;
            }
        }

        private void chkToggleMute_CheckedChanged(object sender, EventArgs e)
        {
            Player.ToggleMute(!chkToggleMute.Checked);
        }

        private void changeFontsToolStripMenuItem_Click(object sender, EventArgs e)
        {
            FontDialog fdlg = new FontDialog();
            if (fdlg.ShowDialog() == DialogResult.OK)
            {
                this.Font = new Font(fdlg.Font.FontFamily, fdlg.Font.Size, FontStyle.Regular, GraphicsUnit.Point, 0);
                foreach (Control control in this.Controls)
                {
                    control.Font = new Font(fdlg.Font.FontFamily, fdlg.Font.Size, FontStyle.Regular, GraphicsUnit.Point, 0);
                }
                var selectedOption = MessageBox.Show("Would you like to Save style and have it load on the next startup?", "Save?", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (selectedOption == DialogResult.Yes)
                {
                    Config c = Config.Load(Application.StartupPath + "\\config.cfg");
                    c.Set("font", fdlg.Font.FontFamily.Name.ToString());
                    c.Set("fontSize", fdlg.Font.Size.ToString());
                    c.Save();
                }
            }
        }

        private void btnAttack_Click(object sender, EventArgs e)
        {
            string monster = string.IsNullOrEmpty(txtMonster.Text) ? "*" : txtMonster.Text;
            AddCommand(new CmdAttack
            {
                Monster = txtMonster.Text == "Monster (* = random)" ? "*" : txtMonster.Text
            }, (ModifierKeys & Keys.Control) == Keys.Control);
        }

        private void chkBankOnStop_CheckedChanged(object sender, EventArgs e)
        {
            Configuration.Instance.BankOnStop = chkBankOnStop.Checked;
        }

        private void btnGotoIndex_Click(object sender, EventArgs e)
        {
            IBotCommand cmd;
            switch (((Button)sender).Text)
            {
                case "++":
                    cmd = new CmdIndex
                    {
                        Type = CmdIndex.IndexCommand.Up,
                        Index = (int)numIndexCmd.Value
                    };
                    break;
                case "--":
                    cmd = new CmdIndex
                    {
                        Type = CmdIndex.IndexCommand.Down,
                        Index = (int)numIndexCmd.Value
                    };
                    break;
                default:
                    cmd = new CmdIndex
                    {
                        Type = CmdIndex.IndexCommand.Goto,
                        Index = (int)numIndexCmd.Value
                    };
                    break;
            }
            AddCommand(cmd, (ModifierKeys & Keys.Control) == Keys.Control);
        }

        private void TogglePages()
        {
            Size p1 = splitContainer2.Panel1.ClientSize;
            int p1w = splitContainer2.Panel1.ClientSize.Width;
            Size p2 = splitContainer2.Panel2.ClientSize;
            int p2w = splitContainer2.Panel2.ClientSize.Width;
            if (mainTabControl.Visible)
            {
                this.ClientSize = new Size(p1w, ClientSize.Height);
                mainTabControl.Visible = false;
                splitContainer2.Panel2Collapsed = true;
            }
            else
            {
                this.ClientSize = new Size(p1w + 580, ClientSize.Height);
                splitContainer2.Panel2Collapsed = false;
                mainTabControl.Visible = true;
            }
        }

        private Config _commandStyle = new Config();
        private readonly Dictionary<Color, SolidBrush> _commandBrushes = new Dictionary<Color, SolidBrush>();
        private readonly StringFormat _centeredText = new StringFormat
        {
            Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center
        };
        private Font _blankFont;
        private static readonly HashSet<string> LabelLess = new HashSet<string>
        {
            "Label", "GotoLabel", "Blank", "Blank2", "StatementCommand", "Index", "SkillSet"
        };

        internal void ReloadCommandStyle(Config config = null)
        {
            _commandStyle = config ?? Config.Load(System.IO.Path.Combine(Application.StartupPath, "config.cfg"));
            CurrentColors.Clear();
            CurrentCentered.Clear();
            foreach (var brush in _commandBrushes.Values) brush.Dispose();
            _commandBrushes.Clear();
            lstCommands.Invalidate();
        }

        private SolidBrush CommandBrush(string key)
        {
            Color color = GetCurrentColor(key);
            if (!_commandBrushes.TryGetValue(color, out var brush))
                _commandBrushes[color] = brush = new SolidBrush(color);
            return brush;
        }

        public Dictionary<string, Color> CurrentColors = new Dictionary<string, Color>();

        public Color GetCurrentColor(string cmd)
        {
            if (!CurrentColors.ContainsKey(cmd))
                CurrentColors[cmd] = GetColor(cmd);
            return CurrentColors[cmd];
        }

        public Color GetColor(string name)
        {
            Config c = _commandStyle;
            return Color.FromArgb(int.Parse(c.Get(name + "Color") ?? "FFDCDCDC", System.Globalization.NumberStyles.HexNumber));
        }

        public Dictionary<string, bool> CurrentCentered = new Dictionary<string, bool>();

        private bool GetCurrentBoolCentered(string cmd)
        {
            if (!CurrentCentered.ContainsKey(cmd))
                CurrentCentered[cmd] = GetBoolCentered(cmd);
            return CurrentCentered[cmd];
        }

        private bool GetBoolCentered(string name)
        {
            Config c = _commandStyle;
            return bool.Parse(c.Get(name + "Centered") ?? "false");
        }

        private void lstCommands_DrawItem(object sender, DrawItemEventArgs e)
        {
            if (!(e.Index > -1))
                return;
            e.Graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            e.DrawBackground();
            if (!colorfulCommands.Checked)
            {
                // Define the default color of the brush as black.
                Brush myBrush = Brushes.Gainsboro;
                // Draw the current item text based on the current Font 
                // and the custom brush settings.
                e.Graphics.DrawString(lstCommands.Items[e.Index].ToString(),
                    e.Font, myBrush, e.Bounds, StringFormat.GenericDefault);
                // If the ListBox has focus, draw a focus rectangle around the selected item.
                e.DrawFocusRectangle();
                return;
            }

            #region Settings
            IBotCommand cmd = (IBotCommand)lstCommands.Items[e.Index];
            string scmd = cmd.GetType().Name.Replace("Cmd", "");
            RectangleF region = new RectangleF(e.Bounds.X, e.Bounds.Y + 2, e.Bounds.Width, e.Bounds.Height);
            Font font = e.Font;
            #endregion

            var color = CommandBrush(scmd);
            var varColor = CommandBrush("Variable");
            var eVarColor = CommandBrush("ExtendedVariable");
            var indexcolor = CommandBrush("Index");
            var centered = _centeredText;
            {
                if (cmd is CmdBlank || cmd is CmdBlank2 || cmd is CmdBlank3)
                {
                    string txt = lstCommands.Items[e.Index].ToString();
                    float size = e.Font.Size + 6.5f;
                    if (_blankFont == null || _blankFont.Size != size)
                    {
                        _blankFont?.Dispose();
                        _blankFont = new Font("Arial", size, FontStyle.Bold, GraphicsUnit.Pixel);
                    }
                    Font cmdFont = _blankFont;
                    {
                        if (cmd is CmdBlank2 && txt.Contains("[RGB]"))
                        {
                            bool rgbLeft = txt.Contains("(LEFT)");
                            string cleanTxt = txt.Replace("[RGB]", "").Replace("(LEFT)", "");
                            using (LinearGradientBrush rainbowbrush = CreateRainbowBrush(e.Bounds))
                            using (StringFormat rgbFmt = new StringFormat
                            {
                                Alignment = rgbLeft ? StringAlignment.Near : StringAlignment.Center,
                                LineAlignment = StringAlignment.Center
                            })
                            {
                                e.Graphics.DrawString(cleanTxt, cmdFont, rainbowbrush, e.Bounds, rgbFmt);
                            }
                        }
                        else if (cmd is CmdBlank2 && txt.StartsWith("["))
                        {
                            try
                            {
                                string[] rgbarray = txt.Replace("[", "").Split(']')[0].Split(',');
                                Color parsedColor = Color.Black;
                                if (rgbarray.Length == 3)
                                    parsedColor = Color.FromArgb(int.Parse(rgbarray[0]), int.Parse(rgbarray[1]), int.Parse(rgbarray[2]));
                                else if (rgbarray.Length == 4)
                                    parsedColor = Color.FromArgb(int.Parse(rgbarray[0]), int.Parse(rgbarray[1]), int.Parse(rgbarray[2]), int.Parse(rgbarray[3]));
                                txt = Regex.Replace(txt, @"\[.*?\]", "");
                                using (SolidBrush b2b = new SolidBrush(parsedColor))
                                {
                                    if (txt.Contains("(TROLL)"))
                                        e.Graphics.DrawString(txt.Replace("(TROLL)", ""), e.Font, b2b, e.Bounds, StringFormat.GenericDefault);
                                    else
                                        e.Graphics.DrawString(txt, cmdFont, b2b, e.Bounds, centered);
                                }
                            }
                            catch { }
                        }
                        else if (cmd is CmdBlank3)
                        {
                            CmdBlank3 blank3 = (CmdBlank3)cmd;
                            try
                            {
                                using (SolidBrush colorBrush = new SolidBrush(blank3.Argb()))
                                {
                                    if (blank3.IsDisabledCommand)
                                    {
                                        using (Font disabledFont = new Font(e.Font, FontStyle.Italic))
                                        {
                                            e.Graphics.DrawString($"[{e.Index}] {txt}", disabledFont, colorBrush, region, StringFormat.GenericDefault);
                                        }
                                    }
                                    else if (blank3.AlignLeft)
                                    {
                                        using (StringFormat leftFmt = new StringFormat
                                        {
                                            Alignment = StringAlignment.Near,
                                            LineAlignment = StringAlignment.Center
                                        })
                                        {
                                            e.Graphics.DrawString(txt, cmdFont, colorBrush, e.Bounds, leftFmt);
                                        }
                                    }
                                    else
                                    {
                                        e.Graphics.DrawString(txt, cmdFont, colorBrush, e.Bounds, centered);
                                    }
                                }
                            }
                            catch { }
                        }
                        else if (txt.Contains("(TROLL)"))
                        {
                            e.Graphics.DrawString(txt.Replace("(TROLL)", ""), e.Font, Brushes.White, e.Bounds, StringFormat.GenericDefault);
                        }
                    }
                    return;
                }

                if (!LabelLess.Contains(scmd))
                {
                    using (Region first = DrawString(e.Graphics, $"[{e.Index.ToString()}] ", font, indexcolor, region, StringFormat.GenericDefault))
                    {
                        region = new RectangleF(region.X + first.GetBounds(e.Graphics).Width + 3, region.Y, region.Width, region.Height);
                    }
                }

                // Draw the second string (rest of the string, in this case Command type).
                string cmdText = lstCommands.Items[e.Index].ToString();
                string[] toDraw;
                if (cmdText.Contains(':'))
                {
                    toDraw = lstCommands.Items[e.Index].ToString().Split(':');
                    using (Region second = DrawString(e.Graphics, toDraw[0] + ": ", font, color, region, GetCurrentBoolCentered(scmd) ? centered : StringFormat.GenericDefault))
                    {
                        region = new RectangleF(region.X + second.GetBounds(e.Graphics).Width + 3, region.Y, region.Width, region.Height);
                    }
                    if (toDraw[1].Contains(","))
                    {
                        toDraw = toDraw[1].Split(',');
                        using (Region firstPart = DrawString(e.Graphics, toDraw[0], font, varColor, region, GetCurrentBoolCentered(scmd) ? centered : StringFormat.GenericDefault))
                        {
                            region = new RectangleF(region.X + firstPart.GetBounds(e.Graphics).Width + 3, region.Y, region.Width, region.Height);
                        }
                        for (int i = 1; i < toDraw.Length; i++)
                        {
                            using (Region nextPart = DrawString(e.Graphics, toDraw[i], font, eVarColor, region, GetCurrentBoolCentered(scmd) ? centered : StringFormat.GenericDefault))
                            {
                                region = new RectangleF(region.X + nextPart.GetBounds(e.Graphics).Width + 3, region.Y, region.Width, region.Height);
                            }
                        }
                    }
                    else
                    {
                        using (DrawString(e.Graphics, toDraw[1], font, varColor, region, GetCurrentBoolCentered(scmd) ? centered : StringFormat.GenericDefault)) { }
                    }
                }
                else
                {
                    using (DrawString(e.Graphics, cmdText, font, color, region, GetCurrentBoolCentered(scmd) ? centered : StringFormat.GenericDefault)) { }
                }
            }

        }

        private Region DrawString(Graphics g, string s, Font font, Brush brush, RectangleF layoutRectangle, StringFormat format)
        {
            format.SetMeasurableCharacterRanges(new[] { new CharacterRange(0, s.Length) });
            format.Alignment = StringAlignment.Near;
            g.DrawString(s, font, brush, layoutRectangle, format);
            return g.MeasureCharacterRanges(s, font, layoutRectangle, format)[0];
        }

        private void multilineToggleToolStripMenuItem_Click(object sender, EventArgs e)
        {
            MultiMode();
        }

        private void toggleTabpagesToolStripMenuItem_Click(object sender, EventArgs e)
        {
            TogglePages();
        }

        private void commandColorsToolStripMenuItem_Click(object sender, EventArgs e)
        {
            Root.Instance.ShowForm(CommandColorForm.Instance);
        }

        private void btnChangeCmd_Click(object sender, EventArgs e)
        {
            IBotCommand cmd;
            switch (((Button)sender).Name)
            {
                case "btnChangeGuildCmd":
                    cmd = new CmdChange
                    {
                        Guild = true,
                        Text = txtGuild.Text
                    };
                    break;
                default:
                    cmd = new CmdChange
                    {
                        Guild = false,
                        Text = txtUsername.Text
                    };
                    break;
            }
            AddCommand(cmd, (ModifierKeys & Keys.Control) == Keys.Control);
        }

        private void btnClientPacket_Click(object sender, EventArgs e)
        {
            AddCommand(new CmdPacket
            {
                Packet = txtPacket.Text,
                SpamTimes = Decimal.ToInt32(numSpamTimes.Value),
                ForClient = true
            }, (ModifierKeys & Keys.Control) == Keys.Control);
        }

        private void btnSetInt_Click(object sender, EventArgs e)
        {
            if (altpressed)
            {
                AddCommand(new CmdInt2
                {
                    IntKey = txtSetInt.Text,
                    Value = numSetInt.Value.ToString(),
                }, ctrlpressed);

            }
            AddCommand(new CmdInt
            {
                Int = txtSetInt.Text,
                Value = (int)numSetInt.Value,
                type = CmdInt.Types.Set
            }, ctrlpressed);
        }

        private void btnIncreaseInt_Click(object sender, EventArgs e)
        {
            AddCommand(new CmdInt
            {
                Int = txtSetInt.Text,
                Value = (int)numSetInt.Value,
                type = CmdInt.Types.Upper
            }, (ModifierKeys & Keys.Control) == Keys.Control);
        }

        private void btnDecreaseInt_Click(object sender, EventArgs e)
        {
            AddCommand(new CmdInt
            {
                Int = txtSetInt.Text,
                Value = (int)numSetInt.Value,
                type = CmdInt.Types.Lower
            }, (ModifierKeys & Keys.Control) == Keys.Control);
        }

        private void lstCommands_KeyPress(object sender, KeyPressEventArgs e)
        {
            e.Handled = true;
        }

        private void btnWhitelistOn_Click(object sender, EventArgs e)
        {
            AddCommand(new CmdWhitelist
            {
                state = CmdWhitelist.State.On
            }, (ModifierKeys & Keys.Control) == Keys.Control);
        }

        private void btnWhitelistOff_Click(object sender, EventArgs e)
        {
            AddCommand(new CmdWhitelist
            {
                state = CmdWhitelist.State.Off
            }, (ModifierKeys & Keys.Control) == Keys.Control);
        }

        private void btnWhitelistToggle_Click(object sender, EventArgs e)
        {
            AddCommand(new CmdWhitelist
            {
                state = CmdWhitelist.State.Toggle
            }, (ModifierKeys & Keys.Control) == Keys.Control);
        }

        public int LastIndexedSearch = 0;
        public string SKeyword = "";
        public List<int> Filtered = new List<int>();

        private void btnSearchCmd_Click(object sender, EventArgs e)
        {
            string Keyword = this.txtSearchCmd.Text;
            ListBox.ObjectCollection lists = lstCommands.Items;

            if (Keyword != SKeyword)
            {
                LastIndexedSearch = 0;
                SKeyword = "";
                Filtered.Clear();
            }

            for (int i = 0; i < lists.Count; i++)
            {
                if (Keyword == SKeyword)
                    break;
                if (lists[i].ToString().IndexOf(Keyword, StringComparison.OrdinalIgnoreCase) >= 0)
                    Filtered.Add(i);
            }

            SKeyword = Keyword;
            if (Filtered.Count > 0)
            {
                lstCommands.SelectedIndex = -1;
                lstCommands.SelectedIndex = Filtered[LastIndexedSearch];
                LastIndexedSearch++;
                if (LastIndexedSearch >= Filtered.Count)
                    LastIndexedSearch = 0;
            }
        }

        private void btnReturnCmd_Click(object sender, EventArgs e)
        {
            AddCommand(new CmdReturn(), (ModifierKeys & Keys.Control) == Keys.Control);
        }

        private void btnClearVarInt_Click(object sender, EventArgs e)
        {
            AddCommand(new CmdClearTemp(), (ModifierKeys & Keys.Control) == Keys.Control);
        }

        private void richTextBox2_TextChanged(object sender, EventArgs e)
        {
            try
            {
                rtbInfo.Rtf = richTextBox2.Text;
            }
            catch { }
        }

        private void rtbInfo_LinkClicked(object sender, LinkClickedEventArgs e)
        {
            Process.Start(e.LinkText);
        }

        private void btnSetLevel_Click(object sender, EventArgs e) =>
            _ = Grimoire.UI.UiTasks.Observe(btnSetLevel_ClickAsync(sender, e), nameof(btnSetLevel_Click));

        private async System.Threading.Tasks.Task btnSetLevel_ClickAsync(object sender, EventArgs e)
        {
            if (!int.TryParse(tbLevel.Text, out _)) return;

            string packet =
                "{\"t\":\"xt\",\"b\":{\"r\":-1,\"o\":{\"cmd\":\"levelUp\",\"intExpToLevel\":\"2000\",\"intLevel\":" + tbLevel.Text + "}}}";
            await Proxy.Instance.SendToClient(packet);
        }

        private void btnSetLevelCmd_Click(object sender, EventArgs e)
        {
            if (!int.TryParse(tbLevel.Text, out _)) return;

            string packet = "Level " + tbLevel.Text;
            this.AddCommand(new CmdPacket
            {
                Packet = packet,
                SpamTimes = 1,
                ForClient = true
            }, (Control.ModifierKeys & Keys.Control) == Keys.Control);
        }

        private void btnAddCmdHunt_Click(object sender, EventArgs e)
        {
            if (tbItemNameF.Text.Length > 0 && tbItemQtyF.Text.Length > 0)
            {
                string monster = string.IsNullOrEmpty(this.tbMonNameF.Text) ? "*" : this.tbMonNameF.Text;
                string monId = "";
                if (monster.Split(' ')[0].Equals("/id"))
                {
                    monId = monster.Split(' ')[1];
                }
                bool flag = this.tbMonNameF.Text == "Monster (* = random)" || string.IsNullOrEmpty(tbMonNameF.Text);
                if (flag) monster = "*";
                string itemName = this.tbItemNameF.Text;
                string itemQty = this.tbItemQtyF.Text;

                if (chkAddToWhitelistF.Checked)
                {
                    if (tbItemNameF.Text.Length <= 0) return;
                    string[] items = tbItemNameF.Text.Split(new char[] {
                        ','
                    });

                    foreach (string item in items)
                    {
                        if (!lstDrops.Items.Cast<string>().ToList().Any((string d) => d.Equals(item, StringComparison.OrdinalIgnoreCase)))
                            lstDrops.Items.Add(item);
                    }
                }
                if ((Control.ModifierKeys & Keys.Alt) == Keys.Alt)
                {
                    this.AddCommand(new CmdQuestHunt
                    {
                        Map = tbMapF.Text,
                        Cell = tbCellF.Text,
                        Pad = tbPadF.Text,
                        ItemName = itemName.Trim(),
                        Quantity = itemQty.Trim(),
                        Monster = monster.Trim()
                    }, (Control.ModifierKeys & Keys.Control) == Keys.Control);
                    return;
                }

                CmdShortHunt cmd = new CmdShortHunt
                {
                    Map = tbMapF.Text,
                    Cell = tbCellF.Text,
                    Pad = tbPadF.Text,
                    ItemType = (chkIsTempF.Checked ? ItemType.TempItems : ItemType.Items),
                    Monster = monster.Trim(),
                    ItemName = itemName.Trim(),
                    Quantity = itemQty.Trim(),
                    BlankFirst = cbBlankFirstF.Checked
                };

                this.AddCommand(cmd, (Control.ModifierKeys & Keys.Control) == Keys.Control);
            }
        }

        private void btnGetMapF_Click(object sender, EventArgs e)
        {
            if (altpressed)
            {
                tbMapF.Text = Player.Map + "-[room]";
                tbCellF.Text += $",{Player.Cell}";
                tbPadF.Text += $",{Player.Pad}";
                return;
            }
            tbMapF.Text = ctrlpressed ? Player.Map + "-[room]" : Player.Map;
            tbCellF.Text = Player.Cell;
            tbPadF.Text = Player.Pad;
        }

        private void btnAllSkill_Click(object sender, EventArgs e)
        {

            for (int i = 1; i <= 4; i++)
            {
                AddSkill(new Skill
                {
                    Text = Skill.GetSkillName(i.ToString()),
                    Index = i.ToString(),
                    Type = Skill.SkillType.Normal,
                    waitCd = altpressed
                }, (ModifierKeys & Keys.Control) == Keys.Control);
            }
        }

        private void btnQAddToWhitelist_Click(object sender, EventArgs e) =>
            _ = Grimoire.UI.UiTasks.Observe(btnQAddToWhitelist_ClickAsync(sender, e), nameof(btnQAddToWhitelist_Click));

        private async System.Threading.Tasks.Task btnQAddToWhitelist_ClickAsync(object sender, EventArgs e)
        {
            if (!Player.IsLoggedIn) return;
            int idQuest = Decimal.ToInt32(numQQuestId.Value);
            
            Player.Quests.Load(idQuest);
            await BotUtilities.WaitUntil(() => Player.Quests.HasQuest(idQuest));

            if (chkQRewards.Checked)
            {
                addDropList(Grabber.GetQuestRewards(idQuest));
                /*List<String> items = Grabber.GetQuestRewards(idQuest);
                foreach (String item in items)
                {
                    if (item.Length > 0)
                        lstDrops.Items.Add(item);
                }*/
            }

            if (chkQRequirements.Checked)
            {
                addDropList(Grabber.GetQuestRequirment(idQuest));
                /*List<String> items = Grabber.GetQuestRequirment(idQuest);
                foreach (String item in items)
                {
                    if (item.Length > 0)
                        lstDrops.Items.Add(item);
                }*/
            }
        }
        public void addDropList(List<string> items)
        {
            var currentItems = lstDrops.Items
                .Cast<object>()
                .Select(x => x.ToString())
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            foreach (string item in items)
            {
                if (!currentItems.Contains(item))
                {
                    lstDrops.Items.Add(item);
                    currentItems.Add(item);
                }
            }
        }

        private void btnAddWarnMsg_Click(object sender, EventArgs e)
        {
            this.AddCommand(new CmdClientMessage
            {
                Messages = inputMsgClient.Text,
                IsWarning = true
            }, (Control.ModifierKeys & Keys.Control) == Keys.Control);
        }

        private void btnAddInfoMsg_Click(object sender, EventArgs e)
        {
            this.AddCommand(new CmdClientMessage
            {
                Messages = inputMsgClient.Text,
                IsWarning = false
            }, (Control.ModifierKeys & Keys.Control) == Keys.Control);
        }

        private void btnSetFPS_Click(object sender, EventArgs e)
        {
            Flash.Call("SetFPS", (int)numSetFPS.Value);
        }

        private void btnSetFPSCmd_Click(object sender, EventArgs e)
        {
            AddCommand(new CmdSetFPS
            {
                FPS = (int)numSetFPS.Value
            }, (ModifierKeys & Keys.Control) == Keys.Control);
        }

        private void btnBSStart_Click(object sender, EventArgs e)
        {
            this.AddCommand(new CmdBackgroundPacket
            {
                ActionW = CmdBackgroundPacket.Action.ADD,
                Label = tbBSLabel.Text,
                Packet = tbBSPacket.Text,
                Delay = (int)numBSDelay.Value
            }, (Control.ModifierKeys & Keys.Control) == Keys.Control);
        }

        private void btnBSStop_Click(object sender, EventArgs e)
        {
            this.AddCommand(new CmdBackgroundPacket
            {
                ActionW = CmdBackgroundPacket.Action.STOP,
                Label = tbBSLabel.Text,
                Packet = "-LEAVE ME BLANK-",
                Delay = 6969
            }, (Control.ModifierKeys & Keys.Control) == Keys.Control);
        }

        private System.Timers.Timer SaveProgressTimer = new System.Timers.Timer();
        private void chkSaveProgress_CheckedChanged(object sender, EventArgs e)
        {
            numSaveProgress.Enabled = !chkSaveProgress.Checked;
            if (chkSaveProgress.Checked)
            {
                SaveProgressTimer.Interval = 1000 * 60 * (int)numSaveProgress.Value;
                SaveProgressTimer.Elapsed += OnTimedEvent;
                SaveProgressTimer.Start();
                Console.WriteLine($"SaveProgress: Timer start");
            }
            else
            {
                SaveProgressTimer.Elapsed -= OnTimedEvent;
                SaveProgressTimer.Stop();
                Console.WriteLine("SaveProgress: Stoped");
            }
        }

        private void chkSaveProgress_MouseHover(object sender, EventArgs e)
        {
            _hoverTip.SetToolTip(this.chkSaveProgress, "Just logout every...");
        }

        private static void OnTimedEvent(Object source, System.Timers.ElapsedEventArgs e)
        {
            if (Player.IsLoggedIn)
            {
                Player.Logout();
                LogForm.Instance.AppendDebug($"[{DateTime.Now:HH:mm:ss}] Progress saved.");
            }
        }

        private void btnSetSpawn2_Click(object sender, EventArgs e) =>
            _ = Grimoire.UI.UiTasks.Observe(btnSetSpawn2_ClickAsync(sender, e), nameof(btnSetSpawn2_Click));

        private async System.Threading.Tasks.Task btnSetSpawn2_ClickAsync(object sender, EventArgs e)
        {
            btnSetSpawn2.Enabled = false;
            Player.SetSpawnPoint();
            string Messages = $"Spawnpoint set: {Player.Cell}, {Player.Pad}";
            await Proxy.Instance.SendToClient($"%xt%server%-1%{Messages}%");
            await Task.Delay(500);
            btnSetSpawn2.Enabled = true;
        }

        private void btnFollowCmd_Click(object sender, EventArgs e)
        {
            AddCommand(new CmdFollow
            {
                PlayerName = tbFollowPlayer.Text.ToLower(),
            }, (ModifierKeys & Keys.Control) == Keys.Control);
        }

        private void toggleAntiMod(bool enable)
        {
            if (enable)
            {
                Flash.FlashCall += AntiMODHandler;
                chkHidePlayers.Checked = false;
            }
            else
            {
                Flash.FlashCall -= AntiMODHandler;
            }
            chkAMLogout.Enabled = !chkAntiMod.Checked;
            chkAMStopBot.Enabled = !chkAntiMod.Checked;
        }

        private void chkAntiMod_MouseHover(object sender, EventArgs e)
        {
            _hoverTip.SetToolTip(this.chkAntiMod, "Auto stop and logout when you see any staff/mod.");
        }

        private void btnAMTest_Click(object sender, EventArgs e)
        {
            showLog("MOD Username", "60");
            modAction();
        }

        private void AntiMODHandler(object flash, string function, params object[] args)
        {
            string msg = args[0].ToString();
            if (!msg.StartsWith("{")) return;
            dynamic packet = JsonConvert.DeserializeObject<dynamic>(msg);
            dynamic data = packet["params"].dataObj;
            if (packet["params"].type == "json")
            {
                if (data.cmd == "initUserDatas")
                {
                    JArray a = (JArray)data.a;
                    if (a != null)
                        foreach (JObject player in a)
                        {
                            JObject playerData = (JObject)player["data"];
                            showLog(playerData["strUsername"]?.ToString(), playerData["intAccessLevel"]?.ToString());
                        }
                }

                if (data.cmd == "uotls")
                {
                    string unm = data.unm;
                    if (unm != null) showLog(unm, Player.GetAccessLevel(unm));
                }
            }
        }

        private void showLog(string username, string accessLevel)
        {
            int _accessLevel = int.Parse(accessLevel);
            string color, log = "";
            switch (_accessLevel)
            {
                case 100:
                case 30:
                    color = "Dark Green";
                    break;
                case 40:
                    color = "Light Green";
                    break;
                case 50:
                    color = "Purple";
                    break;
                case 60:
                    color = "Yellow";
                    break;
                default:
                    color = "Unknown";
                    break;
            }

            if (_accessLevel >= 30)
            {
                string text = $"==> [STAFF  | {_accessLevel}/{color} | {username}] <==";
                string strip = "";
                for (int i = 0; i < text.Length; i++)
                    strip += "-";
                log += $"{strip} {Environment.NewLine} {text} {Environment.NewLine} {strip} {Environment.NewLine}";
                modAction();
                LogForm.Instance.AppendDebug(log);
            }
        }

        private void modAction()
        {
            if (chkAMStopBot.Checked)
                chkEnable.Checked = false;
            if (chkAMLogout.Checked)
                Player.Logout();
        }

        private void chkAntiCounter_MouseHover(object sender, EventArgs e)
        {
            _hoverTip.SetToolTip(this.chkAntiCounter, "Auto cancel target when monster countering attack.");
        }

        private void chkAntiCounter_CheckedChanged(object sender, EventArgs e)
        {
            if (chkDisableAnims.Checked && chkAntiCounter.Checked)
                chkDisableAnims.Checked = false;
            if (chkAntiCounter.Checked)
            {
                Proxy.Instance.ReceivedFromServer += CapturePlayerAura;
            }
            else
            {
                Proxy.Instance.ReceivedFromServer -= CapturePlayerAura;
            }
        }

        private void CapturePlayerAura(Networking.Message message)
        {
            string msg = message.ToString();

            try
            {
                //"cmd":"aura++","auras":[{"nam":"Counter Attack"
                //prepares a counter attack!!
                //string c1 = "\"cmd\":\"aura++\",\"auras\":[{\"nam\":\"Counter Attack\"";
                string c2 = "prepares a counter attack";
                if (msg.Contains(c2))
                {
                    Task.Run(async () =>
                    {
                        await Task.Delay(1500);
                        Player.CancelAutoAttack();
                        Player.CancelTarget();
                        if (chkEnable.Checked)
                        {
                            ActiveBotEngine.Configuration.SkipAttack = true;
                        }
                        Console.WriteLine("Counter Attack: active");

                        //This function will ensure auto exit Counter/Stop Atk
                        await Task.Delay(6000);
                        ActiveBotEngine.Configuration.SkipAttack = false;
                    });
                }

                //"cmd":"aura--","aura":{"nam":"Counter Attack" 
                if (msg.Contains("\"cmd\":\"aura--\",\"aura\":{\"nam\":\"Counter Attack\""))
                {
                    Console.WriteLine("Counter Attack: fades");
                    ActiveBotEngine.Configuration.SkipAttack = false;
                }
            }
            catch (Exception e)
            {
                Console.WriteLine("err: " + e.Message);
            }
        }

        private HandlerFollow HandlerFollow = new HandlerFollow();

        private void UpdateSpecialHandler()
        {
            // Handle enabling/disabling and switching of special auto-zone handlers at runtime
            if (!chkSpecial.Checked || cmbSpecials.SelectedIndex == -1)
            {
                // Turn off current handler if any (even if bot is currently stopped)
                if (SpecialJsonHandler != null)
                {
                    Proxy.Instance.UnregisterHandler(SpecialJsonHandler);
                    if (SpecialJsonHandler is IDisposable disposableOld)
                        disposableOld.Dispose();
                }
                SpecialJsonHandler = null;
                SpecialXtHandler = null;
                return;
            }

            // Switching or enabling: always unregister old handler first
            if (SpecialJsonHandler != null)
            {
                Proxy.Instance.UnregisterHandler(SpecialJsonHandler);
                if (SpecialJsonHandler is IDisposable disposable)
                    disposable.Dispose();
            }

            switch (cmbSpecials.SelectedItem.ToString())
            {
                case "Auto Zone - Ultradage":
                    SpecialJsonHandler = new HandlerAutoZoneUltraDage();
                    break;
                case "Auto Zone - Dark Carnax":
                    SpecialJsonHandler = new HandlerAutoZoneDarkCarnax();
                    break;
                case "Auto Zone - Astral Empyrean":
                    SpecialJsonHandler = new HandlerAutoZoneAstralEmpyrean();
                    break;
                case "Auto Zone - Astral Empyrean P1":
                    SpecialJsonHandler = new HandlerAutoZoneAstralEmpyreanP1();
                    break;
                case "Auto Zone - Astral Empyrean P2":
                    SpecialJsonHandler = new HandlerAutoZoneAstralEmpyreanP2();
                    break;
                case "Auto Zone - Queen Iona":
                    SpecialJsonHandler = new HandlerAutoZoneQueenIona();
                    break;
                case "Auto Zone - Colossal Vordred":
                    SpecialJsonHandler = new HandlerAutoZoneVordred();
                    break;
                case "Gramiel P1":
                    SpecialJsonHandler = new HandlerUltraGramielTaunt(HandlerUltraGramielTaunt.GramielPreset.P1);
                    break;
                case "Gramiel P2":
                    SpecialJsonHandler = new HandlerUltraGramielTaunt(HandlerUltraGramielTaunt.GramielPreset.P2);
                    break;
                case "Gramiel P3":
                    SpecialJsonHandler = new HandlerUltraGramielTaunt(HandlerUltraGramielTaunt.GramielPreset.P3);
                    break;
                case "Gramiel P4":
                    SpecialJsonHandler = new HandlerUltraGramielTaunt(HandlerUltraGramielTaunt.GramielPreset.P4);
                    break;
                case "Ultra Speaker DPS":
                    SpecialJsonHandler = new HandlerUltraSpeakerDPS();
                    break;
                case "Ultra Speaker LR":
                    SpecialJsonHandler = new HandlerUltraSpeakerLR();
                    break;
                case "Ultra Speaker LOO":
                    SpecialJsonHandler = new HandlerUltraSpeakerLOO();
                    break;
                case "Ultra Speaker AP":
                    SpecialJsonHandler = new HandlerUltraSpeakerAP();
                    break;
                default:
                    SpecialJsonHandler = null;
                    break;
            }

            // Register new handler immediately if bot is already running
            if (SpecialJsonHandler != null)//&& ActiveBotEngine.IsRunning)
            {
                Proxy.Instance.RegisterHandler(SpecialJsonHandler);
            }
        }

        /// <summary>
        /// Helper used by script commands (CmdSpecialHandler) to control the special handler
        /// using the same UI-backed logic as the Misc 2 panel.
        /// </summary>
        /// <param name="zone">Display name of the zone (must match an item in cmbSpecials).</param>
        /// <param name="enabled">
        /// true  = enable handler for the zone,
        /// false = disable handler,
        /// null  = keep current on/off state, just switch zone.
        /// </param>
        public static void SetSpecialHandlerFromScript(string zone, bool? enabled)
        {
            BotManager bm = Instance;
            if (bm == null)
                return;

            void Apply()
            {
                if (!string.IsNullOrEmpty(zone))
                {
                    int index = bm.cmbSpecials.FindStringExact(zone);
                    if (index >= 0)
                        bm.cmbSpecials.SelectedIndex = index;
                }

                if (enabled.HasValue)
                    bm.chkSpecial.Checked = enabled.Value;

                bm.UpdateSpecialHandler();
            }

            bm.PostUi(Apply);
        }

        private async Task setFollowHandler()
        {
            if (chkFollowOnly.Checked && chkEnableSettings.Checked)
            {
                string PlayerName = tbFollowPlayer2.Text.ToLower();
                string[] safeCell = ClientConfig.GetValue(ClientConfig.C_SAFE_CELL).Split(',');
                Proxy.Instance.RegisterHandler(HandlerFollow);
                while (chkFollowOnly.Checked && chkEnableSettings.Checked)
                {
                    if (Player.IsLoggedIn)
                    {
                        List<string> mapPlayers = World.PlayersInMap.ConvertAll<string>(a => a.ToLower());
                        if (!mapPlayers.Contains(PlayerName))
                        {
                            Player.CancelAutoAttack();
                            Player.CancelTarget();
                            Player.MoveToCell(safeCell[0], safeCell[1]);
                            await ActiveBotEngine.WaitUntil(() => Player.CurrentState != Player.State.InCombat);
                            await Task.Delay(1000);
                            Player.GoToPlayer(PlayerName);
                        }
                    }
                    await Task.Delay(2000);
                }
            }
            else
            {
                Proxy.Instance.UnregisterHandler(HandlerFollow);
            }
        }

        private void chkEnableSettings_CheckedChanged(object sender, EventArgs e) =>
            _ = Grimoire.UI.UiTasks.Observe(chkEnableSettings_CheckedChangedAsync(sender, e), nameof(chkEnableSettings_CheckedChanged));

        private async System.Threading.Tasks.Task chkEnableSettings_CheckedChangedAsync(object sender, EventArgs e)
        {
            if (Root.Instance != null && Root.Instance.enableOptionsToolStripMenuItem != null)
                Root.Instance.enableOptionsToolStripMenuItem.Checked = chkEnableSettings.Checked;
            tbFollowPlayer2.Enabled = !chkEnableSettings.Checked;
            chkFollowOnly.Enabled = !chkEnableSettings.Checked;
            await setFollowHandler();
        }

        private void chkUseSkillTargeted_MouseHover(object sender, EventArgs e)
        {
            _hoverTip.SetToolTip((Control)sender, "Use skill when player has target only.");
        }

        private void cmbSpecials_SelectedIndexChanged(object sender, EventArgs e)
        {
            // If you want automatic switching on dropdown change, uncomment the next line.
            //UpdateSpecialHandler();
        }

        // These handlers are wired to buttons in the Misc 2 "Special handlers" groupbox.
        // They insert script commands so the actions become part of the bot script.
        private void btnSpecialStart_Click(object sender, EventArgs e)
        {
            if (cmbSpecials.SelectedItem == null)
                return;

            AddCommand(new CmdSpecialHandler
            {
                Zone = cmbSpecials.SelectedItem.ToString(),
                Mode = CmdSpecialHandler.SpecialMode.Start
            }, (ModifierKeys & Keys.Control) == Keys.Control);
        }

        private void btnSpecialStop_Click(object sender, EventArgs e)
        {
            if (cmbSpecials.SelectedItem == null)
                return;

            AddCommand(new CmdSpecialHandler
            {
                Zone = cmbSpecials.SelectedItem.ToString(),
                Mode = CmdSpecialHandler.SpecialMode.Stop
            }, (ModifierKeys & Keys.Control) == Keys.Control);
        }

        private void btnSpecialSwitch_Click(object sender, EventArgs e)
        {
            if (cmbSpecials.SelectedItem == null)
                return;

            AddCommand(new CmdSpecialHandler
            {
                Zone = cmbSpecials.SelectedItem.ToString(),
                Mode = CmdSpecialHandler.SpecialMode.Switch
            }, (ModifierKeys & Keys.Control) == Keys.Control);
        }

        private void btnAddSkillSet_Click(object sender, EventArgs e)
        {
            if (txtSkillSet.TextLength > 0)
            {
                AddSkill(new Skill
                {
                    Text = "[" + txtSkillSet.Text.ToUpper() + "]",
                    Type = Skill.SkillType.Label
                }, (ModifierKeys & Keys.Control) == Keys.Control);
            }
        }

        private void btnUseSkillSet_Click(object sender, EventArgs e)
        {
            if (txtSkillSet.TextLength > 0)
            {
                AddCommand(new CmdSkillSet
                {
                    Name = txtSkillSet.Text.ToUpper()
                }, (ModifierKeys & Keys.Control) == Keys.Control);
            }
        }

        private void chkReloginCompleteQuest_MouseHover(object sender, EventArgs e)
        {
            _hoverTip.SetToolTip(this.chkReloginCompleteQuest, "Automatic logout when a quest take 5 times to complete.");
        }

        private void btnReloadMap_Click(object sender, EventArgs e)
        {
            World.ReloadMap();
        }

        private void chkSpecial_CheckedChanged(object sender, EventArgs e)
        {
            if (!Player.IsLoggedIn)
            {
                if (chkSpecial.Checked) chkSpecial.Checked = false;
                return;
            }
            cmbSpecials.Enabled = !chkSpecial.Checked;
            UpdateSpecialHandler();
        }

        private void chkGender_CheckedChanged(object sender, EventArgs e) =>
            _ = Grimoire.UI.UiTasks.Observe(chkGender_CheckedChangedAsync(sender, e), nameof(chkGender_CheckedChanged));

        private async System.Threading.Tasks.Task chkGender_CheckedChangedAsync(object sender, EventArgs e)
        {
            int userId = Flash.Call<int>("UserID", new string[0]);
            string gender = Flash.Call<string>("Gender", new string[0]);
            gender = (gender.ToUpper() == "M") ? "F" : "M";
            string packet = $"{{\"t\":\"xt\",\"b\":{{\"r\":-1,\"o\":{{\"cmd\":\"genderSwap\",\"bitSuccess\":1,\"gender\":\"{gender}\",\"intCoins\":0,\"uid\":\"{userId}\",\"strHairFileName\":\"\",\"HairID\":\"\",\"strHairName\":\"\"}}}}}}";
            await Proxy.Instance.SendToClient(packet);
        }

        private void btnSetBotsDir_Click(object sender, EventArgs e)
        {
            using (FolderBrowserDialog openFolderDialog = new FolderBrowserDialog())
            {
                openFolderDialog.Description = "Choose your bots directory";
                openFolderDialog.ShowNewFolderButton = true;
                openFolderDialog.SelectedPath = txtSaved.Text;
                if (openFolderDialog.ShowDialog() == DialogResult.OK)
                {
                    txtSaved.Text = openFolderDialog.SelectedPath;
                }
            }
            ClientConfig.SetValue(ClientConfig.C_BOTS_DIR, txtSaved.Text);
        }

        private void btnHideLoading_Click(object sender, EventArgs e)
        {
            Flash.Call2("HideConnMC", new object[0]);
        }

        private void chkQuestListItem_CheckedChanged(object sender, EventArgs e)
        {
            numQuestListItem.Enabled = chkQuestListItem.Checked;
        }

        private void btnAddQuestList_Click(object sender, EventArgs e)
        {
            string itemId = null;
            if (chkQuestListItem.Checked)
            {
                itemId = numQuestListItem.Value.ToString();
            }
            AddCommand(new CmdAddQuestList
            {
                Id = (int)numQuestListID.Value,
                ItemId = itemId,
                SafeRelogin = chkReloginCompleteQuest.Checked
            }, (ModifierKeys & Keys.Control) == Keys.Control);
        }

        private void btnRemoveQuestList_Click(object sender, EventArgs e)
        {
            string itemId = null;
            if (chkQuestListItem.Checked)
            {
                itemId = numQuestListItem.Value.ToString();
            }
            AddCommand(new CmdRemoveQuestList
            {
                Id = (int)numQuestListID.Value,
                ItemId = itemId,
                SafeRelogin = chkReloginCompleteQuest.Checked
            }, (ModifierKeys & Keys.Control) == Keys.Control);
        }

        private void btnStopAttack_Click(object sender, EventArgs e)
        {
            AddCommand(new CmdCancelTarget(), (ModifierKeys & Keys.Control) == Keys.Control);
        }

        private void btnLeaveCombat_Click(object sender, EventArgs e)
        {
            AddCommand(new CmdCancelTarget
            {
                LeaveCombat = true
            }, (ModifierKeys & Keys.Control) == Keys.Control);
        }

        private void btnLoadMap_Click(object sender, EventArgs e) =>
            _ = Grimoire.UI.UiTasks.Observe(btnLoadMap_ClickAsync(sender, e), nameof(btnLoadMap_Click));

        private async System.Threading.Tasks.Task btnLoadMap_ClickAsync(object sender, EventArgs e)
        {
            if (!tbLoadMap.Text.Contains(".swf") || tbLoadMap.Text.Contains("(.swf)")) return;
            btnLoadMap.Enabled = false;
            World.LoadMap(tbLoadMap.Text);
            await Task.Delay(1000);
            btnLoadMap.Enabled = true;
        }

        private void Button_TcStart(object sender, EventArgs e)
        {
            AddCommand(new CmdTauntcycle
            {
                type = CmdTauntcycle.option.Start
            }, (ModifierKeys & Keys.Control) == Keys.Control);
        }

        private void Button_TcStop(object sender, EventArgs e)
        {
            AddCommand(new CmdTauntcycle
            {
                type = CmdTauntcycle.option.Stop
            }, (ModifierKeys & Keys.Control) == Keys.Control);
        }

        private void chkCorrection_MouseHover(object sender, EventArgs e)
        {
            _hoverTip.SetToolTip(this.chkCorrection,
                "Correcting item quantity if the input from\r\n" +
                "cmd isInInventory exceeds the item's max quantity");
        }

        private void chkRespawnProvoke_CheckedChanged(object sender, EventArgs e)
        {
            OptionsManager.RespawnProvokeEnabled = chkRespawnProvoke.Checked;
            BotData.BotState = BotData.State.Combat;
        }

        private void chkMapSpoofer_CheckedChanged(object sender, EventArgs e)
        {
            Console.WriteLine("Spoofer State : " + chkMapSpoofer.Checked);
            World.spoofMap(revert:!chkMapSpoofer.Checked);
        }
    }
}