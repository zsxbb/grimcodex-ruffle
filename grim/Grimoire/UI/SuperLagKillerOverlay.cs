using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Grimoire.Game;
using Grimoire.Game.Data;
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

        private sealed class SmoothItemListBox : ListBox
        {
            public SmoothItemListBox()
            {
                DoubleBuffered = true;
            }
        }

        private const string SearchPlaceholder = "Search inventory or temp item...";

        private volatile HudSnapshot _snapshot = new HudSnapshot();
        private volatile List<TrackedItem> _allItems = new List<TrackedItem>();
        private List<TrackedItem> _displayedItems = new List<TrackedItem>();
        private CancellationTokenSource _pollCts;
        private readonly SemaphoreSlim _wakeSignal = new SemaphoreSlim(0, 1);
        private volatile bool _pausedByWindow;
        private volatile bool _inventoryFetchRequested;

        private readonly Button _btnDisable;
        private readonly Panel _searchHost;
        private readonly TextBox _txtSearch;
        private readonly Button _btnClearSearch;
        private readonly SmoothItemListBox _lstItems;

        private bool _isPlaceholderActive = true;
        private volatile string _searchQuery = "";
        private string _inventorySummaryText = "Idle";
        private Rectangle _inventoryCardRect;
        private Rectangle _searchBoxRect;

        private Font _rowNameFont;
        private Font _rowQtyFont;
        private Font _rowTagFont;
        private Font _searchFont;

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

        public void SetWindowPaused(bool paused)
        {
            bool wasPaused = _pausedByWindow;
            _pausedByWindow = paused;
            if (wasPaused && !paused && Visible)
            {
                if (!string.IsNullOrEmpty(_searchQuery))
                    _inventoryFetchRequested = true;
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
            BackColor = UISkinManager.BaseColor;
            ApplyControlThemes();
            Visible = true;
            BringToFront();
            LayoutOverlayControls();
            if (!string.IsNullOrEmpty(_searchQuery))
                _inventoryFetchRequested = true;
            RefreshFilteredList(forceRedraw: true);
            Invalidate();

            _pollCts = new CancellationTokenSource();
            CancellationToken ct = _pollCts.Token;
            Task.Run(() => PollLoopAsync(ct));
        }

        public void Deactivate()
        {
            StopPolling();
            Visible = false;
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
            _rowNameFont?.Dispose();
            _rowQtyFont?.Dispose();
            _rowTagFont?.Dispose();
            _searchFont?.Dispose();

            _rowNameFont = new Font(HudFontFamily, 8.25f, FontStyle.Regular);
            _rowQtyFont = new Font(HudFontFamily, 8.25f, FontStyle.Bold);
            _rowTagFont = new Font(HudFontFamily, 6.75f, FontStyle.Bold);
            _searchFont = new Font(HudFontFamily, 8.5f, FontStyle.Regular);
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
            _btnDisable.Font = new Font(HudFontFamily, 8.5f, FontStyle.Bold);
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
        }

        private int ComputeInventoryCardHeight(float dpi)
        {
            int headerH = (int)Math.Round(20f * dpi);
            int gap = (int)Math.Round(8f * dpi);
            int playerCardH = (int)Math.Round(104f * dpi);
            int targetCardH = (int)Math.Round(70f * dpi);
            int btnGap = (int)Math.Round(12f * dpi);
            int btnH = (int)Math.Round(26f * dpi);
            int verticalMargin = (int)Math.Round(28f * dpi);

            int fixedH = headerH + gap + playerCardH + gap + targetCardH + gap + btnGap + btnH + verticalMargin;
            int available = ClientSize.Height - fixedH;
            int minH = (int)Math.Round(116f * dpi);
            int maxH = (int)Math.Round(210f * dpi);
            return Math.Max(minH, Math.Min(maxH, available));
        }

        private int GetContentHeight(float dpi, out int invCardH)
        {
            int headerH = (int)Math.Round(20f * dpi);
            int gap = (int)Math.Round(8f * dpi);
            int playerCardH = (int)Math.Round(104f * dpi);
            int targetCardH = (int)Math.Round(70f * dpi);
            invCardH = ComputeInventoryCardHeight(dpi);
            int btnGap = (int)Math.Round(12f * dpi);
            int btnH = (int)Math.Round(26f * dpi);
            return headerH + gap + playerCardH + gap + targetCardH + gap + invCardH + btnGap + btnH;
        }

        private void LayoutOverlayControls()
        {
            if (_btnDisable == null || _btnDisable.IsDisposed)
                return;

            float dpi = CodexThemeEngine.GetDpiScale(this);
            int cardW = Math.Min(ClientSize.Width - (int)Math.Round(28f * dpi), (int)Math.Round(380f * dpi));
            if (cardW < 240) cardW = Math.Max(190, ClientSize.Width - 16);

            int totalH = GetContentHeight(dpi, out int invCardH);
            int startX = (ClientSize.Width - cardW) / 2;
            int topY = Math.Max((int)Math.Round(10f * dpi), (ClientSize.Height - totalH) / 2);

            int headerH = (int)Math.Round(20f * dpi);
            int gap = (int)Math.Round(8f * dpi);
            int playerCardH = (int)Math.Round(104f * dpi);
            int targetCardH = (int)Math.Round(70f * dpi);

            int invY = topY + headerH + gap + playerCardH + gap + targetCardH + gap;
            _inventoryCardRect = new Rectangle(startX, invY, cardW, invCardH);

            int pad = (int)Math.Round(11f * dpi);
            int innerW = Math.Max(80, cardW - pad * 2);
            int searchY = invY + (int)Math.Round(26f * dpi);
            int searchH = (int)Math.Round(24f * dpi);
            _searchBoxRect = new Rectangle(startX + pad, searchY, innerW, searchH);

            _searchHost.SetBounds(
                _searchBoxRect.X + 1,
                _searchBoxRect.Y + 1,
                Math.Max(40, _searchBoxRect.Width - 2),
                Math.Max(16, _searchBoxRect.Height - 2));
            LayoutSearchInnerControls();

            int listY = _searchBoxRect.Bottom + (int)Math.Round(6f * dpi);
            int listH = Math.Max(36, _inventoryCardRect.Bottom - listY - (int)Math.Round(8f * dpi));
            _lstItems.SetBounds(startX + pad, listY, innerW, listH);

            int btnY = topY + totalH - _btnDisable.Height;
            int btnX = (ClientSize.Width - _btnDisable.Width) / 2;
            _btnDisable.Location = new Point(Math.Max(8, btnX), Math.Max(8, btnY));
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

                    if (!IsDisposed && IsHandleCreated && Visible)
                    {
                        bool shouldUpdateList = inventoryUpdated;
                        try
                        {
                            BeginInvoke(new Action(() =>
                            {
                                if (IsDisposed || !Visible)
                                    return;
                                if (shouldUpdateList)
                                    RefreshFilteredList(forceRedraw: false);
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

        private static HudSnapshot ReadSnapshot()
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
                    try { snap.TargetHp = Math.Max(0, Player.GetTargetHealth()); } catch { }
                    try
                    {
                        string maxRaw = Flash.GetGameObject("world.myAvatar.target.objData.intHPMax");
                        if (!string.IsNullOrEmpty(maxRaw))
                        {
                            maxRaw = maxRaw.Trim().Trim('"');
                            if (int.TryParse(maxRaw, NumberStyles.Integer, CultureInfo.InvariantCulture, out int maxHp) && maxHp > 0)
                                snap.TargetHpMax = maxHp;
                        }
                    }
                    catch { }
                }
            }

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
            int cardW = Math.Min(ClientSize.Width - (int)Math.Round(28f * dpi), (int)Math.Round(380f * dpi));
            if (cardW < 240) cardW = Math.Max(190, ClientSize.Width - 16);

            int totalH = GetContentHeight(dpi, out int invCardH);
            int startX = (ClientSize.Width - cardW) / 2;
            int y = Math.Max((int)Math.Round(10f * dpi), (ClientSize.Height - totalH) / 2);

            string fontFamily = HudFontFamily;
            HudSnapshot snap = _snapshot;
            const TextFormatFlags textFlags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;

            using (var headerFont = new Font(fontFamily, 9.5f, FontStyle.Bold))
            using (var sectionFont = new Font(fontFamily, 7.25f, FontStyle.Bold))
            using (var titleFont = new Font(fontFamily, 10f, FontStyle.Bold))
            using (var badgeFont = new Font(fontFamily, 7.75f, FontStyle.Bold))
            using (var subFont = new Font(fontFamily, 8f, FontStyle.Regular))
            using (var barLabelFont = new Font(fontFamily, 8f, FontStyle.Bold))
            using (var barValueFont = new Font(fontFamily, 8.25f, FontStyle.Bold))
            {
                // Header: ● SUPER LAG KILLER
                string headerText = "SUPER LAG KILLER";
                Size headerSize = TextRenderer.MeasureText(g, headerText, headerFont, Size.Empty, textFlags);
                int dotSize = (int)Math.Round(7f * dpi);
                int dotGap = (int)Math.Round(6f * dpi);
                int headerTotalW = dotSize + dotGap + headerSize.Width;
                int hx = startX + (cardW - headerTotalW) / 2;
                int hy = y + ((int)Math.Round(20f * dpi) - headerSize.Height) / 2;

                using (var dotBrush = new SolidBrush(accent))
                    g.FillEllipse(dotBrush, hx, hy + (headerSize.Height - dotSize) / 2f, dotSize, dotSize);
                TextRenderer.DrawText(g, headerText, headerFont, new Point(hx + dotSize + dotGap, hy), text, textFlags);

                y += (int)Math.Round(20f * dpi) + (int)Math.Round(8f * dpi);

                // Player Card
                int playerCardH = (int)Math.Round(104f * dpi);
                Rectangle playerRect = new Rectangle(startX, y, cardW, playerCardH);
                DrawRoundedCard(g, playerRect, cardBg, border, (int)Math.Round(7f * dpi));

                int pad = (int)Math.Round(11f * dpi);
                int innerW = cardW - pad * 2;
                int py = playerRect.Y + (int)Math.Round(8f * dpi);

                TextRenderer.DrawText(g, "PLAYER", sectionFont, new Point(playerRect.X + pad, py), subText, textFlags);
                py += (int)Math.Round(14f * dpi);

                // Username + Class badge
                TextRenderer.DrawText(g, snap.Username, titleFont, new Point(playerRect.X + pad, py), text, textFlags);

                if (!string.IsNullOrEmpty(snap.ClassName))
                {
                    string badgeText = snap.ClassName.ToUpperInvariant();
                    Size bSize = TextRenderer.MeasureText(g, badgeText, badgeFont, Size.Empty, textFlags);
                    int bw = bSize.Width + (int)Math.Round(12f * dpi);
                    int bh = bSize.Height + (int)Math.Round(4f * dpi);
                    Rectangle badgeRect = new Rectangle(playerRect.Right - pad - bw, py - (int)Math.Round(1f * dpi), bw, bh);
                    DrawRoundedCard(g, badgeRect, UISkinManager.NormalColor, border, (int)Math.Round(4f * dpi));
                    TextRenderer.DrawText(g, badgeText, badgeFont,
                        new Point(badgeRect.X + (badgeRect.Width - bSize.Width) / 2, badgeRect.Y + (badgeRect.Height - bSize.Height) / 2),
                        accent, textFlags);
                }

                py += (int)Math.Round(19f * dpi);
                string locLine = snap.IsLoggedIn ? $"Map: {snap.Map}  ·  Cell: {snap.Cell}" : "Waiting for login...";
                TextRenderer.DrawText(g, locLine, subFont, new Point(playerRect.X + pad, py), subText, textFlags);
                py += (int)Math.Round(18f * dpi);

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

                // Player MP Bar
                float mpRatio = snap.MpMax > 0 ? Math.Min(1f, Math.Max(0f, (float)snap.Mp / snap.MpMax)) : 0f;
                string mpVal = snap.MpMax > 0
                    ? $"{snap.Mp.ToString("N0", CultureInfo.InvariantCulture)} / {snap.MpMax.ToString("N0", CultureInfo.InvariantCulture)}"
                    : snap.Mp.ToString("N0", CultureInfo.InvariantCulture);
                DrawStatBar(g, playerRect.X + pad, py, innerW, dpi, "MP", mpVal, mpRatio, accent, text, subText, barLabelFont, barValueFont);

                y += playerCardH + (int)Math.Round(8f * dpi);

                // Target Card
                int targetCardH = (int)Math.Round(70f * dpi);
                Rectangle targetRect = new Rectangle(startX, y, cardW, targetCardH);
                DrawRoundedCard(g, targetRect, cardBg, border, (int)Math.Round(7f * dpi));

                int ty = targetRect.Y + (int)Math.Round(8f * dpi);
                TextRenderer.DrawText(g, "TARGET", sectionFont, new Point(targetRect.X + pad, ty), subText, textFlags);
                ty += (int)Math.Round(14f * dpi);

                TextRenderer.DrawText(g, snap.HasTarget ? snap.TargetName : "No Target", titleFont,
                    new Point(targetRect.X + pad, ty), snap.HasTarget ? text : subText, textFlags);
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
                        targetRatio = snap.TargetHp > 0 ? 1f : 0f;
                        targetHpText = snap.TargetHp.ToString("N0", CultureInfo.InvariantCulture);
                    }
                }

                DrawStatBar(g, targetRect.X + pad, ty, innerW, dpi, "HP", targetHpText, targetRatio, targetColor, text, subText, barLabelFont, barValueFont);

                y += targetCardH + (int)Math.Round(8f * dpi);

                // Inventory Search + Live Qty Card
                Rectangle invRect = new Rectangle(startX, y, cardW, invCardH);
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
            Font valueFont)
        {
            const TextFormatFlags textFlags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
            int labelW = (int)Math.Round(22f * dpi);
            int valW = (int)Math.Round(104f * dpi);
            int gap = (int)Math.Round(6f * dpi);
            int barH = (int)Math.Round(7f * dpi);
            int barX = x + labelW + gap;
            int barW = Math.Max(36, width - labelW - valW - gap * 2);

            Size lblSz = TextRenderer.MeasureText(g, label, labelFont, Size.Empty, textFlags);
            Size valSz = TextRenderer.MeasureText(g, valueText, valueFont, Size.Empty, textFlags);
            int barY = y + (lblSz.Height - barH) / 2;

            TextRenderer.DrawText(g, label, labelFont, new Point(x, y), subTextColor, textFlags);

            Rectangle trackRect = new Rectangle(barX, barY, barW, barH);
            int radius = Math.Max(2, barH / 2);
            DrawRoundedFill(g, trackRect, Color.FromArgb(48, 48, 56), radius);

            int fillW = (int)Math.Round(barW * ratio);
            if (fillW > 0)
            {
                Rectangle fillRect = new Rectangle(barX, barY, Math.Max(radius * 2, fillW), barH);
                if (fillRect.Width > barW) fillRect.Width = barW;
                DrawRoundedFill(g, fillRect, fillColor, radius);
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
                try { _wakeSignal.Dispose(); } catch { }
                _rowNameFont?.Dispose();
                _rowQtyFont?.Dispose();
                _rowTagFont?.Dispose();
                _searchFont?.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
