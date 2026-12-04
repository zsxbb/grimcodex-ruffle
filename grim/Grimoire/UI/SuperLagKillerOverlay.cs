using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Grimoire.Game;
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

        private volatile HudSnapshot _snapshot = new HudSnapshot();
        private CancellationTokenSource _pollCts;
        private readonly Button _btnDisable;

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

            Controls.Add(_btnDisable);
            Resize += (s, e) => PositionDisableButton();
        }

        public void Activate()
        {
            StopPolling();
            BackColor = UISkinManager.BaseColor;
            ApplyButtonTheme();
            Visible = true;
            BringToFront();
            PositionDisableButton();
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

        private void ApplyButtonTheme()
        {
            float dpi = CodexThemeEngine.GetDpiScale(this);
            _btnDisable.BackColor = UISkinManager.NormalColor;
            _btnDisable.ForeColor = UISkinManager.TextColor;
            _btnDisable.FlatAppearance.BorderColor = UISkinManager.BorderColor;
            _btnDisable.FlatAppearance.MouseOverBackColor = UISkinManager.HoverColor;
            _btnDisable.FlatAppearance.MouseDownBackColor = UISkinManager.PressedColor;
            _btnDisable.Font = new Font(HudFontFamily, 8.5f, FontStyle.Bold);
            _btnDisable.Size = new Size((int)Math.Round(168f * dpi), (int)Math.Round(26f * dpi));
        }

        private void PositionDisableButton()
        {
            if (_btnDisable == null || _btnDisable.IsDisposed)
                return;

            float dpi = CodexThemeEngine.GetDpiScale(this);
            int totalH = GetContentHeight(dpi);
            int topY = Math.Max((int)Math.Round(12f * dpi), (ClientSize.Height - totalH) / 2);
            int btnY = topY + totalH - _btnDisable.Height;
            int btnX = (ClientSize.Width - _btnDisable.Width) / 2;
            _btnDisable.Location = new Point(Math.Max(8, btnX), Math.Max(8, btnY));
        }

        private int GetContentHeight(float dpi)
        {
            int headerH = (int)Math.Round(20f * dpi);
            int gap = (int)Math.Round(8f * dpi);
            int playerCardH = (int)Math.Round(104f * dpi);
            int targetCardH = (int)Math.Round(70f * dpi);
            int btnH = (int)Math.Round(26f * dpi);
            return headerH + gap + playerCardH + gap + targetCardH + (int)Math.Round(12f * dpi) + btnH;
        }

        private async Task PollLoopAsync(CancellationToken ct)
        {
            while (!ct.IsCancellationRequested)
            {
                try
                {
                    var next = ReadSnapshot();
                    _snapshot = next;

                    if (!IsDisposed && IsHandleCreated && Visible)
                    {
                        try
                        {
                            BeginInvoke(new Action(() =>
                            {
                                if (!IsDisposed && Visible)
                                    Invalidate();
                            }));
                        }
                        catch { }
                    }
                }
                catch { }

                try
                {
                    await Task.Delay(1000, ct).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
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
            int cardW = Math.Min(ClientSize.Width - (int)Math.Round(28f * dpi), (int)Math.Round(356f * dpi));
            if (cardW < 240) cardW = Math.Max(190, ClientSize.Width - 16);

            int totalH = GetContentHeight(dpi);
            int startX = (ClientSize.Width - cardW) / 2;
            int y = Math.Max((int)Math.Round(12f * dpi), (ClientSize.Height - totalH) / 2);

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
                StopPolling();
            base.Dispose(disposing);
        }
    }
}

