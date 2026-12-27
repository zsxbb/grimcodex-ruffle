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

namespace Grimoire.UI
{
    public partial class BankForm : GrimDarkForm
    {
        private const int LVM_SETITEMSTATE = 0x102B;
        private const uint LVIF_STATE = 0x0008;
        private const uint LVIS_SELECTED = 0x0002;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private struct LVITEM
        {
            public uint mask;
            public int iItem;
            public int iSubItem;
            public uint state;
            public uint stateMask;
            public IntPtr pszText;
            public int cchTextMax;
            public int iImage;
            public IntPtr lParam;
            public int iIndent;
            public int iGroupId;
            public uint cColumns;
            public IntPtr puColumns;
            public IntPtr piColFmt;
            public int iGroup;
        }

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, ref LVITEM lParam);

        private DarkLabel lblSearch;
        private DarkTextBox txtSearch;
        private DarkLabel lblCategory;
        private DarkComboBox cmbCategory;
        private DarkLabel lblAc;
        private DarkComboBox cmbAcFilter;
        private DarkButton btnRefresh;

        private DarkLabel lblBankHeader;
        private DarkLabel lblInvHeader;
        private ListView lvBank;
        private ListView lvInv;

        private DarkButton btnBankToInv;
        private DarkButton btnInvToBank;
        private DarkButton btnSwap;
        private DarkLabel lblStatus;

        private Timer _searchDebounceTimer;

        private List<InventoryItem> _allBankItems = new List<InventoryItem>();
        private List<InventoryItem> _allInvItems = new List<InventoryItem>();
        private List<InventoryItem> _filteredBank = new List<InventoryItem>();
        private List<InventoryItem> _filteredInv = new List<InventoryItem>();

        private readonly Dictionary<int, ListViewItem> _bankRowCache = new Dictionary<int, ListViewItem>();
        private readonly Dictionary<int, ListViewItem> _invRowCache = new Dictionary<int, ListViewItem>();

        private int _bankUsedSlots;
        private int _bankTotalSlots;
        private int _invBagUsedSlots;
        private int _invMaxSlots;
        private int _invMiscUsedSlots;
        private int _invMiscMaxSlots;

        private bool _layoutInitialized;
        private bool _isBusy;
        private bool _adjustingColumns;

        private int _bankSortCol = 1;
        private bool _bankSortDesc = false;
        private int _invSortCol = 1;
        private bool _invSortDesc = false;

        private static readonly HashSet<string> MiscCategories = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Item", "Misc", "Resource", "Quest Item", "Note"
        };

        private static readonly HashSet<string> HouseCategories = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "House", "Wall Item", "Floor Item", "Guild"
        };

        public BankForm()
        {
            InitializeComponent();
            InitializeBankUi();
        }

        private void InitializeBankUi()
        {
            Text = "Bank";
            FormBorderStyle = FormBorderStyle.Sizable;
            MaximizeBox = true;
            MinimizeBox = true;

            _searchDebounceTimer = new Timer { Interval = 130 };
            _searchDebounceTimer.Tick += (s, e) =>
            {
                _searchDebounceTimer.Stop();
                ApplyFilters();
            };

            lblSearch = new DarkLabel { Text = "Search", AutoSize = true };
            txtSearch = new DarkTextBox();

            lblCategory = new DarkLabel { Text = "Category", AutoSize = true };
            cmbCategory = new DarkComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
            cmbCategory.Items.AddRange(new object[]
            {
                "All",
                "Weapons",
                "Class",
                "Armor",
                "Helm",
                "Cape",
                "Pet",
                "Necklace",
                "Item / Misc",
                "House"
            });
            cmbCategory.SelectedIndex = 0;

            lblAc = new DarkLabel { Text = "Type", AutoSize = true };
            cmbAcFilter = new DarkComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
            cmbAcFilter.Items.AddRange(new object[] { "All", "AC", "Non-AC" });
            cmbAcFilter.SelectedIndex = 0;

            btnRefresh = new DarkButton { Text = "Refresh" };

            lblBankHeader = new DarkLabel { Text = "Bank : 0 / 0", AutoSize = false };
            lblInvHeader = new DarkLabel { Text = "Inventory : 0 / 0", AutoSize = false };

            lvBank = CreateVirtualListView(isBank: true);
            lvInv = CreateVirtualListView(isBank: false);

            btnBankToInv = new DarkButton { Text = "→ Inv" };
            btnInvToBank = new DarkButton { Text = "← Bank" };
            btnSwap = new DarkButton { Text = "⇄ Swap" };

            lblStatus = new DarkLabel
            {
                Text = "Ready",
                AutoSize = false,
                ForeColor = Color.FromArgb(165, 175, 190)
            };

            Controls.AddRange(new Control[]
            {
                lblSearch, txtSearch, lblCategory, cmbCategory, lblAc, cmbAcFilter, btnRefresh,
                lblBankHeader, lblInvHeader, lvBank, lvInv,
                btnBankToInv, btnInvToBank, btnSwap,
                lblStatus
            });

            txtSearch.TextChanged += (s, e) =>
            {
                _searchDebounceTimer.Stop();
                _searchDebounceTimer.Start();
            };
            cmbCategory.SelectedIndexChanged += (s, e) => ApplyFilters();
            cmbAcFilter.SelectedIndexChanged += (s, e) => ApplyFilters();
            btnRefresh.Click += async (s, e) => await RefreshDataAsync(forceLoadBank: true);

            btnBankToInv.Click += async (s, e) => await TransferBankToInvAsync();
            btnInvToBank.Click += async (s, e) => await TransferInvToBankAsync();
            btnSwap.Click += async (s, e) => await SwapSelectedAsync();

            lvBank.SelectedIndexChanged += (s, e) => UpdateActionButtons();
            lvInv.SelectedIndexChanged += (s, e) => UpdateActionButtons();
            lvBank.VirtualItemsSelectionRangeChanged += (s, e) => UpdateActionButtons();
            lvInv.VirtualItemsSelectionRangeChanged += (s, e) => UpdateActionButtons();
            lvBank.DoubleClick += async (s, e) => await TransferBankToInvAsync();
            lvInv.DoubleClick += async (s, e) => await TransferInvToBankAsync();
            lvBank.KeyDown += (s, e) => HandleListKeyDown(lvBank, e);
            lvInv.KeyDown += (s, e) => HandleListKeyDown(lvInv, e);

            UpdateActionButtons();
        }

        private ListView CreateVirtualListView(bool isBank)
        {
            var lv = new ListView
            {
                View = View.Details,
                VirtualMode = true,
                FullRowSelect = true,
                GridLines = false,
                MultiSelect = true,
                HideSelection = false,
                OwnerDraw = true,
                HeaderStyle = ColumnHeaderStyle.Clickable,
                BorderStyle = BorderStyle.FixedSingle,
                BackColor = Color.FromArgb(24, 24, 30),
                ForeColor = Color.White
            };

            lv.Columns.Add("ID", 52, HorizontalAlignment.Center);
            lv.Columns.Add("Name", 150, HorizontalAlignment.Left);
            lv.Columns.Add("Qty", 38, HorizontalAlignment.Center);
            lv.Columns.Add("Category", 66, HorizontalAlignment.Center);
            lv.Columns.Add("Tag", 42, HorizontalAlignment.Center);

            lv.RetrieveVirtualItem += (s, e) =>
            {
                var cache = isBank ? _bankRowCache : _invRowCache;
                if (cache.TryGetValue(e.ItemIndex, out ListViewItem cached))
                {
                    e.Item = cached;
                    return;
                }

                var list = isBank ? _filteredBank : _filteredInv;
                if (e.ItemIndex < 0 || e.ItemIndex >= list.Count)
                {
                    e.Item = new ListViewItem(new[] { "", "", "", "", "" });
                    return;
                }

                InventoryItem item = list[e.ItemIndex];
                ListViewItem lvi = BuildListViewItem(item, isInventory: !isBank);
                if (cache.Count > 500)
                    cache.Clear();
                cache[e.ItemIndex] = lvi;
                e.Item = lvi;
            };

            lv.DrawColumnHeader += (s, e) =>
            {
                using (var brush = new SolidBrush(Color.FromArgb(35, 35, 45)))
                    e.Graphics.FillRectangle(brush, e.Bounds);

                int pad = Math.Max(3, (int)Math.Round(5f * CodexThemeEngine.GetDpiScale(lv)));
                Rectangle textRect = e.ColumnIndex == 1
                    ? new Rectangle(e.Bounds.X + pad, e.Bounds.Y, Math.Max(0, e.Bounds.Width - pad * 2), e.Bounds.Height)
                    : e.Bounds;
                TextFormatFlags flags = e.ColumnIndex == 1
                    ? (TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis)
                    : (TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

                TextRenderer.DrawText(e.Graphics, e.Header.Text, e.Font, textRect, Color.White, flags);

                using (var p = new Pen(Color.FromArgb(55, 55, 68)))
                {
                    e.Graphics.DrawLine(p, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
                    if (e.ColumnIndex < lv.Columns.Count - 1)
                        e.Graphics.DrawLine(p, e.Bounds.Right - 1, e.Bounds.Top + 4, e.Bounds.Right - 1, e.Bounds.Bottom - 4);
                }
            };

            lv.DrawItem += (s, e) => { e.DrawDefault = false; };

            lv.DrawSubItem += (s, e) =>
            {
                bool isSelected = e.Item.Selected;
                Color backColor = isSelected ? Color.FromArgb(60, 120, 200) : Color.FromArgb(32, 32, 42);

                InventoryItem tagItem = e.Item.Tag as InventoryItem;
                bool isAc = tagItem != null && tagItem.IsAcItem;
                bool isEquipped = tagItem != null && tagItem.IsEquipped;

                Color foreColor = isSelected
                    ? Color.White
                    : (isEquipped
                        ? Color.FromArgb(140, 215, 255)
                        : (isAc ? Color.FromArgb(255, 215, 0) : Color.Gainsboro));

                using (var b = new SolidBrush(backColor))
                    e.Graphics.FillRectangle(b, e.Bounds);

                int textPad = Math.Max(3, (int)Math.Round(5f * CodexThemeEngine.GetDpiScale(lv)));
                Rectangle textRect = e.ColumnIndex == 1
                    ? new Rectangle(e.Bounds.X + textPad, e.Bounds.Y, Math.Max(0, e.Bounds.Width - textPad * 2), e.Bounds.Height)
                    : e.Bounds;

                TextFormatFlags flags = e.ColumnIndex == 1
                    ? (TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis)
                    : (TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.EndEllipsis);

                TextRenderer.DrawText(e.Graphics, e.SubItem.Text, e.SubItem.Font, textRect, foreColor, flags);

                using (var p = new Pen(Color.FromArgb(48, 48, 58)))
                {
                    e.Graphics.DrawLine(p, e.Bounds.Right - 1, e.Bounds.Top, e.Bounds.Right - 1, e.Bounds.Bottom);
                    e.Graphics.DrawLine(p, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
                }
            };

            lv.ColumnClick += (s, e) =>
            {
                if (isBank)
                {
                    _bankSortDesc = (e.Column == _bankSortCol) && !_bankSortDesc;
                    _bankSortCol = e.Column;
                    SortItemList(_filteredBank, _bankSortCol, _bankSortDesc, isInventory: false);
                    _bankRowCache.Clear();
                    lv.SelectedIndices.Clear();
                    lv.Invalidate();
                }
                else
                {
                    _invSortDesc = (e.Column == _invSortCol) && !_invSortDesc;
                    _invSortCol = e.Column;
                    SortItemList(_filteredInv, _invSortCol, _invSortDesc, isInventory: true);
                    _invRowCache.Clear();
                    lv.SelectedIndices.Clear();
                    lv.Invalidate();
                }
                UpdateActionButtons();
            };

            lv.Resize += (s, e) => { if (!_arrangingControls) AdjustColumns(lv); };

            lv.GetType().GetProperty("DoubleBuffered",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                ?.SetValue(lv, true, null);

            return lv;
        }

        private static ListViewItem BuildListViewItem(InventoryItem item, bool isInventory)
        {
            var lvi = new ListViewItem(item.Id.ToString());
            lvi.Tag = item;

            string displayName = item.Name ?? string.Empty;
            if (isInventory && item.IsEquipped)
                displayName += " [E]";
            lvi.SubItems.Add(displayName);
            lvi.SubItems.Add(item.Quantity.ToString());
            lvi.SubItems.Add(item.Category ?? string.Empty);

            string tag = isInventory && item.IsEquipped
                ? "Eqp"
                : (item.IsAcItem ? "AC" : "Free");
            lvi.SubItems.Add(tag);

            return lvi;
        }

        private void HandleListKeyDown(ListView lv, KeyEventArgs e)
        {
            if (e.Control && e.KeyCode == Keys.A && lv.IsHandleCreated && lv.VirtualListSize > 0)
            {
                e.SuppressKeyPress = true;
                var lvi = new LVITEM
                {
                    mask = LVIF_STATE,
                    state = LVIS_SELECTED,
                    stateMask = LVIS_SELECTED
                };
                SendMessage(lv.Handle, LVM_SETITEMSTATE, new IntPtr(-1), ref lvi);
                UpdateActionButtons();
            }
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            ApplyResponsiveLayout(setInitialSize: !_layoutInitialized);
            _layoutInitialized = true;
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            AdjustColumns(lvBank);
            AdjustColumns(lvInv);
        }

        private int _refreshGen;

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (Visible && !_isBusy)
            {
                _ = RefreshDataAsync(forceLoadBank: _allBankItems.Count == 0, silentWhenLoggedOut: true);
            }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (_layoutInitialized)
                ApplyResponsiveLayout(setInitialSize: false);
        }

        protected override void OnDpiChanged(DpiChangedEventArgs e)
        {
            base.OnDpiChanged(e);
            ApplyResponsiveLayout(setInitialSize: false);
        }

        private int ScalePx(int px, float dpi) => Math.Max(1, (int)Math.Round(px * dpi));

        private bool _arrangingControls;
        private void ApplyResponsiveLayout(bool setInitialSize)
        {
            if (_arrangingControls || IsDisposed || Disposing || WindowState == FormWindowState.Minimized) return;
            _arrangingControls = true;
            SuspendLayout();
            try { ArrangeControls(setInitialSize); }
            finally
            {
                try { ResumeLayout(true); }
                finally { _arrangingControls = false; }
            }
        }

        private void ArrangeControls(bool setInitialSize)
        {
            float dpi = CodexThemeEngine.GetDpiScale(this);
            int pad = ScalePx(10, dpi);
            int gap = ScalePx(6, dpi);
            int rowGap = ScalePx(6, dpi);
            int ctrlH = ScalePx(23, dpi);

            if (setInitialSize)
            {
                Size nonClient = Size - ClientSize;
                MinimumSize = new Size(ScalePx(540, dpi) + nonClient.Width, ScalePx(300, dpi) + nonClient.Height);
                ClientSize = new Size(ScalePx(680, dpi), ScalePx(390, dpi));
            }

            int w = ClientSize.Width;
            int h = ClientSize.Height;
            int contentW = Math.Max(260, w - pad * 2);

            // Top bar: Search + Category + Type + Refresh
            int y = pad;
            lblSearch.Location = new Point(pad, y + ScalePx(4, dpi));
            int lblSearchW = lblSearch.PreferredWidth + ScalePx(5, dpi);

            int lblCatW = lblCategory.PreferredWidth + ScalePx(5, dpi);

            int lblAcW = lblAc.PreferredWidth + ScalePx(5, dpi);

            int catW = ScalePx(96, dpi);
            int acW = ScalePx(72, dpi);
            int refreshW = Math.Max(ScalePx(66, dpi), TextRenderer.MeasureText("Refresh", btnRefresh.Font ?? Font).Width + ScalePx(16, dpi));

            int fixedRight = lblCatW + catW + gap + lblAcW + acW + gap + refreshW + gap;
            int searchW = Math.Max(ScalePx(90, dpi), contentW - lblSearchW - fixedRight);

            txtSearch.SetBounds(pad + lblSearchW, y + ScalePx(1, dpi), searchW, ctrlH);
            int curX = txtSearch.Right + gap;
            lblCategory.Location = new Point(curX, y + ScalePx(4, dpi));
            curX += lblCatW;
            cmbCategory.SetBounds(curX, y, catW, ctrlH);
            curX = cmbCategory.Right + gap;
            lblAc.Location = new Point(curX, y + ScalePx(4, dpi));
            curX += lblAcW;
            cmbAcFilter.SetBounds(curX, y, acW, ctrlH);
            curX = cmbAcFilter.Right + gap;
            btnRefresh.SetBounds(curX, y, refreshW, ctrlH);

            y += ctrlH + rowGap;

            // Bottom status
            int statusH = ScalePx(18, dpi);
            int statusY = h - pad - statusH;
            lblStatus.SetBounds(pad, statusY, contentW, statusH);

            // Headers row (Left = Bank, Right = Inventory)
            int headerH = ScalePx(18, dpi);
            int midW = Math.Max(
                ScalePx(68, dpi),
                Math.Max(
                    TextRenderer.MeasureText("← Bank", btnInvToBank.Font ?? Font).Width,
                    TextRenderer.MeasureText("⇄ Swap", btnSwap.Font ?? Font).Width) + ScalePx(16, dpi));
            int paneW = Math.Max(ScalePx(150, dpi), (contentW - midW - gap * 2) / 2);
            int rightPaneX = pad + paneW + gap + midW + gap;
            int rightPaneW = Math.Max(ScalePx(150, dpi), w - pad - rightPaneX);

            lblBankHeader.SetBounds(pad, y, paneW, headerH);
            lblInvHeader.SetBounds(rightPaneX, y, rightPaneW, headerH);

            int listY = y + headerH + ScalePx(3, dpi);
            int listH = Math.Max(ScalePx(110, dpi), statusY - rowGap - listY);

            lvBank.SetBounds(pad, listY, paneW, listH);
            lvInv.SetBounds(rightPaneX, listY, rightPaneW, listH);

            // Middle transfer buttons centered vertically
            int midX = pad + paneW + gap;
            int btnH = ScalePx(26, dpi);
            int totalMidH = (btnH * 3) + (gap * 2);
            int midStartY = listY + Math.Max(0, (listH - totalMidH) / 2);

            btnBankToInv.SetBounds(midX, midStartY, midW, btnH);
            btnInvToBank.SetBounds(midX, btnBankToInv.Bottom + gap, midW, btnH);
            btnSwap.SetBounds(midX, btnInvToBank.Bottom + gap, midW, btnH);

            AdjustColumns(lvBank);
            AdjustColumns(lvInv);
        }

        private void AdjustColumns(ListView lv)
        {
            if (_adjustingColumns || lv == null || lv.IsDisposed || !lv.IsHandleCreated || lv.Columns.Count < 5)
                return;

            int availW = lv.ClientRectangle.Width;
            if (availW <= 0)
                return;

            _adjustingColumns = true;
            try
            {
                float dpi = CodexThemeEngine.GetDpiScale(lv);
                Font f = lv.Font ?? Font;
                int pad = ScalePx(10, dpi);

                int MeasureCol(params string[] samples)
                {
                    int max = 0;
                    foreach (string s in samples)
                    {
                        int w = TextRenderer.MeasureText(s, f, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.SingleLine).Width;
                        if (w > max) max = w;
                    }
                    return max + pad;
                }

                int idW = Math.Max(ScalePx(46, dpi), MeasureCol("ID", "99999"));
                int qtyW = Math.Max(ScalePx(36, dpi), MeasureCol("Qty", "9999"));
                int catW = Math.Max(ScalePx(62, dpi), MeasureCol("Category", "Necklace"));
                int tagW = Math.Max(ScalePx(38, dpi), MeasureCol("Tag", "Free", "Eqp"));

                int fixedW = idW + qtyW + catW + tagW;
                int nameW = Math.Max(ScalePx(70, dpi), availW - fixedW);

                lv.Columns[0].Width = idW;
                lv.Columns[1].Width = nameW;
                lv.Columns[2].Width = qtyW;
                lv.Columns[3].Width = catW;
                lv.Columns[4].Width = tagW;
            }
            finally
            {
                _adjustingColumns = false;
            }
        }

        private async Task RefreshDataAsync(bool forceLoadBank, bool silentWhenLoggedOut = false)
        {
            if (_isBusy)
                return;

            if (!Player.IsLoggedIn)
            {
                if (!silentWhenLoggedOut)
                    SetStatus("Log in first to manage Bank & Inventory.", isError: true);
                return;
            }

            int gen = System.Threading.Interlocked.Increment(ref _refreshGen);
            string capturedUser = Player.Username ?? string.Empty;
            _isBusy = true;
            UpdateActionButtons();
            SetStatus("Loading Bank & Inventory...", isError: false);

            try
            {
                if (forceLoadBank)
                {
                    List<InventoryItem> preCheck = await Task.Run(() =>
                    {
                        try { return Player.Bank.Items ?? new List<InventoryItem>(); }
                        catch { return new List<InventoryItem>(); }
                    });

                    if (IsDisposed || System.Threading.Volatile.Read(ref _refreshGen) != gen)
                        return;

                    if (preCheck.Count == 0 && World.RoomId > 0)
                    {
                        await Proxy.Instance.SendToServer($"%xt%zm%loadBank%{World.RoomId}%All%");
                        await Task.Delay(500);
                    }
                }

                if (IsDisposed || System.Threading.Volatile.Read(ref _refreshGen) != gen)
                    return;

                bool applied = await ReloadListsInternalAsync(gen, capturedUser);
                if (applied)
                    SetStatus("Loaded Bank & Inventory.", isError: false);
            }
            catch (Exception ex)
            {
                if (!IsDisposed && System.Threading.Volatile.Read(ref _refreshGen) == gen)
                    SetStatus($"Refresh error: {ex.Message}", isError: true);
            }
            finally
            {
                _isBusy = false;
                if (!IsDisposed)
                    UpdateActionButtons();
            }
        }

        private static bool IsClassItem(InventoryItem item) =>
            item?.Category != null && item.Category.Equals("Class", StringComparison.OrdinalIgnoreCase);

        private static bool IsMiscItem(InventoryItem item) =>
            item?.Category != null && MiscCategories.Contains(item.Category);

        private static bool IsHouseItem(InventoryItem item) =>
            item?.Category != null && HouseCategories.Contains(item.Category);

        private async Task<bool> ReloadListsInternalAsync(int expectedGen = -1, string expectedUser = null)
        {
            if (expectedGen < 0)
            {
                expectedGen = System.Threading.Interlocked.Increment(ref _refreshGen);
                expectedUser = Player.Username ?? string.Empty;
            }

            Player.Inventory.InvalidateCache();

            var snapshot = await Task.Run(() =>
            {
                List<InventoryItem> bankItems = new List<InventoryItem>();
                List<InventoryItem> invItems = new List<InventoryItem>();
                int bUsed = 0, bTotal = 0;
                int iMax = 0, miscMax = 0;

                try { bankItems = Player.Bank.Items ?? new List<InventoryItem>(); } catch { }
                try { invItems = Player.Inventory.Items ?? new List<InventoryItem>(); } catch { }
                try { bUsed = Player.Bank.UsedSlots; } catch { }
                try { bTotal = Player.Bank.TotalSlots; } catch { }
                try { iMax = Player.Inventory.MaxSlots; } catch { }
                try { miscMax = Player.Inventory.MiscSlots; } catch { }

                // Separate Bag slots from Class & Misc items (matching AQW InvCat rules)
                int bagUsed = 0;
                int miscUsed = 0;
                foreach (InventoryItem it in invItems)
                {
                    if (it == null || IsClassItem(it) || IsHouseItem(it))
                        continue;
                    if (IsMiscItem(it))
                        miscUsed++;
                    else
                        bagUsed++;
                }

                if (miscMax <= 0 && miscUsed > 0)
                    miscMax = 100;

                return new
                {
                    BankItems = bankItems,
                    InvItems = invItems,
                    BankUsed = bUsed,
                    BankTotal = bTotal,
                    BagUsed = bagUsed,
                    InvMax = iMax,
                    MiscUsed = miscUsed,
                    MiscMax = miscMax
                };
            });

            if (IsDisposed || System.Threading.Volatile.Read(ref _refreshGen) != expectedGen)
                return false;

            if (!string.IsNullOrEmpty(expectedUser) &&
                (!Player.IsLoggedIn || !string.Equals(Player.Username ?? string.Empty, expectedUser, StringComparison.OrdinalIgnoreCase)))
                return false;

            _allBankItems = snapshot.BankItems;
            _allInvItems = snapshot.InvItems;
            _bankUsedSlots = snapshot.BankUsed;
            _bankTotalSlots = snapshot.BankTotal;
            _invBagUsedSlots = snapshot.BagUsed;
            _invMaxSlots = snapshot.InvMax;
            _invMiscUsedSlots = snapshot.MiscUsed;
            _invMiscMaxSlots = snapshot.MiscMax;

            ApplyFilters();
            return true;
        }

        private void ApplyFilters()
        {
            string query = txtSearch.Text?.Trim() ?? string.Empty;
            string category = cmbCategory.SelectedItem?.ToString() ?? "All";
            string acFilter = cmbAcFilter.SelectedItem?.ToString() ?? "All";

            _filteredBank = _allBankItems.Where(i => MatchesFilter(i, query, category, acFilter)).ToList();
            _filteredInv = _allInvItems.Where(i => MatchesFilter(i, query, category, acFilter)).ToList();

            SortItemList(_filteredBank, _bankSortCol, _bankSortDesc, isInventory: false);
            SortItemList(_filteredInv, _invSortCol, _invSortDesc, isInventory: true);

            UpdateVirtualList(lvBank, _bankRowCache, _filteredBank.Count);
            UpdateVirtualList(lvInv, _invRowCache, _filteredInv.Count);

            lblBankHeader.Text = $"Bank : {_bankUsedSlots}/{_bankTotalSlots}  ({ _filteredBank.Count})";
            lblInvHeader.Text = _invMiscMaxSlots > 0
                ? $"Bag : {_invBagUsedSlots}/{_invMaxSlots} | Misc : {_invMiscUsedSlots}/{_invMiscMaxSlots}  ({_filteredInv.Count})"
                : $"Inventory : {_invBagUsedSlots}/{_invMaxSlots}  ({_filteredInv.Count})";

            UpdateActionButtons();
        }

        private static void UpdateVirtualList(ListView lv, Dictionary<int, ListViewItem> cache, int count)
        {
            lv.BeginUpdate();
            try
            {
                cache.Clear();
                lv.SelectedIndices.Clear();
                lv.VirtualListSize = count;
                lv.Invalidate();
            }
            finally
            {
                lv.EndUpdate();
            }
        }

        private static void SortItemList(List<InventoryItem> list, int col, bool desc, bool isInventory)
        {
            list.Sort((a, b) =>
            {
                int res;
                switch (col)
                {
                    case 0:
                        res = a.Id.CompareTo(b.Id);
                        break;
                    case 2:
                        res = a.Quantity.CompareTo(b.Quantity);
                        break;
                    case 3:
                        res = string.Compare(a.Category ?? string.Empty, b.Category ?? string.Empty, StringComparison.OrdinalIgnoreCase);
                        break;
                    case 4:
                        string ta = (isInventory && a.IsEquipped) ? "Eqp" : (a.IsAcItem ? "AC" : "Free");
                        string tb = (isInventory && b.IsEquipped) ? "Eqp" : (b.IsAcItem ? "AC" : "Free");
                        res = string.Compare(ta, tb, StringComparison.OrdinalIgnoreCase);
                        break;
                    default:
                        res = string.Compare(a.Name ?? string.Empty, b.Name ?? string.Empty, StringComparison.OrdinalIgnoreCase);
                        break;
                }
                if (res == 0 && col != 1)
                    res = string.Compare(a.Name ?? string.Empty, b.Name ?? string.Empty, StringComparison.OrdinalIgnoreCase);
                return desc ? -res : res;
            });
        }

        private static bool MatchesFilter(InventoryItem item, string query, string category, string acFilter)
        {
            if (item == null)
                return false;

            if (!string.IsNullOrEmpty(query))
            {
                bool nameMatch = !string.IsNullOrEmpty(item.Name) &&
                                 item.Name.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
                bool idMatch = item.Id.ToString().IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
                if (!nameMatch && !idMatch)
                    return false;
            }

            if (acFilter == "AC" && !item.IsAcItem)
                return false;
            if (acFilter == "Non-AC" && item.IsAcItem)
                return false;

            if (!string.IsNullOrEmpty(category) && category != "All")
            {
                string cat = item.Category ?? string.Empty;
                if (category == "Weapons")
                {
                    if (!InventoryItem.Weapons.Contains(cat))
                        return false;
                }
                else if (category == "Item / Misc")
                {
                    if (!MiscCategories.Contains(cat))
                        return false;
                }
                else if (category == "House")
                {
                    if (!HouseCategories.Contains(cat))
                        return false;
                }
                else if (!string.Equals(cat, category, StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }
            }

            return true;
        }

        private List<InventoryItem> GetSelectedItems(ListView lv, List<InventoryItem> source)
        {
            var result = new List<InventoryItem>();
            foreach (int idx in lv.SelectedIndices)
            {
                if (idx >= 0 && idx < source.Count)
                {
                    InventoryItem item = source[idx];
                    if (item != null && !string.IsNullOrEmpty(item.Name))
                        result.Add(item);
                }
            }
            return result;
        }

        private bool HasLocalInvSpace(InventoryItem item, ref int bagFree, ref int miscFree)
        {
            if (item == null)
                return false;

            if (_allInvItems.Any(i => i.Id == item.Id && i.Quantity + item.Quantity <= i.MaxStack))
                return true;

            if (IsClassItem(item) || IsHouseItem(item))
                return true;

            if (IsMiscItem(item))
            {
                if (_invMiscMaxSlots <= 0)
                    return true;
                if (miscFree <= 0)
                    return false;
                miscFree--;
                return true;
            }

            if (_invMaxSlots <= 0)
                return true;
            if (bagFree <= 0)
                return false;
            bagFree--;
            return true;
        }

        private async Task TransferBankToInvAsync()
        {
            if (_isBusy || !Player.IsLoggedIn)
                return;

            List<InventoryItem> selected = GetSelectedItems(lvBank, _filteredBank);
            if (selected.Count == 0)
                return;

            _isBusy = true;
            UpdateActionButtons();
            int moved = 0;
            int skippedSpace = 0;
            int bagFree = Math.Max(0, _invMaxSlots - _invBagUsedSlots);
            int miscFree = Math.Max(0, _invMiscMaxSlots - _invMiscUsedSlots);

            try
            {
                foreach (InventoryItem item in selected)
                {
                    if (IsDisposed || !Player.IsLoggedIn)
                        break;

                    if (!HasLocalInvSpace(item, ref bagFree, ref miscFree))
                    {
                        skippedSpace++;
                        continue;
                    }

                    await Task.Run(() => Player.Bank.TransferFromBank(item.Name));
                    moved++;
                    await Task.Delay(200);
                }

                await Task.Delay(200);
                await ReloadListsInternalAsync();

                if (skippedSpace > 0)
                    SetStatus($"Moved {moved} item(s) to Inventory. Skipped {skippedSpace} (Inventory full).", isError: moved == 0);
                else
                    SetStatus($"Moved {moved} item(s) from Bank to Inventory.", isError: false);
            }
            catch (Exception ex)
            {
                SetStatus($"Transfer error: {ex.Message}", isError: true);
            }
            finally
            {
                _isBusy = false;
                UpdateActionButtons();
            }
        }

        private async Task TransferInvToBankAsync()
        {
            if (_isBusy || !Player.IsLoggedIn)
                return;

            List<InventoryItem> selected = GetSelectedItems(lvInv, _filteredInv);
            if (selected.Count == 0)
                return;

            _isBusy = true;
            UpdateActionButtons();
            int moved = 0;
            int skippedEquipped = 0;
            int skippedProhibited = 0;
            int skippedFull = 0;

            try
            {
                int availBank = await Task.Run(() =>
                {
                    try { return Player.Bank.AvailableSlots; }
                    catch { return 0; }
                });

                foreach (InventoryItem item in selected)
                {
                    if (IsDisposed || !Player.IsLoggedIn)
                        break;

                    if (item.IsEquipped)
                    {
                        skippedEquipped++;
                        continue;
                    }

                    bool canBank = await Task.Run(() =>
                    {
                        try { return Player.Inventory.CanBank(item); }
                        catch { return true; }
                    });

                    if (!canBank)
                    {
                        skippedProhibited++;
                        continue;
                    }

                    if (!item.IsAcItem)
                    {
                        bool stacksIntoExistingBank = _allBankItems.Any(b =>
                            b.Id == item.Id && b.Quantity + item.Quantity <= b.MaxStack);
                        if (!stacksIntoExistingBank)
                        {
                            if (availBank <= 0)
                            {
                                skippedFull++;
                                continue;
                            }
                            availBank--;
                        }
                    }

                    await Task.Run(() => Player.Bank.TransferToBank(item.Name));
                    moved++;
                    await Task.Delay(200);
                }

                await Task.Delay(200);
                await ReloadListsInternalAsync();

                var notes = new List<string>();
                if (skippedEquipped > 0) notes.Add($"{skippedEquipped} equipped");
                if (skippedProhibited > 0) notes.Add($"{skippedProhibited} class locked");
                if (skippedFull > 0) notes.Add($"{skippedFull} bank full");

                if (notes.Count > 0)
                    SetStatus($"Moved {moved} item(s) to Bank. Skipped: {string.Join(", ", notes)}.", isError: moved == 0);
                else
                    SetStatus($"Moved {moved} item(s) from Inventory to Bank.", isError: false);
            }
            catch (Exception ex)
            {
                SetStatus($"Transfer error: {ex.Message}", isError: true);
            }
            finally
            {
                _isBusy = false;
                UpdateActionButtons();
            }
        }

        private async Task SwapSelectedAsync()
        {
            if (_isBusy || !Player.IsLoggedIn)
                return;

            if (lvBank.SelectedIndices.Count != 1 || lvInv.SelectedIndices.Count != 1)
            {
                SetStatus("Select exactly 1 item in Bank and 1 item in Inventory to swap.", isError: true);
                return;
            }

            InventoryItem bankItem = _filteredBank[lvBank.SelectedIndices[0]];
            InventoryItem invItem = _filteredInv[lvInv.SelectedIndices[0]];

            if (bankItem == null || invItem == null)
                return;

            if (invItem.IsEquipped)
            {
                SetStatus("Cannot swap an equipped item.", isError: true);
                return;
            }

            bool canBank = await Task.Run(() =>
            {
                try { return Player.Inventory.CanBank(invItem); }
                catch { return true; }
            });

            if (!canBank)
            {
                SetStatus($"Cannot bank '{invItem.Name}' (Class rules).", isError: true);
                return;
            }

            _isBusy = true;
            UpdateActionButtons();
            try
            {
                await Task.Run(() => Player.Bank.Swap(invItem.Name, bankItem.Name));
                await Task.Delay(350);
                await ReloadListsInternalAsync();
                SetStatus($"Swapped '{invItem.Name}' <-> '{bankItem.Name}'.", isError: false);
            }
            catch (Exception ex)
            {
                SetStatus($"Swap error: {ex.Message}", isError: true);
            }
            finally
            {
                _isBusy = false;
                UpdateActionButtons();
            }
        }

        private void UpdateActionButtons()
        {
            bool idle = !_isBusy;
            btnRefresh.Enabled = idle;
            btnBankToInv.Enabled = idle && lvBank.SelectedIndices.Count > 0;
            btnInvToBank.Enabled = idle && lvInv.SelectedIndices.Count > 0;
            btnSwap.Enabled = idle && lvBank.SelectedIndices.Count == 1 && lvInv.SelectedIndices.Count == 1;
        }

        private void SetStatus(string message, bool isError)
        {
            if (IsDisposed)
                return;
            lblStatus.ForeColor = isError
                ? Color.FromArgb(240, 110, 110)
                : Color.FromArgb(145, 210, 165);
            lblStatus.Text = message;
        }

        private void BankForm_FormClosing(object sender, FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing || e.CloseReason == CloseReason.TaskManagerClosing)
            {
                e.Cancel = true;
                Hide();
            }
        }
    }
}
