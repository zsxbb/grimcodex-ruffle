using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Grimoire.UI
{
    public class ThemedTabControl : FlatTabControl.FlatTabControl
    {
        private const int WM_SIZE = 0x0005;
        private const int WM_SHOWWINDOW = 0x0018;
        private const int WM_WINDOWPOSCHANGED = 0x0047;
        private const int WM_HSCROLL = 0x0114;
        private const int WM_LBUTTONDOWN = 0x0201;
        private const int WM_LBUTTONDBLCLK = 0x0203;
        private const int WM_MOUSEWHEEL = 0x020A;
        private const int WM_PARENTNOTIFY = 0x0210;

        private const int SB_THUMBPOSITION = 4;
        private const int SB_ENDSCROLL = 8;

        private const int UDM_SETPOS32 = 0x0471;
        private const int UDM_GETPOS32 = 0x0472;

        private const int SW_HIDE = 0;
        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_NOZORDER = 0x0004;
        private const uint SWP_NOACTIVATE = 0x0010;

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern IntPtr FindWindowEx(IntPtr hwndParent, IntPtr hwndChildAfter, string lpszClass, string lpszWindow);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint uFlags);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        private int _hoveredIndex = -1;
        private int _hoveredArrow = 0; // -1 = left, 0 = none, 1 = right
        private bool _isOverflowing;
        private bool _canScrollLeft;
        private bool _canScrollRight;
        private Rectangle _leftArrowRect = Rectangle.Empty;
        private Rectangle _rightArrowRect = Rectangle.Empty;
        private bool _resettingScroll;
        private IntPtr _cachedUpDown;
        private bool _upDownParked;

        public ThemedTabControl() : base()
        {
            this.SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.Style |= 0x02000000; // WS_CLIPCHILDREN: clip child TabPage areas so parent background doesn't overwrite children
                return cp;
            }
        }

        private IntPtr GetNativeUpDownHandle()
        {
            if (!IsHandleCreated || IsDisposed)
                return IntPtr.Zero;
            if (_cachedUpDown != IntPtr.Zero && IsWindow(_cachedUpDown))
                return _cachedUpDown;
            _cachedUpDown = FindWindowEx(this.Handle, IntPtr.Zero, "msctls_updown32", null);
            _upDownParked = false;
            return _cachedUpDown;
        }

        [DllImport("user32.dll")]
        private static extern bool IsWindow(IntPtr hWnd);

        private void HideNativeUpDown()
        {
            IntPtr upDown = GetNativeUpDownHandle();
            if (upDown == IntPtr.Zero)
                return;

            // Avoid calling SetWindowPos/ShowWindow repeatedly on every paint/window message.
            if (!_upDownParked || IsWindowVisible(upDown))
            {
                if (IsWindowVisible(upDown))
                    ShowWindow(upDown, SW_HIDE);
                SetWindowPos(upDown, IntPtr.Zero, -200, -200, 0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);
                _upDownParked = true;
            }
        }

        private void UpdateScrollArrowMetrics(out Rectangle trackBounds)
        {
            trackBounds = Rectangle.Empty;
            _isOverflowing = false;
            _canScrollLeft = false;
            _canScrollRight = false;
            _leftArrowRect = Rectangle.Empty;
            _rightArrowRect = Rectangle.Empty;

            if (!IsHandleCreated || IsDisposed || TabCount <= 0)
                return;

            Rectangle firstTab = GetTabRect(0);
            int minLeft = firstTab.Left;
            int maxRight = firstTab.Right;
            int minTop = firstTab.Top;
            int maxBottom = firstTab.Bottom;
            for (int i = 1; i < TabCount; i++)
            {
                Rectangle tr = GetTabRect(i);
                if (tr.Left < minLeft) minLeft = tr.Left;
                if (tr.Right > maxRight) maxRight = tr.Right;
                if (tr.Top < minTop) minTop = tr.Top;
                if (tr.Bottom > maxBottom) maxBottom = tr.Bottom;
            }

            int clientW = ClientRectangle.Width;
            int availW = Math.Max(0, clientW - 4);
            int totalSpan = maxRight - minLeft;
            int trackTop = Math.Max(1, minTop);
            int trackHeight = Math.Max(16, (maxBottom - minTop) - 1);

            // Decide overflow strictly from actual tab rectangles — Win32 msctls_updown32 keeps
            // a stale range even after hiding itself when the control widens.
            if (Multiline || totalSpan <= availW)
            {
                int trackLeft = Math.Max(1, minLeft - 1);
                int trackRight = Math.Min(clientW - 2, maxRight + 1);
                trackBounds = new Rectangle(trackLeft, trackTop, Math.Max(4, trackRight - trackLeft), trackHeight);
                return;
            }

            _isOverflowing = true;
            trackBounds = new Rectangle(1, trackTop, Math.Max(4, clientW - 3), trackHeight);

            float dpi = CodexThemeEngine.GetDpiScale(this);
            int arrowW = Math.Max(20, (int)Math.Round(22f * dpi));
            int arrowH = Math.Max(14, trackHeight - 2);
            int arrowY = trackTop + 1;

            _leftArrowRect = new Rectangle(2, arrowY, arrowW, arrowH);
            _rightArrowRect = new Rectangle(Math.Max(2, clientW - arrowW - 2), arrowY, arrowW, arrowH);

            _canScrollLeft = minLeft < _leftArrowRect.Right;
            _canScrollRight = maxRight > _rightArrowRect.Left;
        }

        private int GetCurrentScrollIndex(IntPtr upDown)
        {
            if (upDown != IntPtr.Zero)
            {
                int pos = SendMessage(upDown, UDM_GETPOS32, IntPtr.Zero, IntPtr.Zero).ToInt32();
                if (pos >= 0 && pos < TabCount)
                    return pos;
            }
            for (int i = 0; i < TabCount; i++)
            {
                if (GetTabRect(i).Left >= 0)
                    return i;
            }
            return 0;
        }

        private void ResetScrollIfNeeded()
        {
            if (_resettingScroll || Multiline || TabCount <= 0 || !IsHandleCreated || IsDisposed)
                return;

            Rectangle firstTab = GetTabRect(0);
            int minLeft = firstTab.Left;
            int maxRight = firstTab.Right;
            for (int i = 1; i < TabCount; i++)
            {
                Rectangle tr = GetTabRect(i);
                if (tr.Left < minLeft) minLeft = tr.Left;
                if (tr.Right > maxRight) maxRight = tr.Right;
            }

            int availW = Math.Max(0, ClientRectangle.Width - 4);
            IntPtr upDown = GetNativeUpDownHandle();
            int curPos = (upDown != IntPtr.Zero) ? SendMessage(upDown, UDM_GETPOS32, IntPtr.Zero, IntPtr.Zero).ToInt32() : 0;
            if ((maxRight - minLeft) <= availW && (minLeft < 0 || curPos > 0))
            {
                _resettingScroll = true;
                try
                {
                    if (upDown != IntPtr.Zero)
                        SendMessage(upDown, UDM_SETPOS32, IntPtr.Zero, IntPtr.Zero);
                    IntPtr wParam = (IntPtr)(SB_THUMBPOSITION & 0xFFFF);
                    SendMessage(this.Handle, WM_HSCROLL, wParam, upDown);
                    SendMessage(this.Handle, WM_HSCROLL, (IntPtr)SB_ENDSCROLL, upDown);
                    HideNativeUpDown();
                    InvalidateHeaderStrip();
                }
                finally
                {
                    _resettingScroll = false;
                }
            }
        }

        private bool ScrollTabs(int delta)
        {
            if (Multiline || TabCount <= 1 || !IsHandleCreated || IsDisposed)
                return false;

            UpdateScrollArrowMetrics(out _);
            if (!_isOverflowing)
                return false;
            if (delta < 0 && !_canScrollLeft)
                return false;
            if (delta > 0 && !_canScrollRight)
                return false;

            IntPtr upDown = GetNativeUpDownHandle();
            int cur = GetCurrentScrollIndex(upDown);
            int next = Math.Max(0, Math.Min(TabCount - 1, cur + delta));
            if (next == cur)
            {
                // Ensure we can still advance if upDown clamped pos below true scroll index
                if (delta > 0 && cur < TabCount - 1)
                    next = cur + 1;
                else if (delta < 0 && cur > 0)
                    next = cur - 1;
                else
                    return false;
            }

            if (upDown != IntPtr.Zero)
                SendMessage(upDown, UDM_SETPOS32, IntPtr.Zero, (IntPtr)next);

            IntPtr wParam = (IntPtr)((SB_THUMBPOSITION & 0xFFFF) | ((next & 0xFFFF) << 16));
            SendMessage(this.Handle, WM_HSCROLL, wParam, upDown);
            SendMessage(this.Handle, WM_HSCROLL, (IntPtr)SB_ENDSCROLL, upDown);
            HideNativeUpDown();
            InvalidateHeaderStrip();
            return true;
        }

        private void InvalidateHeaderStrip()
        {
            if (!IsHandleCreated || IsDisposed || !Visible)
                return;
            int headerH = Math.Max(ItemSize.Height + 12, DisplayRectangle.Top + 4);
            Invalidate(new Rectangle(0, 0, Width, headerH));
        }

        protected override void WndProc(ref Message m)
        {
            if ((m.Msg == WM_LBUTTONDOWN || m.Msg == WM_LBUTTONDBLCLK) && !Multiline && TabCount > 0)
            {
                int raw = m.LParam.ToInt32();
                int x = unchecked((short)(raw & 0xFFFF));
                int y = unchecked((short)((raw >> 16) & 0xFFFF));
                Point pt = new Point(x, y);

                UpdateScrollArrowMetrics(out _);
                if (_isOverflowing)
                {
                    if (_leftArrowRect.Contains(pt))
                    {
                        if (_canScrollLeft) ScrollTabs(-1);
                        return;
                    }
                    if (_rightArrowRect.Contains(pt))
                    {
                        if (_canScrollRight) ScrollTabs(1);
                        return;
                    }
                }
            }
            else if (m.Msg == WM_MOUSEWHEEL && !Multiline && TabCount > 1)
            {
                Point clientPt = PointToClient(Cursor.Position);
                int headerLimit = Math.Max(ItemSize.Height + 10, DisplayRectangle.Top + 2);
                if (clientPt.Y >= 0 && clientPt.Y <= headerLimit)
                {
                    UpdateScrollArrowMetrics(out _);
                    if (_isOverflowing)
                    {
                        int wheelDelta = unchecked((short)((m.WParam.ToInt64() >> 16) & 0xFFFF));
                        ScrollTabs(wheelDelta > 0 ? -1 : 1);
                        return;
                    }
                }
            }

            base.WndProc(ref m);

            if (m.Msg == WM_SIZE || m.Msg == WM_WINDOWPOSCHANGED)
            {
                _upDownParked = false;
                HideNativeUpDown();
                ResetScrollIfNeeded();
            }
            else if (m.Msg == WM_PARENTNOTIFY)
            {
                _cachedUpDown = IntPtr.Zero;
                _upDownParked = false;
                HideNativeUpDown();
            }
            else if (m.Msg == WM_HSCROLL || m.Msg == WM_SHOWWINDOW)
            {
                HideNativeUpDown();
                if (m.Msg == WM_SHOWWINDOW)
                    ResetScrollIfNeeded();
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            HideNativeUpDown();
            ResetScrollIfNeeded();
            SyncTabPages();
        }

        protected override void OnControlAdded(ControlEventArgs e)
        {
            base.OnControlAdded(e);
            HideNativeUpDown();
            // WinForms owns initial selection until the tab control is shown.
            if (IsHandleCreated && Visible) SyncTabPages();
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (Visible && IsHandleCreated)
            {
                HideNativeUpDown();
                ResetScrollIfNeeded();
                SyncTabPages();
                BeginInvoke(new Action(() =>
                {
                    if (!IsDisposed && IsHandleCreated && Visible)
                    {
                        HideNativeUpDown();
                        ResetScrollIfNeeded();
                    }
                }));
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);

            int newArrow = 0;
            bool overArrowZone = false;
            if (_isOverflowing)
            {
                if (_leftArrowRect.Contains(e.Location))
                {
                    overArrowZone = true;
                    if (_canScrollLeft) newArrow = -1;
                }
                else if (_rightArrowRect.Contains(e.Location))
                {
                    overArrowZone = true;
                    if (_canScrollRight) newArrow = 1;
                }
            }

            if (newArrow != _hoveredArrow)
            {
                _hoveredArrow = newArrow;
                this.Cursor = newArrow != 0 ? Cursors.Hand : Cursors.Default;
                InvalidateHeaderStrip();
            }

            int newHover = -1;
            if (!overArrowZone)
            {
                for (int i = 0; i < this.TabCount; i++)
                {
                    if (this.GetTabRect(i).Contains(e.Location))
                    {
                        newHover = i;
                        break;
                    }
                }
            }
            if (newHover != _hoveredIndex)
            {
                int oldHover = _hoveredIndex;
                _hoveredIndex = newHover;
                if (oldHover >= 0 && oldHover < this.TabCount)
                    this.Invalidate(Rectangle.Inflate(this.GetTabRect(oldHover), 4, 4));
                if (_hoveredIndex >= 0 && _hoveredIndex < this.TabCount)
                    this.Invalidate(Rectangle.Inflate(this.GetTabRect(_hoveredIndex), 4, 4));
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_hoveredArrow != 0)
            {
                _hoveredArrow = 0;
                this.Cursor = Cursors.Default;
                InvalidateHeaderStrip();
            }
            if (_hoveredIndex != -1)
            {
                int oldHover = _hoveredIndex;
                _hoveredIndex = -1;
                if (oldHover >= 0 && oldHover < this.TabCount)
                    this.Invalidate(Rectangle.Inflate(this.GetTabRect(oldHover), 4, 4));
            }
        }

        protected override void OnSelectedIndexChanged(EventArgs e)
        {
            base.OnSelectedIndexChanged(e);
            HideNativeUpDown();
            ResetScrollIfNeeded();
            SyncTabPages();
            InvalidateHeaderStrip();
        }

        public void SyncTabPages()
        {
            if (!IsHandleCreated || !Visible || Disposing || IsDisposed || TabCount == 0) return;
            var selected = SelectedTab;
            if (selected == null) return;
            // Visibility already triggers painting. Avoid invalidating every child again.
            foreach (TabPage page in TabPages)
                if (!page.IsDisposed && page != selected && page.Visible) page.Visible = false;
            if (!selected.IsDisposed && !selected.Visible) selected.Visible = true;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (!this.Visible) return;

            UpdateScrollArrowMetrics(out Rectangle trackBounds);

            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.Default;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            Rectangle clientRectangle = this.ClientRectangle;
            Rectangle displayRectangle = this.DisplayRectangle;

            Color baseColor = UISkinManager.BaseColor;
            Color borderColor = UISkinManager.CodexStyleEnabled
                ? CodexThemeEngine.GetSoftBorderColor(0.50f)
                : UISkinManager.BorderColor;
            Color textColor = UISkinManager.TextColor;
            Color secondaryColor = UISkinManager.SecondaryTextColor;
            Color normalColor = UISkinManager.NormalColor;
            Color hoverColor = UISkinManager.HoverColor;
            Color accentColor = CodexThemeEngine.GetEffectiveAccent();

            // Fill entire background
            using (SolidBrush brush = new SolidBrush(baseColor))
            {
                g.FillRectangle(brush, clientRectangle);
            }

            if (UISkinManager.CodexStyleEnabled)
            {
                // Draw sleek rounded content container
                RectangleF contentRect = new RectangleF(
                    Math.Max(0.5f, displayRectangle.Left - 2f),
                    Math.Max(0.5f, displayRectangle.Top - 1.5f),
                    Math.Min(clientRectangle.Width - 1.5f, displayRectangle.Width + 3.5f),
                    Math.Min(clientRectangle.Height - displayRectangle.Top + 0.5f, displayRectangle.Height + 2.5f));

                using (GraphicsPath contentPath = CodexThemeEngine.CreateRoundedRectPath(contentRect, 8f))
                using (Pen borderPen = new Pen(borderColor, 1f))
                {
                    g.DrawPath(borderPen, contentPath);
                }

                Color trackColor = CodexThemeEngine.IsDarkColor(baseColor)
                    ? CodexThemeEngine.Blend(baseColor, Color.Black, 0.24f)
                    : CodexThemeEngine.Blend(baseColor, UISkinManager.BorderColor, 0.16f);

                // Draw Codex Segmented Control pill track across the tab row
                if (this.TabCount > 0 && trackBounds.Width > 0)
                {
                    RectangleF trackRect = new RectangleF(
                        trackBounds.X,
                        trackBounds.Y,
                        Math.Min(clientRectangle.Width - 2.5f, trackBounds.Width),
                        trackBounds.Height);

                    using (GraphicsPath trackPath = CodexThemeEngine.CreateRoundedRectPath(trackRect, 7f))
                    {
                        using (SolidBrush tb = new SolidBrush(trackColor))
                            g.FillPath(tb, trackPath);
                        using (Pen tp = new Pen(CodexThemeEngine.GetSoftBorderColor(0.32f), 1f))
                            g.DrawPath(tp, trackPath);
                    }
                }

                // Draw each segmented pill tab (clipped cleanly between left/right scroll arrows when narrow)
                GraphicsState saved = g.Save();
                if (trackBounds.Width > 0)
                {
                    int clipLeft = _isOverflowing ? _leftArrowRect.Right : trackBounds.Left;
                    int clipRight = _isOverflowing ? _rightArrowRect.Left : trackBounds.Right;
                    g.SetClip(new Rectangle(clipLeft, 0, Math.Max(1, clipRight - clipLeft), Math.Max(trackBounds.Bottom + 4, displayRectangle.Top)));
                }
                for (int i = 0; i < this.TabCount; i++)
                {
                    Rectangle bounds = GetTabRect(i);
                    if (bounds.Right < 0 || bounds.Left > clientRectangle.Width) continue;
                    if (!e.ClipRectangle.IntersectsWith(Rectangle.Inflate(bounds, 4, 4))) continue;
                    DrawCodexSegmentedTab(g, this.TabPages[i], i, bounds, baseColor, borderColor, textColor, secondaryColor, normalColor, hoverColor, accentColor);
                }
                g.Restore(saved);

                DrawScrollArrows(g, trackColor, borderColor, normalColor, accentColor);
                return;
            }

            // Classic fallback path
            using (Pen pen = new Pen(borderColor))
            {
                Rectangle r = displayRectangle;
                r.Inflate(SystemInformation.Border3DSize.Width, SystemInformation.Border3DSize.Width);
                g.DrawRectangle(pen, r);
            }

            GraphicsState classicSaved = g.Save();
            if (_isOverflowing && trackBounds.Width > 0)
            {
                int clipLeft = _leftArrowRect.Right;
                int clipRight = _rightArrowRect.Left;
                g.SetClip(new Rectangle(clipLeft, 0, Math.Max(1, clipRight - clipLeft), Math.Max(trackBounds.Bottom + 4, displayRectangle.Top)));
            }
            for (int i = 0; i < this.TabCount; i++)
            {
                Rectangle bounds = GetTabRect(i);
                if (bounds.Right < 0 || bounds.Left > clientRectangle.Width) continue;
                DrawClassicTab(g, this.TabPages[i], i, baseColor, borderColor, textColor, normalColor, hoverColor);
            }
            g.Restore(classicSaved);

            DrawScrollArrows(g, baseColor, borderColor, normalColor, accentColor);
        }

        private void DrawScrollArrows(Graphics g, Color edgeBackdrop, Color borderColor, Color normalColor, Color accentColor)
        {
            if (!_isOverflowing)
                return;

            float dpi = CodexThemeEngine.GetDpiScale(this);
            int fadeW = Math.Max(8, (int)Math.Round(12f * dpi));

            if (_leftArrowRect.Width > 0)
            {
                if (_canScrollLeft)
                {
                    Rectangle fadeRect = new Rectangle(_leftArrowRect.Right, _leftArrowRect.Y, fadeW, _leftArrowRect.Height);
                    using (var lg = new LinearGradientBrush(fadeRect, edgeBackdrop, Color.FromArgb(0, edgeBackdrop), LinearGradientMode.Horizontal))
                        g.FillRectangle(lg, fadeRect);
                }

                DrawSingleScrollArrow(g, _leftArrowRect, isLeft: true, isEnabled: _canScrollLeft, isHovered: _canScrollLeft && _hoveredArrow == -1, borderColor, normalColor, accentColor);
            }

            if (_rightArrowRect.Width > 0)
            {
                if (_canScrollRight)
                {
                    Rectangle fadeRect = new Rectangle(Math.Max(0, _rightArrowRect.Left - fadeW), _rightArrowRect.Y, fadeW, _rightArrowRect.Height);
                    using (var lg = new LinearGradientBrush(fadeRect, Color.FromArgb(0, edgeBackdrop), edgeBackdrop, LinearGradientMode.Horizontal))
                        g.FillRectangle(lg, fadeRect);
                }

                DrawSingleScrollArrow(g, _rightArrowRect, isLeft: false, isEnabled: _canScrollRight, isHovered: _canScrollRight && _hoveredArrow == 1, borderColor, normalColor, accentColor);
            }
        }

        private static void DrawSingleScrollArrow(
            Graphics g,
            Rectangle rect,
            bool isLeft,
            bool isEnabled,
            bool isHovered,
            Color borderColor,
            Color normalColor,
            Color accentColor)
        {
            RectangleF pill = new RectangleF(rect.X + 0.5f, rect.Y + 0.5f, Math.Max(4f, rect.Width - 1f), Math.Max(4f, rect.Height - 1f));
            Color fill = !isEnabled
                ? Color.FromArgb(90, normalColor)
                : isHovered
                    ? accentColor
                    : CodexThemeEngine.Blend(normalColor, accentColor, 0.24f);
            Color stroke = !isEnabled
                ? Color.FromArgb(70, borderColor)
                : isHovered
                    ? accentColor
                    : CodexThemeEngine.Blend(borderColor, accentColor, 0.50f);
            Color chevronColor = !isEnabled
                ? Color.FromArgb(110, UISkinManager.SecondaryTextColor)
                : isHovered
                    ? CodexThemeEngine.GetContrastingTextColor(accentColor)
                    : CodexThemeEngine.GetContrastingTextColor(fill);

            using (GraphicsPath path = CodexThemeEngine.CreateRoundedRectPath(pill, 5f))
            {
                using (var fb = new SolidBrush(fill))
                    g.FillPath(fb, path);
                using (var bp = new Pen(stroke, 1f))
                    g.DrawPath(bp, path);
            }

            float cx = pill.X + pill.Width * 0.5f;
            float cy = pill.Y + pill.Height * 0.5f;
            float dx = Math.Max(2.5f, Math.Min(4.0f, pill.Width * 0.16f));
            float dy = Math.Max(3.5f, Math.Min(5.0f, pill.Height * 0.22f));

            PointF[] pts = isLeft
                ? new[] { new PointF(cx + dx * 0.6f, cy - dy), new PointF(cx - dx * 0.7f, cy), new PointF(cx + dx * 0.6f, cy + dy) }
                : new[] { new PointF(cx - dx * 0.6f, cy - dy), new PointF(cx + dx * 0.7f, cy), new PointF(cx - dx * 0.6f, cy + dy) };

            using (var pen = new Pen(chevronColor, 1.9f)
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round,
                LineJoin = LineJoin.Round
            })
            {
                g.DrawLines(pen, pts);
            }
        }

        private void DrawCodexSegmentedTab(
            Graphics g, TabPage tabPage, int nIndex, Rectangle tabRect,
            Color baseColor, Color borderColor, Color textColor, Color secondaryColor,
            Color normalColor, Color hoverColor, Color accentColor)
        {
            if (tabRect.Width <= 0 || tabRect.Height <= 0) return;

            bool isSelected = (this.SelectedIndex == nIndex);
            bool isHovered = (nIndex == _hoveredIndex && !isSelected);

            RectangleF pillRect = new RectangleF(tabRect.X + 1.5f, tabRect.Y + 2f, Math.Max(4f, tabRect.Width - 3f), Math.Max(12f, tabRect.Height - 5f));

            if (isSelected)
            {
                Color pillFill = CodexThemeEngine.IsDarkColor(baseColor)
                    ? CodexThemeEngine.Blend(normalColor, Color.White, 0.08f)
                    : Color.White;
                // Keep custom tint on vivid light themes like Cute Sakura
                if (!CodexThemeEngine.IsDarkColor(baseColor))
                {
                    pillFill = CodexThemeEngine.Blend(baseColor, Color.White, 0.72f);
                }

                using (GraphicsPath pillPath = CodexThemeEngine.CreateRoundedRectPath(pillRect, 5.5f))
                {
                    using (SolidBrush fb = new SolidBrush(pillFill))
                        g.FillPath(fb, pillPath);
                    using (Pen bp = new Pen(CodexThemeEngine.GetSoftBorderColor(0.55f), 1f))
                        g.DrawPath(bp, pillPath);
                }

                // Subtle Codex accent indicator bar at bottom of active pill
                float barW = Math.Min(pillRect.Width - 10f, Math.Max(12f, pillRect.Width * 0.45f));
                if (barW > 6f)
                {
                    RectangleF barRect = new RectangleF(
                        pillRect.X + (pillRect.Width - barW) / 2f,
                        pillRect.Bottom - 2.2f,
                        barW,
                        1.8f);
                    using (GraphicsPath barPath = CodexThemeEngine.CreateRoundedRectPath(barRect, 1f))
                    using (SolidBrush ab = new SolidBrush(accentColor))
                    {
                        g.FillPath(ab, barPath);
                    }
                }
            }
            else if (isHovered)
            {
                Color hoverPill = CodexThemeEngine.Blend(baseColor, hoverColor, 0.45f);
                using (GraphicsPath pillPath = CodexThemeEngine.CreateRoundedRectPath(pillRect, 5.5f))
                using (SolidBrush hb = new SolidBrush(hoverPill))
                {
                    g.FillPath(hb, pillPath);
                }
            }

            int textXOffset = 0;
            if (this.ImageList != null && tabPage.ImageIndex >= 0 && tabPage.ImageIndex < this.ImageList.Images.Count)
            {
                Image img = this.ImageList.Images[tabPage.ImageIndex];
                int imgY = tabRect.Y + (tabRect.Height - img.Height) / 2;
                g.DrawImage(img, tabRect.X + 4, imgY, img.Width, img.Height);
                textXOffset = img.Width + 4;
            }

            Rectangle textRect = new Rectangle(tabRect.X + textXOffset + 1, tabRect.Y + 1, Math.Max(0, tabRect.Width - textXOffset - 2), tabRect.Height - 2);
            Color currentText = isSelected
                ? textColor
                : (isHovered ? textColor : CodexThemeEngine.Blend(textColor, secondaryColor, 0.42f));

            float fontSize = this.Font != null ? Math.Min(this.Font.Size, 8.25f) : 8.25f;
            Font tabFont = CodexThemeEngine.GetCachedFont(fontSize, isSelected ? FontStyle.Bold : FontStyle.Regular, false);

            TextRenderer.DrawText(g, tabPage.Text, tabFont, textRect, currentText,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
        }

        private void DrawClassicTab(Graphics g, TabPage tabPage, int nIndex, Color baseColor, Color borderColor, Color textColor, Color normalColor, Color hoverColor)
        {
            Rectangle tabRect = this.GetTabRect(nIndex);
            if (tabRect.Width <= 0 || tabRect.Height <= 0) return;

            bool isSelected = (this.SelectedIndex == nIndex);
            bool isHovered = (nIndex == _hoveredIndex && !isSelected);

            Color tabBg = isSelected ? baseColor : (isHovered ? hoverColor : normalColor);

            using (SolidBrush brush = new SolidBrush(tabBg))
                g.FillRectangle(brush, tabRect);
            using (Pen pen = new Pen(borderColor))
                g.DrawRectangle(pen, tabRect);

            Rectangle textRect = new Rectangle(tabRect.X + 2, tabRect.Y, Math.Max(0, tabRect.Width - 4), tabRect.Height);
            Font tabFont = CodexThemeEngine.GetCachedFont(this.Font != null ? this.Font.Size : 8.25f, isSelected ? FontStyle.Bold : FontStyle.Regular, false);
            TextRenderer.DrawText(g, tabPage.Text, tabFont, textRect, textColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
        }
    }
}
