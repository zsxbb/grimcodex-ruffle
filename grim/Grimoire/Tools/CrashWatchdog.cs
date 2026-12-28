using Grimoire.Botting;
using Grimoire.Game;
using Grimoire.UI;
using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Grimoire.Tools
{
    /// <summary>
    /// Global crash, unobserved-task, and UI/FFI freeze watchdog for GrimCodex Ruffle.
    /// Writes diagnostics to a single capped file (<c>Logs\crash.log</c>, max 512 KB)
    /// and surfaces concise user alerts on crashes.
    /// </summary>
    public static class CrashWatchdog
    {
        private const int PingIntervalMs = 2000;
        private const int FreezeThresholdMs = 8000;
        private const int FreezeReportCooldownMs = 30000;
        private const int CrashDialogCooldownMs = 15000;
        private const int ExceptionDedupCooldownMs = 10000;
        private const long MaxLogBytes = 512L * 1024L;

        private static readonly object FileLock = new object();
        private static int _installed;
        private static volatile bool _stopping;
        private static volatile bool _inSizeMoveLoop;
        private static volatile bool _inMenuLoop;
        private static Thread _watchdogThread;
        private static Thread _uiThread;

        private static long _lastUiDialogTicks;
        private static long _lastUiPongTicks;
        private static string _lastExceptionSig;
        private static long _lastExceptionTicks;
        private static int _suppressedExceptionCount;
        private static string _activeFlashCall;
        private static long _activeFlashCallStartTicks;
        private static string _uiActiveFlashCall;
        private static long _uiActiveFlashCallStartTicks;

        public static string LogDirectory => Path.Combine(Application.StartupPath, "Logs");

        public static string CurrentLogPath =>
            Path.Combine(LogDirectory, "crash.log");

        /// <summary>
        /// Installs process-wide managed exception handlers and starts the UI/FFI freeze watchdog.
        /// </summary>
        public static void Install()
        {
            Volatile.Write(ref _uiThread, Thread.CurrentThread);
            if (Interlocked.Exchange(ref _installed, 1) != 0)
                return;

            try
            {
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            }
            catch { }

            Application.ThreadException += OnUiThreadException;
            AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;
            TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;

            _stopping = false;
            _watchdogThread = new Thread(WatchdogLoop)
            {
                Name = "GrimCodex-Watchdog",
                IsBackground = true
            };
            _watchdogThread.Start();
        }

        public static void Shutdown()
        {
            _stopping = true;
        }

        public static void SetSizeMoveActive(bool active)
        {
            _inSizeMoveLoop = active;
        }

        public static void SetMenuLoopActive(bool active)
        {
            _inMenuLoop = active;
        }

        public static void BeginFlashCall(string functionName)
        {
            Volatile.Write(ref _activeFlashCallStartTicks, GetTickCount64Safe());
            Volatile.Write(ref _activeFlashCall, functionName);
        }

        public static void EndFlashCall()
        {
            Volatile.Write(ref _activeFlashCall, null);
        }

        public static void BeginUiFlashCall(string functionName)
        {
            Volatile.Write(ref _uiActiveFlashCallStartTicks, GetTickCount64Safe());
            Volatile.Write(ref _uiActiveFlashCall, functionName);
        }

        public static void EndUiFlashCall()
        {
            Volatile.Write(ref _uiActiveFlashCall, null);
        }

        public static void LogException(string source, Exception ex)
        {
            if (ex == null) return;
            if (!ShouldLogException(source, ex, out int suppressed))
                return;

            string report = FormatExceptionReport(source, ex, suppressed);
            WriteReport(report);
            AppendDebugSafe($"[CrashWatchdog] {source}: {ex.GetType().Name}: {ex.Message}");
        }

        private static void OnUiThreadException(object sender, ThreadExceptionEventArgs e)
        {
            Exception ex = e?.Exception;
            string logPath = CurrentLogPath;
            if (ShouldLogException("UI ThreadException", ex, out int suppressed))
            {
                string report = FormatExceptionReport("UI ThreadException", ex, suppressed);
                logPath = WriteReport(report);
                AppendDebugSafe($"[UI Error] {ex?.GetType().Name}: {ex?.Message} (log: {logPath})");
            }
            ShowCrashDialog(ex, logPath, isFatal: false);
        }

        private static void OnDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
        {
            Exception ex = e.ExceptionObject as Exception;
            string kind = e.IsTerminating ? "Fatal UnhandledException" : "UnhandledException";
            string logPath = CurrentLogPath;
            if (e.IsTerminating || ShouldLogException(kind, ex, out int suppressed))
            {
                int sup = e.IsTerminating ? Interlocked.Exchange(ref _suppressedExceptionCount, 0) : 0;
                string report = ex != null
                    ? FormatExceptionReport(kind, ex, e.IsTerminating ? sup : 0)
                    : $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] [{kind}] {e.ExceptionObject}{Environment.NewLine}";
                logPath = WriteReport(report);
                AppendDebugSafe($"[{kind}] {ex?.Message ?? e.ExceptionObject?.ToString()}");
            }

            if (e.IsTerminating)
            {
                ShowCrashDialog(ex, logPath, isFatal: true);
            }
        }

        private static void OnUnobservedTaskException(object sender, UnobservedTaskExceptionEventArgs e)
        {
            try
            {
                e.SetObserved();
                if (!ShouldLogException("UnobservedTaskException", e.Exception, out int suppressed))
                    return;

                string report = FormatExceptionReport("UnobservedTaskException", e.Exception, suppressed);
                WriteReport(report);
                AppendDebugSafe($"[Task Error] {e.Exception?.GetBaseException()?.Message}");
            }
            catch { }
        }

        private static bool ShouldLogException(string source, Exception ex, out int suppressedBeforeThis)
        {
            suppressedBeforeThis = 0;
            string sig = $"{source}|{ex?.GetType().FullName}|{ex?.Message}";
            long now = GetTickCount64Safe();

            lock (FileLock)
            {
                if (sig == _lastExceptionSig && _lastExceptionTicks != 0 &&
                    unchecked(now - _lastExceptionTicks) < ExceptionDedupCooldownMs)
                {
                    _suppressedExceptionCount++;
                    return false;
                }

                suppressedBeforeThis = _suppressedExceptionCount;
                _suppressedExceptionCount = 0;
                _lastExceptionSig = sig;
                _lastExceptionTicks = now;
                return true;
            }
        }

        private static void WatchdogLoop()
        {
            long initialTicks = GetTickCount64Safe();
            Volatile.Write(ref _lastUiPongTicks, initialTicks);
            long prevLoopTicks = initialTicks;
            long pingSentTicks = initialTicks;
            long lastFreezeReportTicks = 0;
            bool inFreeze = false;
            long freezeStartTicks = 0;
            int pingPending = 0;

            while (!_stopping)
            {
                try
                {
                    Thread.Sleep(PingIntervalMs);
                    if (_stopping)
                        break;

                    long now = GetTickCount64Safe();
                    long loopDelta = unchecked(now - prevLoopTicks);
                    prevLoopTicks = now;

                    // Ignore large clock jumps caused by system sleep / modern standby.
                    if (loopDelta > PingIntervalMs * 4L)
                    {
                        Volatile.Write(ref _lastUiPongTicks, now);
                        pingSentTicks = now;
                        inFreeze = false;
                        continue;
                    }

                    Root root = Root.Instance;
                    if (root == null || root.IsDisposed || !root.IsHandleCreated)
                    {
                        Volatile.Write(ref _lastUiPongTicks, now);
                        pingSentTicks = now;
                        pingPending = 0;
                        inFreeze = false;
                        continue;
                    }

                    if (_inSizeMoveLoop || _inMenuLoop)
                    {
                        pingSentTicks = now;
                        inFreeze = false;
                        continue;
                    }

                    if (Volatile.Read(ref pingPending) == 0)
                    {
                        if (inFreeze)
                        {
                            long totalFreezeMs = Math.Max(0, unchecked(Volatile.Read(ref _lastUiPongTicks) - freezeStartTicks));
                            WriteReport($"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] [FREEZE RECOVERED] UI responsive again after {totalFreezeMs} ms{Environment.NewLine}");
                            AppendDebugSafe($"[Watchdog] UI freeze recovered ({totalFreezeMs} ms).");
                            inFreeze = false;
                        }

                        pingSentTicks = now;
                        Interlocked.Exchange(ref pingPending, 1);
                        try
                        {
                            root.BeginInvoke(new Action(() =>
                            {
                                Volatile.Write(ref _lastUiPongTicks, GetTickCount64Safe());
                                Interlocked.Exchange(ref pingPending, 0);
                            }));
                        }
                        catch
                        {
                            Interlocked.Exchange(ref pingPending, 0);
                        }
                        continue;
                    }

                    long stallMs = unchecked(now - pingSentTicks);
                    if (stallMs >= FreezeThresholdMs)
                    {
                        if (!inFreeze)
                        {
                            inFreeze = true;
                            freezeStartTicks = pingSentTicks;
                        }

                        if (lastFreezeReportTicks == 0 || unchecked(now - lastFreezeReportTicks) >= FreezeReportCooldownMs)
                        {
                            lastFreezeReportTicks = now;
                            string freezeReport = BuildFreezeReport(stallMs);
                            WriteReport(freezeReport);
                            AppendDebugSafe($"[Watchdog] UI freeze detected ({stallMs} ms). See {CurrentLogPath}");
                        }
                    }
                }
                catch { }
            }
        }

        private static string BuildFreezeReport(long stallMs)
        {
            // Capture the UI thread stack immediately before gathering metadata so the trace
            // reflects the actual stall rather than post-recovery WaitMessage().
            string uiStack = TryCaptureUiStackTrace();
            var sb = new StringBuilder();
            sb.AppendLine($"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] [FREEZE DETECTED] UI unresponsive for {stallMs} ms");
            AppendContextSnapshot(sb, includeUiDiagnostics: true);
            if (!string.IsNullOrEmpty(uiStack))
            {
                sb.AppendLine("UIThreadStack:");
                sb.Append(uiStack);
            }
            sb.AppendLine(new string('-', 72));
            return sb.ToString();
        }

        private static string FormatExceptionReport(string source, Exception ex, int suppressedCount = 0)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] [{source}]");
            if (suppressedCount > 0)
                sb.AppendLine($"SuppressedDuplicates: {suppressedCount}");
            AppendContextSnapshot(sb);
            if (ex != null)
            {
                sb.AppendLine("Exception:");
                sb.AppendLine(ex.ToString());
            }
            sb.AppendLine(new string('-', 72));
            return sb.ToString();
        }

        private static void AppendContextSnapshot(StringBuilder sb, bool includeUiDiagnostics = false)
        {
            try
            {
                sb.AppendLine($"Version: {Program.Version} | OS: {Environment.OSVersion} | x64: {Environment.Is64BitProcess}");
                sb.AppendLine($"Memory: WorkingSet={Environment.WorkingSet / (1024 * 1024)} MB, ManagedHeap={GC.GetTotalMemory(false) / (1024 * 1024)} MB");

                if (includeUiDiagnostics)
                {
                    Thread ui = Volatile.Read(ref _uiThread);
                    if (ui != null)
                        sb.AppendLine($"UIThreadState: {ui.ThreadState}");

                    string uiCall = Volatile.Read(ref _uiActiveFlashCall);
                    if (!string.IsNullOrEmpty(uiCall))
                    {
                        long uiElapsed = unchecked(GetTickCount64Safe() - Volatile.Read(ref _uiActiveFlashCallStartTicks));
                        sb.AppendLine($"UiActiveFlashCall: {uiCall} ({uiElapsed} ms)");
                    }
                }

                string activeCall = Volatile.Read(ref _activeFlashCall);
                if (!string.IsNullOrEmpty(activeCall))
                {
                    long elapsed = unchecked(GetTickCount64Safe() - Volatile.Read(ref _activeFlashCallStartTicks));
                    sb.AppendLine($"ActiveFlashCall: {activeCall} ({elapsed} ms)");
                }

                sb.AppendLine($"BotRunning: {BotManager.ExistingInstance?.ActiveBotEngine?.IsRunning ?? false}");
            }
            catch { }
        }

#pragma warning disable 618
        private static string TryCaptureUiStackTrace()
        {
            Thread ui = Volatile.Read(ref _uiThread);
            if (ui == null || !ui.IsAlive)
                return null;

            bool suspended = false;
            StackTrace st = null;
            try
            {
                ui.Suspend();
                suspended = true;
                st = new StackTrace(ui, false);
            }
            catch
            {
                return null;
            }
            finally
            {
                if (suspended)
                {
                    try { ui.Resume(); } catch { }
                }
            }

            if (st == null || st.FrameCount == 0)
                return null;

            var sb = new StringBuilder();
            int maxFrames = Math.Min(st.FrameCount, 24);
            for (int i = 0; i < maxFrames; i++)
            {
                StackFrame f = st.GetFrame(i);
                var m = f?.GetMethod();
                if (m == null) continue;
                string typeName = m.DeclaringType != null ? m.DeclaringType.FullName : "<global>";
                sb.Append("  at ").Append(typeName).Append('.').Append(m.Name).Append("()");
                int il = f.GetILOffset();
                if (il != StackFrame.OFFSET_UNKNOWN)
                    sb.Append(" [IL 0x").Append(il.ToString("X")).Append(']');
                sb.AppendLine();
            }
            return sb.ToString();
        }
#pragma warning restore 618

        private static string WriteReport(string content)
        {
            string path = CurrentLogPath;
            try
            {
                lock (FileLock)
                {
                    Directory.CreateDirectory(LogDirectory);
                    TrimLogIfNeeded(path);
                    File.AppendAllText(path, content, Encoding.UTF8);
                }
            }
            catch { }
            return path;
        }

        private static void TrimLogIfNeeded(string path)
        {
            try
            {
                var info = new FileInfo(path);
                if (!info.Exists || info.Length < MaxLogBytes)
                    return;

                int keepBytes = (int)(MaxLogBytes / 2);
                byte[] tail = new byte[keepBytes];
                int read = 0;
                using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    fs.Seek(-keepBytes, SeekOrigin.End);
                    while (read < keepBytes)
                    {
                        int n = fs.Read(tail, read, keepBytes - read);
                        if (n <= 0) break;
                        read += n;
                    }
                }

                int startIdx = 0;
                for (int i = 0; i < read; i++)
                {
                    if (tail[i] == (byte)'\n')
                    {
                        startIdx = i + 1;
                        break;
                    }
                }

                byte[] header = Encoding.UTF8.GetBytes($"[Trimmed older entries to stay within {MaxLogBytes / 1024} KB]{Environment.NewLine}");
                using (var fs = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read))
                {
                    fs.Write(header, 0, header.Length);
                    if (read > startIdx)
                        fs.Write(tail, startIdx, read - startIdx);
                }
            }
            catch { }
        }

        private static void AppendDebugSafe(string line)
        {
            try
            {
                LogForm.ExistingInstance?.AppendDebug(line + "\r\n");
            }
            catch { }
        }

        private static void ShowCrashDialog(Exception ex, string logPath, bool isFatal)
        {
            long now = GetTickCount64Safe();
            long prev = Volatile.Read(ref _lastUiDialogTicks);
            if (!isFatal && prev != 0 && unchecked(now - prev) < CrashDialogCooldownMs)
                return;
            Volatile.Write(ref _lastUiDialogTicks, now);

            string title = isFatal ? "GrimCodex Ruffle - Fatal Error" : "GrimCodex Ruffle - Error";
            string errSummary = ex != null ? $"{ex.GetType().Name}: {ex.Message}" : "Unknown error";
            string msg =
                $"{(isFatal ? "A fatal error occurred." : "An unexpected error occurred.")}\n\n" +
                $"{errSummary}\n\n" +
                $"Detail log disimpan di:\n{logPath}";

            try
            {
                MessageBox.Show(msg, title, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            catch { }
        }

        private static long GetTickCount64Safe()
        {
            return Stopwatch.GetTimestamp() * 1000L / Stopwatch.Frequency;
        }
    }
}
