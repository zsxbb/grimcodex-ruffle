using Grimoire.Game;
using Grimoire.Tools;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Grimoire.UI
{
    internal sealed class SkuaForm : GrimDarkForm
    {
        private readonly Root root;
        private readonly TextBox search = new TextBox { Dock = DockStyle.Fill };
        private readonly ListBox list = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false, HorizontalScrollbar = false,
            BorderStyle = BorderStyle.None, DrawMode = DrawMode.OwnerDrawFixed,
            BackColor = Color.FromArgb(37, 37, 42), ForeColor = Color.WhiteSmoke };
        private readonly ScriptDetails details = new ScriptDetails { Dock = DockStyle.Fill };
        private readonly Label count = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
        private readonly Label status = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true, UseMnemonic = false };
        private readonly Button run = new ActionButton(true) { Text = "Run", Dock = DockStyle.Fill, Enabled = false };
        private readonly Button stop = new ActionButton(false) { Text = "Stop", Dock = DockStyle.Fill, Enabled = false };
        private SkuaCatalog catalog;
        private SkuaSearch index;
        private CancellationTokenSource current;
        private bool previousAttack, controlsAttack;
        private readonly Dictionary<ToolStripMenuItem, bool> previousOptions = new Dictionary<ToolStripMenuItem, bool>();

        internal SkuaForm(Root owner)
        {
            root = owner;
            Text = "Skua Scripts";
            ClientSize = new Size(540, 676);
            MinimumSize = new Size(390, 560);
            StartPosition = FormStartPosition.CenterScreen;
            TopMost = true;
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 7, Padding = new Padding(10) };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 82));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 82));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            var cardRow = new RowStyle(SizeType.Absolute, 130);
            var activityRow = new RowStyle(SizeType.Absolute, 48);
            layout.RowStyles.Add(cardRow);
            layout.RowStyles.Add(activityRow);
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
            const string url = "https://github.com/auqw/Skua";
            const string message = "Still experimental. Powered by the auqw team's script, so please support them:";
            var footer = new LinkLabel
            {
                Dock = DockStyle.Fill, Text = message + "\n" + url, UseMnemonic = false,
                TextAlign = ContentAlignment.MiddleCenter, LinkBehavior = LinkBehavior.HoverUnderline,
                Margin = new Padding(3, 6, 3, 0), Padding = new Padding(6, 4, 6, 4)
            };
            footer.Links.Clear();
            footer.Links.Add(message.Length + 1, url.Length);
            footer.LinkClicked += (s,e) =>
            {
                try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true }); }
                catch (Exception ex) { status.Text = ex.Message; }
            };
            var footerRow = new RowStyle(SizeType.Absolute, 68);
            layout.RowStyles.Add(footerRow);
            Action resizeRows = () =>
            {
                cardRow.Height = details.Font.Height * 8 + 12;
                activityRow.Height = status.Font.Height * 2 + 12;
                int width = Math.Max(100, layout.ClientSize.Width - layout.Padding.Horizontal - 24);
                var size = TextRenderer.MeasureText(footer.Text, footer.Font, new Size(width, int.MaxValue),
                    TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
                footerRow.Height = size.Height + footer.Margin.Vertical + footer.Padding.Vertical + 6;
            };
            layout.SizeChanged += (s,e) => resizeRows();
            footer.FontChanged += (s,e) => resizeRows();
            details.FontChanged += (s,e) => resizeRows();
            status.FontChanged += (s,e) => resizeRows();
            Shown += (s,e) => resizeRows();
            var caption = new Label { Text = "Search scripts   ·   Name, #tag, path or description", AutoSize = true };
            layout.Controls.Add(caption, 0, 0);
            layout.SetColumnSpan(caption, 3);
            layout.Controls.Add(search, 0, 1);
            layout.SetColumnSpan(search, 3);
            layout.Controls.Add(list, 0, 2);
            layout.SetColumnSpan(list, 3);
            layout.Controls.Add(details, 0, 3);
            layout.SetColumnSpan(details, 3);
            var activity = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = new Padding(3, 3, 3, 3), Padding = new Padding(8, 0, 6, 0) };
            activity.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            activity.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            activity.Controls.Add(new Label { Text = "Activity", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(4, 0, 12, 0) }, 0, 0);
            activity.Controls.Add(status, 1, 0);
            layout.Controls.Add(activity, 0, 4);
            layout.SetColumnSpan(activity, 3);
            layout.Controls.Add(count, 0, 5);
            layout.Controls.Add(run, 1, 5);
            layout.Controls.Add(stop, 2, 5);
            layout.Controls.Add(footer, 0, 6);
            layout.SetColumnSpan(footer, 3);
            Controls.Add(layout);
            Action applyColors = () =>
            {
                list.BackColor = Color.FromArgb(27, 29, 36);
                activity.BackColor = Color.FromArgb(24, 51, 49);
                activity.Controls[0].BackColor = status.BackColor = activity.BackColor;
                activity.Controls[0].ForeColor = Color.FromArgb(110, 231, 197);
                status.ForeColor = Color.FromArgb(230, 249, 243);
                count.ForeColor = Color.FromArgb(188, 194, 207);
                footer.BackColor = Color.FromArgb(23, 25, 31);
                footer.ForeColor = Color.FromArgb(187, 193, 208);
                footer.LinkColor = footer.VisitedLinkColor = Color.FromArgb(125, 202, 255);
                footer.ActiveLinkColor = Color.White;
            };
            applyColors();
            Shown += (s,e) => applyColors();
            VisibleChanged += (s,e) => { if (Visible) applyColors(); };
            list.FontChanged += (s,e) => list.ItemHeight = list.Font.Height + 8;
            list.ItemHeight = list.Font.Height + 8;
            list.DrawItem += (s,e) =>
            {
                bool selected = (e.State & DrawItemState.Selected) != 0;
                using (var brush = new SolidBrush(selected ? Color.FromArgb(47, 84, 132) : list.BackColor))
                    e.Graphics.FillRectangle(brush, e.Bounds);
                if (e.Index < 0 || e.Index >= list.Items.Count) return;
                var rect = Rectangle.Inflate(e.Bounds, -7, 0);
                TextRenderer.DrawText(e.Graphics, list.Items[e.Index].ToString(), list.Font, rect,
                    selected ? Color.White : Color.WhiteSmoke,
                    TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.PathEllipsis);
            };
            list.HandleCreated += (s,e) => SetWindowTheme(list.Handle, "DarkMode_Explorer", null);
            Disposed += (s,e) => { current?.Cancel(); root?.SetSkuaActive(false); };
            Shown += (s,e) => LoadCatalog();
            search.TextChanged += (s,e) => Filter();
            list.SelectedIndexChanged += (s,e) => UpdateSelection();
            run.Click += (s,e) => { _ = StartScript(); };
            stop.Click += (s,e) => StopScript();
            FormClosing += (s,e) =>
            {
                if (e.CloseReason == CloseReason.UserClosing || e.CloseReason == CloseReason.TaskManagerClosing)
                {
                    e.Cancel = true;
                    Hide();
                }
                else StopScript();
            };
        }

        [System.Runtime.InteropServices.DllImport("uxtheme.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr handle, string app, string subId);

        private void Post(Action action)
        {
            if (IsDisposed || Disposing || !IsHandleCreated) return;
            try { BeginInvoke(new Action(() => { if (!IsDisposed && !Disposing) action(); })); }
            catch (InvalidOperationException) { }
        }

        private void LoadCatalog()
        {
            status.Text = "Loading scripts...";
            catalog = new SkuaCatalog();
            _ = Task.Run(async () =>
            {
                try
                {
                    var data = await catalog.LoadAsync();
                    var loaded = new SkuaSearch(data);
                    Post(() => { index = loaded; Filter(); });
                }
                catch (Exception ex) { Post(() => status.Text = ex.Message); }
            });
        }

        private void Filter()
        {
            if (index == null) return;
            var matches = index.Find(search.Text, out bool approximate);
            list.BeginUpdate();
            try
            {
                list.Items.Clear();
                list.Items.AddRange(matches);
                if (list.Items.Count > 0) list.SelectedIndex = 0;
                UpdateSelection();
                if (current == null) status.Text = list.Items.Count == 0 ? "No matching scripts" : approximate ? "Similar matches – check the script before running" : "Ready";
                count.Text = list.Items.Count + (list.Items.Count == 1 ? " script" : " scripts") + (catalog?.Offline == true ? " (offline)" : "");
            }
            finally { list.EndUpdate(); }
        }

        private void UpdateSelection()
        {
            var item = list.SelectedItem as SkuaEntry;
            details.ShowEntry(item);
            run.Enabled = current == null && item != null;
        }

        internal sealed class ActionButton : Button
        {
            private readonly bool positive;
            private bool hover, pressed;
            public ActionButton(bool positive)
            {
                this.positive = positive;
                FlatStyle = FlatStyle.Flat;
                DoubleBuffered = true;
                Cursor = Cursors.Hand;
                MouseEnter += (s,e) => { hover = true; Invalidate(); };
                MouseLeave += (s,e) => { hover = pressed = false; Invalidate(); };
                MouseDown += (s,e) => { pressed = true; Invalidate(); };
                MouseUp += (s,e) => { pressed = false; Invalidate(); };
                EnabledChanged += (s,e) => { pressed = hover = false; Invalidate(); };
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                if (Width < 14 || Height < 14) return;
                Color color = positive ? Color.FromArgb(19, 122, 79) : Color.FromArgb(188, 51, 65);
                if (!Enabled) color = positive ? Color.FromArgb(33, 63, 51) : Color.FromArgb(75, 39, 47);
                else if (pressed) color = ControlPaint.Dark(color, .15f);
                else if (hover) color = ControlPaint.Light(color, .12f);
                var text = Enabled ? Color.White : positive ? Color.FromArgb(142, 201, 172) : Color.FromArgb(231, 153, 162);
                var g = e.Graphics;
                g.Clear(Parent?.BackColor ?? BackColor);
                using (var path = new System.Drawing.Drawing2D.GraphicsPath())
                using (var fill = new SolidBrush(color))
                {
                    g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                    path.AddArc(0, 0, 12, 12, 180, 90);
                    path.AddArc(Width - 13, 0, 12, 12, 270, 90);
                    path.AddArc(Width - 13, Height - 13, 12, 12, 0, 90);
                    path.AddArc(0, Height - 13, 12, 12, 90, 90);
                    path.CloseFigure();
                    g.FillPath(fill, path);
                }
                TextRenderer.DrawText(g, Text, Font, ClientRectangle, text,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
                if (Focused && ShowFocusCues)
                    ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(ClientRectangle, -4, -4), text, color);
            }
        }

        private sealed class ScriptDetails : Control
        {
            private readonly ToolTip tip = new ToolTip();
            private string title = "", description = "", path = "";
            private string[] tags = Array.Empty<string>();

            public ScriptDetails()
            {
                DoubleBuffered = true;
                ResizeRedraw = true;
                TabStop = false;
                AccessibleRole = AccessibleRole.StaticText;
            }

            private static string Clean(string value)
            {
                var text = (value ?? "").Replace('\r', ' ').Replace('\n', ' ').Trim();
                return text.Equals("null", StringComparison.OrdinalIgnoreCase) ? "" : text;
            }

            public void ShowEntry(SkuaEntry entry)
            {
                path = entry?.Path ?? "";
                title = Clean(entry?.Name);
                if (title.Length == 0) title = System.IO.Path.GetFileNameWithoutExtension(path);
                description = Clean(entry?.Description);
                tags = (entry?.Tags ?? Array.Empty<string>()).Select(Clean).Where(t => t.Length > 0).ToArray();
                AccessibleName = string.Join(Environment.NewLine, new[] { title, description, path, string.Join(", ", tags) }
                    .Where(t => t.Length > 0));
                tip.SetToolTip(this, AccessibleName);
                Invalidate();
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing) tip.Dispose();
                base.Dispose(disposing);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                g.Clear(Color.FromArgb(37, 46, 63));
                int h = Font.Height, x = h * 2 / 3, w = Width - 2 * x;
                if (w <= 0 || path.Length == 0) return;
                const TextFormatFlags flags = TextFormatFlags.PreserveGraphicsTranslateTransform | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;
                const TextFormatFlags line = flags | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter;
                using (var bold = new Font(Font, FontStyle.Bold))
                using (var small = new Font(Font.FontFamily, Font.Size * .9f, Font.Style, Font.Unit))
                using (var fill = new SolidBrush(Color.FromArgb(49, 64, 84)))
                {
                    TextRenderer.DrawText(g, "SCRIPT DETAILS", small, new Rectangle(x, h / 4, w, h),
                        Color.FromArgb(141, 201, 255), line);
                    g.TranslateTransform(0, h);
                    TextRenderer.DrawText(g, title, bold, new Rectangle(x, h / 2, w, h + 3),
                        Color.WhiteSmoke, line | TextFormatFlags.EndEllipsis);
                    TextRenderer.DrawText(g, description, Font, new Rectangle(x, h * 2, w, h * 2),
                        Color.FromArgb(203, 204, 210), flags | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis);
                    TextRenderer.DrawText(g, path.Replace('/', '\\'), small, new Rectangle(x, 4 * h, w, h + 2),
                        Color.FromArgb(162, 166, 176), line | TextFormatFlags.PathEllipsis);
                    int right = x + w, gap = h / 3;
                    for (int i = 0; i < tags.Length; i++)
                    {
                        string tag = tags[i];
                        int width = TextRenderer.MeasureText(g, tag, small, Size.Empty, line).Width + h;
                        bool more = width + (i + 1 < tags.Length ? h * 3 : 0) > right - x;
                        if (more) { tag = "+" + (tags.Length - i); width = Math.Min(h * 3, right - x); }
                        var box = new Rectangle(x, 5 * h + h / 3, width, h + h / 3);
                        g.FillRectangle(fill, box);
                        TextRenderer.DrawText(g, tag, small, box, Color.FromArgb(143, 218, 232), line | TextFormatFlags.HorizontalCenter);
                        if (more) break;
                        x += width + gap;
                    }
                }
            }
        }

        internal void StopScript()
        {
            if (current == null) return;
            status.Text = "Stopping...";
            current.Cancel();
        }

        private bool Busy => root.chkStartBot.Checked || BotManager.ExistingInstance?.ActiveBotEngine?.IsRunning == true;

        private async Task StartScript()
        {
            if (current != null || !(list.SelectedItem is SkuaEntry item)) return;
            if (Busy) { status.Text = "Stop the current bot first."; return; }
            var session = current = new CancellationTokenSource();
            var token = session.Token;

            previousAttack = root.chkAutoAttack.Checked;
            run.Enabled = list.Enabled = search.Enabled = false;
            stop.Enabled = true;
            root.SetSkuaActive(true);
            status.Text = "Preparing scripts...";
            Action<string> report = message => Post(() =>
            {
                if (session == current && !token.IsCancellationRequested) status.Text = message.Replace("[Quest worker]", "Quest").Replace('\r', ' ').Replace('\n', ' ').Trim();
            });
            string result = "Finished";
            try
            {
                await Task.Run(async () =>
                {
                    if (!Player.IsLoggedIn) throw new InvalidOperationException("Log in first.");
                    report(SkuaRuntime.CurrentProgress ?? "Checking Skua runtime...");
                    Action<string> onRuntimeProgress = msg => { if (!string.IsNullOrEmpty(msg)) report(msg); };
                    SkuaRuntime.ProgressChanged += onRuntimeProgress;
                    try
                    {
                        var runtime = SkuaRuntime.EnsureAsync();
                        _ = runtime.ContinueWith(
                            t => { var _ = t.Exception; },
                            CancellationToken.None,
                            TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
                            TaskScheduler.Default);
                        var cancelled = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                        using (token.Register(() => cancelled.TrySetResult(true)))
                        {
                            await Task.WhenAny(runtime, cancelled.Task);
                            token.ThrowIfCancellationRequested();
                            try { await runtime; }
                            catch (Exception ex) { throw new InvalidOperationException("Skua install failed. Retry Run. " + ex.Message, ex); }
                        }
                    }
                    finally
                    {
                        SkuaRuntime.ProgressChanged -= onRuntimeProgress;
                    }
                    report("Preparing scripts...");
                    string path = await catalog.PrepareAsync(item, token);
                    token.ThrowIfCancellationRequested();
                    if (await OnUiAsync(() => Busy, token)) throw new InvalidOperationException("Another bot is active.");
                    report("Compiling...");
                    var worker = new SkuaSession(
                        target => OnUiAsync(() => SetAttack(target), token),
                        (key, value) => Post(() =>
                        {
                            if (session == current && !token.IsCancellationRequested) SetOption(key, value);
                        }), report, async fields =>
                        {
                            string[] values = null;
                            await OnUiAsync(() =>
                            {
                                status.Text = "Waiting for script options";
                                using (var dialog = new SkuaOptionsForm(item.Name ?? item.ToString(), fields))
                                using (token.Register(() => Post(() => { if (!dialog.IsDisposed) dialog.Close(); })))
                                {
                                    UISkinManager.ApplyThemeIfNeeded(dialog);
                                    if (dialog.ShowDialog(this) == DialogResult.OK && !Busy)
                                        values = dialog.Values;
                                    else session.Cancel();
                                }
                                return true;
                            }, token);
                            return values;
                        });
                    await worker.RunAsync(path, catalog.RunFolder, token);
                    result = worker.EndStatus;
                }, token).ConfigureAwait(false);
            }
            catch (Exception ex) { result = ex.Message; }
            if (IsDisposed || Disposing || !IsHandleCreated) { current = null; session.Dispose(); return; }
            try
            {
                await OnUiAsync(() =>
                {
                    current = null;
                    root.SetSkuaActive(false);
                    root.SkuaTarget = null;
                    if (!root.IsDisposed && !root.Disposing)
                    {
                        if (controlsAttack) root.chkAutoAttack.Checked = previousAttack && !Busy;
                        foreach (var opt in previousOptions)
                            if (opt.Key.Checked != opt.Value) opt.Key.PerformClick();
                    }
                    previousOptions.Clear();
                    controlsAttack = false;
                    search.Enabled = list.Enabled = true;
                    run.Enabled = list.SelectedItem != null;
                    stop.Enabled = false;
                    status.Text = token.IsCancellationRequested ? "Stopped" : result;
                    return true;
                }, CancellationToken.None).ConfigureAwait(false);
            }
            catch (InvalidOperationException) when (IsDisposed || Disposing || !IsHandleCreated) { }
            finally { session.Dispose(); }
        }

        private async Task<bool> OnUiAsync(Func<bool> action, CancellationToken token)
        {
            var done = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            using (token.Register(() => done.TrySetCanceled()))
            {
                BeginInvoke(new Action(() =>
                {
                    if (token.IsCancellationRequested) return;
                    try { done.TrySetResult(action()); }
                    catch (Exception ex) { done.TrySetException(ex); }
                }));
                return await done.Task.ConfigureAwait(false);
            }
        }

        private bool SetAttack(string target)
        {
            if (Busy || current == null || current.IsCancellationRequested) return false;
            if (target == null && !controlsAttack && !root.chkAutoAttack.Checked) return true;
            root.SkuaTarget = target;
            controlsAttack = true;
            root.chkAutoAttack.Checked = target != null;
            return target == null || root.chkAutoAttack.Checked;
        }

        private void SetOption(string key, bool value)
        {
            ToolStripMenuItem control;
            switch (key)
            {
                case "InfiniteRange": control = root.infRangeToolStripMenuItem; break;
                case "Provoke": case "AggroAll": control = root.provokeToolStripMenuItem1; break;
                case "DisableAnimations": control = root.disableAnimationsToolStripMenuItem; break;
                case "HidePlayers": control = root.hidePlayersToolStripMenuItem; break;
                case "EnemyMagnet": control = root.enemyMagnetToolStripMenuItem; break;
                case "LagKiller": control = root.lagKillerToolStripMenuItem; break;
                case "SkipCutscenes": control = root.skipCutscenesToolStripMenuItem; break;
                default: return;
            }
            if (control.Checked == value) return;
            if (!previousOptions.ContainsKey(control)) previousOptions.Add(control, control.Checked);
            control.PerformClick();
        }
    }
}
