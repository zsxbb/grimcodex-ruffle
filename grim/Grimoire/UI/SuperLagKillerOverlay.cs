using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Grimoire.Game;
using Grimoire.Game.Data;
using Grimoire.Networking;
using Grimoire.Tools;

namespace Grimoire.UI
{
    public sealed class SuperLagKillerOverlay : Panel
    {
        public event EventHandler DisableRequested;

        private sealed class HudSnapshot
        {
            public bool IsLoggedIn;
            public string Username = "-";
            public string ClassName = "-";
            public string Map = "-";
            public string AreaName = "-";
            public string Cell = "-";
            public int Hp;
            public int HpMax;
            public int Mp;
            public int MpMax;
            public bool HasTarget;
            public string TargetName = "No Target";
            public int TargetHp;
            public int TargetHpMax;
        }

        private sealed class RoomPlayerItem : IEquatable<RoomPlayerItem>
        {
            public string Name;
            public bool IsSelf;

            public bool Equals(RoomPlayerItem other)
            {
                if (other == null) return false;
                return IsSelf == other.IsSelf && string.Equals(Name, other.Name, StringComparison.Ordinal);
            }
        }

        private enum ChatKind
        {
            Zone,
            Party,
            Guild,
            Whisper,
            Mod,
            System
        }

        private enum ChatSendChannel
        {
            Zone,
            Party,
            Guild,
            Whisper
        }

        private sealed class ChatEntry
        {
            public DateTime Time;
            public ChatKind Kind;
            public string Sender;
            public string Text;
            public bool IsSelf;
            public string Tag;
        }

        private sealed class TrackedItem : IEquatable<TrackedItem>
        {
            public int Id;
            public string Name;
            public int Quantity;
            public int MaxStack;
            public bool IsTemp;
            public bool IsEquipped;
            public string Category;

            public bool Equals(TrackedItem other)
            {
                if (other == null) return false;
                return Id == other.Id
                    && Quantity == other.Quantity
                    && MaxStack == other.MaxStack
                    && IsTemp == other.IsTemp
                    && IsEquipped == other.IsEquipped
                    && string.Equals(Name, other.Name, StringComparison.Ordinal);
            }
        }

        private sealed class ActiveQuestReqDto
        {
            public int ItemID { get; set; }
            public string sName { get; set; }
            public bool bTemp { get; set; }
            public int iQty { get; set; }
            public int owned { get; set; }
        }

        private sealed class ActiveQuestDto
        {
            public int QuestID { get; set; }
            public string sName { get; set; }
            public bool canComplete { get; set; }
            public List<ActiveQuestReqDto> RequiredItems { get; set; }
        }

        private sealed class QuestRowItem : IEquatable<QuestRowItem>
        {
            public bool IsHeader;
            public int QuestId;
            public string Title;
            public bool CanComplete;
            public bool IsTemp;
            public int Owned;
            public int Required;

            public bool Equals(QuestRowItem other)
            {
                if (other == null) return false;
                return IsHeader == other.IsHeader
                    && QuestId == other.QuestId
                    && CanComplete == other.CanComplete
                    && IsTemp == other.IsTemp
                    && Owned == other.Owned
                    && Required == other.Required
                    && string.Equals(Title, other.Title, StringComparison.Ordinal);
            }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.Style |= 0x02000000; // WS_CLIPCHILDREN: prevent parent repaints from flickering child lists
                return cp;
            }
        }

        private sealed class SmoothItemListBox : ListBox
        {
            public SmoothItemListBox()
            {
                DoubleBuffered = true;
            }
        }

        // 100% flicker-free offscreen double-buffered scrollable quest list (zero Win32 ListBox erase flash)
        private sealed class QuestListPanel : Control
        {
            private List<QuestRowItem> _rows = new List<QuestRowItem>();
            private int _scrollY;
            private int _rowHeight = 21;
            private bool _draggingThumb;
            private int _dragStartY;
            private int _dragStartScroll;
            private Rectangle _thumbRect;

            public Font NameFont { get; set; }
            public Font QtyFont { get; set; }
            public Font TagFont { get; set; }
            public Font EmptyFont { get; set; }
            public string EmptyText { get; set; } = "No active quests";

            public int RowHeight
            {
                get => _rowHeight;
                set
                {
                    int next = Math.Max(18, value);
                    if (_rowHeight != next)
                    {
                        _rowHeight = next;
                        ClampScroll();
                        Invalidate();
                    }
                }
            }

            public int ItemCount => _rows.Count;

            public QuestListPanel()
            {
                SetStyle(
                    ControlStyles.AllPaintingInWmPaint |
                    ControlStyles.UserPaint |
                    ControlStyles.OptimizedDoubleBuffer |
                    ControlStyles.ResizeRedraw,
                    true);
                UpdateStyles();
                TabStop = false;
            }

            public void SetRows(List<QuestRowItem> rows)
            {
                _rows = rows ?? new List<QuestRowItem>();
                ClampScroll();
                Invalidate();
            }

            public void SetEmptyText(string text)
            {
                if (!string.Equals(EmptyText, text, StringComparison.Ordinal))
                {
                    EmptyText = text;
                    if (_rows.Count == 0)
                        Invalidate();
                }
            }

            private int MaxScrollY
            {
                get
                {
                    int contentH = _rows.Count * _rowHeight;
                    return Math.Max(0, contentH - Math.Max(0, ClientSize.Height));
                }
            }

            private void ClampScroll()
            {
                int max = MaxScrollY;
                if (_scrollY < 0) _scrollY = 0;
                else if (_scrollY > max) _scrollY = max;
            }

            protected override void OnResize(EventArgs e)
            {
                base.OnResize(e);
                ClampScroll();
            }

            protected override void OnMouseWheel(MouseEventArgs e)
            {
                base.OnMouseWheel(e);
                int max = MaxScrollY;
                if (max <= 0) return;
                int delta = -(e.Delta / 120) * (_rowHeight * 2);
                int next = Math.Max(0, Math.Min(max, _scrollY + delta));
                if (next != _scrollY)
                {
                    _scrollY = next;
                    Invalidate();
                }
            }

            protected override void OnMouseDown(MouseEventArgs e)
            {
                base.OnMouseDown(e);
                if (e.Button == MouseButtons.Left && !_thumbRect.IsEmpty && _thumbRect.Contains(e.Location))
                {
                    _draggingThumb = true;
                    _dragStartY = e.Y;
                    _dragStartScroll = _scrollY;
                    Capture = true;
                }
            }

            protected override void OnMouseMove(MouseEventArgs e)
            {
                base.OnMouseMove(e);
                if (!_draggingThumb) return;
                int max = MaxScrollY;
                int trackH = Math.Max(1, ClientSize.Height - _thumbRect.Height);
                int dy = e.Y - _dragStartY;
                int next = Math.Max(0, Math.Min(max, _dragStartScroll + (int)Math.Round(dy * (double)max / trackH)));
                if (next != _scrollY)
                {
                    _scrollY = next;
                    Invalidate();
                }
            }

            protected override void OnMouseUp(MouseEventArgs e)
            {
                base.OnMouseUp(e);
                if (_draggingThumb)
                {
                    _draggingThumb = false;
                    Capture = false;
                }
            }

            protected override void OnPaintBackground(PaintEventArgs pevent)
            {
                // Intentionally empty: OnPaint renders the entire offscreen buffer cleanly.
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                float dpi = CodexThemeEngine.GetDpiScale(this);
                Color cardBg = CodexThemeEngine.GetCardSurfaceColor();
                Color readyGreen = Color.FromArgb(72, 199, 116);
                Color tempAmber = Color.FromArgb(242, 201, 76);
                Color textColor = UISkinManager.TextColor;
                Color subColor = UISkinManager.SecondaryTextColor;
                Color accent = UISkinManager.AccentColor;

                using (var bgBrush = new SolidBrush(cardBg))
                    g.FillRectangle(bgBrush, ClientRectangle);

                if (_rows.Count == 0)
                {
                    _thumbRect = Rectangle.Empty;
                    TextRenderer.DrawText(
                        g,
                        EmptyText ?? "No active quests",
                        EmptyFont ?? Font,
                        ClientRectangle,
                        subColor,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                    return;
                }

                int maxScroll = MaxScrollY;
                int barW = maxScroll > 0 ? Math.Max(4, (int)Math.Round(5f * dpi)) : 0;
                int rightMargin = maxScroll > 0 ? barW + (int)Math.Round(4f * dpi) : 0;
                int viewW = Math.Max(40, ClientSize.Width - rightMargin);

                const TextFormatFlags flags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter;
                int padX = (int)Math.Round(6f * dpi);
                Font nameFont = NameFont ?? Font;
                Font qtyFont = QtyFont ?? Font;
                Font tagFont = TagFont ?? Font;

                int firstIdx = Math.Max(0, _scrollY / _rowHeight);
                int lastIdx = Math.Min(_rows.Count - 1, (_scrollY + ClientSize.Height) / _rowHeight + 1);

                for (int i = firstIdx; i <= lastIdx; i++)
                {
                    var row = _rows[i];
                    if (row == null) continue;
                    int y = i * _rowHeight - _scrollY;
                    Rectangle bounds = new Rectangle(0, y, viewW, _rowHeight);

                    if (row.IsHeader)
                    {
                        if (i > 0)
                        {
                            using (var sepPen = new Pen(Color.FromArgb(42, subColor), 1f))
                                g.DrawLine(sepPen, bounds.X + padX, bounds.Y, bounds.Right - padX, bounds.Y);
                        }

                        Rectangle hdrBg = new Rectangle(bounds.X + 1, bounds.Y + 1, Math.Max(4, bounds.Width - 2), Math.Max(4, bounds.Height - 2));
                        Color tint = row.CanComplete ? Color.FromArgb(30, readyGreen) : Color.FromArgb(18, textColor);
                        DrawRoundedFill(g, hdrBg, tint, (int)Math.Round(3f * dpi));

                        string badge = row.CanComplete ? "READY" : $"#{row.QuestId}";
                        Color badgeFg = row.CanComplete ? readyGreen : subColor;
                        Size bSz = TextRenderer.MeasureText(g, badge, tagFont, Size.Empty, flags);
                        Rectangle bRect = new Rectangle(bounds.Right - padX - bSz.Width, bounds.Y, bSz.Width, bounds.Height);
                        TextRenderer.DrawText(g, badge, tagFont, bRect, badgeFg, flags);

                        int titleW = Math.Max(20, bRect.Left - (bounds.X + padX) - (int)Math.Round(6f * dpi));
                        Rectangle tRect = new Rectangle(bounds.X + padX, bounds.Y, titleW, bounds.Height);
                        TextRenderer.DrawText(g, row.Title, qtyFont, tRect, row.CanComplete ? readyGreen : textColor, flags | TextFormatFlags.EndEllipsis);
                    }
                    else
                    {
                        string qtyText = $"{row.Owned.ToString("N0", CultureInfo.InvariantCulture)} / {row.Required.ToString("N0", CultureInfo.InvariantCulture)}";
                        Color qtyColor = row.CanComplete ? readyGreen : (row.IsTemp ? tempAmber : accent);
                        Size qSz = TextRenderer.MeasureText(g, qtyText, qtyFont, Size.Empty, flags);
                        Rectangle qRect = new Rectangle(bounds.Right - padX - qSz.Width, bounds.Y, qSz.Width, bounds.Height);
                        TextRenderer.DrawText(g, qtyText, qtyFont, qRect, qtyColor, flags);

                        int leftX = bounds.X + padX + (int)Math.Round(8f * dpi);
                        if (row.IsTemp)
                        {
                            const string tTag = "TEMP";
                            Size tSz = TextRenderer.MeasureText(g, tTag, tagFont, Size.Empty, flags);
                            int tw = tSz.Width + (int)Math.Round(6f * dpi);
                            int th = Math.Min(bounds.Height - 4, tSz.Height + (int)Math.Round(2f * dpi));
                            Rectangle tRect = new Rectangle(leftX, bounds.Y + (bounds.Height - th) / 2, tw, th);
                            DrawRoundedFill(g, tRect, Color.FromArgb(68, 56, 26), (int)Math.Round(3f * dpi));
                            TextRenderer.DrawText(g, tTag, tagFont, tRect, tempAmber, flags | TextFormatFlags.HorizontalCenter);
                            leftX = tRect.Right + (int)Math.Round(5f * dpi);
                        }

                        int nW = Math.Max(20, qRect.Left - leftX - (int)Math.Round(6f * dpi));
                        Rectangle nRect = new Rectangle(leftX, bounds.Y, nW, bounds.Height);
                        TextRenderer.DrawText(g, row.Title, nameFont, nRect, row.CanComplete ? readyGreen : subColor, flags | TextFormatFlags.EndEllipsis);
                    }
                }

                if (maxScroll > 0 && ClientSize.Height > 12)
                {
                    int trackX = ClientSize.Width - barW;
                    int contentH = _rows.Count * _rowHeight;
                    int thumbH = Math.Max((int)Math.Round(22f * dpi), (int)Math.Round(ClientSize.Height * (double)ClientSize.Height / contentH));
                    thumbH = Math.Min(ClientSize.Height, thumbH);
                    int travel = Math.Max(0, ClientSize.Height - thumbH);
                    int thumbY = travel > 0 ? (int)Math.Round(travel * (_scrollY / (double)maxScroll)) : 0;

                    DrawRoundedFill(g, new Rectangle(trackX, 0, barW, ClientSize.Height), Color.FromArgb(30, subColor), barW / 2);
                    _thumbRect = new Rectangle(trackX, thumbY, barW, thumbH);
                    DrawRoundedFill(g, _thumbRect, Color.FromArgb(140, subColor), barW / 2);
                }
                else
                {
                    _thumbRect = Rectangle.Empty;
                }
            }
        }

        private const string SearchPlaceholder = "Search inventory or temp item...";
        private const string ChatPlaceholder = "Type a message to room...";
        private const int MaxChatEntries = 150;
        private const int MaxChatLength = 200;

        private static readonly Color ManaBlueColor = Color.FromArgb(46, 134, 255);
        private static readonly Color PartyChatColor = Color.FromArgb(102, 217, 255);
        private static readonly Color GuildChatColor = Color.FromArgb(57, 255, 20);
        private static readonly Color WhisperChatColor = Color.FromArgb(255, 119, 204);

        private const int SB_VERT = 1;
        private const int WM_USER = 0x0400;
        private const int EM_GETSCROLLPOS = WM_USER + 221;
        private const int EM_SETSCROLLPOS = WM_USER + 222;

        [StructLayout(LayoutKind.Sequential)]
        private struct NativePoint
        {
            public int X;
            public int Y;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct SCROLLINFO
        {
            public uint cbSize;
            public uint fMask;
            public int nMin;
            public int nMax;
            public uint nPage;
            public int nPos;
            public int nTrackPos;
        }

        [DllImport("user32.dll")]
        private static extern bool GetScrollInfo(IntPtr hwnd, int nBar, ref SCROLLINFO lpsi);

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, ref NativePoint lParam);

        private volatile HudSnapshot _snapshot = new HudSnapshot();
        private volatile List<TrackedItem> _allItems = new List<TrackedItem>();
        private List<TrackedItem> _displayedItems = new List<TrackedItem>();
        private volatile List<RoomPlayerItem> _roomPlayers = new List<RoomPlayerItem>();
        private List<RoomPlayerItem> _displayedPlayers = new List<RoomPlayerItem>();
        private string _roomPlayersSummaryText = "0 in room";

        private volatile List<QuestRowItem> _activeQuestRows = new List<QuestRowItem>();
        private List<QuestRowItem> _displayedQuestRows = new List<QuestRowItem>();
        private volatile int _activeQuestCount;
        private volatile int _readyQuestCount;
        private string _questsSummaryText = "0 active";

        private readonly object _chatLock = new object();
        private readonly Queue<ChatEntry> _pendingChat = new Queue<ChatEntry>();
        private readonly List<ChatEntry> _chatHistory = new List<ChatEntry>();
        private int _chatFlushPending;
        private bool _chatHooked;
        private bool _chatNeedsRebuild;

        private CancellationTokenSource _pollCts;
        private readonly SemaphoreSlim _wakeSignal = new SemaphoreSlim(0, 1);
        private volatile bool _pausedByWindow;
        private volatile bool _inventoryFetchRequested;

        private readonly Button _btnDisable;
        private readonly Panel _searchHost;
        private readonly TextBox _txtSearch;
        private readonly Button _btnClearSearch;
        private readonly SmoothItemListBox _lstItems;

        private readonly SmoothItemListBox _lstPlayers;
        private readonly QuestListPanel _lstQuests;
        private readonly RichTextBox _rtbChat;
        private readonly Panel _chatInputHost;
        private readonly Label _lblChatPrefix;
        private readonly TextBox _txtChat;
        private readonly Button _btnSendChat;
        private readonly Button _btnClearChat;
        private readonly Button _btnChZone;
        private readonly Button _btnChParty;
        private readonly Button _btnChGuild;
        private readonly Button _btnChWhisper;

        private ChatSendChannel _chatChannel = ChatSendChannel.Zone;
        private string _whisperTarget = "";
        private volatile string _lastWhisperFrom = "";
        private bool _isPlaceholderActive = true;
        private bool _isChatPlaceholderActive = true;
        private bool _suppressChatTextChanged;
        private volatile string _searchQuery = "";
        private string _inventorySummaryText = "Idle";

        private bool _isTwoColumnLayout;
        private int _layoutHeaderTopY;
        private Rectangle _playerCardRect;
        private Rectangle _targetCardRect;
        private Rectangle _inventoryCardRect;
        private Rectangle _searchBoxRect;
        private Rectangle _playersCardRect;
        private Rectangle _questsCardRect;
        private Rectangle _chatCardRect;
        private Rectangle _chatViewportRect;
        private Rectangle _chatInputRect;

        private Font _rowNameFont;
        private Font _rowQtyFont;
        private Font _rowTagFont;
        private Font _searchFont;
        private Font _chatFont;
        private Font _chatBoldFont;
        private Font _miniBtnFont;
        private Font _btnDisableFont;

        public SuperLagKillerOverlay()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);
            UpdateStyles();

            Dock = DockStyle.Fill;
            BackColor = UISkinManager.BaseColor;
            Visible = false;

            _searchHost = new Panel
            {
                BorderStyle = BorderStyle.None,
                BackColor = UISkinManager.NormalColor,
                Cursor = Cursors.IBeam
            };

            _txtSearch = new TextBox
            {
                BorderStyle = BorderStyle.None,
                BackColor = UISkinManager.NormalColor,
                ForeColor = UISkinManager.SecondaryTextColor,
                Text = SearchPlaceholder,
                TabStop = true
            };
            _txtSearch.GotFocus += TxtSearch_GotFocus;
            _txtSearch.LostFocus += TxtSearch_LostFocus;
            _txtSearch.TextChanged += TxtSearch_TextChanged;
            _txtSearch.KeyDown += TxtSearch_KeyDown;

            _btnClearSearch = new Button
            {
                Text = "×",
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                TabStop = false,
                Visible = false,
                BackColor = UISkinManager.NormalColor,
                ForeColor = UISkinManager.SecondaryTextColor
            };
            _btnClearSearch.FlatAppearance.BorderSize = 0;
            _btnClearSearch.FlatAppearance.MouseOverBackColor = UISkinManager.HoverColor;
            _btnClearSearch.FlatAppearance.MouseDownBackColor = UISkinManager.PressedColor;
            _btnClearSearch.Click += (s, e) =>
            {
                _searchQuery = "";
                _isPlaceholderActive = false;
                _allItems = new List<TrackedItem>();
                _inventoryFetchRequested = false;
                _btnClearSearch.Visible = false;
                _txtSearch.Text = "";
                LayoutSearchInnerControls();
                _txtSearch.Focus();
                RefreshFilteredList(forceRedraw: true);
            };

            _searchHost.Controls.Add(_txtSearch);
            _searchHost.Controls.Add(_btnClearSearch);
            _searchHost.Click += (s, e) => _txtSearch.Focus();

            _lstItems = new SmoothItemListBox
            {
                BorderStyle = BorderStyle.None,
                DrawMode = DrawMode.OwnerDrawFixed,
                IntegralHeight = false,
                SelectionMode = SelectionMode.One,
                TabStop = false,
                BackColor = CodexThemeEngine.GetCardSurfaceColor(),
                ForeColor = UISkinManager.TextColor
            };
            _lstItems.DrawItem += LstItems_DrawItem;

            _lstPlayers = new SmoothItemListBox
            {
                BorderStyle = BorderStyle.None,
                DrawMode = DrawMode.OwnerDrawFixed,
                IntegralHeight = false,
                SelectionMode = SelectionMode.None,
                TabStop = false,
                Visible = false,
                BackColor = CodexThemeEngine.GetCardSurfaceColor(),
                ForeColor = UISkinManager.TextColor
            };
            _lstPlayers.DrawItem += LstPlayers_DrawItem;

            _lstQuests = new QuestListPanel
            {
                Visible = true,
                BackColor = CodexThemeEngine.GetCardSurfaceColor(),
                ForeColor = UISkinManager.TextColor
            };

            _rtbChat = new RichTextBox
            {
                BorderStyle = BorderStyle.None,
                ReadOnly = true,
                WordWrap = true,
                DetectUrls = false,
                ScrollBars = RichTextBoxScrollBars.Vertical,
                ShortcutsEnabled = true,
                TabStop = false,
                Visible = false,
                BackColor = CodexThemeEngine.GetCardSurfaceColor(),
                ForeColor = UISkinManager.TextColor
            };

            _chatInputHost = new Panel
            {
                BorderStyle = BorderStyle.None,
                BackColor = UISkinManager.NormalColor,
                Cursor = Cursors.IBeam
            };

            _lblChatPrefix = new Label
            {
                AutoSize = false,
                TextAlign = ContentAlignment.MiddleLeft,
                BackColor = Color.Transparent,
                Visible = false,
                Cursor = Cursors.Hand
            };
            _lblChatPrefix.Click += (s, e) =>
            {
                if (_chatChannel == ChatSendChannel.Whisper && !string.IsNullOrEmpty(_whisperTarget))
                {
                    _whisperTarget = "";
                    UpdateChatChannelButtonsVisual();
                    RefreshChatPlaceholderIfIdle();
                }
                _txtChat.Focus();
            };

            _txtChat = new TextBox
            {
                BorderStyle = BorderStyle.None,
                BackColor = UISkinManager.NormalColor,
                ForeColor = UISkinManager.SecondaryTextColor,
                Text = ChatPlaceholder,
                MaxLength = MaxChatLength,
                TabStop = true
            };
            _txtChat.GotFocus += TxtChat_GotFocus;
            _txtChat.LostFocus += TxtChat_LostFocus;
            _txtChat.TextChanged += TxtChat_TextChanged;
            _txtChat.KeyDown += TxtChat_KeyDown;

            _chatInputHost.Controls.Add(_lblChatPrefix);
            _chatInputHost.Controls.Add(_txtChat);
            _chatInputHost.Click += (s, e) => _txtChat.Focus();

            _btnSendChat = new Button
            {
                Text = "Send",
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                TabStop = false,
                BackColor = UISkinManager.NormalColor,
                ForeColor = UISkinManager.TextColor
            };
            _btnSendChat.FlatAppearance.BorderColor = UISkinManager.BorderColor;
            _btnSendChat.FlatAppearance.BorderSize = 1;
            _btnSendChat.FlatAppearance.MouseOverBackColor = UISkinManager.HoverColor;
            _btnSendChat.FlatAppearance.MouseDownBackColor = UISkinManager.PressedColor;
            _btnSendChat.Click += (s, e) => SendChatMessage();

            _btnClearChat = new Button
            {
                Text = "Clear",
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                TabStop = false,
                BackColor = CodexThemeEngine.GetCardSurfaceColor(),
                ForeColor = UISkinManager.SecondaryTextColor
            };
            _btnClearChat.FlatAppearance.BorderSize = 0;
            _btnClearChat.FlatAppearance.MouseOverBackColor = UISkinManager.HoverColor;
            _btnClearChat.FlatAppearance.MouseDownBackColor = UISkinManager.PressedColor;
            _btnClearChat.Click += (s, e) => ClearChatHistory();

            _btnChZone = CreateChatChannelButton("/s", ChatSendChannel.Zone);
            _btnChParty = CreateChatChannelButton("/p", ChatSendChannel.Party);
            _btnChGuild = CreateChatChannelButton("/g", ChatSendChannel.Guild);
            _btnChWhisper = CreateChatChannelButton("/w", ChatSendChannel.Whisper);

            _btnDisable = new Button
            {
                Text = "Disable Super Lag Killer",
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                TabStop = false,
                BackColor = UISkinManager.NormalColor,
                ForeColor = UISkinManager.TextColor
            };
            _btnDisable.FlatAppearance.BorderColor = UISkinManager.BorderColor;
            _btnDisable.FlatAppearance.BorderSize = 1;
            _btnDisable.FlatAppearance.MouseOverBackColor = UISkinManager.HoverColor;
            _btnDisable.FlatAppearance.MouseDownBackColor = UISkinManager.PressedColor;
            _btnDisable.Click += (s, e) => DisableRequested?.Invoke(this, EventArgs.Empty);

            Controls.Add(_searchHost);
            Controls.Add(_lstItems);
            Controls.Add(_lstPlayers);
            Controls.Add(_lstQuests);
            Controls.Add(_rtbChat);
            Controls.Add(_chatInputHost);
            Controls.Add(_btnSendChat);
            Controls.Add(_btnClearChat);
            Controls.Add(_btnChZone);
            Controls.Add(_btnChParty);
            Controls.Add(_btnChGuild);
            Controls.Add(_btnChWhisper);
            Controls.Add(_btnDisable);

            Resize += (s, e) => LayoutOverlayControls();
        }

        private void TxtSearch_GotFocus(object sender, EventArgs e)
        {
            if (_isPlaceholderActive)
            {
                _isPlaceholderActive = false;
                _txtSearch.Text = "";
                _txtSearch.ForeColor = UISkinManager.TextColor;
            }
        }

        private void TxtSearch_LostFocus(object sender, EventArgs e)
        {
            if (string.IsNullOrEmpty(_txtSearch.Text))
            {
                _isPlaceholderActive = true;
                _txtSearch.ForeColor = UISkinManager.SecondaryTextColor;
                _txtSearch.Text = SearchPlaceholder;
            }
        }

        private void TxtSearch_TextChanged(object sender, EventArgs e)
        {
            if (_isPlaceholderActive)
                return;

            string query = (_txtSearch.Text ?? "").Trim();
            if (string.Equals(_searchQuery, query, StringComparison.Ordinal))
                return;

            bool hadQuery = !string.IsNullOrEmpty(_searchQuery);
            _searchQuery = query;
            _btnClearSearch.Visible = query.Length > 0;
            LayoutSearchInnerControls();

            if (query.Length == 0)
            {
                _allItems = new List<TrackedItem>();
                _inventoryFetchRequested = false;
                RefreshFilteredList(forceRedraw: true);
                return;
            }

            if (!hadQuery || _allItems.Count == 0)
            {
                _inventoryFetchRequested = true;
                SignalPollWake();
            }

            RefreshFilteredList(forceRedraw: true);
        }

        private void TxtSearch_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape && !_isPlaceholderActive && _txtSearch.Text.Length > 0)
            {
                _txtSearch.Text = "";
                e.SuppressKeyPress = true;
            }
        }

        private void TxtChat_GotFocus(object sender, EventArgs e)
        {
            if (_isChatPlaceholderActive)
            {
                _suppressChatTextChanged = true;
                try
                {
                    _isChatPlaceholderActive = false;
                    _txtChat.Text = "";
                    _txtChat.ForeColor = GetActiveChannelInputColor();
                }
                finally
                {
                    _suppressChatTextChanged = false;
                }
            }
        }

        private void TxtChat_LostFocus(object sender, EventArgs e)
        {
            if (string.IsNullOrEmpty(_txtChat.Text))
            {
                _suppressChatTextChanged = true;
                try
                {
                    _isChatPlaceholderActive = true;
                    _txtChat.ForeColor = UISkinManager.SecondaryTextColor;
                    _txtChat.Text = GetChatPlaceholder();
                }
                finally
                {
                    _suppressChatTextChanged = false;
                }
            }
        }

        private void TxtChat_TextChanged(object sender, EventArgs e)
        {
            if (_isChatPlaceholderActive || _suppressChatTextChanged)
                return;

            string text = _txtChat.Text ?? "";
            if (text.Length < 3 || text[0] != '/' || text[2] != ' ')
                return;

            char c = char.ToLowerInvariant(text[1]);
            ChatSendChannel nextChannel;
            if (c == 's') nextChannel = ChatSendChannel.Zone;
            else if (c == 'p') nextChannel = ChatSendChannel.Party;
            else if (c == 'g') nextChannel = ChatSendChannel.Guild;
            else if (c == 'w') nextChannel = ChatSendChannel.Whisper;
            else return;

            string remainder = text.Length > 3 ? text.Substring(3) : "";
            _suppressChatTextChanged = true;
            try
            {
                _txtChat.Text = remainder;
                _txtChat.SelectionStart = remainder.Length;
            }
            finally
            {
                _suppressChatTextChanged = false;
            }

            SelectChatChannel(nextChannel, focusInput: false, resetWhisperTarget: nextChannel == ChatSendChannel.Whisper);
        }

        private void TxtChat_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                SendChatMessage();
            }
            else if (e.KeyCode == Keys.Back && !_isChatPlaceholderActive && string.IsNullOrEmpty(_txtChat.Text) &&
                     _chatChannel == ChatSendChannel.Whisper && !string.IsNullOrEmpty(_whisperTarget))
            {
                _whisperTarget = "";
                UpdateChatChannelButtonsVisual();
                RefreshChatPlaceholderIfIdle();
                e.SuppressKeyPress = true;
            }
            else if (e.KeyCode == Keys.Escape && !_isChatPlaceholderActive && _txtChat.Text.Length > 0)
            {
                _txtChat.Text = "";
                e.SuppressKeyPress = true;
            }
        }

        public void SetWindowPaused(bool paused)
        {
            bool wasPaused = _pausedByWindow;
            _pausedByWindow = paused;
            if (wasPaused && !paused && Visible)
            {
                if (!string.IsNullOrEmpty(_searchQuery))
                    _inventoryFetchRequested = true;
                ScheduleChatFlush();
                SignalPollWake();
            }
        }

        private void SignalPollWake()
        {
            try
            {
                if (_wakeSignal.CurrentCount == 0)
                    _wakeSignal.Release();
            }
            catch { }
        }

        public void Activate()
        {
            StopPolling();
            HookChat();
            BackColor = UISkinManager.BaseColor;
            ApplyControlThemes();
            Visible = true;
            BringToFront();
            LayoutOverlayControls();
            if (!string.IsNullOrEmpty(_searchQuery))
                _inventoryFetchRequested = true;
            RefreshFilteredList(forceRedraw: true);
            RefreshRoomPlayersList(forceRedraw: true);
            RefreshActiveQuestsList(forceRedraw: true);
            ScheduleChatFlush();
            Invalidate();

            _pollCts = new CancellationTokenSource();
            CancellationToken ct = _pollCts.Token;
            Task.Run(() => PollLoopAsync(ct));
        }

        public void Deactivate()
        {
            StopPolling();
            UnhookChat();
            Visible = false;
        }

        private void HookChat()
        {
            if (_chatHooked)
                return;
            try
            {
                Proxy.Instance.ReceivedFromServer += OnServerMessage;
                _chatHooked = true;
            }
            catch { }
        }

        private void UnhookChat()
        {
            if (!_chatHooked)
                return;
            _chatHooked = false;
            try
            {
                Proxy.Instance.ReceivedFromServer -= OnServerMessage;
            }
            catch { }
        }

        private void StopPolling()
        {
            var cts = Interlocked.Exchange(ref _pollCts, null);
            if (cts != null)
            {
                try { cts.Cancel(); } catch { }
                try { cts.Dispose(); } catch { }
            }
        }

        private static string ResolveSfProFont()
        {
            string[] preferred = { "SF Pro Text", "SF Pro Display", "SF Pro" };
            try
            {
                using (var installed = new InstalledFontCollection())
                {
                    foreach (string target in preferred)
                    {
                        foreach (FontFamily ff in installed.Families)
                        {
                            if (ff.Name.Equals(target, StringComparison.OrdinalIgnoreCase))
                                return ff.Name;
                        }
                    }
                }
            }
            catch { }
            return CodexThemeEngine.UiFontFamily;
        }

        private static string _hudFontFamily;
        private static string HudFontFamily => _hudFontFamily ?? (_hudFontFamily = ResolveSfProFont());

        private void EnsureCachedFonts(float dpi)
        {
            if (_rowNameFont == null) _rowNameFont = CodexThemeEngine.GetCachedFontByFamily(HudFontFamily, 8.25f, FontStyle.Regular);
            if (_rowQtyFont == null) _rowQtyFont = CodexThemeEngine.GetCachedFontByFamily(HudFontFamily, 8.25f, FontStyle.Bold);
            if (_rowTagFont == null) _rowTagFont = CodexThemeEngine.GetCachedFontByFamily(HudFontFamily, 6.75f, FontStyle.Bold);
            if (_searchFont == null) _searchFont = CodexThemeEngine.GetCachedFontByFamily(HudFontFamily, 8.5f, FontStyle.Regular);
            if (_chatFont == null) _chatFont = CodexThemeEngine.GetCachedFontByFamily(HudFontFamily, 8.25f, FontStyle.Regular);
            if (_chatBoldFont == null) _chatBoldFont = CodexThemeEngine.GetCachedFontByFamily(HudFontFamily, 8.25f, FontStyle.Bold);
            if (_miniBtnFont == null) _miniBtnFont = CodexThemeEngine.GetCachedFontByFamily(HudFontFamily, 7.25f, FontStyle.Bold);
            if (_btnDisableFont == null) _btnDisableFont = CodexThemeEngine.GetCachedFontByFamily(HudFontFamily, 8.5f, FontStyle.Bold);
        }

        private void ApplyControlThemes()
        {
            float dpi = CodexThemeEngine.GetDpiScale(this);
            EnsureCachedFonts(dpi);

            Color cardBg = CodexThemeEngine.GetCardSurfaceColor();
            Color inputBg = UISkinManager.NormalColor;

            _btnDisable.BackColor = inputBg;
            _btnDisable.ForeColor = UISkinManager.TextColor;
            _btnDisable.FlatAppearance.BorderColor = UISkinManager.BorderColor;
            _btnDisable.FlatAppearance.MouseOverBackColor = UISkinManager.HoverColor;
            _btnDisable.FlatAppearance.MouseDownBackColor = UISkinManager.PressedColor;
            _btnDisable.Font = _btnDisableFont;
            _btnDisable.Size = new Size((int)Math.Round(168f * dpi), (int)Math.Round(26f * dpi));

            _searchHost.BackColor = inputBg;
            _txtSearch.BackColor = inputBg;
            _txtSearch.ForeColor = _isPlaceholderActive ? UISkinManager.SecondaryTextColor : UISkinManager.TextColor;
            _txtSearch.Font = _searchFont;

            _btnClearSearch.BackColor = inputBg;
            _btnClearSearch.ForeColor = UISkinManager.SecondaryTextColor;
            _btnClearSearch.FlatAppearance.MouseOverBackColor = UISkinManager.HoverColor;
            _btnClearSearch.FlatAppearance.MouseDownBackColor = UISkinManager.PressedColor;
            _btnClearSearch.Font = _rowQtyFont;

            _lstItems.BackColor = cardBg;
            _lstItems.ForeColor = UISkinManager.TextColor;
            _lstItems.ItemHeight = Math.Max(20, (int)Math.Round(22f * dpi));

            _lstPlayers.BackColor = cardBg;
            _lstPlayers.ForeColor = UISkinManager.TextColor;
            _lstPlayers.ItemHeight = Math.Max(19, (int)Math.Round(20f * dpi));

            _lstQuests.BackColor = cardBg;
            _lstQuests.ForeColor = UISkinManager.TextColor;
            _lstQuests.NameFont = _rowNameFont;
            _lstQuests.QtyFont = _rowQtyFont;
            _lstQuests.TagFont = _rowTagFont;
            _lstQuests.EmptyFont = _searchFont;
            _lstQuests.RowHeight = Math.Max(19, (int)Math.Round(21f * dpi));

            _rtbChat.BackColor = cardBg;
            _rtbChat.ForeColor = UISkinManager.TextColor;
            _rtbChat.Font = _chatFont;

            _chatInputHost.BackColor = inputBg;
            _lblChatPrefix.Font = _chatBoldFont;
            _txtChat.BackColor = inputBg;
            _txtChat.ForeColor = _isChatPlaceholderActive ? UISkinManager.SecondaryTextColor : GetActiveChannelInputColor();
            _txtChat.Font = _searchFont;

            _btnSendChat.BackColor = inputBg;
            _btnSendChat.ForeColor = UISkinManager.TextColor;
            _btnSendChat.FlatAppearance.BorderColor = UISkinManager.BorderColor;
            _btnSendChat.FlatAppearance.MouseOverBackColor = UISkinManager.HoverColor;
            _btnSendChat.FlatAppearance.MouseDownBackColor = UISkinManager.PressedColor;
            _btnSendChat.Font = _rowQtyFont;

            _btnClearChat.BackColor = cardBg;
            _btnClearChat.ForeColor = UISkinManager.SecondaryTextColor;
            _btnClearChat.FlatAppearance.MouseOverBackColor = UISkinManager.HoverColor;
            _btnClearChat.FlatAppearance.MouseDownBackColor = UISkinManager.PressedColor;
            _btnClearChat.Font = _miniBtnFont;

            UpdateChatChannelButtonsVisual();
        }

        private void LayoutOverlayControls()
        {
            if (_btnDisable == null || _btnDisable.IsDisposed)
                return;

            float dpi = CodexThemeEngine.GetDpiScale(this);
            int headerH = (int)Math.Round(20f * dpi);
            int gap = (int)Math.Round(8f * dpi);
            int btnGap = (int)Math.Round(12f * dpi);
            int btnH = _btnDisable.Height;
            int topBottomMargin = (int)Math.Round(24f * dpi);
            int pad = (int)Math.Round(11f * dpi);

            int playerCardH = (int)Math.Round(86f * dpi);
            int targetCardH = (int)Math.Round(70f * dpi);

            int threeColThreshold = (int)Math.Round(740f * dpi);
            int twoColThreshold = (int)Math.Round(560f * dpi);
            _isTwoColumnLayout = ClientSize.Width >= twoColThreshold;

            if (ClientSize.Width >= threeColThreshold)
            {
                int sideMargin = (int)Math.Round(16f * dpi);
                int colGap = (int)Math.Round(8f * dpi);
                int maxTotalW = (int)Math.Round(1080f * dpi);
                int availW = Math.Min(maxTotalW, ClientSize.Width - sideMargin * 2);
                int colW = Math.Max(220, (availW - colGap * 2) / 3);
                int qColW = Math.Max(220, availW - colW * 2 - colGap * 2);

                int totalW = colW * 2 + qColW + colGap * 2;
                int leftX = (ClientSize.Width - totalW) / 2;
                int midX = leftX + colW + colGap;
                int rightX = midX + colW + colGap;

                int fixedOuterH = headerH + gap + btnGap + btnH + topBottomMargin;
                int availBodyH = ClientSize.Height - fixedOuterH;
                int minBodyH = playerCardH + gap + targetCardH + gap + (int)Math.Round(116f * dpi);
                int maxBodyH = (int)Math.Round(460f * dpi);
                int bodyH = Math.Max(minBodyH, Math.Min(maxBodyH, availBodyH));

                int totalH = headerH + gap + bodyH + btnGap + btnH;
                _layoutHeaderTopY = Math.Max((int)Math.Round(10f * dpi), (ClientSize.Height - totalH) / 2);
                int bodyY = _layoutHeaderTopY + headerH + gap;

                // Column 1 (Left): Player, Target, Inventory (slightly narrower horizontally)
                _playerCardRect = new Rectangle(leftX, bodyY, colW, playerCardH);
                _targetCardRect = new Rectangle(leftX, _playerCardRect.Bottom + gap, colW, targetCardH);
                int invY = _targetCardRect.Bottom + gap;
                int invH = Math.Max((int)Math.Round(110f * dpi), bodyY + bodyH - invY);
                _inventoryCardRect = new Rectangle(leftX, invY, colW, invH);

                // Column 2 (Middle): Room Players, Room Chat
                int playersH = (int)Math.Round(bodyH * 0.36f);
                int minPlayersH = (int)Math.Round(118f * dpi);
                int maxPlayersH = (int)Math.Round(176f * dpi);
                playersH = Math.Max(minPlayersH, Math.Min(maxPlayersH, playersH));
                _playersCardRect = new Rectangle(midX, bodyY, colW, playersH);

                int chatY = _playersCardRect.Bottom + gap;
                int chatH = Math.Max((int)Math.Round(150f * dpi), bodyY + bodyH - chatY);
                _chatCardRect = new Rectangle(midX, chatY, colW, chatH);

                // Column 3 (Top-Right): Active Quests / Questline (scrollable)
                _questsCardRect = new Rectangle(rightX, bodyY, qColW, bodyH);

                int btnY = bodyY + bodyH + btnGap;
                int btnX = (ClientSize.Width - _btnDisable.Width) / 2;
                _btnDisable.Location = new Point(Math.Max(8, btnX), Math.Max(8, btnY));
            }
            else if (_isTwoColumnLayout)
            {
                int sideMargin = (int)Math.Round(16f * dpi);
                int colGap = (int)Math.Round(8f * dpi);
                int maxColW = (int)Math.Round(390f * dpi);
                int colW = Math.Min(maxColW, (ClientSize.Width - sideMargin * 2 - colGap) / 2);
                if (colW < 240) colW = Math.Max(200, (ClientSize.Width - sideMargin * 2 - colGap) / 2);

                int totalW = colW * 2 + colGap;
                int leftX = (ClientSize.Width - totalW) / 2;
                int rightX = leftX + colW + colGap;

                int fixedOuterH = headerH + gap + btnGap + btnH + topBottomMargin;
                int availBodyH = ClientSize.Height - fixedOuterH;
                int minBodyH = playerCardH + gap + targetCardH + gap + (int)Math.Round(116f * dpi);
                int maxBodyH = (int)Math.Round(460f * dpi);
                int bodyH = Math.Max(minBodyH, Math.Min(maxBodyH, availBodyH));

                int totalH = headerH + gap + bodyH + btnGap + btnH;
                _layoutHeaderTopY = Math.Max((int)Math.Round(10f * dpi), (ClientSize.Height - totalH) / 2);
                int bodyY = _layoutHeaderTopY + headerH + gap;

                _playerCardRect = new Rectangle(leftX, bodyY, colW, playerCardH);
                _targetCardRect = new Rectangle(leftX, _playerCardRect.Bottom + gap, colW, targetCardH);
                int invY = _targetCardRect.Bottom + gap;
                int invH = Math.Max((int)Math.Round(110f * dpi), bodyY + bodyH - invY);
                _inventoryCardRect = new Rectangle(leftX, invY, colW, invH);

                // Top-Right: Quests, then Room Players, then Room Chat
                int qH = Math.Max((int)Math.Round(104f * dpi), (int)Math.Round(bodyH * 0.34f));
                _questsCardRect = new Rectangle(rightX, bodyY, colW, qH);

                int playersH = Math.Max((int)Math.Round(84f * dpi), (int)Math.Round(bodyH * 0.24f));
                _playersCardRect = new Rectangle(rightX, _questsCardRect.Bottom + gap, colW, playersH);

                int chatY = _playersCardRect.Bottom + gap;
                int chatH = Math.Max((int)Math.Round(110f * dpi), bodyY + bodyH - chatY);
                _chatCardRect = new Rectangle(rightX, chatY, colW, chatH);

                int btnY = bodyY + bodyH + btnGap;
                int btnX = (ClientSize.Width - _btnDisable.Width) / 2;
                _btnDisable.Location = new Point(Math.Max(8, btnX), Math.Max(8, btnY));
            }
            else
            {
                int cardW = Math.Min(ClientSize.Width - (int)Math.Round(28f * dpi), (int)Math.Round(380f * dpi));
                if (cardW < 240) cardW = Math.Max(190, ClientSize.Width - 16);
                int startX = (ClientSize.Width - cardW) / 2;

                int fixedH = headerH + gap + playerCardH + gap + targetCardH + gap + gap + gap + gap + btnGap + btnH + topBottomMargin;
                int rem = Math.Max(260, ClientSize.Height - fixedH);
                int qH = Math.Max((int)Math.Round(72f * dpi), Math.Min((int)Math.Round(112f * dpi), rem / 4));
                int invH = Math.Max((int)Math.Round(68f * dpi), Math.Min((int)Math.Round(104f * dpi), rem / 4));
                int playersH = Math.Max((int)Math.Round(62f * dpi), Math.Min((int)Math.Round(88f * dpi), rem / 5));
                int chatH = Math.Max((int)Math.Round(82f * dpi), rem - qH - invH - playersH);

                int totalH = headerH + gap + playerCardH + gap + targetCardH + gap + qH + gap + invH + gap + playersH + gap + chatH + btnGap + btnH;
                _layoutHeaderTopY = Math.Max((int)Math.Round(8f * dpi), (ClientSize.Height - totalH) / 2);
                int y = _layoutHeaderTopY + headerH + gap;

                _playerCardRect = new Rectangle(startX, y, cardW, playerCardH);
                y += playerCardH + gap;
                _targetCardRect = new Rectangle(startX, y, cardW, targetCardH);
                y += targetCardH + gap;
                _questsCardRect = new Rectangle(startX, y, cardW, qH);
                y += qH + gap;
                _inventoryCardRect = new Rectangle(startX, y, cardW, invH);
                y += invH + gap;
                _playersCardRect = new Rectangle(startX, y, cardW, playersH);
                y += playersH + gap;
                _chatCardRect = new Rectangle(startX, y, cardW, chatH);
                y += chatH + btnGap;

                int btnX = (ClientSize.Width - _btnDisable.Width) / 2;
                _btnDisable.Location = new Point(Math.Max(8, btnX), Math.Max(8, y));
            }

            // Inventory card internals
            int invInnerW = Math.Max(80, _inventoryCardRect.Width - pad * 2);
            int searchY = _inventoryCardRect.Y + (int)Math.Round(26f * dpi);
            int searchH = (int)Math.Round(24f * dpi);
            _searchBoxRect = new Rectangle(_inventoryCardRect.X + pad, searchY, invInnerW, searchH);

            _searchHost.SetBounds(
                _searchBoxRect.X + 1,
                _searchBoxRect.Y + 1,
                Math.Max(40, _searchBoxRect.Width - 2),
                Math.Max(16, _searchBoxRect.Height - 2));
            LayoutSearchInnerControls();

            int listY = _searchBoxRect.Bottom + (int)Math.Round(6f * dpi);
            int listH = Math.Max(28, _inventoryCardRect.Bottom - listY - (int)Math.Round(8f * dpi));
            _lstItems.SetBounds(_inventoryCardRect.X + pad, listY, invInnerW, listH);

            // Room Players card internals (reserve compact bottom strip for full Map-Room & Cell)
            int pInnerW = Math.Max(80, _playersCardRect.Width - pad * 2);
            int pListY = _playersCardRect.Y + (int)Math.Round(26f * dpi);
            int pFooterH = (int)Math.Round(22f * dpi);
            int pListH = Math.Max(22, _playersCardRect.Bottom - pListY - pFooterH - (int)Math.Round(4f * dpi));
            _lstPlayers.SetBounds(_playersCardRect.X + pad, pListY, pInnerW, pListH);

            // Active Quests card internals
            int qInnerW = Math.Max(80, _questsCardRect.Width - pad * 2);
            int qListY = _questsCardRect.Y + (int)Math.Round(26f * dpi);
            int qListH = Math.Max(24, _questsCardRect.Bottom - qListY - (int)Math.Round(8f * dpi));
            _lstQuests.SetBounds(_questsCardRect.X + pad, qListY, qInnerW, qListH);

            // Room Chat card internals
            int cInnerW = Math.Max(80, _chatCardRect.Width - pad * 2);
            int clearW = (int)Math.Round(40f * dpi);
            int clearH = (int)Math.Round(16f * dpi);
            int headerBtnY = _chatCardRect.Y + (int)Math.Round(6f * dpi);
            _btnClearChat.SetBounds(
                _chatCardRect.Right - pad - clearW,
                headerBtnY,
                clearW,
                clearH);

            int chBtnW = (int)Math.Round(24f * dpi);
            int chGap = (int)Math.Round(3f * dpi);
            int chGroupW = chBtnW * 4 + chGap * 3;
            int chMinX = _chatCardRect.X + pad + (int)Math.Round(74f * dpi);
            int chStartX = _btnClearChat.Left - (int)Math.Round(8f * dpi) - chGroupW;
            bool showChBtns = chStartX >= chMinX;
            _btnChZone.Visible = showChBtns;
            _btnChParty.Visible = showChBtns;
            _btnChGuild.Visible = showChBtns;
            _btnChWhisper.Visible = showChBtns;
            if (showChBtns)
            {
                _btnChZone.SetBounds(chStartX, headerBtnY, chBtnW, clearH);
                _btnChParty.SetBounds(chStartX + (chBtnW + chGap), headerBtnY, chBtnW, clearH);
                _btnChGuild.SetBounds(chStartX + (chBtnW + chGap) * 2, headerBtnY, chBtnW, clearH);
                _btnChWhisper.SetBounds(chStartX + (chBtnW + chGap) * 3, headerBtnY, chBtnW, clearH);
            }

            int sendW = (int)Math.Round(54f * dpi);
            int sendGap = (int)Math.Round(6f * dpi);
            int inputH = (int)Math.Round(24f * dpi);
            int inputY = _chatCardRect.Bottom - pad - inputH;
            int inputW = Math.Max(40, cInnerW - sendW - sendGap);

            _chatInputRect = new Rectangle(_chatCardRect.X + pad, inputY, inputW, inputH);
            _chatInputHost.SetBounds(
                _chatInputRect.X + 1,
                _chatInputRect.Y + 1,
                Math.Max(30, _chatInputRect.Width - 2),
                Math.Max(16, _chatInputRect.Height - 2));
            LayoutChatInnerControls();

            _btnSendChat.SetBounds(
                _chatInputRect.Right + sendGap,
                inputY,
                sendW,
                inputH);

            int chatTopY = _chatCardRect.Y + (int)Math.Round(26f * dpi);
            int chatViewH = Math.Max(24, _chatInputRect.Top - chatTopY - (int)Math.Round(6f * dpi));
            _chatViewportRect = new Rectangle(_chatCardRect.X + pad, chatTopY, cInnerW, chatViewH);
            _rtbChat.SetBounds(_chatViewportRect.X, _chatViewportRect.Y, _chatViewportRect.Width, _chatViewportRect.Height);
        }

        private void LayoutChatInnerControls()
        {
            if (_chatInputHost == null || _chatInputHost.IsDisposed)
                return;

            float dpi = CodexThemeEngine.GetDpiScale(this);
            int hPad = (int)Math.Round(6f * dpi);
            int txtH = _txtChat.PreferredHeight;
            int txtY = Math.Max(1, (_chatInputHost.Height - txtH) / 2);

            int textStartX = hPad;
            if (_lblChatPrefix != null && _lblChatPrefix.Visible && !string.IsNullOrEmpty(_lblChatPrefix.Text))
            {
                const TextFormatFlags flags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
                Size prefSz = TextRenderer.MeasureText(_lblChatPrefix.Text, _lblChatPrefix.Font ?? _chatBoldFont ?? Font, Size.Empty, flags);
                int maxPrefixW = Math.Max(32, _chatInputHost.Width / 2);
                int prefixW = Math.Min(maxPrefixW, prefSz.Width + (int)Math.Round(2f * dpi));
                _lblChatPrefix.SetBounds(hPad, 0, prefixW, _chatInputHost.Height);
                textStartX = hPad + prefixW + (int)Math.Round(4f * dpi);
            }

            _txtChat.SetBounds(
                textStartX,
                txtY,
                Math.Max(24, _chatInputHost.Width - textStartX - hPad),
                txtH);
        }

        private void LayoutSearchInnerControls()
        {
            if (_searchHost == null || _searchHost.IsDisposed)
                return;

            float dpi = CodexThemeEngine.GetDpiScale(this);
            int hPad = (int)Math.Round(6f * dpi);
            int clearW = _btnClearSearch.Visible ? (int)Math.Round(20f * dpi) : 0;
            int txtH = _txtSearch.PreferredHeight;
            int txtY = Math.Max(1, (_searchHost.Height - txtH) / 2);

            _txtSearch.SetBounds(
                hPad,
                txtY,
                Math.Max(24, _searchHost.Width - hPad * 2 - clearW),
                txtH);

            if (_btnClearSearch.Visible)
            {
                _btnClearSearch.SetBounds(
                    _searchHost.Width - clearW - 1,
                    1,
                    clearW,
                    Math.Max(14, _searchHost.Height - 2));
            }
        }

        private async Task PollLoopAsync(CancellationToken ct)
        {
            int invTick = 0;
            int roomTick = 0;
            int questTick = 0;
            string lastMap = null;
            bool wasLoggedIn = false;

            while (!ct.IsCancellationRequested)
            {
                if (_pausedByWindow)
                {
                    try
                    {
                        await _wakeSignal.WaitAsync(1000, ct).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException)
                    {
                        break;
                    }
                    catch { }
                    continue;
                }

                try
                {
                    var next = ReadSnapshot();
                    _snapshot = next;

                    bool hasQuery = !string.IsNullOrEmpty(_searchQuery);
                    bool inventoryUpdated = false;
                    bool playersUpdated = false;
                    bool questsUpdated = false;

                    if (next.IsLoggedIn && hasQuery)
                    {
                        bool forceFetch = _inventoryFetchRequested;
                        if (forceFetch || invTick % 2 == 0)
                        {
                            _inventoryFetchRequested = false;
                            var fetched = ReadTrackedItems();
                            if (fetched != null)
                            {
                                _allItems = fetched;
                                inventoryUpdated = true;
                            }
                        }
                        invTick++;
                    }
                    else
                    {
                        invTick = 0;
                        _inventoryFetchRequested = false;
                        if (_allItems.Count > 0)
                        {
                            _allItems = new List<TrackedItem>();
                            inventoryUpdated = true;
                        }
                    }

                    if (next.IsLoggedIn)
                    {
                        bool mapChanged = !wasLoggedIn || !string.Equals(lastMap, next.Map, StringComparison.OrdinalIgnoreCase);
                        if (mapChanged || roomTick % 2 == 0)
                        {
                            var players = ReadRoomPlayers(next.Username);
                            if (players != null)
                            {
                                _roomPlayers = players;
                                playersUpdated = true;
                            }
                        }
                        lastMap = next.Map;
                        roomTick++;

                        if (mapChanged || questTick % 2 == 0)
                        {
                            int qCount;
                            int rCount;
                            var qRows = ReadActiveQuestRows(out qCount, out rCount);
                            if (qRows != null)
                            {
                                _activeQuestRows = qRows;
                                _activeQuestCount = qCount;
                                _readyQuestCount = rCount;
                                questsUpdated = true;
                            }
                        }
                        questTick++;
                    }
                    else
                    {
                        roomTick = 0;
                        questTick = 0;
                        lastMap = null;
                        if (_roomPlayers.Count > 0)
                        {
                            _roomPlayers = new List<RoomPlayerItem>();
                            playersUpdated = true;
                        }
                        if (_activeQuestRows.Count > 0 || _activeQuestCount > 0)
                        {
                            _activeQuestRows = new List<QuestRowItem>();
                            _activeQuestCount = 0;
                            _readyQuestCount = 0;
                            questsUpdated = true;
                        }
                    }
                    wasLoggedIn = next.IsLoggedIn;

                    if (!IsDisposed && IsHandleCreated && Visible)
                    {
                        bool shouldUpdateList = inventoryUpdated;
                        bool shouldUpdatePlayers = playersUpdated;
                        bool shouldUpdateQuests = questsUpdated;
                        try
                        {
                            BeginInvoke(new Action(() =>
                            {
                                if (IsDisposed || !Visible)
                                    return;
                                if (shouldUpdateList)
                                    RefreshFilteredList(forceRedraw: false);
                                if (shouldUpdatePlayers)
                                    RefreshRoomPlayersList(forceRedraw: false);
                                if (shouldUpdateQuests)
                                    RefreshActiveQuestsList(forceRedraw: false);
                                Invalidate();
                            }));
                        }
                        catch { }
                    }
                }
                catch { }

                try
                {
                    await _wakeSignal.WaitAsync(1000, ct).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch { }
            }
        }

        private static List<RoomPlayerItem> ReadRoomPlayers(string selfUsername)
        {
            var map = new Dictionary<string, RoomPlayerItem>(StringComparer.OrdinalIgnoreCase);
            try
            {
                List<string> rawPlayers = World.PlayersInMap;
                if (rawPlayers != null)
                {
                    foreach (string p in rawPlayers)
                    {
                        if (string.IsNullOrWhiteSpace(p))
                            continue;
                        string name = p.Trim().Trim('"');
                        if (name.Length == 0 || name.Equals("null", StringComparison.OrdinalIgnoreCase) || name.Equals("undefined", StringComparison.OrdinalIgnoreCase))
                            continue;
                        if (!map.ContainsKey(name))
                        {
                            map[name] = new RoomPlayerItem
                            {
                                Name = name,
                                IsSelf = !string.IsNullOrEmpty(selfUsername) && name.Equals(selfUsername, StringComparison.OrdinalIgnoreCase)
                            };
                        }
                    }
                }
            }
            catch
            {
                return null;
            }

            if (map.Count == 0 && !string.IsNullOrEmpty(selfUsername) && !selfUsername.Equals("-", StringComparison.Ordinal))
            {
                return new List<RoomPlayerItem>();
            }

            return map.Values
                .OrderByDescending(x => x.IsSelf)
                .ThenBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        private void RefreshRoomPlayersList(bool forceRedraw)
        {
            if (_lstPlayers == null || _lstPlayers.IsDisposed)
                return;

            List<RoomPlayerItem> source = _roomPlayers ?? new List<RoomPlayerItem>();
            string nextSummary = $"{source.Count} in room";

            bool changed = forceRedraw
                || !string.Equals(_roomPlayersSummaryText, nextSummary, StringComparison.Ordinal)
                || source.Count != _displayedPlayers.Count;

            if (!changed)
            {
                for (int i = 0; i < source.Count; i++)
                {
                    if (!source[i].Equals(_displayedPlayers[i]))
                    {
                        changed = true;
                        break;
                    }
                }
            }

            if (!changed)
                return;

            _roomPlayersSummaryText = nextSummary;
            _displayedPlayers = new List<RoomPlayerItem>(source);

            int prevTopIndex = _lstPlayers.TopIndex;
            _lstPlayers.BeginUpdate();
            try
            {
                _lstPlayers.Items.Clear();
                foreach (var p in _displayedPlayers)
                {
                    _lstPlayers.Items.Add(p);
                }

                if (prevTopIndex >= 0 && prevTopIndex < _lstPlayers.Items.Count)
                    _lstPlayers.TopIndex = prevTopIndex;
            }
            finally
            {
                _lstPlayers.EndUpdate();
            }

            _lstPlayers.Visible = _displayedPlayers.Count > 0;
            Invalidate(_playersCardRect);
        }

        private static List<QuestRowItem> ReadActiveQuestRows(out int questCount, out int readyCount)
        {
            questCount = 0;
            readyCount = 0;
            List<ActiveQuestDto> quests;
            try
            {
                quests = Flash.Call<List<ActiveQuestDto>>("GetActiveQuests", Array.Empty<string>());
            }
            catch
            {
                return null;
            }

            if (quests == null)
                return null;

            var rows = new List<QuestRowItem>();
            foreach (var q in quests)
            {
                if (q == null || q.QuestID <= 0)
                    continue;
                questCount++;
                if (q.canComplete)
                    readyCount++;

                rows.Add(new QuestRowItem
                {
                    IsHeader = true,
                    QuestId = q.QuestID,
                    Title = string.IsNullOrWhiteSpace(q.sName) ? $"Quest {q.QuestID}" : q.sName.Trim(),
                    CanComplete = q.canComplete
                });

                if (q.RequiredItems != null)
                {
                    foreach (var req in q.RequiredItems.OrderBy(r => r != null ? r.ItemID : 0))
                    {
                        if (req == null) continue;
                        int needed = Math.Max(0, req.iQty);
                        int owned = Math.Max(0, req.owned);
                        rows.Add(new QuestRowItem
                        {
                            IsHeader = false,
                            QuestId = q.QuestID,
                            Title = string.IsNullOrWhiteSpace(req.sName) ? $"Item {req.ItemID}" : req.sName.Trim(),
                            CanComplete = needed > 0 && owned >= needed,
                            IsTemp = req.bTemp,
                            Owned = owned,
                            Required = needed
                        });
                    }
                }
            }
            return rows;
        }

        private void RefreshActiveQuestsList(bool forceRedraw)
        {
            if (_lstQuests == null || _lstQuests.IsDisposed)
                return;

            List<QuestRowItem> source = _activeQuestRows ?? new List<QuestRowItem>();
            int qCount = _activeQuestCount;
            int rCount = _readyQuestCount;
            string nextSummary = rCount > 0 ? $"{qCount} active · {rCount} ready" : $"{qCount} active";

            _lstQuests.SetEmptyText(_snapshot.IsLoggedIn ? "No active quests" : "Login to view active quests");

            bool changed = forceRedraw
                || !string.Equals(_questsSummaryText, nextSummary, StringComparison.Ordinal)
                || source.Count != _displayedQuestRows.Count;

            if (!changed)
            {
                for (int i = 0; i < source.Count; i++)
                {
                    if (!source[i].Equals(_displayedQuestRows[i]))
                    {
                        changed = true;
                        break;
                    }
                }
            }

            if (!changed)
                return;

            _questsSummaryText = nextSummary;
            _displayedQuestRows = new List<QuestRowItem>(source);
            _lstQuests.SetRows(_displayedQuestRows);
            Invalidate(_questsCardRect);
        }

        private void LstPlayers_DrawItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= _lstPlayers.Items.Count)
                return;

            var player = _lstPlayers.Items[e.Index] as RoomPlayerItem;
            if (player == null)
                return;

            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float dpi = CodexThemeEngine.GetDpiScale(this);

            Color cardBg = CodexThemeEngine.GetCardSurfaceColor();
            Color subColor = UISkinManager.SecondaryTextColor;
            Color accent = UISkinManager.AccentColor;
            Color textColor = player.IsSelf ? accent : UISkinManager.TextColor;

            using (var bgBrush = new SolidBrush(cardBg))
                g.FillRectangle(bgBrush, e.Bounds);

            const TextFormatFlags flags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter;
            Font nameFont = player.IsSelf ? (_rowQtyFont ?? Font) : (_rowNameFont ?? Font);
            Font tagFont = _rowTagFont ?? Font;

            int padX = (int)Math.Round(6f * dpi);
            int leftX = e.Bounds.X + padX;
            int rightLimit = e.Bounds.Right - padX;

            if (player.IsSelf)
            {
                const string tag = "YOU";
                Size tagSize = TextRenderer.MeasureText(g, tag, tagFont, Size.Empty, flags);
                int tw = tagSize.Width + (int)Math.Round(8f * dpi);
                int th = Math.Min(e.Bounds.Height - 4, tagSize.Height + (int)Math.Round(2f * dpi));
                Rectangle tagRect = new Rectangle(rightLimit - tw, e.Bounds.Y + (e.Bounds.Height - th) / 2, tw, th);
                DrawRoundedFill(g, tagRect, Color.FromArgb(24, 52, 82), (int)Math.Round(3f * dpi));
                TextRenderer.DrawText(g, tag, tagFont, tagRect, accent, flags | TextFormatFlags.HorizontalCenter);
                rightLimit = tagRect.Left - (int)Math.Round(6f * dpi);
            }

            int dotSize = Math.Max(4, (int)Math.Round(5f * dpi));
            Color dotColor = player.IsSelf ? accent : Color.FromArgb(72, 199, 116);
            using (var dotBrush = new SolidBrush(dotColor))
                g.FillEllipse(dotBrush, leftX, e.Bounds.Y + (e.Bounds.Height - dotSize) / 2f, dotSize, dotSize);
            leftX += dotSize + (int)Math.Round(7f * dpi);

            Rectangle nameRect = new Rectangle(leftX, e.Bounds.Y, Math.Max(20, rightLimit - leftX), e.Bounds.Height);
            TextRenderer.DrawText(g, player.Name, nameFont, nameRect, textColor, flags | TextFormatFlags.EndEllipsis);

            if (e.Index < _lstPlayers.Items.Count - 1)
            {
                using (var sepPen = new Pen(Color.FromArgb(28, subColor), 1f))
                    g.DrawLine(sepPen, e.Bounds.X + padX, e.Bounds.Bottom - 1, e.Bounds.Right - padX, e.Bounds.Bottom - 1);
            }
        }

        private void OnServerMessage(Networking.Message message)
        {
            if (!_chatHooked || IsDisposed)
                return;

            var xt = message as XtMessage;
            if (xt == null || xt.Arguments == null || xt.Arguments.Length < 5)
                return;

            string cmd = xt.Command;
            if (string.IsNullOrEmpty(cmd))
                return;

            string rawText = xt.Arguments[4] ?? "";
            if (string.IsNullOrWhiteSpace(rawText))
                return;

            if (rawText.IndexOf("[CodexVoicePing:", StringComparison.Ordinal) >= 0 ||
                rawText.IndexOf("[CodexVoiceReply:", StringComparison.Ordinal) >= 0 ||
                rawText.IndexOf("[CodexVoiceDisconnect]", StringComparison.Ordinal) >= 0)
            {
                return;
            }

            string selfName = _snapshot?.Username;
            ChatEntry entry = null;

            switch (cmd)
            {
                case "chatm":
                    {
                        ChatKind kind = ChatKind.Zone;
                        string tag = null;
                        string body = rawText;

                        int tilde = rawText.IndexOf('~');
                        if (tilde > 0)
                        {
                            string prefix = rawText.Substring(0, tilde).ToLowerInvariant();
                            body = rawText.Substring(tilde + 1);
                            if (prefix == "guild")
                            {
                                kind = ChatKind.Guild;
                                tag = "Guild";
                            }
                            else if (prefix == "party")
                            {
                                kind = ChatKind.Party;
                                tag = "Party";
                            }
                            else if (prefix == "moderator" || prefix == "mod")
                            {
                                kind = ChatKind.Mod;
                                tag = "MOD";
                            }
                            else if (prefix == "server" || prefix == "admin")
                            {
                                kind = ChatKind.System;
                                tag = "SYS";
                            }
                        }

                        string rawSender = xt.Arguments.Length > 5 ? (xt.Arguments[5] ?? "") : "";
                        int senderTilde = rawSender.IndexOf('~');
                        string sender = (senderTilde >= 0 ? rawSender.Substring(senderTilde + 1) : rawSender).Trim();

                        entry = new ChatEntry
                        {
                            Time = DateTime.Now,
                            Kind = kind,
                            Tag = tag,
                            Sender = sender,
                            Text = body,
                            IsSelf = !string.IsNullOrEmpty(selfName) && sender.Equals(selfName, StringComparison.OrdinalIgnoreCase)
                        };
                        break;
                    }
                case "whisper":
                    {
                        string from = xt.Arguments.Length > 5 ? (xt.Arguments[5] ?? "").Trim() : "";
                        string to = xt.Arguments.Length > 6 ? (xt.Arguments[6] ?? "").Trim() : "";
                        bool fromMe = !string.IsNullOrEmpty(selfName) && from.Equals(selfName, StringComparison.OrdinalIgnoreCase);
                        if (!fromMe && !string.IsNullOrEmpty(from))
                            _lastWhisperFrom = from;
                        entry = new ChatEntry
                        {
                            Time = DateTime.Now,
                            Kind = ChatKind.Whisper,
                            Tag = fromMe ? "To" : "From",
                            Sender = fromMe ? to : from,
                            Text = rawText,
                            IsSelf = fromMe
                        };
                        break;
                    }
                case "warning":
                case "message":
                    {
                        entry = new ChatEntry
                        {
                            Time = DateTime.Now,
                            Kind = ChatKind.System,
                            Tag = "SYS",
                            Sender = "",
                            Text = rawText,
                            IsSelf = false
                        };
                        break;
                    }
            }

            if (entry != null)
            {
                EnqueueChatEntry(entry);
            }
        }

        private void EnqueueChatEntry(ChatEntry entry)
        {
            lock (_chatLock)
            {
                _pendingChat.Enqueue(entry);
                while (_pendingChat.Count > MaxChatEntries)
                    _pendingChat.Dequeue();
            }
            ScheduleChatFlush();
        }

        private void ScheduleChatFlush()
        {
            if (_pausedByWindow || IsDisposed || !IsHandleCreated || !Visible)
                return;

            if (Interlocked.CompareExchange(ref _chatFlushPending, 1, 0) != 0)
                return;

            try
            {
                BeginInvoke(new Action(FlushPendingChatOnUi));
            }
            catch
            {
                Interlocked.Exchange(ref _chatFlushPending, 0);
            }
        }

        private void FlushPendingChatOnUi()
        {
            Interlocked.Exchange(ref _chatFlushPending, 0);
            if (IsDisposed || _rtbChat == null || _rtbChat.IsDisposed)
                return;

            List<ChatEntry> incoming = null;
            lock (_chatLock)
            {
                if (_pendingChat.Count > 0)
                {
                    incoming = new List<ChatEntry>(_pendingChat.Count);
                    while (_pendingChat.Count > 0)
                        incoming.Add(_pendingChat.Dequeue());
                }
            }

            if ((incoming == null || incoming.Count == 0) && !_chatNeedsRebuild)
                return;

            bool scrollToEnd = IsChatNearBottom();
            bool addedAny = false;

            if (incoming != null && incoming.Count > 0)
            {
                foreach (var entry in incoming)
                {
                    _chatHistory.Add(entry);
                    if (entry.IsSelf)
                        scrollToEnd = true;
                }
                addedAny = true;
            }

            if (_chatHistory.Count > MaxChatEntries)
            {
                _chatHistory.RemoveRange(0, _chatHistory.Count - MaxChatEntries);
                _chatNeedsRebuild = true;
            }

            if (_chatHistory.Count == 0)
            {
                _chatNeedsRebuild = false;
                _rtbChat.Clear();
                _rtbChat.Visible = false;
                Invalidate(_chatCardRect);
                return;
            }

            if (!_rtbChat.Visible)
            {
                _rtbChat.Visible = true;
                Invalidate(_chatCardRect);
            }

            NativePoint savedScroll = default;
            if (!scrollToEnd)
                SendMessage(_rtbChat.Handle, EM_GETSCROLLPOS, IntPtr.Zero, ref savedScroll);

            if (_chatNeedsRebuild)
            {
                _chatNeedsRebuild = false;
                _rtbChat.Clear();
                foreach (var entry in _chatHistory)
                    AppendChatEntryToBox(entry);
            }
            else if (addedAny)
            {
                foreach (var entry in incoming)
                    AppendChatEntryToBox(entry);
            }

            if (scrollToEnd)
            {
                _rtbChat.SelectionStart = _rtbChat.TextLength;
                _rtbChat.ScrollToCaret();
            }
            else
            {
                SendMessage(_rtbChat.Handle, EM_SETSCROLLPOS, IntPtr.Zero, ref savedScroll);
            }
        }

        private bool IsChatNearBottom()
        {
            if (!_rtbChat.IsHandleCreated || _rtbChat.TextLength == 0)
                return true;

            try
            {
                var si = new SCROLLINFO
                {
                    cbSize = (uint)Marshal.SizeOf(typeof(SCROLLINFO)),
                    fMask = 0x17 // SIF_ALL
                };
                if (!GetScrollInfo(_rtbChat.Handle, SB_VERT, ref si))
                    return true;
                if (si.nMax <= (int)si.nPage)
                    return true;
                return (si.nPos + (int)si.nPage) >= (si.nMax - 12);
            }
            catch
            {
                return true;
            }
        }

        private void AppendChatEntryToBox(ChatEntry entry)
        {
            if (_rtbChat.TextLength > 0)
                _rtbChat.AppendText("\n");

            Font regular = _chatFont ?? Font;
            Font bold = _chatBoldFont ?? Font;
            Color muted = Color.FromArgb(138, 138, 148);
            Color bodyColor = Color.FromArgb(242, 242, 246);
            Color accent = UISkinManager.AccentColor;

            AppendColoredSegment($"[{entry.Time:HH:mm}] ", muted, regular);

            Color channelBodyColor = bodyColor;
            if (!string.IsNullOrEmpty(entry.Tag))
            {
                Color tagColor;
                switch (entry.Kind)
                {
                    case ChatKind.Guild:
                        tagColor = GuildChatColor;
                        channelBodyColor = GuildChatColor;
                        break;
                    case ChatKind.Party:
                        tagColor = PartyChatColor;
                        channelBodyColor = PartyChatColor;
                        break;
                    case ChatKind.Whisper:
                        tagColor = WhisperChatColor;
                        channelBodyColor = WhisperChatColor;
                        break;
                    case ChatKind.Mod:
                        tagColor = Color.FromArgb(242, 201, 76);
                        break;
                    default:
                        tagColor = Color.FromArgb(242, 170, 76);
                        break;
                }
                AppendColoredSegment($"[{entry.Tag}] ", tagColor, bold);
            }

            if (!string.IsNullOrEmpty(entry.Sender))
            {
                Color senderColor;
                switch (entry.Kind)
                {
                    case ChatKind.Party:
                        senderColor = PartyChatColor;
                        break;
                    case ChatKind.Guild:
                        senderColor = GuildChatColor;
                        break;
                    case ChatKind.Whisper:
                        senderColor = WhisperChatColor;
                        break;
                    default:
                        senderColor = entry.IsSelf ? accent : Color.FromArgb(228, 228, 236);
                        break;
                }
                AppendColoredSegment($"{entry.Sender}: ", senderColor, bold);
            }

            AppendColoredSegment(entry.Text ?? "", entry.Kind == ChatKind.System ? Color.FromArgb(242, 201, 76) : channelBodyColor, regular);
        }

        private void AppendColoredSegment(string text, Color color, Font font)
        {
            if (string.IsNullOrEmpty(text))
                return;
            _rtbChat.SelectionStart = _rtbChat.TextLength;
            _rtbChat.SelectionLength = 0;
            _rtbChat.SelectionColor = color;
            _rtbChat.SelectionFont = font;
            _rtbChat.AppendText(text);
        }

        private void ClearChatHistory()
        {
            lock (_chatLock)
            {
                _pendingChat.Clear();
            }
            _chatHistory.Clear();
            _chatNeedsRebuild = false;
            _rtbChat.Clear();
            _rtbChat.Visible = false;
            Invalidate(_chatCardRect);
        }

        private Button CreateChatChannelButton(string label, ChatSendChannel channel)
        {
            var btn = new Button
            {
                Text = label,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                TabStop = false,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };
            btn.FlatAppearance.BorderSize = 0;
            btn.Click += (s, e) =>
            {
                bool resetWhisper = channel == ChatSendChannel.Whisper &&
                                    _chatChannel == ChatSendChannel.Whisper &&
                                    !string.IsNullOrEmpty(_whisperTarget);
                SelectChatChannel(channel, focusInput: true, resetWhisperTarget: resetWhisper);
            };
            return btn;
        }

        private void SelectChatChannel(ChatSendChannel channel, bool focusInput, bool resetWhisperTarget = false)
        {
            _chatChannel = channel;
            if (channel == ChatSendChannel.Whisper)
            {
                if (resetWhisperTarget)
                {
                    _whisperTarget = "";
                }
                else if (string.IsNullOrEmpty(_whisperTarget) && !string.IsNullOrEmpty(_lastWhisperFrom))
                {
                    _whisperTarget = _lastWhisperFrom;
                }
            }
            UpdateChatChannelButtonsVisual();
            RefreshChatPlaceholderIfIdle();
            if (focusInput && _txtChat != null && !_txtChat.IsDisposed)
            {
                _txtChat.Focus();
            }
        }

        private Color GetActiveChannelInputColor()
        {
            switch (_chatChannel)
            {
                case ChatSendChannel.Party:
                    return PartyChatColor;
                case ChatSendChannel.Guild:
                    return GuildChatColor;
                case ChatSendChannel.Whisper:
                    return WhisperChatColor;
                default:
                    return UISkinManager.TextColor;
            }
        }

        private void UpdateChatChannelButtonsVisual()
        {
            ApplyChannelButtonStyle(_btnChZone, _chatChannel == ChatSendChannel.Zone, Color.FromArgb(62, 102, 148), Color.White);
            ApplyChannelButtonStyle(_btnChParty, _chatChannel == ChatSendChannel.Party, Color.FromArgb(32, 138, 176), Color.White);
            ApplyChannelButtonStyle(_btnChGuild, _chatChannel == ChatSendChannel.Guild, Color.FromArgb(28, 148, 42), Color.White);
            ApplyChannelButtonStyle(_btnChWhisper, _chatChannel == ChatSendChannel.Whisper, Color.FromArgb(198, 66, 148), Color.White);

            if (_lblChatPrefix != null && !_lblChatPrefix.IsDisposed)
            {
                switch (_chatChannel)
                {
                    case ChatSendChannel.Party:
                        _lblChatPrefix.Text = "[Party]";
                        _lblChatPrefix.ForeColor = PartyChatColor;
                        _lblChatPrefix.Visible = true;
                        break;
                    case ChatSendChannel.Guild:
                        _lblChatPrefix.Text = "[Guild]";
                        _lblChatPrefix.ForeColor = GuildChatColor;
                        _lblChatPrefix.Visible = true;
                        break;
                    case ChatSendChannel.Whisper:
                        _lblChatPrefix.Text = string.IsNullOrEmpty(_whisperTarget) ? "[Whisper]" : $"[To {_whisperTarget}]";
                        _lblChatPrefix.ForeColor = WhisperChatColor;
                        _lblChatPrefix.Visible = true;
                        break;
                    default:
                        _lblChatPrefix.Text = "";
                        _lblChatPrefix.Visible = false;
                        break;
                }
            }

            if (_txtChat != null && !_txtChat.IsDisposed)
            {
                _txtChat.ForeColor = _isChatPlaceholderActive ? UISkinManager.SecondaryTextColor : GetActiveChannelInputColor();
            }

            LayoutChatInnerControls();
        }

        private void ApplyChannelButtonStyle(Button btn, bool active, Color activeBg, Color activeFg)
        {
            if (btn == null || btn.IsDisposed)
                return;

            Color inactiveBg = Color.FromArgb(38, 38, 46);
            btn.BackColor = active ? activeBg : inactiveBg;
            btn.ForeColor = active ? activeFg : UISkinManager.SecondaryTextColor;
            btn.FlatAppearance.MouseOverBackColor = active ? activeBg : UISkinManager.HoverColor;
            btn.FlatAppearance.MouseDownBackColor = active ? activeBg : UISkinManager.PressedColor;
            if (_miniBtnFont != null)
                btn.Font = _miniBtnFont;
        }

        private string GetChatPlaceholder()
        {
            switch (_chatChannel)
            {
                case ChatSendChannel.Party:
                    return "Type party message...";
                case ChatSendChannel.Guild:
                    return "Type guild message...";
                case ChatSendChannel.Whisper:
                    return string.IsNullOrEmpty(_whisperTarget)
                        ? "<name> <message>"
                        : "Type whisper message...";
                default:
                    return ChatPlaceholder;
            }
        }

        private void RefreshChatPlaceholderIfIdle()
        {
            if (_txtChat == null || _txtChat.IsDisposed)
                return;

            if (_isChatPlaceholderActive)
            {
                _suppressChatTextChanged = true;
                try
                {
                    _txtChat.ForeColor = UISkinManager.SecondaryTextColor;
                    _txtChat.Text = GetChatPlaceholder();
                }
                finally
                {
                    _suppressChatTextChanged = false;
                }
            }
            else
            {
                _txtChat.ForeColor = GetActiveChannelInputColor();
            }
        }

        private void ParseWhisperCommand(string rest, out string target, out string message)
        {
            target = "";
            message = "";
            string trimmed = (rest ?? "").Trim();
            if (trimmed.Length == 0)
                return;

            // Match multi-word room player or last whisper sender first
            var candidates = new List<string>();
            if (!string.IsNullOrEmpty(_whisperTarget))
                candidates.Add(_whisperTarget);
            if (!string.IsNullOrEmpty(_lastWhisperFrom))
                candidates.Add(_lastWhisperFrom);
            try
            {
                var snapPlayers = _roomPlayers;
                if (snapPlayers != null)
                {
                    foreach (var p in snapPlayers)
                    {
                        if (p != null && !string.IsNullOrEmpty(p.Name))
                            candidates.Add(p.Name);
                    }
                }
            }
            catch { }

            string bestMatch = null;
            foreach (string cand in candidates)
            {
                if (string.IsNullOrEmpty(cand)) continue;
                if (trimmed.Equals(cand, StringComparison.OrdinalIgnoreCase) ||
                    (trimmed.StartsWith(cand + " ", StringComparison.OrdinalIgnoreCase)))
                {
                    if (bestMatch == null || cand.Length > bestMatch.Length)
                        bestMatch = cand;
                }
            }

            if (bestMatch != null)
            {
                target = bestMatch;
                message = trimmed.Length > bestMatch.Length ? trimmed.Substring(bestMatch.Length).Trim() : "";
                return;
            }

            int sp = trimmed.IndexOf(' ');
            if (sp < 0)
            {
                target = trimmed;
                message = "";
            }
            else
            {
                target = trimmed.Substring(0, sp).Trim();
                message = trimmed.Substring(sp + 1).Trim();
            }
        }

        private void AppendSystemChatNotice(string text)
        {
            EnqueueChatEntry(new ChatEntry
            {
                Time = DateTime.Now,
                Kind = ChatKind.System,
                Tag = "SYS",
                Sender = "",
                Text = text
            });
        }

        private void SendChatMessage()
        {
            if (_isChatPlaceholderActive)
                return;

            string raw = (_txtChat.Text ?? "").Replace("\r", " ").Replace("\n", " ").Replace("%", " ").Trim();
            if (raw.Length == 0)
                return;

            // Slash command handling: /s, /p, /g, /w
            ChatSendChannel sendChannel = _chatChannel;
            string sendTarget = _whisperTarget;
            string msg = raw;

            if (raw.StartsWith("/"))
            {
                int sp = raw.IndexOf(' ');
                string cmd = (sp < 0 ? raw : raw.Substring(0, sp)).ToLowerInvariant();
                string rest = sp < 0 ? "" : raw.Substring(sp + 1).Trim();

                if (cmd == "/s")
                {
                    SelectChatChannel(ChatSendChannel.Zone, focusInput: false);
                    sendChannel = ChatSendChannel.Zone;
                    if (rest.Length == 0)
                    {
                        _txtChat.Text = "";
                        _txtChat.Focus();
                        return;
                    }
                    msg = rest;
                }
                else if (cmd == "/p")
                {
                    SelectChatChannel(ChatSendChannel.Party, focusInput: false);
                    sendChannel = ChatSendChannel.Party;
                    if (rest.Length == 0)
                    {
                        _txtChat.Text = "";
                        _txtChat.Focus();
                        return;
                    }
                    msg = rest;
                }
                else if (cmd == "/g")
                {
                    SelectChatChannel(ChatSendChannel.Guild, focusInput: false);
                    sendChannel = ChatSendChannel.Guild;
                    if (rest.Length == 0)
                    {
                        _txtChat.Text = "";
                        _txtChat.Focus();
                        return;
                    }
                    msg = rest;
                }
                else if (cmd == "/w")
                {
                    if (rest.Length == 0)
                    {
                        SelectChatChannel(ChatSendChannel.Whisper, focusInput: false, resetWhisperTarget: true);
                        _txtChat.Text = "";
                        _txtChat.Focus();
                        return;
                    }

                    string wTarget;
                    string wMsg;
                    ParseWhisperCommand(rest, out wTarget, out wMsg);
                    if (!string.IsNullOrEmpty(wTarget))
                    {
                        _whisperTarget = wTarget;
                        sendTarget = wTarget;
                    }
                    SelectChatChannel(ChatSendChannel.Whisper, focusInput: false);
                    sendChannel = ChatSendChannel.Whisper;

                    if (wMsg.Length == 0)
                    {
                        _txtChat.Text = "";
                        _txtChat.Focus();
                        return;
                    }
                    msg = wMsg;
                }
            }

            if (sendChannel == ChatSendChannel.Whisper && string.IsNullOrEmpty(sendTarget))
            {
                string wTarget;
                string wMsg;
                ParseWhisperCommand(msg, out wTarget, out wMsg);
                if (!string.IsNullOrEmpty(wTarget))
                {
                    _whisperTarget = wTarget;
                    sendTarget = wTarget;
                    UpdateChatChannelButtonsVisual();
                    if (wMsg.Length == 0)
                    {
                        _txtChat.Text = "";
                        _txtChat.Focus();
                        return;
                    }
                    msg = wMsg;
                }
                else
                {
                    AppendSystemChatNotice("Select whisper target first: /w <player> <message>");
                    return;
                }
            }

            if (msg.Length > MaxChatLength)
                msg = msg.Substring(0, MaxChatLength);

            if (!_snapshot.IsLoggedIn)
            {
                AppendSystemChatNotice("Login first to send chat messages.");
                return;
            }

            _txtChat.Text = "";
            _txtChat.Focus();

            string finalMsg = msg;
            string finalTarget = sendTarget;
            ChatSendChannel finalChannel = sendChannel;
            Task.Run(async () =>
            {
                try
                {
                    int roomId = 1;
                    try
                    {
                        int cur = World.RoomId;
                        if (cur > 0) roomId = cur;
                    }
                    catch { }

                    string packet;
                    switch (finalChannel)
                    {
                        case ChatSendChannel.Party:
                            packet = $"%xt%zm%message%{roomId}%{finalMsg}%party%";
                            break;
                        case ChatSendChannel.Guild:
                            packet = $"%xt%zm%message%{roomId}%{finalMsg}%guild%";
                            break;
                        case ChatSendChannel.Whisper:
                            packet = $"%xt%zm%whisper%{roomId}%{finalMsg}%{finalTarget}%";
                            break;
                        default:
                            packet = $"%xt%zm%message%{roomId}%{finalMsg}%zone%";
                            break;
                    }

                    await Proxy.Instance.SendToServer(packet).ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    AppendSystemChatNotice($"Send failed: {ex.Message}");
                }
            });
        }

        private static List<TrackedItem> ReadTrackedItems()
        {
            var result = new List<TrackedItem>();
            try
            {
                List<TempItem> tempItems = Player.TempInventory?.Items;
                if (tempItems != null)
                {
                    foreach (var t in tempItems)
                    {
                        if (t == null || string.IsNullOrWhiteSpace(t.Name))
                            continue;
                        result.Add(new TrackedItem
                        {
                            Id = t.Id,
                            Name = t.Name.Trim(),
                            Quantity = Math.Max(0, t.Quantity),
                            MaxStack = Math.Max(1, t.MaxStack),
                            IsTemp = true,
                            IsEquipped = false,
                            Category = t.Type ?? "Temp"
                        });
                    }
                }
            }
            catch { }

            try
            {
                List<InventoryItem> invItems = Player.Inventory?.Items;
                if (invItems != null)
                {
                    foreach (var it in invItems)
                    {
                        if (it == null || string.IsNullOrWhiteSpace(it.Name))
                            continue;
                        result.Add(new TrackedItem
                        {
                            Id = it.Id,
                            Name = it.Name.Trim(),
                            Quantity = Math.Max(0, it.Quantity),
                            MaxStack = Math.Max(1, it.MaxStack),
                            IsTemp = false,
                            IsEquipped = it.IsEquipped,
                            Category = it.Category ?? ""
                        });
                    }
                }
            }
            catch { }

            return result;
        }

        private void RefreshFilteredList(bool forceRedraw)
        {
            if (_lstItems == null || _lstItems.IsDisposed)
                return;

            List<TrackedItem> source = _allItems ?? new List<TrackedItem>();
            string query = _searchQuery;

            List<TrackedItem> filtered;
            string nextSummary;
            if (string.IsNullOrEmpty(query))
            {
                filtered = new List<TrackedItem>();
                nextSummary = "Idle";
            }
            else
            {
                filtered = source
                    .Where(x => x.Name.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)
                    .OrderByDescending(x => x.Name.StartsWith(query, StringComparison.OrdinalIgnoreCase))
                    .ThenByDescending(x => x.IsTemp)
                    .ThenBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
                    .ToList();

                nextSummary = _inventoryFetchRequested && source.Count == 0
                    ? "Searching..."
                    : $"{filtered.Count} match{(filtered.Count == 1 ? "" : "es")}";
            }

            bool changed = forceRedraw
                || !string.Equals(_inventorySummaryText, nextSummary, StringComparison.Ordinal)
                || filtered.Count != _displayedItems.Count;

            if (!changed)
            {
                for (int i = 0; i < filtered.Count; i++)
                {
                    if (!filtered[i].Equals(_displayedItems[i]))
                    {
                        changed = true;
                        break;
                    }
                }
            }

            if (!changed)
                return;

            _inventorySummaryText = nextSummary;
            _displayedItems = filtered;

            int prevTopIndex = _lstItems.TopIndex;
            TrackedItem prevSelected = _lstItems.SelectedItem as TrackedItem;

            _lstItems.BeginUpdate();
            try
            {
                _lstItems.Items.Clear();
                foreach (var item in filtered)
                {
                    _lstItems.Items.Add(item);
                }

                if (prevSelected != null)
                {
                    int idx = filtered.FindIndex(x => x.Id == prevSelected.Id && x.IsTemp == prevSelected.IsTemp && string.Equals(x.Name, prevSelected.Name, StringComparison.OrdinalIgnoreCase));
                    if (idx >= 0)
                        _lstItems.SelectedIndex = idx;
                }

                if (prevTopIndex >= 0 && prevTopIndex < _lstItems.Items.Count)
                    _lstItems.TopIndex = prevTopIndex;
            }
            finally
            {
                _lstItems.EndUpdate();
            }

            _lstItems.Visible = filtered.Count > 0;
            Invalidate(_inventoryCardRect);
        }

        private void LstItems_DrawItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= _lstItems.Items.Count)
                return;

            var item = _lstItems.Items[e.Index] as TrackedItem;
            if (item == null)
                return;

            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float dpi = CodexThemeEngine.GetDpiScale(this);

            bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
            Color cardBg = CodexThemeEngine.GetCardSurfaceColor();
            Color rowBg = selected ? UISkinManager.HoverColor : cardBg;
            Color textColor = UISkinManager.TextColor;
            Color subColor = UISkinManager.SecondaryTextColor;
            Color accent = UISkinManager.AccentColor;

            using (var bgBrush = new SolidBrush(rowBg))
                g.FillRectangle(bgBrush, e.Bounds);

            if (selected)
            {
                Rectangle pill = new Rectangle(e.Bounds.X + 1, e.Bounds.Y + 1, Math.Max(4, e.Bounds.Width - 2), Math.Max(4, e.Bounds.Height - 2));
                DrawRoundedFill(g, pill, UISkinManager.HoverColor, (int)Math.Round(4f * dpi));
            }

            const TextFormatFlags flags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter;
            Font nameFont = _rowNameFont ?? Font;
            Font qtyFont = _rowQtyFont ?? Font;
            Font tagFont = _rowTagFont ?? Font;

            string qtyText = item.MaxStack > 1
                ? $"{item.Quantity.ToString("N0", CultureInfo.InvariantCulture)} / {item.MaxStack.ToString("N0", CultureInfo.InvariantCulture)}"
                : $"x{item.Quantity.ToString("N0", CultureInfo.InvariantCulture)}";

            bool isMaxed = item.MaxStack > 1 && item.Quantity >= item.MaxStack;
            Color qtyColor = isMaxed
                ? Color.FromArgb(72, 199, 116)
                : item.IsTemp
                    ? Color.FromArgb(242, 201, 76)
                    : accent;

            int padX = (int)Math.Round(6f * dpi);
            Size qtySize = TextRenderer.MeasureText(g, qtyText, qtyFont, Size.Empty, flags);
            Rectangle qtyRect = new Rectangle(
                e.Bounds.Right - padX - qtySize.Width,
                e.Bounds.Y,
                qtySize.Width,
                e.Bounds.Height);
            TextRenderer.DrawText(g, qtyText, qtyFont, qtyRect, qtyColor, flags);

            int rightLimit = qtyRect.Left - (int)Math.Round(8f * dpi);
            int leftX = e.Bounds.X + padX;

            if (item.IsTemp || item.IsEquipped)
            {
                string tag = item.IsTemp ? "TEMP" : "EQ";
                Color tagBg = item.IsTemp
                    ? Color.FromArgb(68, 56, 26)
                    : Color.FromArgb(24, 52, 82);
                Color tagFg = item.IsTemp
                    ? Color.FromArgb(242, 201, 76)
                    : accent;

                Size tagSize = TextRenderer.MeasureText(g, tag, tagFont, Size.Empty, flags);
                int tw = tagSize.Width + (int)Math.Round(8f * dpi);
                int th = Math.Min(e.Bounds.Height - 4, tagSize.Height + (int)Math.Round(2f * dpi));
                Rectangle tagRect = new Rectangle(leftX, e.Bounds.Y + (e.Bounds.Height - th) / 2, tw, th);
                DrawRoundedFill(g, tagRect, tagBg, (int)Math.Round(3f * dpi));
                TextRenderer.DrawText(g, tag, tagFont, tagRect, tagFg, flags | TextFormatFlags.HorizontalCenter);
                leftX = tagRect.Right + (int)Math.Round(6f * dpi);
            }

            int nameW = Math.Max(20, rightLimit - leftX);
            Rectangle nameRect = new Rectangle(leftX, e.Bounds.Y, nameW, e.Bounds.Height);
            TextRenderer.DrawText(g, item.Name, nameFont, nameRect, textColor, flags | TextFormatFlags.EndEllipsis);

            // Subtle bottom row separator
            if (e.Index < _lstItems.Items.Count - 1)
            {
                using (var sepPen = new Pen(Color.FromArgb(32, subColor), 1f))
                    g.DrawLine(sepPen, e.Bounds.X + padX, e.Bounds.Bottom - 1, e.Bounds.Right - padX, e.Bounds.Bottom - 1);
            }
        }

        private int _targetMapId;
        private int _knownMaxHp;
        private string _targetMap, _targetCell, _monsterName;

        private void ReadTargetHealth(HudSnapshot snap)
        {
            int id = 0;
            try { id = Player.CurrentTargetId; } catch { }
            if (id != _targetMapId || snap.Map != _targetMap || snap.Cell != _targetCell || snap.TargetName != _monsterName)
                _knownMaxHp = 0;
            _targetMapId = id;
            _targetMap = snap.Map;
            _targetCell = snap.Cell;
            _monsterName = snap.TargetName;
            int hp = -1, max = 0;
            try { hp = Player.GetTargetHealth(); } catch { }
            try
            {
                string raw = Flash.GetGameObject("world.myAvatar.target.objData.intHPMax");
                if (raw != null) LenientIntConverter.TryParse(raw.Trim('"'), out max);
            }
            catch { }
            if (max <= 0 && id > 0)
            {
                max = _knownMaxHp;
                if (max <= 0)
                {
                    try
                    {
                        string raw = Flash.GetGameObject("world.monTree." + id + ".intHPMax");
                        if (raw != null) LenientIntConverter.TryParse(raw.Trim('"'), out max);
                    }
                    catch { }
                }
            }
            if (max <= 0 || max < hp || hp < 0)
            {
                try
                {
                    var visible = World.VisibleMonsters;
                    var match = visible?.FirstOrDefault(m => m != null && id > 0 && m.MonMapID == id);
                    if (match == null && visible != null)
                    {
                        var same = visible.Where(m => m != null && string.Equals(m.Name, snap.TargetName,
                            StringComparison.OrdinalIgnoreCase)).ToList();
                        if (same.Count > 0 && same.All(m => m.MaxHealth == same[0].MaxHealth))
                        {
                            max = same[0].MaxHealth;
                            if (same.Count == 1) match = same[0];
                        }
                    }
                    if (match != null)
                    {
                        if (match.MaxHealth > 0) max = match.MaxHealth;
                        if (hp < 0) hp = match.Health;
                    }
                }
                catch { }
            }
            snap.TargetHp = Math.Max(0, hp);
            _knownMaxHp = snap.TargetHpMax = hp >= 0 && max >= hp ? max : 0;
        }

        private HudSnapshot ReadSnapshot()
        {
            var snap = new HudSnapshot();
            bool loggedIn = false;
            try { loggedIn = Player.IsLoggedIn; } catch { }
            snap.IsLoggedIn = loggedIn;
            if (!loggedIn)
            {
                snap.Username = "Not Logged In";
                snap.ClassName = "";
                return snap;
            }

            try { snap.Username = CleanText(Player.Username, "-"); } catch { }
            try { snap.ClassName = CleanText(Player.EquippedClass, "-"); } catch { }
            try { snap.Map = CleanText(Player.Map, "-"); } catch { }
            try { snap.AreaName = CleanText(Flash.GetGameObject("world.strAreaName"), snap.Map); } catch { snap.AreaName = snap.Map; }
            try { snap.Cell = CleanText(Player.Cell, "-"); } catch { }
            try { snap.Hp = Math.Max(0, Player.Health); } catch { }
            try { snap.HpMax = Math.Max(0, Player.HealthMax); } catch { }
            try { snap.Mp = Math.Max(0, Player.Mana); } catch { }
            try { snap.MpMax = Math.Max(0, Player.ManaMax); } catch { }

            bool hasTarget = false;
            try { hasTarget = Player.HasTarget; } catch { }
            if (hasTarget)
            {
                string tName = null;
                try { tName = CleanText(Player.GetTargetName, null); } catch { }
                if (!string.IsNullOrEmpty(tName))
                {
                    snap.HasTarget = true;
                    snap.TargetName = tName;
                    ReadTargetHealth(snap);
                }
            }
            if (!snap.HasTarget) _knownMaxHp = 0;

            return snap;
        }

        private static string CleanText(string value, string fallback)
        {
            if (string.IsNullOrWhiteSpace(value))
                return fallback;
            string trimmed = value.Trim().Trim('"');
            if (string.IsNullOrEmpty(trimmed) || trimmed.Equals("null", StringComparison.OrdinalIgnoreCase) || trimmed.Equals("undefined", StringComparison.OrdinalIgnoreCase))
                return fallback;
            return trimmed;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Color bg = UISkinManager.BaseColor;
            Color cardBg = CodexThemeEngine.GetCardSurfaceColor();
            Color border = UISkinManager.BorderColor;
            Color text = Color.FromArgb(248, 248, 250);
            Color subText = Color.FromArgb(182, 182, 190);
            Color accent = UISkinManager.AccentColor;

            using (var bgBrush = new SolidBrush(bg))
                g.FillRectangle(bgBrush, ClientRectangle);

            float dpi = CodexThemeEngine.GetDpiScale(this);
            if (_playerCardRect.Width <= 0)
                LayoutOverlayControls();

            int pad = (int)Math.Round(11f * dpi);
            int innerW = Math.Max(40, _playerCardRect.Width - pad * 2);

            string fontFamily = HudFontFamily;
            HudSnapshot snap = _snapshot;
            const TextFormatFlags textFlags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;

            var headerFont = CodexThemeEngine.GetCachedFontByFamily(fontFamily, 9.5f, FontStyle.Bold);
            var sectionFont = CodexThemeEngine.GetCachedFontByFamily(fontFamily, 7.25f, FontStyle.Bold);
            var titleFont = CodexThemeEngine.GetCachedFontByFamily(fontFamily, 10f, FontStyle.Bold);
            var badgeFont = CodexThemeEngine.GetCachedFontByFamily(fontFamily, 7.75f, FontStyle.Bold);
            var subFont = CodexThemeEngine.GetCachedFontByFamily(fontFamily, 8f, FontStyle.Regular);
            var barLabelFont = CodexThemeEngine.GetCachedFontByFamily(fontFamily, 8f, FontStyle.Bold);
            var barValueFont = CodexThemeEngine.GetCachedFontByFamily(fontFamily, 8.25f, FontStyle.Bold);
            {
                // Header: ● SUPER LAG KILLER
                string headerText = "SUPER LAG KILLER";
                Size headerSize = TextRenderer.MeasureText(g, headerText, headerFont, Size.Empty, textFlags);
                int dotSize = (int)Math.Round(7f * dpi);
                int dotGap = (int)Math.Round(6f * dpi);
                int headerTotalW = dotSize + dotGap + headerSize.Width;
                int hx = (ClientSize.Width - headerTotalW) / 2;
                int hy = _layoutHeaderTopY + ((int)Math.Round(20f * dpi) - headerSize.Height) / 2;

                using (var dotBrush = new SolidBrush(accent))
                    g.FillEllipse(dotBrush, hx, hy + (headerSize.Height - dotSize) / 2f, dotSize, dotSize);
                TextRenderer.DrawText(g, headerText, headerFont, new Point(hx + dotSize + dotGap, hy), text, textFlags);

                // Player Card
                Rectangle playerRect = _playerCardRect;
                DrawRoundedCard(g, playerRect, cardBg, border, (int)Math.Round(7f * dpi));

                int py = playerRect.Y + (int)Math.Round(8f * dpi);

                TextRenderer.DrawText(g, "PLAYER", sectionFont, new Point(playerRect.X + pad, py), subText, textFlags);
                py += (int)Math.Round(14f * dpi);

                // Username + Class badge
                int badgeLeftLimit = playerRect.Right - pad;
                if (!string.IsNullOrEmpty(snap.ClassName))
                {
                    string badgeText = snap.ClassName.ToUpperInvariant();
                    Size bSize = TextRenderer.MeasureText(g, badgeText, badgeFont, Size.Empty, textFlags);
                    int bw = Math.Min((int)Math.Round(playerRect.Width * 0.52f), bSize.Width + (int)Math.Round(12f * dpi));
                    int bh = bSize.Height + (int)Math.Round(4f * dpi);
                    Rectangle badgeRect = new Rectangle(playerRect.Right - pad - bw, py - (int)Math.Round(1f * dpi), bw, bh);
                    badgeLeftLimit = badgeRect.Left - (int)Math.Round(6f * dpi);
                    DrawRoundedCard(g, badgeRect, UISkinManager.NormalColor, border, (int)Math.Round(4f * dpi));
                    TextRenderer.DrawText(g, badgeText, badgeFont,
                        new Rectangle(badgeRect.X + 4, badgeRect.Y, Math.Max(8, badgeRect.Width - 8), badgeRect.Height),
                        accent, textFlags | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
                }
                Rectangle userRect = new Rectangle(playerRect.X + pad, py, Math.Max(20, badgeLeftLimit - (playerRect.X + pad)), (int)Math.Round(18f * dpi));
                TextRenderer.DrawText(g, snap.Username, titleFont, userRect, text, textFlags | TextFormatFlags.EndEllipsis);

                py += (int)Math.Round(20f * dpi);

                // Player HP Bar
                float hpRatio = snap.HpMax > 0 ? Math.Min(1f, Math.Max(0f, (float)snap.Hp / snap.HpMax)) : 0f;
                Color hpColor = hpRatio < 0.25f
                    ? Color.FromArgb(235, 87, 87)
                    : hpRatio < 0.50f
                        ? Color.FromArgb(242, 201, 76)
                        : Color.FromArgb(72, 199, 116);
                string hpVal = snap.HpMax > 0
                    ? $"{snap.Hp.ToString("N0", CultureInfo.InvariantCulture)} / {snap.HpMax.ToString("N0", CultureInfo.InvariantCulture)}"
                    : snap.Hp.ToString("N0", CultureInfo.InvariantCulture);
                DrawStatBar(g, playerRect.X + pad, py, innerW, dpi, "HP", hpVal, hpRatio, hpColor, text, subText, barLabelFont, barValueFont);

                py += (int)Math.Round(20f * dpi);

                // Player MP Bar (always AQW blue regardless of UI Skin accent)
                float mpRatio = snap.MpMax > 0 ? Math.Min(1f, Math.Max(0f, (float)snap.Mp / snap.MpMax)) : 0f;
                string mpVal = snap.MpMax > 0
                    ? $"{snap.Mp.ToString("N0", CultureInfo.InvariantCulture)} / {snap.MpMax.ToString("N0", CultureInfo.InvariantCulture)}"
                    : snap.Mp.ToString("N0", CultureInfo.InvariantCulture);
                DrawStatBar(g, playerRect.X + pad, py, innerW, dpi, "MP", mpVal, mpRatio, ManaBlueColor, text, subText, barLabelFont, barValueFont);

                // Target Card
                Rectangle targetRect = _targetCardRect;
                DrawRoundedCard(g, targetRect, cardBg, border, (int)Math.Round(7f * dpi));

                int ty = targetRect.Y + (int)Math.Round(8f * dpi);
                TextRenderer.DrawText(g, "TARGET", sectionFont, new Point(targetRect.X + pad, ty), subText, textFlags);
                ty += (int)Math.Round(14f * dpi);

                TextRenderer.DrawText(g, snap.HasTarget ? snap.TargetName : "No Target", titleFont,
                    new Rectangle(targetRect.X + pad, ty, innerW, (int)Math.Round(18f * dpi)), snap.HasTarget ? text : subText, textFlags | TextFormatFlags.EndEllipsis);
                ty += (int)Math.Round(22f * dpi);

                float targetRatio = 0f;
                string targetHpText = "-";
                Color targetColor = Color.FromArgb(224, 79, 95);

                if (snap.HasTarget)
                {
                    if (snap.TargetHpMax > 0)
                    {
                        targetRatio = Math.Min(1f, Math.Max(0f, (float)snap.TargetHp / snap.TargetHpMax));
                        targetHpText = $"{snap.TargetHp.ToString("N0", CultureInfo.InvariantCulture)} / {snap.TargetHpMax.ToString("N0", CultureInfo.InvariantCulture)}";
                    }
                    else
                    {
                        // Unknown maximum should never be shown as full health.
                        targetRatio = 0f;
                        targetHpText = snap.TargetHp.ToString("N0", CultureInfo.InvariantCulture);
                    }
                }

                DrawStatBar(g, targetRect.X + pad, ty, innerW, dpi, "HP", targetHpText, targetRatio, targetColor,
                    text, subText, barLabelFont, barValueFont, true);

                // Inventory Search + Live Qty Card
                Rectangle invRect = _inventoryCardRect;
                DrawRoundedCard(g, invRect, cardBg, border, (int)Math.Round(7f * dpi));

                int iy = invRect.Y + (int)Math.Round(8f * dpi);
                TextRenderer.DrawText(g, "INVENTORY", sectionFont, new Point(invRect.X + pad, iy), subText, textFlags);

                string summaryText = snap.IsLoggedIn ? _inventorySummaryText : "Offline";
                Size sumSz = TextRenderer.MeasureText(g, summaryText, sectionFont, Size.Empty, textFlags);
                TextRenderer.DrawText(g, summaryText, sectionFont, new Point(invRect.Right - pad - sumSz.Width, iy), subText, textFlags);

                // Search input border
                if (_searchBoxRect.Width > 0 && _searchBoxRect.Height > 0)
                {
                    DrawRoundedCard(g, _searchBoxRect, UISkinManager.NormalColor, border, (int)Math.Round(5f * dpi));
                }

                // Empty state inside inventory card
                if (_lstItems.Items.Count == 0 && _lstItems.Height > 20)
                {
                    string emptyText = !snap.IsLoggedIn
                        ? "Login to search inventory items"
                        : string.IsNullOrEmpty(_searchQuery)
                            ? "Type item name to track live qty"
                            : _inventoryFetchRequested && _allItems.Count == 0
                                ? "Searching inventory..."
                                : "No matching items";
                    TextRenderer.DrawText(
                        g,
                        emptyText,
                        subFont,
                        _lstItems.Bounds,
                        subText,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                }

                // Room Players Card
                Rectangle pRect = _playersCardRect;
                DrawRoundedCard(g, pRect, cardBg, border, (int)Math.Round(7f * dpi));

                int riy = pRect.Y + (int)Math.Round(8f * dpi);
                TextRenderer.DrawText(g, "ROOM PLAYERS", sectionFont, new Point(pRect.X + pad, riy), subText, textFlags);

                string pSummary = snap.IsLoggedIn ? _roomPlayersSummaryText : "Offline";
                Size pSumSz = TextRenderer.MeasureText(g, pSummary, sectionFont, Size.Empty, textFlags);
                Color pSumColor = snap.IsLoggedIn && _displayedPlayers.Count > 0 ? accent : subText;
                TextRenderer.DrawText(g, pSummary, sectionFont, new Point(pRect.Right - pad - pSumSz.Width, riy), pSumColor, textFlags);

                if (_lstPlayers.Items.Count == 0 && _lstPlayers.Height > 18)
                {
                    string emptyPlayers = !snap.IsLoggedIn ? "Login to see players in room" : "No players detected";
                    TextRenderer.DrawText(
                        g,
                        emptyPlayers,
                        subFont,
                        _lstPlayers.Bounds,
                        subText,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                }

                // Footer strip below Room Players: full Map-Room & Cell
                int pFooterH = (int)Math.Round(22f * dpi);
                int pFooterY = pRect.Bottom - pFooterH;
                using (var sepPen = new Pen(Color.FromArgb(44, subText), 1f))
                    g.DrawLine(sepPen, pRect.X + pad, pFooterY, pRect.Right - pad, pFooterY);
                string fullArea = string.IsNullOrEmpty(snap.AreaName) || snap.AreaName == "-" ? snap.Map : snap.AreaName;
                string locFooter = snap.IsLoggedIn ? $"Map: {fullArea}  ·  Cell: {snap.Cell}" : "Waiting for login...";
                TextRenderer.DrawText(
                    g,
                    locFooter,
                    subFont,
                    new Rectangle(pRect.X + pad, pFooterY + 1, Math.Max(40, pRect.Width - pad * 2), pFooterH - 2),
                    subText,
                    textFlags | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

                // Active Quests / Questline Card (Top-Right)
                Rectangle qRect = _questsCardRect;
                DrawRoundedCard(g, qRect, cardBg, border, (int)Math.Round(7f * dpi));

                int qiy = qRect.Y + (int)Math.Round(8f * dpi);
                TextRenderer.DrawText(g, "CURRENT QUESTS", sectionFont, new Point(qRect.X + pad, qiy), subText, textFlags);

                string qSummary = snap.IsLoggedIn ? _questsSummaryText : "Offline";
                Size qSumSz = TextRenderer.MeasureText(g, qSummary, sectionFont, Size.Empty, textFlags);
                Color qSumColor = snap.IsLoggedIn && _readyQuestCount > 0
                    ? Color.FromArgb(72, 199, 116)
                    : (snap.IsLoggedIn && _activeQuestCount > 0 ? accent : subText);
                TextRenderer.DrawText(g, qSummary, sectionFont, new Point(qRect.Right - pad - qSumSz.Width, qiy), qSumColor, textFlags);

                // Room Chat Card
                Rectangle cRect = _chatCardRect;
                DrawRoundedCard(g, cRect, cardBg, border, (int)Math.Round(7f * dpi));

                int ciy = cRect.Y + (int)Math.Round(8f * dpi);
                TextRenderer.DrawText(g, "ROOM CHAT", sectionFont, new Point(cRect.X + pad, ciy), subText, textFlags);

                if (_chatInputRect.Width > 0 && _chatInputRect.Height > 0)
                {
                    DrawRoundedCard(g, _chatInputRect, UISkinManager.NormalColor, border, (int)Math.Round(5f * dpi));
                }

                if (!_rtbChat.Visible && _chatViewportRect.Height > 18)
                {
                    string emptyChat = !snap.IsLoggedIn ? "Login to read and send room chat" : "No messages yet";
                    TextRenderer.DrawText(
                        g,
                        emptyChat,
                        subFont,
                        _chatViewportRect,
                        subText,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                }
            }
        }

        private static void DrawStatBar(
            Graphics g,
            int x,
            int y,
            int width,
            float dpi,
            string label,
            string valueText,
            float ratio,
            Color fillColor,
            Color textColor,
            Color subTextColor,
            Font labelFont,
            Font valueFont,
            bool monster = false)
        {
            const TextFormatFlags textFlags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
            int labelW = (int)Math.Round(22f * dpi);
            int gap = (int)Math.Round(6f * dpi);
            int barH = (int)Math.Round((monster ? 10f : 7f) * dpi);
            int barX = x + labelW + gap;

            Size lblSz = TextRenderer.MeasureText(g, label, labelFont, Size.Empty, textFlags);
            Size valSz = TextRenderer.MeasureText(g, valueText, valueFont, Size.Empty, textFlags);
            int valW = (int)Math.Round(104f * dpi);
            if (monster) valW = Math.Max(valW, valSz.Width);
            int barW = Math.Max(monster ? 0 : 36, width - labelW - valW - gap * 2);
            int barY = y + (lblSz.Height - barH) / 2;

            TextRenderer.DrawText(g, label, labelFont, new Point(x, y), subTextColor, textFlags);

            Rectangle trackRect = new Rectangle(barX, barY, barW, barH);
            int radius = Math.Max(2, barH / 2);
            if (barW >= radius * 2) DrawRoundedFill(g, trackRect, Color.FromArgb(48, 48, 56), radius);

            int fillW = barW >= radius * 2 ? (int)Math.Round(barW * ratio) : 0;
            if (fillW > 0)
            {
                var saved = g.Save();
                try
                {
                    g.SetClip(new Rectangle(barX, barY, fillW, barH), CombineMode.Intersect);
                    DrawRoundedFill(g, trackRect, fillColor, radius);
                }
                finally { g.Restore(saved); }
            }

            int vx = x + width - valSz.Width;
            TextRenderer.DrawText(g, valueText, valueFont, new Point(vx, y), textColor, textFlags);
        }

        private static void DrawRoundedCard(Graphics g, Rectangle rect, Color fill, Color border, int radius)
        {
            using (GraphicsPath path = CreateRoundedRect(rect, radius))
            using (var fillBrush = new SolidBrush(fill))
            using (var borderPen = new Pen(border, 1f))
            {
                g.FillPath(fillBrush, path);
                g.DrawPath(borderPen, path);
            }
        }

        private static void DrawRoundedFill(Graphics g, Rectangle rect, Color fill, int radius)
        {
            using (GraphicsPath path = CreateRoundedRect(rect, radius))
            using (var fillBrush = new SolidBrush(fill))
            {
                g.FillPath(fillBrush, path);
            }
        }

        private static GraphicsPath CreateRoundedRect(Rectangle rect, int radius)
        {
            int d = Math.Max(2, Math.Min(radius * 2, Math.Min(rect.Width, rect.Height)));
            var path = new GraphicsPath();
            path.AddArc(rect.X, rect.Y, d, d, 180, 90);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                StopPolling();
                UnhookChat();
                try { _wakeSignal.Dispose(); } catch { }
            }
            base.Dispose(disposing);
        }
    }
}
