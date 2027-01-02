using System;
using System.Drawing;
using System.Windows.Forms;
using DarkUI.Forms;

namespace Grimoire.UI
{
    internal static class UiTasks
    {
        public static async System.Threading.Tasks.Task Observe(System.Threading.Tasks.Task task, string operation)
        {
            try { await task.ConfigureAwait(false); }
            catch (OperationCanceledException) when (task.IsCanceled) { }
            catch (Exception ex) { Report(ex, operation); }
        }

        public static void Report(Exception ex, string operation)
        {
            System.Diagnostics.Trace.TraceError("{0}: {1}", operation, ex);
            try { LogForm.ExistingInstance?.AppendDebug($"[{operation}] {ex.Message}"); }
            catch (Exception logError) { System.Diagnostics.Debug.WriteLine(logError); }
        }
    }

    public class GrimDarkForm : DarkForm
    {
        private static Icon _appLogoIcon;
        private static bool _appLogoLoaded;

        public static Icon AppLogoIcon
        {
            get
            {
                if (!_appLogoLoaded)
                {
                    _appLogoLoaded = true;
                    try
                    {
                        _appLogoIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                    }
                    catch { }
                    if (_appLogoIcon == null)
                    {
                        try { _appLogoIcon = global::Properties.Resources.GrimoireIcon; } catch { }
                    }
                }
                return _appLogoIcon;
            }
        }

        public GrimDarkForm()
        {
            // Reset baseline font before child InitializeComponent() runs so AutoScaleDimensions(6F, 13F)
            // scales cleanly at native DPI (~1.35x) instead of inflating ~1.67x from DarkForm's 9pt font.
            this.Font = Control.DefaultFont;
            this.DoubleBuffered = true;
            ApplyAppLogoIcon();
        }

        protected void ApplyAppLogoIcon()
        {
            try
            {
                if (!this.ShowIcon)
                    this.ShowIcon = true;
                Icon logo = AppLogoIcon;
                if (logo != null && !ReferenceEquals(this.Icon, logo))
                    this.Icon = logo;
            }
            catch { }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                // Clip child controls to prevent parent background overdraw without paying
                // WS_EX_COMPOSITED's full bottom-up software repaint penalty on every timer tick.
                cp.Style |= 0x02000000;   // WS_CLIPCHILDREN
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            if (this.Icon == null)
                ApplyAppLogoIcon();
            base.OnHandleCreated(e);
            CodexThemeEngine.InvalidateDpiCache(this);
            CodexThemeEngine.ApplyWindowChrome(this);
        }

        protected override void OnDpiChanged(DpiChangedEventArgs e)
        {
            CodexThemeEngine.InvalidateDpiCache(this);
            base.OnDpiChanged(e);
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            UISkinManager.ApplyThemeIfNeeded(this);
        }
    }
}
