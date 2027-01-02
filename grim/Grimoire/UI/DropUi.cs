using DarkUI.Forms;
using Grimoire.Botting;
using Grimoire.Game;
using Grimoire.Game.Data;
using Grimoire.Tools;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Grimoire.UI
{
    public partial class DropUi : GrimDarkForm
    {
        public static DropUi instance { get; } = new DropUi();

        private readonly HashSet<string> blacklisted = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private bool _layoutInitialized;
        private bool _isTakingDrops;

        public DropUi()
        {
            InitializeComponent();
            InitListView();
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
            AdjustColumnWidth();
        }

        protected override void OnDpiChanged(DpiChangedEventArgs e)
        {
            base.OnDpiChanged(e);
            ApplyResponsiveLayout(setInitialSize: false);
        }

        private int ScalePx(int px, float dpi) => Math.Max(1, (int)Math.Round(px * dpi));

        private void ApplyResponsiveLayout(bool setInitialSize)
        {
            float dpi = CodexThemeEngine.GetDpiScale(this);
            int padX = ScalePx(12, dpi);
            int padY = ScalePx(10, dpi);
            int gap = ScalePx(8, dpi);
            int rowGap = ScalePx(6, dpi);
            int btnPadX = ScalePx(22, dpi);

            Font btnFont = darkButton1.Font ?? Font;
            Font cbFont = cbRejectDrop.Font ?? Font;
            Font lblFont = lblCount.Font ?? Font;

            int MeasureTextW(string text, Font f) =>
                TextRenderer.MeasureText(text, f, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.SingleLine).Width;

            int textH = TextRenderer.MeasureText("Ag", btnFont, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.SingleLine).Height;
            int rowH = Math.Max(ScalePx(28, dpi), textH + ScalePx(10, dpi));

            int col0W = Math.Max(ScalePx(136, dpi), Math.Max(MeasureTextW(darkButton1.Text, btnFont), MeasureTextW(darkButton2.Text, btnFont)) + btnPadX);
            int cbW = MeasureTextW(cbRejectDrop.Text, cbFont) + ScalePx(30, dpi);
            int takeAcW = MeasureTextW(btnTakeAcDrop.Text, btnFont) + btnPadX;
            int col1MinW = Math.Max(ScalePx(165, dpi), Math.Max(cbW, takeAcW));
            int col2W = Math.Max(
                ScalePx(124, dpi),
                Math.Max(
                    MeasureTextW(btnTakedrop.Text, btnFont) + btnPadX,
                    MeasureTextW("Drop count : 9999", lblFont) + ScalePx(10, dpi)));

            pnlBottom.Padding = new Padding(padX, padY, padX, padY);
            pnlBottom.Height = (rowH * 2) + rowGap + (padY * 2);

            tblBottom.SuspendLayout();
            tblBottom.ColumnStyles[0] = new ColumnStyle(SizeType.Absolute, col0W + gap);
            tblBottom.ColumnStyles[1] = new ColumnStyle(SizeType.Percent, 100f);
            tblBottom.ColumnStyles[2] = new ColumnStyle(SizeType.Absolute, col2W + gap);

            darkButton1.Margin = new Padding(0, 0, gap, rowGap / 2);
            cbRejectDrop.Margin = new Padding(ScalePx(4, dpi), 0, gap, rowGap / 2);
            btnTakedrop.Margin = new Padding(gap, 0, 0, rowGap / 2);
            darkButton2.Margin = new Padding(0, rowGap - (rowGap / 2), gap, 0);
            btnTakeAcDrop.Margin = new Padding(0, rowGap - (rowGap / 2), gap, 0);
            lblCount.Margin = new Padding(gap, rowGap - (rowGap / 2), 0, 0);
            tblBottom.ResumeLayout(true);

            int minClientW = (padX * 2) + col0W + col1MinW + col2W + (gap * 3);
            int minClientH = pnlBottom.Height + ScalePx(180, dpi);

            Size nonClient = Size - ClientSize;
            MinimumSize = new Size(minClientW + nonClient.Width, minClientH + nonClient.Height);

            if (setInitialSize)
            {
                int desiredClientW = Math.Max(minClientW + ScalePx(20, dpi), ScalePx(520, dpi));
                int desiredClientH = Math.Max(minClientH + ScalePx(80, dpi), ScalePx(360, dpi));
                ClientSize = new Size(desiredClientW, desiredClientH);
            }
            else if (ClientSize.Width < minClientW || ClientSize.Height < minClientH)
            {
                ClientSize = new Size(Math.Max(ClientSize.Width, minClientW), Math.Max(ClientSize.Height, minClientH));
            }

            _lastAdjustedWidth = -1;
            AdjustColumnWidth();
        }

        #region ListView Related
        private void InitListView()
        {
            listView.View = View.Details;
            listView.FullRowSelect = true;
            listView.GridLines = false;
            listView.MultiSelect = true;
            listView.HideSelection = false;
            listView.OwnerDraw = true;
            listView.HeaderStyle = ColumnHeaderStyle.Clickable;

            // Column init (widths are recalculated dynamically for active DPI)
            listView.Columns.Clear();
            listView.Columns.Add("Name", 200);
            listView.Columns.Add("Qty", 50, HorizontalAlignment.Center);
            listView.Columns.Add("Category", 85, HorizontalAlignment.Center);
            listView.Columns.Add("AC | Member", 110, HorizontalAlignment.Center);

            // --- DRAW COLUMN HEADER ---
            listView.DrawColumnHeader += (s, e) =>
            {
                using (var brush = new SolidBrush(Color.FromArgb(35, 35, 45)))
                    e.Graphics.FillRectangle(brush, e.Bounds);

                int pad = Math.Max(4, (int)Math.Round(6f * CodexThemeEngine.GetDpiScale(listView)));
                Rectangle textRect = new Rectangle(e.Bounds.X + pad, e.Bounds.Y, Math.Max(0, e.Bounds.Width - pad * 2), e.Bounds.Height);
                TextFormatFlags flags = e.ColumnIndex == 0
                    ? (TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis)
                    : (TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

                TextRenderer.DrawText(e.Graphics, e.Header.Text, e.Font, textRect, Color.White, flags);

                using (var p = new Pen(Color.FromArgb(55, 55, 68)))
                {
                    e.Graphics.DrawLine(p, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
                    if (e.ColumnIndex < listView.Columns.Count - 1)
                        e.Graphics.DrawLine(p, e.Bounds.Right - 1, e.Bounds.Top + 4, e.Bounds.Right - 1, e.Bounds.Bottom - 4);
                }
            };

            // --- DRAW ITEM ---
            listView.DrawItem += (s, e) =>
            {
                e.DrawDefault = false;
            };

            // --- DRAW SUB ITEM ---
            listView.DrawSubItem += (s, e) =>
            {
                bool isSelected = e.Item.Selected;

                Color backColor = isSelected ? Color.FromArgb(60, 120, 200) : Color.FromArgb(36, 36, 46);

                // Highlight AC items in golden/yellow text
                bool isAc = false;
                if (e.Item.Tag is InventoryItem tagItem)
                {
                    isAc = tagItem.IsAcItem;
                }
                else if (e.Item.SubItems.Count > 3 && e.Item.SubItems[3].Text.StartsWith("AC", StringComparison.OrdinalIgnoreCase))
                {
                    isAc = true;
                }

                Color foreColor = isSelected 
                    ? Color.White 
                    : (isAc ? Color.FromArgb(255, 215, 0) : Color.Gainsboro);

                // Background
                using (var b = new SolidBrush(backColor))
                    e.Graphics.FillRectangle(b, e.Bounds);

                // Text Alignment
                int textPad = Math.Max(4, (int)Math.Round(6f * CodexThemeEngine.GetDpiScale(listView)));
                Rectangle textRect = e.ColumnIndex == 0
                    ? new Rectangle(e.Bounds.X + textPad, e.Bounds.Y, Math.Max(0, e.Bounds.Width - textPad * 2), e.Bounds.Height)
                    : e.Bounds;
                TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis;
                if (e.ColumnIndex == 1 || e.ColumnIndex == 2 || e.ColumnIndex == 3)
                {
                    flags = TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.EndEllipsis;
                }

                TextRenderer.DrawText(e.Graphics, e.SubItem.Text, e.SubItem.Font,
                    textRect, foreColor, flags);

                // Grid separators
                using (var p = new Pen(Color.FromArgb(50, 50, 60)))
                {
                    e.Graphics.DrawLine(p, e.Bounds.Right - 1, e.Bounds.Top, e.Bounds.Right - 1, e.Bounds.Bottom);
                    e.Graphics.DrawLine(p, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
                }
            };

            // Sorting
            listView.ColumnClick += (s, e) =>
            {
                if (e.Column == lastColumn)
                    descending = !descending;
                else
                    descending = false;

                lastColumn = e.Column;
                listView.ListViewItemSorter = new ListViewItemComparer(e.Column, descending);
                listView.Sort();
            };

            // Double click to take drop immediately
            listView.DoubleClick += async (s, e) =>
            {
                if (listView.SelectedItems.Count > 0)
                {
                    var selected = listView.SelectedItems[0];
                    if (selected.Tag is InventoryItem ii && ii.Id > 0)
                    {
                        await World.DropStack.GetDrop(ii.Id);
                    }
                    else
                    {
                        await World.DropStack.GetDrop(selected.Text);
                    }
                }
            };

            listView.Resize += (s, e) => AdjustColumnWidth();
            EnableDoubleBuffer(listView);
        }

        private int lastColumn = -1;
        private bool descending = false;

        private bool _adjustingColumns;
        private int _lastAdjustedWidth = -1;
        private float _lastAdjustedDpi;

        private bool EnsureUiThread(Action uiAction)
        {
            if (IsDisposed || Disposing)
                return false;

            if (IsHandleCreated)
            {
                if (InvokeRequired)
                {
                    try { BeginInvoke(uiAction); } catch { }
                    return false;
                }
                return true;
            }

            Root root = Root.Instance;
            if (root != null && !root.IsDisposed && root.IsHandleCreated)
            {
                if (root.InvokeRequired)
                {
                    try { root.BeginInvoke(uiAction); } catch { }
                    return false;
                }
                return true;
            }

            return false;
        }

        private void AdjustColumnWidth()
        {
            if (_adjustingColumns || listView == null || listView.IsDisposed || !IsHandleCreated || !listView.IsHandleCreated || listView.Columns.Count < 4)
                return;

            int availableWidth = listView.ClientRectangle.Width;
            if (availableWidth <= 0)
                return;

            float dpi = CodexThemeEngine.GetDpiScale(listView);
            if (availableWidth == _lastAdjustedWidth && Math.Abs(dpi - _lastAdjustedDpi) < 0.001f)
                return;

            _adjustingColumns = true;
            try
            {
                _lastAdjustedWidth = availableWidth;
                _lastAdjustedDpi = dpi;
                Font f = listView.Font ?? Font;
                int colPad = ScalePx(18, dpi);

                int MeasureCol(params string[] samples)
                {
                    int max = 0;
                    foreach (string s in samples)
                    {
                        int w = TextRenderer.MeasureText(s, f, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.SingleLine).Width;
                        if (w > max) max = w;
                    }
                    return max + colPad;
                }

                int qtyW = Math.Max(ScalePx(48, dpi), MeasureCol("Qty", "9999"));
                int catW = Math.Max(ScalePx(84, dpi), MeasureCol("Category", "Resource", "Weapon"));
                int acW = Math.Max(ScalePx(104, dpi), MeasureCol("AC | Member", "No | Free", "AC | Free"));

                int fixedColumnsWidth = qtyW + catW + acW;
                int nameWidth = availableWidth - fixedColumnsWidth;
                if (nameWidth < ScalePx(100, dpi))
                    nameWidth = ScalePx(100, dpi);

                listView.Columns[0].Width = nameWidth;
                listView.Columns[1].Width = qtyW;
                listView.Columns[2].Width = catW;
                listView.Columns[3].Width = acW;
            }
            finally
            {
                _adjustingColumns = false;
            }
        }

        private void EnableDoubleBuffer(ListView lv)
        {
            lv.GetType().GetProperty("DoubleBuffered",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                ?.SetValue(lv, true, null);
        }

        private List<ListViewItem> GetSelected()
        {
            return listView.SelectedItems.Cast<ListViewItem>().ToList();
        }
        #endregion

        private readonly object _dropQueueLock = new object();
        private readonly Queue<DropMutation> _dropQueue = new Queue<DropMutation>();
        private int _dropFlushScheduled;

        private struct DropMutation
        {
            public bool IsRemove;
            public string RemoveName;
            public InventoryItem AddItem;
        }

        private void ScheduleDropFlush()
        {
            if (System.Threading.Interlocked.CompareExchange(ref _dropFlushScheduled, 1, 0) != 0)
                return;

            Action flush = FlushPendingDropMutations;
            if (IsDisposed || Disposing)
            {
                System.Threading.Interlocked.Exchange(ref _dropFlushScheduled, 0);
                return;
            }

            if (IsHandleCreated)
            {
                if (InvokeRequired)
                {
                    try { BeginInvoke(flush); }
                    catch { System.Threading.Interlocked.Exchange(ref _dropFlushScheduled, 0); }
                }
                else
                {
                    flush();
                }
                return;
            }

            Root root = Root.Instance;
            if (root != null && !root.IsDisposed && root.IsHandleCreated)
            {
                if (root.InvokeRequired)
                {
                    try { root.BeginInvoke(flush); }
                    catch { System.Threading.Interlocked.Exchange(ref _dropFlushScheduled, 0); }
                }
                else
                {
                    flush();
                }
                return;
            }

            System.Threading.Interlocked.Exchange(ref _dropFlushScheduled, 0);
        }

        private void FlushPendingDropMutations()
        {
            System.Threading.Interlocked.Exchange(ref _dropFlushScheduled, 0);
            if (IsDisposed || Disposing || listView == null || listView.IsDisposed)
                return;

            List<DropMutation> batch = null;
            lock (_dropQueueLock)
            {
                if (_dropQueue.Count == 0)
                    return;
                batch = new List<DropMutation>(_dropQueue.Count);
                while (_dropQueue.Count > 0)
                    batch.Add(_dropQueue.Dequeue());
            }

            bool changed = false;
            listView.BeginUpdate();
            try
            {
                foreach (DropMutation op in batch)
                {
                    if (op.IsRemove)
                    {
                        var existing = listView.Items.Cast<ListViewItem>()
                            .FirstOrDefault(i => i.Text.EqualsIgnoreCase(op.RemoveName));
                        if (existing != null)
                        {
                            listView.Items.Remove(existing);
                            changed = true;
                        }
                    }
                    else if (op.AddItem != null && !string.IsNullOrWhiteSpace(op.AddItem.Name))
                    {
                        InventoryItem item = op.AddItem;
                        if (blacklisted.Contains(item.Name))
                            continue;

                        ListViewItem existing = null;
                        foreach (ListViewItem lvi in listView.Items)
                        {
                            if (lvi.Text.EqualsIgnoreCase(item.Name))
                            {
                                existing = lvi;
                                break;
                            }
                        }

                        if (existing != null)
                        {
                            if (int.TryParse(existing.SubItems[1].Text, out int qty))
                                existing.SubItems[1].Text = (qty + item.Quantity).ToString();
                            if (item.Id > 0)
                                existing.Tag = item;
                            changed = true;
                        }
                        else
                        {
                            var lvi = new ListViewItem(item.Name);
                            lvi.Tag = item;
                            lvi.SubItems.Add(item.Quantity.ToString());
                            lvi.SubItems.Add(item.Category ?? "Item");
                            string acmember = (item.IsAcItem ? "AC" : "No") + " | " + (item.IsMemberOnly ? "Yes" : "Free");
                            lvi.SubItems.Add(acmember);
                            listView.Items.Add(lvi);
                            changed = true;
                        }
                    }
                }
            }
            finally
            {
                listView.EndUpdate();
            }

            if (changed)
                UpdateDropCount();

            bool more;
            lock (_dropQueueLock)
                more = _dropQueue.Count > 0;
            if (more)
                ScheduleDropFlush();
        }

        public void RemoveItem(string itemName)
        {
            if (string.IsNullOrEmpty(itemName)) return;

            lock (_dropQueueLock)
            {
                _dropQueue.Enqueue(new DropMutation { IsRemove = true, RemoveName = itemName });
            }
            ScheduleDropFlush();
        }

        public void AddItem(InventoryItem item)
        {
            if (item == null || string.IsNullOrWhiteSpace(item.Name))
                return;

            lock (_dropQueueLock)
            {
                _dropQueue.Enqueue(new DropMutation { IsRemove = false, AddItem = item });
            }
            ScheduleDropFlush();
        }

        private void btnTakeDrop_Click(object sender, EventArgs e) =>
            _ = Grimoire.UI.UiTasks.Observe(btnTakeDrop_ClickAsync(sender, e), nameof(btnTakeDrop_Click));

        private async System.Threading.Tasks.Task btnTakeDrop_ClickAsync(object sender, EventArgs e)
        {
            if (_isTakingDrops)
                return;

            var selectedItems = GetSelected();
            if (selectedItems.Count == 0)
            {
                MessageBox.Show("Please select at least one item to take.", "Info", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            _isTakingDrops = true;
            try
            {
                foreach (var item in selectedItems)
                {
                    if (IsDisposed) return;
                    if (item.Tag is InventoryItem ii && ii.Id > 0)
                    {
                        await World.DropStack.GetDrop(ii.Id);
                    }
                    else
                    {
                        await World.DropStack.GetDrop(item.Text);
                    }
                    await Task.Delay(250);
                }
                if (!IsDisposed)
                    UpdateDropCount();
            }
            finally
            {
                _isTakingDrops = false;
            }
        }

        private void btnTakeAcDrop_Click(object sender, EventArgs e) =>
            _ = Grimoire.UI.UiTasks.Observe(btnTakeAcDrop_ClickAsync(sender, e), nameof(btnTakeAcDrop_Click));

        private async System.Threading.Tasks.Task btnTakeAcDrop_ClickAsync(object sender, EventArgs e)
        {
            if (_isTakingDrops)
                return;

            var toTakeIds = new HashSet<int>();
            var toTakeNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            // 1. From World.DropStack
            foreach (var drop in World.DropStack.Where(d => d.IsAcItem))
            {
                if (drop.Id > 0)
                    toTakeIds.Add(drop.Id);
            }

            // 2. From ListView items (in case of UI sync or tag info)
            foreach (ListViewItem lvi in listView.Items)
            {
                if (lvi.Tag is InventoryItem ii && ii.IsAcItem && ii.Id > 0)
                {
                    toTakeIds.Add(ii.Id);
                }
                else if (lvi.SubItems.Count > 3 && lvi.SubItems[3].Text.StartsWith("AC", StringComparison.OrdinalIgnoreCase))
                {
                    toTakeNames.Add(lvi.Text);
                }
            }

            if (toTakeIds.Count == 0 && toTakeNames.Count == 0)
            {
                return;
            }

            _isTakingDrops = true;
            try
            {
                foreach (int id in toTakeIds)
                {
                    if (IsDisposed) return;
                    await World.DropStack.GetDrop(id);
                    await Task.Delay(250);
                }

                foreach (string name in toTakeNames)
                {
                    if (IsDisposed) return;
                    await World.DropStack.GetDrop(name);
                    await Task.Delay(250);
                }

                if (!IsDisposed)
                    UpdateDropCount();
            }
            finally
            {
                _isTakingDrops = false;
            }
        }

        private void btnRejectBlacklist_Click(object sender, EventArgs e)
        {
            var selected = GetSelected();
            if (selected.Count == 0) return;

            foreach (var item in selected)
            {
                string name = item.Text;
                blacklisted.Add(name);

                var drop = World.DropStack.FirstOrDefault(d => d.Name.EqualsIgnoreCase(name));
                if (drop != null)
                {
                    if (!string.IsNullOrEmpty(drop.Name))
                        Flash.Call("RejectDrop", new string[2] { drop.Name.ToLower(), drop.Id.ToString() });
                    World.DropStack.Remove(name);
                }
                if (item.ListView != null)
                    listView.Items.Remove(item);
            }

            UpdateDropCount();
        }

        private bool clearAlertMsg = false;
        private void btnClear_Click(object sender, EventArgs e)
        {
            if (!clearAlertMsg)
            {
                var result = MessageBox.Show(
                    "This action will clear all Blacklist and Current drops within the UI.\n" +
                    "Do you wish to proceed?",
                    "Caution",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Warning
                );

                if (result == DialogResult.Yes)
                {
                    clearDrop();
                    blacklisted.Clear();
                    clearAlertMsg = true;
                }
                return;
            }
            clearDrop();
        }

        public void clearDrop()
        {
            if (!EnsureUiThread(clearDrop))
                return;

            World.DropStack?.Clear();
            listView.Items.Clear();
            UpdateDropCount();
        }

        private bool messageAlrShown = false;
        private void RejectIngameDrop_Checkedchanged(object sender, EventArgs e)
        {
            Player.isRejectingAllDrop = cbRejectDrop.Checked;
            if (messageAlrShown)
                return;

            MessageBox.Show("This option will automatically reject non-AC drops in-game (preserves AC items). It does not override whitelist settings from bot manager.",
                "Information",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
            messageAlrShown = true;
        }

        private void UpdateDropCount()
        {
            if (!EnsureUiThread(UpdateDropCount))
                return;

            lblCount.Text = $"Drop count : {listView.Items.Count}";
            if (IsHandleCreated && Visible)
                AdjustColumnWidth();
        }

        private void DropUi_FormClosing(object sender, FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing || e.CloseReason == CloseReason.TaskManagerClosing)
            {
                e.Cancel = true;
                if (Root.Instance != null && !Root.Instance.IsDisposed && Root.Instance.Visible && Root.Instance.WindowState != FormWindowState.Minimized)
                {
                    Root.Instance.Activate();
                }
                Hide();
            }
        }
    }

    public class ListViewItemComparer : System.Collections.IComparer
    {
        private readonly int col;
        private readonly bool descending;

        public ListViewItemComparer(int column, bool descending = false)
        {
            col = column;
            this.descending = descending;
        }

        public int Compare(object x, object y)
        {
            var a = ((ListViewItem)x).SubItems[col].Text;
            var b = ((ListViewItem)y).SubItems[col].Text;

            int result;
            if (int.TryParse(a, out int na) && int.TryParse(b, out int nb))
                result = na.CompareTo(nb);
            else
                result = string.Compare(a, b, StringComparison.OrdinalIgnoreCase);

            return descending ? -result : result;
        }
    }
}
