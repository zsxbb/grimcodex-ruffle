using Grimoire.UI;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Xml.Linq;

namespace Grimoire.Tools.FlashBridge
{
    public sealed class RuffleFlashBridge : IFlashBridge
    {
        private const int CallTimeoutMs = 5000;
        private const string EngineDllName = "grimcodex_engine.dll";

        private Panel _embedHost;
        private StartupSplashPanel _splashOverlay;
        private int _splashDismissed;
        private Control _hostContainer;
        private int _uiThreadId;
        private IntPtr _dllModule = IntPtr.Zero;
        private IntPtr _engineHandle = IntPtr.Zero;
        private IntPtr _childHwnd = IntPtr.Zero;

        private readonly object _handleLock = new object();
        private const int ExternalCapacity = 4096;
        private const int ExternalCharBudget = 16 * 1024 * 1024;
        // A second window absorbs bursts of short packets under the same byte budget.
        private const int PacketBurstLimit = ExternalCapacity * 2;
        private readonly LinkedList<ExtCallItem> _extCallQueue = new LinkedList<ExtCallItem>();
        private readonly Queue<LinkedListNode<ExtCallItem>> _optionalCalls =
            new Queue<LinkedListNode<ExtCallItem>>();
        private bool _externalClosed;
        private long _packetsRejected;
        public long PacketsRejected => Interlocked.Read(ref _packetsRejected);
        private long _externalChars;
        private long _externalRejected;
        private int _disposeStarted;
        private Task _externalWorker;
        private readonly TaskCompletionSource<bool> _ffiExited =
            new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        [ThreadStatic] private static bool _inNativeCallback;
        [ThreadStatic] private static bool _waitingForEngine;
        internal long ExternalRejected => Interlocked.Read(ref _externalRejected);
        private readonly BlockingCollection<Action> _ffiQueue = new BlockingCollection<Action>(4096);
        private Thread _ffiThread;
        private int _ffiThreadId;

        // Native shutdown can outlive the form. Permanent trampolines ignore retired IDs.
        private static readonly ConcurrentDictionary<UIntPtr, RuffleFlashBridge> Hosts =
            new ConcurrentDictionary<UIntPtr, RuffleFlashBridge>();
        private static long _nextHost;
        private readonly UIntPtr _hostId = new UIntPtr((ulong)Interlocked.Increment(ref _nextHost));
        private static readonly ReadyCallbackDelegate _readyDelegate = (id, hwnd) =>
        {
            bool prior = _inNativeCallback;
            _inNativeCallback = true;
            try { if (Hosts.TryGetValue(id, out var host)) host.OnEngineReady(id, hwnd); }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex); }
            finally { _inNativeCallback = prior; }
        };
        private static readonly ExtCallCallbackDelegate _extCallDelegate = (id, name, args, reply) =>
        {
            bool prior = _inNativeCallback;
            _inNativeCallback = true;
            try { if (Hosts.TryGetValue(id, out var host)) return host.OnEngineExternalCall(id, name, args, reply); }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex); }
            finally { _inNativeCallback = prior; }
            return IntPtr.Zero;
        };
        private static readonly TextMissCallbackDelegate _textMissDelegate = (id, text, ctx) =>
        {
            try { if (Hosts.TryGetValue(id, out var host)) host.OnEngineTextMiss(id, text, ctx); }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex); }
        };


        private CancellationTokenSource _cts;
        private volatile bool _ready;
        private volatile bool _disposed;
        private string _pendingQuality;
        private bool _pendingLowResource;
        private bool _pendingMinimized;
        private readonly object _textOverrideLock = new object();
        private bool _pendingTextOverrideEnabled;
        private string _pendingTextOverridePayload;
        private bool _pendingTextOverrideClear;
        private int _pendingResizeW;
        private int _pendingResizeH;
        private int _resizeQueued;

        public string EngineName => "ruffle";
        public bool IsReady => !_disposed && _ready && _engineHandle != IntPtr.Zero;

        public event Func<string, object[], string> ExternalCallReceived;
        public event Action<string, int> TextOverrideMiss;
        public event Action EngineReady;

        private static readonly object _preloadLock = new object();
        private static Task<IntPtr> _preloadTask;
        private static string _preloadedDllPath;

        /// <summary>
        /// Begins mapping <c>runtime\grimcodex_engine.dll</c> on a background thread early during
        /// process startup so disk I/O and antivirus scanning overlap with WinForms initialization.
        /// </summary>
        public static void PreloadEngineLibraryAsync()
        {
            lock (_preloadLock)
            {
                if (_preloadTask != null)
                    return;

                string dllPath = ResolveRuffleEngineLibrary();
                if (string.IsNullOrEmpty(dllPath) || !File.Exists(dllPath))
                    return;

                _preloadedDllPath = dllPath;
                _preloadTask = Task.Run(() =>
                {
                    try { return LoadLibraryW(dllPath); }
                    catch { return IntPtr.Zero; }
                });
            }
        }

        private sealed class ExtCallItem
        {
            public string Name;
            public string ArgsJson;
            public bool IsTextMiss;
            public int TextCtx;
        }

        #region Native Interop (In-Process grimcodex_engine.dll)

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate void ReadyCallbackDelegate(UIntPtr userData, ulong hwnd);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate IntPtr ExtCallCallbackDelegate(UIntPtr userData, IntPtr namePtr, IntPtr argsJsonPtr, byte needsReturn);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate void TextMissCallbackDelegate(UIntPtr userData, IntPtr textPtr, byte ctx);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr LoadLibraryW(string lpFileName);

        [DllImport("user32.dll")]
        private static extern IntPtr SetFocus(IntPtr hWnd);

        private const uint QS_SENDMESSAGE = 0x0040;
        private const uint PM_NOREMOVE = 0x0000;
        private const uint PM_QS_SENDMESSAGE = QS_SENDMESSAGE << 16;
        private const uint WAIT_OBJECT_0 = 0x00000000;

        [StructLayout(LayoutKind.Sequential)]
        private struct NativeMsg
        {
            public IntPtr hwnd;
            public uint message;
            public IntPtr wParam;
            public IntPtr lParam;
            public uint time;
            public int ptX;
            public int ptY;
        }

        [DllImport("user32.dll")]
        private static extern uint MsgWaitForMultipleObjects(
            uint nCount,
            IntPtr[] pHandles,
            bool bWaitAll,
            uint dwMilliseconds,
            uint dwWakeMask);

        [DllImport("user32.dll")]
        private static extern bool PeekMessage(
            out NativeMsg lpMsg,
            IntPtr hWnd,
            uint wMsgFilterMin,
            uint wMsgFilterMax,
            uint wRemoveMsg);

        private sealed class PendingUiCall
        {
            public readonly ManualResetEvent Done = new ManualResetEvent(false);
            public volatile bool HasResult;
            public string JsonResult;
            private int _refCount = 2;

            public void Release()
            {
                if (Interlocked.Decrement(ref _refCount) == 0)
                {
                    Done.Dispose();
                }
            }
        }

        [DllImport(EngineDllName, CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr grim_engine_start(
            ulong parentHwnd,
            IntPtr swfPath,
            IntPtr baseUrl,
            IntPtr spoofUrl,
            uint width,
            uint height,
            ReadyCallbackDelegate onReady,
            ExtCallCallbackDelegate onExtCall,
            UIntPtr userData);

        [DllImport(EngineDllName, CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr grim_engine_call(
            IntPtr handle,
            IntPtr name,
            IntPtr argsJson,
            uint timeoutMs);

        [DllImport(EngineDllName, CallingConvention = CallingConvention.Cdecl)]
        private static extern int grim_engine_call_fire_and_forget(
            IntPtr handle,
            IntPtr name,
            IntPtr argsJson);

        [DllImport(EngineDllName, CallingConvention = CallingConvention.Cdecl)]
        private static extern int grim_engine_resize(
            IntPtr handle,
            uint width,
            uint height);

        [DllImport(EngineDllName, CallingConvention = CallingConvention.Cdecl)]
        private static extern int grim_engine_set_quality(
            IntPtr handle,
            IntPtr quality);

        [DllImport(EngineDllName, CallingConvention = CallingConvention.Cdecl)]
        private static extern int grim_engine_set_low_resource(
            IntPtr handle,
            byte enabled);

        [DllImport(EngineDllName, CallingConvention = CallingConvention.Cdecl)]
        private static extern int grim_engine_set_minimized(
            IntPtr handle,
            byte minimized);

        [DllImport(EngineDllName, CallingConvention = CallingConvention.Cdecl)]
        private static extern int grim_engine_free_memory(
            IntPtr handle,
            byte thorough);

        [DllImport(EngineDllName, CallingConvention = CallingConvention.Cdecl)]
        private static extern int grim_engine_text_override_set_enabled(
            IntPtr handle,
            byte enabled);

        [DllImport(EngineDllName, CallingConvention = CallingConvention.Cdecl)]
        private static extern int grim_engine_text_override_load(
            IntPtr handle,
            IntPtr payloadJson,
            byte clearExisting);

        [DllImport(EngineDllName, CallingConvention = CallingConvention.Cdecl)]
        private static extern int grim_engine_text_override_clear(
            IntPtr handle);

        [DllImport(EngineDllName, CallingConvention = CallingConvention.Cdecl)]
        private static extern int grim_engine_text_override_set_miss_callback(
            IntPtr handle,
            TextMissCallbackDelegate callback,
            UIntPtr userData);

        [DllImport(EngineDllName, CallingConvention = CallingConvention.Cdecl)]
        private static extern void grim_engine_shutdown(IntPtr handle);

        [DllImport(EngineDllName, CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr grim_engine_alloc_string(byte[] bytes, UIntPtr len);

        [DllImport(EngineDllName, CallingConvention = CallingConvention.Cdecl)]
        private static extern void grim_engine_free_string(IntPtr ptr);

        #endregion

        public void LoadSwf(string swfPath, Control hostContainer)
        {
            if (hostContainer == null)
                throw new ArgumentNullException(nameof(hostContainer));
            if (string.IsNullOrEmpty(swfPath) || !File.Exists(swfPath))
                throw new FileNotFoundException("SWF file not found.", swfPath);

            string dllPath = ResolveRuffleEngineLibrary();
            if (string.IsNullOrEmpty(dllPath) || !File.Exists(dllPath))
            {
                throw new FileNotFoundException(
                    "Ruffle engine DLL not found. Place 'runtime\\grimcodex_engine.dll' next to GrimCodex Ruffle.exe or set 'rufflePath' in ClientConfig.cfg.");
            }

            _hostContainer = hostContainer;
            _uiThreadId = Thread.CurrentThread.ManagedThreadId;
            if (_disposed) throw new ObjectDisposedException(nameof(RuffleFlashBridge));
            if (_cts != null) throw new InvalidOperationException("Engine already started.");
            _cts = new CancellationTokenSource();

            _embedHost = new Panel
            {
                Name = "ruffleHost",
                Dock = DockStyle.Fill,
                BackColor = Color.Black,
                TabStop = true
            };
            _embedHost.SizeChanged += EmbedHost_SizeChanged;
            _embedHost.GotFocus += (s, e) =>
            {
                if (_childHwnd != IntPtr.Zero)
                    SetFocus(_childHwnd);
            };
            _embedHost.MouseDown += (s, e) =>
            {
                if (_childHwnd != IntPtr.Zero)
                    SetFocus(_childHwnd);
            };

            Flash.LastSwfLoadProgress = -1;
            _splashDismissed = 0;
            _splashOverlay = new StartupSplashPanel(() => _disposed || Flash.LastSwfLoadProgress >= 0);

            hostContainer.Controls.Clear();
            hostContainer.Controls.Add(_embedHost);
            hostContainer.Controls.Add(_splashOverlay);
            _splashOverlay.BringToFront();
            _splashOverlay.CreateControl();
            IntPtr _ = _splashOverlay.Handle;

            Flash.SwfLoadProgress -= OnSwfLoadProgress;
            Flash.SwfLoadProgress += OnSwfLoadProgress;

            IntPtr parentHwnd = _embedHost.Handle;
            int width = Math.Max(1, _embedHost.ClientSize.Width);
            int height = Math.Max(1, _embedHost.ClientSize.Height);

            string fullSwfPath = Path.GetFullPath(swfPath);
            string spoofUrl = ClientConfig.GetValue(ClientConfig.C_SPOOF_URL);
            if (string.IsNullOrWhiteSpace(spoofUrl))
                spoofUrl = "https://game.aq.com/game/";

            string workingDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location) ?? Environment.CurrentDirectory;
            string baseUri = new Uri(workingDir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar).AbsoluteUri;

            Hosts[_hostId] = this;
            var token = _cts.Token;
            _externalWorker = Task.Run(() => ExternalCallWorkerLoop(token));

            // Launch dedicated FFI thread immediately; it reuses the early-preloaded DLL handle
            // if PreloadEngineLibraryAsync() was triggered at process startup.
            _ffiThread = new Thread(() =>
            {
                try { FfiWorkerLoop(dllPath, parentHwnd, fullSwfPath, baseUri, spoofUrl, width, height); }
                finally
                {
                    Hosts.TryRemove(_hostId, out var removedHost);
                    CloseExternal();
                    _ffiExited.TrySetResult(true);
                }
            })
            {
                Name = "GrimCodex-FFI",
                IsBackground = true
            };
            try { _ffiThread.Start(); }
            catch
            {
                _ffiExited.TrySetResult(true);
                Dispose();
                throw;
            }
        }

        private IntPtr AcquireEngineModule(string dllPath)
        {
            Task<IntPtr> preload = null;
            string preloadedPath = null;
            lock (_preloadLock)
            {
                preload = _preloadTask;
                preloadedPath = _preloadedDllPath;
            }

            if (preload != null && string.Equals(preloadedPath, dllPath, StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    IntPtr preloaded = preload.GetAwaiter().GetResult();
                    if (preloaded != IntPtr.Zero)
                        return preloaded;
                }
                catch { }
            }

            return LoadLibraryW(dllPath);
        }

        private void FfiWorkerLoop(
            string dllPath,
            IntPtr parentHwnd,
            string fullSwfPath,
            string baseUri,
            string spoofUrl,
            int width,
            int height)
        {
            _ffiThreadId = Thread.CurrentThread.ManagedThreadId;

            IntPtr swfPtr = IntPtr.Zero;
            IntPtr basePtr = IntPtr.Zero;
            IntPtr spoofPtr = IntPtr.Zero;
            try
            {
                if (_disposed)
                    return;

                _dllModule = AcquireEngineModule(dllPath);
                if (_dllModule == IntPtr.Zero)
                {
                    int err = Marshal.GetLastWin32Error();
                    throw new DllNotFoundException($"Failed to load '{dllPath}' (Win32 error {err}). Ensure GrimCodex Ruffle is running as 64-bit (x64).");
                }

                if (_disposed)
                    return;

                swfPtr = AllocUtf8(fullSwfPath);
                basePtr = AllocUtf8(baseUri);
                spoofPtr = AllocUtf8(spoofUrl);

                LogDebug($"[Ruffle] Starting in-process engine: {dllPath}");
                IntPtr handle = grim_engine_start(
                    (ulong)parentHwnd.ToInt64(),
                    swfPtr,
                    basePtr,
                    spoofPtr,
                    (uint)width,
                    (uint)height,
                    _readyDelegate,
                    _extCallDelegate,
                    _hostId);

                if (handle == IntPtr.Zero)
                {
                    throw new InvalidOperationException("grim_engine_start failed to initialize the in-process Ruffle engine.");
                }

                if (_disposed)
                {
                    try { grim_engine_shutdown(handle); } catch { }
                    return;
                }

                lock (_handleLock)
                {
                    _engineHandle = handle;
                }

                if (_ready)
                {
                    SyncCurrentSizeAndQuality();
                }
            }
            catch (Exception ex)
            {
                ReportEngineStartError(ex);
                return;
            }
            finally
            {
                FreeUtf8(swfPtr);
                FreeUtf8(basePtr);
                FreeUtf8(spoofPtr);
            }

            try
            {
                foreach (Action work in _ffiQueue.GetConsumingEnumerable())
                {
                    // Queued requests release their wait handles even during shutdown.
                    try { work(); }
                    catch { }
                }
            }
            catch (ObjectDisposedException) { }
            finally
            {
                IntPtr handleToClose;
                lock (_handleLock)
                {
                    handleToClose = _engineHandle;
                    _engineHandle = IntPtr.Zero;
                }
                if (handleToClose != IntPtr.Zero)
                {
                    try { grim_engine_text_override_set_miss_callback(handleToClose, null, UIntPtr.Zero); } catch { }
                    try { grim_engine_text_override_clear(handleToClose); } catch { }
                    try { grim_engine_shutdown(handleToClose); }
                    catch { }
                }
            }
        }

        private void ReportEngineStartError(Exception ex)
        {
            LogDebug($"[Ruffle] Failed to start engine: {ex.Message}");
            if (!_disposed && Root.Instance != null && Root.Instance.IsHandleCreated && !Root.Instance.IsDisposed)
            {
                try
                {
                    Root.Instance.BeginInvoke(new Action(() =>
                    {
                        MessageBox.Show(
                            $"Failed to start GrimCodex Ruffle engine:\n\n{ex.Message}",
                            "GrimCodex Ruffle",
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Error);
                    }));
                }
                catch { }
            }
        }

        private void OnEngineReady(UIntPtr userData, ulong hwndVal)
        {
            if (_disposed)
                return;

            if (hwndVal != 0)
                _childHwnd = new IntPtr(unchecked((long)hwndVal));

            _ready = true;
            LogDebug($"[Ruffle] In-process engine ready (hwnd=0x{hwndVal:X}).");
            SyncCurrentSizeAndQuality();
            ScheduleSplashDismiss(180);
            try { EngineReady?.Invoke(); } catch { }
        }

        private void OnSwfLoadProgress(int progress)
        {
            if (progress >= 0)
            {
                DismissSplashOverlay();
            }
        }

        private void ScheduleSplashDismiss(int delayMs)
        {
            if (Volatile.Read(ref _splashDismissed) != 0)
                return;

            Task.Delay(delayMs).ContinueWith(_ => DismissSplashOverlay());
        }

        private void DismissSplashOverlay()
        {
            if (Interlocked.Exchange(ref _splashDismissed, 1) != 0)
                return;

            try { Flash.SwfLoadProgress -= OnSwfLoadProgress; } catch { }

            var splash = _splashOverlay;
            if (splash == null)
                return;

            Action removeAction = () =>
            {
                var current = _splashOverlay;
                _splashOverlay = null;
                if (current == null || current.IsDisposed)
                    return;
                try
                {
                    current.Parent?.Controls.Remove(current);
                    current.Dispose();
                }
                catch { }
            };

            try
            {
                Control marshalTarget = null;
                if (_hostContainer != null && _hostContainer.IsHandleCreated && !_hostContainer.IsDisposed)
                    marshalTarget = _hostContainer;
                else if (splash.IsHandleCreated && !splash.IsDisposed)
                    marshalTarget = splash;

                if (marshalTarget == null)
                {
                    // UI handle not ready yet; allow retry or UI-thread failsafe timer to dismiss cleanly.
                    Interlocked.Exchange(ref _splashDismissed, 0);
                    return;
                }

                if (marshalTarget.InvokeRequired)
                    marshalTarget.BeginInvoke(removeAction);
                else
                    removeAction();
            }
            catch
            {
                Interlocked.Exchange(ref _splashDismissed, 0);
            }
        }

        private IntPtr OnEngineExternalCall(UIntPtr userData, IntPtr namePtr, IntPtr argsJsonPtr, byte needsReturn)
        {
            if (_disposed)
                return IntPtr.Zero;

            string name = ReadUtf8(namePtr);
            if (string.IsNullOrEmpty(name))
                return IntPtr.Zero;

            string argsJson = ReadUtf8(argsJsonPtr) ?? "[]";

            if (needsReturn != 0)
            {
                try
                {
                    JArray rawArgs = JArray.Parse(argsJson);
                    object[] args = BuildExternalCallArgs(rawArgs);
                    string result = InvokeExternalCallHandler(name, args, marshalToUi: false);
                    if (result != null)
                    {
                        byte[] bytes = Encoding.UTF8.GetBytes(result);
                        return grim_engine_alloc_string(bytes, (UIntPtr)bytes.Length);
                    }
                }
                catch (Exception ex)
                {
                    LogDebug($"[Ruffle] Sync ExternalCall '{name}' error: {ex.Message}");
                }
                return IntPtr.Zero;
            }

            QueueExternal(new ExtCallItem { Name = name, ArgsJson = argsJson });
            return IntPtr.Zero;
        }

        private void OnEngineTextMiss(UIntPtr userData, IntPtr textPtr, byte ctx)
        {
            if (_disposed) return;
            string text = ReadUtf8(textPtr);
            if (!string.IsNullOrEmpty(text))
                QueueExternal(new ExtCallItem { Name = text, IsTextMiss = true, TextCtx = ctx });
        }

        private static bool Optional(ExtCallItem call) => call.IsTextMiss || call.Name == "debug";
        private static long Cost(ExtCallItem call) => (long)call.Name.Length + (call.ArgsJson?.Length ?? 0);

        // Only queue accounting is serialized. No dispatch, FFI or wait for space under this lock.
        private void QueueExternal(ExtCallItem item)
        {
            bool packet = item.Name == "serverPacketV2" || item.Name == "packetFromServer" ||
                item.Name == "packetFromClient" || item.Name == "pext";
            bool control = item.Name == "connection" || item.Name == "getServers" ||
                item.Name == "getServers2" || item.Name == "progress";
            bool optional = Optional(item);
            int limit = optional ? 512 : control ? PacketBurstLimit :
                (packet ? PacketBurstLimit : ExternalCapacity) - 64;
            long budget = optional ? ExternalCharBudget / 8 : control ? ExternalCharBudget : ExternalCharBudget - 524288;
            long cost = Cost(item);
            lock (_extCallQueue)
            {
                if (_disposed || _externalClosed) return;
                var last = _extCallQueue.Last;
                if (item.Name == "progress" && last?.Value.Name == "progress" &&
                    _externalChars - Cost(last.Value) + cost <= budget)
                {
                    _externalChars += cost - Cost(last.Value);
                    last.Value = item;
                    return;
                }
                while (!optional && cost <= budget && _optionalCalls.Count > 0 &&
                    (_extCallQueue.Count >= limit || _externalChars + cost > budget))
                {
                    var victim = _optionalCalls.Dequeue();
                    _externalChars -= Cost(victim.Value);
                    _extCallQueue.Remove(victim);
                    Interlocked.Increment(ref _externalRejected);
                }
                if (_extCallQueue.Count >= limit || _externalChars + cost > budget)
                {
                    if (packet) Interlocked.Increment(ref _packetsRejected);
                    Interlocked.Increment(ref _externalRejected);
                    return;
                }
                var node = _extCallQueue.AddLast(item);
                if (optional) _optionalCalls.Enqueue(node);
                _externalChars += cost;
                Monitor.Pulse(_extCallQueue);
            }
        }

        private void CloseExternal()
        {
            lock (_extCallQueue)
            {
                _externalClosed = true;
                Monitor.PulseAll(_extCallQueue);
            }
        }

        private bool TakeExternal(out ExtCallItem item)
        {
            lock (_extCallQueue)
            {
                while (_extCallQueue.Count == 0 && !_externalClosed)
                    Monitor.Wait(_extCallQueue);
                item = null;
                if (_disposed || _extCallQueue.Count == 0) return false;
                item = _extCallQueue.First.Value;
                _extCallQueue.RemoveFirst();
                if (Optional(item)) _optionalCalls.Dequeue();
                _externalChars -= Cost(item);
                return true;
            }
        }

        private void ExternalCallWorkerLoop(CancellationToken ct)
        {
            try
            {
                long reported = 0;
                while (!ct.IsCancellationRequested && TakeExternal(out var item))
                {
                    long rejected = ExternalRejected;
                    if (rejected > reported)
                    {
                        System.Diagnostics.Trace.WriteLine($"[Ruffle] External callbacks rejected: {rejected}, packets: {PacketsRejected}");
                        reported = rejected;
                    }
                    try
                    {
                        if (item.IsTextMiss)
                        {
                            TextOverrideMiss?.Invoke(item.Name, item.TextCtx);
                            continue;
                        }

                        JArray rawArgs = string.IsNullOrEmpty(item.ArgsJson)
                            ? new JArray()
                            : JArray.Parse(item.ArgsJson);
                        object[] args = BuildExternalCallArgs(rawArgs);
                        // NotifyServersLoaded marshals server-list UI updates onto the UI thread via
                        // BeginInvoke, so keep JSON parsing and high-frequency external calls on this
                        // worker thread to avoid blocking the WinForms message loop.
                        InvokeExternalCallHandler(item.Name, args, marshalToUi: false);
                    }
                    catch (Exception ex)
                    {
                        LogDebug($"[Ruffle] ExternalCall '{item.Name}' parse error: {ex.Message}");
                    }
                }
            }
            catch (OperationCanceledException) { }
            catch (ObjectDisposedException) { }
        }

        private string InvokeExternalCallHandler(string name, object[] args, bool marshalToUi)
        {
            var handler = ExternalCallReceived;
            if (handler == null)
                return null;

            if (marshalToUi && Root.Instance != null && Root.Instance.IsHandleCreated && !Root.Instance.IsDisposed)
            {
                try
                {
                    Root.Instance.BeginInvoke(new Action(() =>
                    {
                        try { handler(name, args); }
                        catch (Exception ex) { LogDebug($"[Ruffle] ExternalCall '{name}' error: {ex.Message}"); }
                    }));
                    return null;
                }
                catch { }
            }

            try
            {
                return handler(name, args);
            }
            catch (Exception ex)
            {
                LogDebug($"[Ruffle] ExternalCall '{name}' error: {ex.Message}");
                return null;
            }
        }

        private void SyncCurrentSizeAndQuality()
        {
            try
            {
                if (_embedHost != null && !_embedHost.IsDisposed)
                {
                    Action sync = () =>
                    {
                        if (_embedHost != null && !_embedHost.IsDisposed)
                            Resize(_embedHost.ClientSize.Width, _embedHost.ClientSize.Height);
                    };
                    if (_embedHost.InvokeRequired && _embedHost.IsHandleCreated)
                        _embedHost.BeginInvoke(sync);
                    else
                        sync();
                }

                if (!string.IsNullOrEmpty(_pendingQuality))
                    SetQuality(_pendingQuality);
                if (_pendingLowResource)
                    SetLowResourceMode(true);
                if (_pendingMinimized)
                    SetMinimized(true);

                SyncTextOverridesToEngine();
            }
            catch { }
        }

        private void SyncTextOverridesToEngine()
        {
            string pendingPayload;
            bool pendingClear;
            bool pendingEnabled;
            lock (_textOverrideLock)
            {
                pendingPayload = _pendingTextOverridePayload;
                pendingClear = _pendingTextOverrideClear;
                pendingEnabled = _pendingTextOverrideEnabled;
            }

            EnqueueFfiWork(() =>
            {
                IntPtr handle = GetLiveHandle();
                if (handle == IntPtr.Zero)
                    return;

                try
                {
                    grim_engine_text_override_set_miss_callback(handle, _textMissDelegate, _hostId);
                }
                catch { }

                if (!string.IsNullOrEmpty(pendingPayload))
                {
                    IntPtr ptr = IntPtr.Zero;
                    try
                    {
                        ptr = AllocUtf8(pendingPayload);
                        grim_engine_text_override_load(handle, ptr, (byte)(pendingClear ? 1 : 0));
                    }
                    catch { }
                    finally
                    {
                        FreeUtf8(ptr);
                    }
                }

                if (pendingEnabled)
                {
                    try
                    {
                        grim_engine_text_override_set_enabled(handle, 1);
                    }
                    catch { }
                }
            });
        }

        public void SetTextOverrideEnabled(bool enabled)
        {
            lock (_textOverrideLock)
            {
                _pendingTextOverrideEnabled = enabled;
            }

            if (GetLiveHandle() == IntPtr.Zero)
                return;

            EnqueueFfiWork(() =>
            {
                IntPtr handle = GetLiveHandle();
                if (handle == IntPtr.Zero)
                    return;

                try
                {
                    grim_engine_text_override_set_enabled(handle, (byte)(enabled ? 1 : 0));
                }
                catch { }
            });
        }

        public void LoadTextOverrides(string payloadJson, bool clearExisting)
        {
            if (string.IsNullOrEmpty(payloadJson))
                return;

            lock (_textOverrideLock)
            {
                if (clearExisting || string.IsNullOrEmpty(_pendingTextOverridePayload))
                {
                    _pendingTextOverridePayload = payloadJson;
                    _pendingTextOverrideClear = clearExisting;
                }
            }

            if (GetLiveHandle() == IntPtr.Zero)
                return;

            EnqueueFfiWork(() =>
            {
                IntPtr handle = GetLiveHandle();
                if (handle == IntPtr.Zero)
                    return;

                IntPtr ptr = IntPtr.Zero;
                try
                {
                    ptr = AllocUtf8(payloadJson);
                    grim_engine_text_override_load(handle, ptr, (byte)(clearExisting ? 1 : 0));
                }
                catch { }
                finally
                {
                    FreeUtf8(ptr);
                }
            });
        }

        public void ClearTextOverrides()
        {
            lock (_textOverrideLock)
            {
                _pendingTextOverrideEnabled = false;
                _pendingTextOverridePayload = null;
                _pendingTextOverrideClear = false;
            }

            if (GetLiveHandle() == IntPtr.Zero)
                return;

            EnqueueFfiWork(() =>
            {
                IntPtr handle = GetLiveHandle();
                if (handle == IntPtr.Zero)
                    return;

                try
                {
                    grim_engine_text_override_clear(handle);
                }
                catch { }
            });
        }

        private void EmbedHost_SizeChanged(object sender, EventArgs e)
        {
            if (_embedHost == null || _embedHost.IsDisposed)
                return;
            Resize(_embedHost.ClientSize.Width, _embedHost.ClientSize.Height);
        }

        public string CallFunctionXml(string xmlRequest)
        {
            if (string.IsNullOrEmpty(xmlRequest))
                return string.Empty;

            XElement root = XElement.Parse(xmlRequest);
            string name = root.Attribute("name")?.Value;
            if (string.IsNullOrEmpty(name))
                return string.Empty;

            XElement argsEl = root.Element("arguments");
            object[] args = argsEl == null
                ? new object[0]
                : argsEl.Elements().Select(ParseFlashXmlArg).ToArray();

            return CallFunction(name, args);
        }

        private int _overloadCount;
        private bool EnqueueFfiWork(Action work)
        {
            if (_disposed)
                return false;
            try
            {
                if (_ffiQueue.TryAdd(work)) return true;
                if (Interlocked.Increment(ref _overloadCount) % 1024 == 1)
                    LogDebug("[Ruffle] FFI queue full. Request rejected.");
                return false;
            }
            catch
            {
                return false;
            }
        }

        public string CallFunctionJson(string functionName, params object[] args)
        {
            // Synchronous callbacks and pumped UI messages cannot safely enter Player again.
            if (_inNativeCallback || _waitingForEngine) return null;
            _waitingForEngine = true;
            try { return CallEngineJson(functionName, args); }
            finally { _waitingForEngine = false; }
        }

        private string CallEngineJson(string functionName, object[] args)
        {
            IntPtr handle = GetLiveHandle();
            if (!IsReady || handle == IntPtr.Zero || string.IsNullOrEmpty(functionName))
                return null;

            try
            {
                string argsJson = SerializeArgsJson(args);
                int currentTid = Thread.CurrentThread.ManagedThreadId;
                if (_ffiThreadId != 0 && currentTid == _ffiThreadId)
                    return InvokeEngineCallDirect(handle, functionName, argsJson);

                bool isUiThread = _uiThreadId != 0 && currentTid == _uiThreadId;
                return InvokeEngineCallOnFfiThread(handle, functionName, argsJson, pumpSendMessage: isUiThread);
            }
            catch
            {
                return null;
            }
        }

        public string CallFunction(string functionName, params object[] args)
        {
            try
            {
                string jsonStr = CallFunctionJson(functionName, args);

                if (jsonStr == null)
                    return string.Empty;
                if (jsonStr.Length == 0)
                    return "<null/>";

                JToken token = JToken.Parse(jsonStr);
                return JsonTokenToFlashXml(token);
            }
            catch
            {
                return string.Empty;
            }
        }

        private string InvokeEngineCallDirect(IntPtr handle, string functionName, string argsJson)
        {
            IntPtr namePtr = IntPtr.Zero;
            IntPtr argsPtr = IntPtr.Zero;
            IntPtr resPtr = IntPtr.Zero;
            try
            {
                CrashWatchdog.BeginFlashCall(functionName);
                namePtr = AllocUtf8(functionName);
                argsPtr = AllocUtf8(argsJson);

                resPtr = grim_engine_call(handle, namePtr, argsPtr, CallTimeoutMs);
                if (resPtr == IntPtr.Zero)
                    return null;

                return ReadUtf8(resPtr) ?? string.Empty;
            }
            finally
            {
                CrashWatchdog.EndFlashCall();
                if (resPtr != IntPtr.Zero)
                    grim_engine_free_string(resPtr);
                FreeUtf8(namePtr);
                FreeUtf8(argsPtr);
            }
        }

        /// <summary>
        /// Runs <see cref="grim_engine_call"/> on the dedicated FFI thread to keep native calls
        /// serialized off the ThreadPool. When called from the WinForms UI thread, waits with
        /// <c>QS_SENDMESSAGE</c> pumping to avoid cross-thread <c>WS_CHILD</c> HWND deadlocks.
        /// </summary>
        private string InvokeEngineCallOnFfiThread(IntPtr handle, string functionName, string argsJson, bool pumpSendMessage)
        {
            int submitted = Environment.TickCount;
            var pending = new PendingUiCall();
            bool queued = EnqueueFfiWork(() =>
            {
                try
                {
                    if (unchecked(Environment.TickCount - submitted) >= (pumpSendMessage ? 2000 : CallTimeoutMs)) return;
                    IntPtr live = GetLiveHandle();
                    if (live != IntPtr.Zero && IsReady)
                    {
                        pending.JsonResult = InvokeEngineCallDirect(live, functionName, argsJson);
                        pending.HasResult = true;
                    }
                }
                catch
                {
                    pending.JsonResult = null;
                }
                finally
                {
                    try { pending.Done.Set(); } catch { }
                    pending.Release();
                }
            });

            if (!queued)
            {
                pending.Release();
                pending.Release();
                return null;
            }

            if (!pumpSendMessage)
            {
                try
                {
                    pending.Done.WaitOne(CallTimeoutMs);
                    return pending.HasResult ? pending.JsonResult : null;
                }
                finally
                {
                    pending.Release();
                }
            }

            bool addedRef = false;
            try
            {
                CrashWatchdog.BeginUiFlashCall(functionName);
                pending.Done.SafeWaitHandle.DangerousAddRef(ref addedRef);
                IntPtr[] waitHandles = new[] { pending.Done.SafeWaitHandle.DangerousGetHandle() };
                int startTick = Environment.TickCount;
                const int uiTimeoutMs = 2000;

                while (true)
                {
                    int elapsed = unchecked(Environment.TickCount - startTick);
                    int remaining = uiTimeoutMs - elapsed;
                    if (remaining <= 0)
                        break;

                    uint waitRes = MsgWaitForMultipleObjects(
                        1, waitHandles, false, (uint)remaining, QS_SENDMESSAGE);
                    if (waitRes == WAIT_OBJECT_0)
                        break;

                    if (waitRes == WAIT_OBJECT_0 + 1)
                    {
                        NativeMsg msg;
                        PeekMessage(out msg, IntPtr.Zero, 0, 0, PM_NOREMOVE | PM_QS_SENDMESSAGE);
                        continue;
                    }

                    break;
                }

                return pending.HasResult ? pending.JsonResult : null;
            }
            finally
            {
                CrashWatchdog.EndUiFlashCall();
                if (addedRef)
                    pending.Done.SafeWaitHandle.DangerousRelease();
                pending.Release();
            }
        }

        public void CallFunctionFireAndForget(string functionName, params object[] args)
        {
            if (!IsReady || GetLiveHandle() == IntPtr.Zero || string.IsNullOrEmpty(functionName))
                return;

            string argsJson = SerializeArgsJson(args);
            EnqueueFfiWork(() =>
            {
                IntPtr handle = GetLiveHandle();
                if (!IsReady || handle == IntPtr.Zero)
                    return;

                IntPtr namePtr = IntPtr.Zero;
                IntPtr argsPtr = IntPtr.Zero;
                try
                {
                    namePtr = AllocUtf8(functionName);
                    argsPtr = AllocUtf8(argsJson);
                    grim_engine_call_fire_and_forget(handle, namePtr, argsPtr);
                }
                catch { }
                finally
                {
                    FreeUtf8(namePtr);
                    FreeUtf8(argsPtr);
                }
            });
        }

        public void SetQuality(string quality)
        {
            if (string.IsNullOrEmpty(quality))
                return;

            _pendingQuality = quality;
            if (GetLiveHandle() == IntPtr.Zero)
                return;

            string lowerQuality = quality.ToLowerInvariant();
            EnqueueFfiWork(() =>
            {
                IntPtr handle = GetLiveHandle();
                if (handle == IntPtr.Zero)
                    return;

                IntPtr qPtr = IntPtr.Zero;
                try
                {
                    qPtr = AllocUtf8(lowerQuality);
                    grim_engine_set_quality(handle, qPtr);
                }
                catch { }
                finally
                {
                    FreeUtf8(qPtr);
                }
            });
        }

        public void SetLowResourceMode(bool enabled)
        {
            _pendingLowResource = enabled;

            if (_embedHost != null && !_embedHost.IsDisposed)
            {
                Action toggleHost = () =>
                {
                    if (_embedHost != null && !_embedHost.IsDisposed)
                        _embedHost.Visible = !enabled;
                };
                if (_embedHost.InvokeRequired && _embedHost.IsHandleCreated)
                    try { _embedHost.BeginInvoke(toggleHost); } catch { }
                else
                    toggleHost();
            }

            if (GetLiveHandle() == IntPtr.Zero)
                return;

            EnqueueFfiWork(() =>
            {
                IntPtr handle = GetLiveHandle();
                if (handle == IntPtr.Zero)
                    return;

                try
                {
                    grim_engine_set_low_resource(handle, (byte)(enabled ? 1 : 0));
                }
                catch { }
            });
        }

        public void SetMinimized(bool minimized)
        {
            _pendingMinimized = minimized;
            if (GetLiveHandle() == IntPtr.Zero)
                return;

            EnqueueFfiWork(() =>
            {
                IntPtr handle = GetLiveHandle();
                if (handle == IntPtr.Zero)
                    return;

                try
                {
                    grim_engine_set_minimized(handle, (byte)(minimized ? 1 : 0));
                }
                catch { }
            });
        }

        public void FreeMemory(bool thorough = true)
        {
            if (GetLiveHandle() == IntPtr.Zero)
                return;

            EnqueueFfiWork(() =>
            {
                IntPtr handle = GetLiveHandle();
                if (handle == IntPtr.Zero)
                    return;

                try
                {
                    grim_engine_free_memory(handle, (byte)(thorough ? 1 : 0));
                }
                catch { }
            });
        }

        public void Resize(int width, int height)
        {
            if (width <= 0 || height <= 0)
                return;

            if (GetLiveHandle() == IntPtr.Zero)
                return;

            Volatile.Write(ref _pendingResizeW, width);
            Volatile.Write(ref _pendingResizeH, height);

            // Coalesce burst resize events (window drag / DPI switch) into a single native resize call.
            if (Interlocked.Exchange(ref _resizeQueued, 1) != 0)
                return;

            bool enqueued = EnqueueFfiWork(() =>
            {
                Interlocked.Exchange(ref _resizeQueued, 0);
                IntPtr handle = GetLiveHandle();
                if (handle == IntPtr.Zero)
                    return;

                int w = Volatile.Read(ref _pendingResizeW);
                int h = Volatile.Read(ref _pendingResizeH);
                if (w <= 0 || h <= 0)
                    return;

                try
                {
                    grim_engine_resize(handle, (uint)w, (uint)h);
                }
                catch { }
            });
            if (!enqueued)
            {
                Interlocked.Exchange(ref _resizeQueued, 0);
            }
        }

        private IntPtr GetLiveHandle()
        {
            if (_disposed)
                return IntPtr.Zero;
            lock (_handleLock)
            {
                return _disposed ? IntPtr.Zero : _engineHandle;
            }
        }

        private static string SerializeArgsJson(object[] args)
        {
            if (args == null || args.Length == 0)
                return "[]";

            var argArray = new JArray();
            foreach (object arg in args)
                argArray.Add(arg == null ? JValue.CreateNull() : JToken.FromObject(arg));
            return argArray.ToString(Formatting.None);
        }

        private static IntPtr AllocUtf8(string text)
        {
            if (text == null)
                return IntPtr.Zero;
            byte[] bytes = Encoding.UTF8.GetBytes(text);
            IntPtr ptr = Marshal.AllocHGlobal(bytes.Length + 1);
            if (bytes.Length > 0)
                Marshal.Copy(bytes, 0, ptr, bytes.Length);
            Marshal.WriteByte(ptr, bytes.Length, 0);
            return ptr;
        }

        private static void FreeUtf8(IntPtr ptr)
        {
            if (ptr != IntPtr.Zero)
                Marshal.FreeHGlobal(ptr);
        }

        [DllImport("kernel32.dll", EntryPoint = "lstrlenA", ExactSpelling = true)]
        private static extern int Utf8ByteCount(IntPtr value);

        private static unsafe string ReadUtf8(IntPtr ptr)
        {
            if (ptr == IntPtr.Zero) return null;
            int length = Utf8ByteCount(ptr);
            return length == 0 ? string.Empty : Encoding.UTF8.GetString((byte*)ptr, length);
        }

        private static object[] BuildExternalCallArgs(JArray rawArgs)
        {
            if (rawArgs == null || rawArgs.Count == 0)
                return new object[0];

            // Fast path: almost all AQW ExternalInterface calls pass a single string argument
            // (packetFromServer, packetFromClient, pext, progress, etc.); skip XML round-trip.
            if (rawArgs.Count == 1 && rawArgs[0] != null && rawArgs[0].Type == JTokenType.String)
                return new object[] { SanitizeXmlText(rawArgs[0].Value<string>()) };

            var sb = new StringBuilder();
            sb.Append("<arguments>");
            foreach (JToken tok in rawArgs)
                sb.Append(JsonTokenToFlashXml(tok));
            sb.Append("</arguments>");

            XElement argsEl = XElement.Parse(sb.ToString());
            return new object[] { argsEl.Value };
        }

        private static object ParseFlashXmlArg(XElement el)
        {
            switch (el.Name.LocalName)
            {
                case "null":
                case "undefined":
                    return null;
                case "true":
                    return true;
                case "false":
                    return false;
                case "number":
                    if (long.TryParse(el.Value, out long l)) return l;
                    if (double.TryParse(el.Value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double d)) return d;
                    return 0;
                case "array":
                    return el.Elements("property")
                        .OrderBy(p => int.TryParse(p.Attribute("id")?.Value, out int idx) ? idx : int.MaxValue)
                        .Select(p => ParseFlashXmlArg(p.Elements().FirstOrDefault() ?? new XElement("null")))
                        .ToArray();
                case "object":
                    var dict = new Dictionary<string, object>();
                    foreach (XElement prop in el.Elements("property"))
                    {
                        string key = prop.Attribute("id")?.Value ?? string.Empty;
                        dict[key] = ParseFlashXmlArg(prop.Elements().FirstOrDefault() ?? new XElement("null"));
                    }
                    return dict;
                default:
                    return el.Value;
            }
        }

        private static string JsonTokenToFlashXml(JToken token)
        {
            if (token == null || token.Type == JTokenType.Null || token.Type == JTokenType.Undefined)
                return "<null/>";

            switch (token.Type)
            {
                case JTokenType.Boolean:
                    return token.Value<bool>() ? "<true/>" : "<false/>";

                case JTokenType.Integer:
                    return $"<number>{token.Value<long>()}</number>";

                case JTokenType.Float:
                    return $"<number>{token.Value<double>().ToString(System.Globalization.CultureInfo.InvariantCulture)}</number>";

                case JTokenType.String:
                    return new XElement("string", SanitizeXmlText(token.Value<string>())).ToString(SaveOptions.DisableFormatting);

                case JTokenType.Array:
                    var arr = (JArray)token;
                    var sbArr = new StringBuilder("<array>");
                    for (int i = 0; i < arr.Count; i++)
                    {
                        sbArr.Append($"<property id=\"{i}\">{JsonTokenToFlashXml(arr[i])}</property>");
                    }
                    sbArr.Append("</array>");
                    return sbArr.ToString();

                case JTokenType.Object:
                    var obj = (JObject)token;
                    var sbObj = new StringBuilder("<object>");
                    foreach (var prop in obj.Properties())
                    {
                        string escapedKey = System.Security.SecurityElement.Escape(prop.Name) ?? string.Empty;
                        sbObj.Append($"<property id=\"{escapedKey}\">{JsonTokenToFlashXml(prop.Value)}</property>");
                    }
                    sbObj.Append("</object>");
                    return sbObj.ToString();

                default:
                    return new XElement("string", SanitizeXmlText(token.ToString())).ToString(SaveOptions.DisableFormatting);
            }
        }

        private static string SanitizeXmlText(string input)
        {
            if (string.IsNullOrEmpty(input))
                return string.Empty;

            StringBuilder sb = null;
            for (int i = 0; i < input.Length; i++)
            {
                char c = input[i];
                bool valid = c == 0x9 || c == 0xA || c == 0xD || (c >= 0x20 && c <= 0xD7FF) || (c >= 0xE000 && c <= 0xFFFD);
                if (!valid)
                {
                    if (sb == null)
                    {
                        sb = new StringBuilder(input.Length);
                        sb.Append(input, 0, i);
                    }
                }
                else if (sb != null)
                {
                    sb.Append(c);
                }
            }
            return sb != null ? sb.ToString() : input;
        }

        internal static string ResolveRuffleEngineLibrary()
        {
            string exeDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location) ?? Environment.CurrentDirectory;

            string configured = ClientConfig.GetValue(ClientConfig.C_RUFFLE_PATH);
            if (!string.IsNullOrWhiteSpace(configured))
            {
                string resolved = Path.IsPathRooted(configured) ? configured : Path.GetFullPath(Path.Combine(exeDir, configured));
                if (File.Exists(resolved) && resolved.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
                    return resolved;
            }

            string[] candidates =
            {
                Path.Combine(exeDir, "runtime", EngineDllName),
                Path.Combine(exeDir, EngineDllName),
                Path.GetFullPath(Path.Combine(exeDir, "..", "..", "..", "..", "engine", "target", "release", EngineDllName)),
                Path.GetFullPath(Path.Combine(exeDir, "..", "..", "..", "..", "engine", "target", "dist", EngineDllName))
            };

            return candidates.FirstOrDefault(File.Exists);
        }

        private static void LogDebug(string message)
        {
            try
            {
                Console.WriteLine(message);
                LogForm.Instance.AppendDebug(message + "\r\n");
            }
            catch { }
        }

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposeStarted, 1) != 0) return;
            _disposed = true;
            Hosts.TryRemove(_hostId, out _);
            _ready = false;

            try { CloseExternal(); } catch { }
            try { _ffiQueue.CompleteAdding(); } catch { }
            try { _cts?.Cancel(); } catch { }

            // Never join the native worker from a UI or engine callback. Dispose the
            // collections only after both enumerators have exited.
            if (_ffiThread == null) _ffiExited.TrySetResult(true);
            _ = Task.WhenAll(_externalWorker ?? Task.CompletedTask, _ffiExited.Task).ContinueWith(done =>
            {
                if (done.IsFaulted) System.Diagnostics.Trace.WriteLine(done.Exception);
                lock (_extCallQueue)
                {
                    _extCallQueue.Clear();
                    _optionalCalls.Clear();
                    _externalChars = 0;
                }
                while (_ffiQueue.TryTake(out var work))
                {
                    try { work(); } catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex); }
                }
                _cts?.Dispose();
                _ffiQueue.Dispose();
            }, TaskScheduler.Default);

            try { Flash.SwfLoadProgress -= OnSwfLoadProgress; } catch { }
            DismissSplashOverlay();

            var host = _embedHost;
            _embedHost = null;
            if (host != null && !host.IsDisposed)
            {
                Action close = () => { host.SizeChanged -= EmbedHost_SizeChanged; host.Dispose(); };
                if (_uiThreadId == Thread.CurrentThread.ManagedThreadId) close();
                else if (host.IsHandleCreated)
                {
                    try { host.BeginInvoke(close); } catch (InvalidOperationException) { }
                }
            }
        }
        private sealed class StartupSplashPanel : Panel
        {
            private readonly System.Windows.Forms.Timer _animTimer;
            private readonly System.Diagnostics.Stopwatch _clock;
            private readonly Image _logoImage;
            private readonly Func<bool> _shouldAutoDismiss;
            private float _outerAngle = -35f;
            private float _innerAngle = 25f;

            // Cached per-size geometry & pre-rendered static foreground (logo + gold line + "Loading...")
            // so OnPaint avoids per-frame HighQualityBicubic resampling and GDI+ handle churn.
            private Size _cachedSize;
            private Bitmap _fgCache;
            private Point _fgPos;
            private Pen _outerPen;
            private Pen _innerPen;
            private RectangleF _outerRect;
            private RectangleF _innerRect;
            private Rectangle _dirtyRect;

            public StartupSplashPanel(Func<bool> shouldAutoDismiss = null)
            {
                Name = "ruffleStartupSplash";
                Dock = DockStyle.Fill;
                BackColor = Color.Black;
                DoubleBuffered = true;
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);

                _shouldAutoDismiss = shouldAutoDismiss;
                _logoImage = LoadEmbeddedLogo();
                _clock = System.Diagnostics.Stopwatch.StartNew();
                _animTimer = new System.Windows.Forms.Timer { Interval = 15 };
                _animTimer.Tick += (s, e) =>
                {
                    float elapsed = (float)_clock.Elapsed.TotalSeconds;
                    // Failsafe on UI thread: never allow the startup splash to stay stuck above Ruffle
                    if (elapsed >= 5.0f || (_shouldAutoDismiss != null && _shouldAutoDismiss()))
                    {
                        try
                        {
                            _animTimer.Stop();
                            Parent?.Controls.Remove(this);
                            Dispose();
                        }
                        catch { }
                        return;
                    }
                    // Match grimoire.swf's 14-frame @ 24fps (~620 deg/s) dual-ring spin speed
                    _outerAngle = (-35f + elapsed * 620f) % 360f;
                    _innerAngle = (25f - (elapsed * 780f) % 360f + 360f) % 360f;
                    if (_dirtyRect.Width > 0 && _dirtyRect.Height > 0 && _cachedSize == ClientSize)
                        Invalidate(_dirtyRect);
                    else
                        Invalidate();
                };
                _animTimer.Start();
            }

            private static Image LoadEmbeddedLogo()
            {
                try
                {
                    var asm = Assembly.GetExecutingAssembly();
                    string resName = asm.GetManifestResourceNames()
                        .FirstOrDefault(n => n.EndsWith("AqwSplashLogo.png", StringComparison.OrdinalIgnoreCase));
                    if (!string.IsNullOrEmpty(resName))
                    {
                        using (var stream = asm.GetManifestResourceStream(resName))
                        {
                            if (stream != null)
                            {
                                using (var raw = Image.FromStream(stream))
                                {
                                    return new Bitmap(raw);
                                }
                            }
                        }
                    }
                }
                catch { }
                return null;
            }

            private void EnsureCache(int w, int h)
            {
                if (_cachedSize.Width == w && _cachedSize.Height == h && _outerPen != null && _innerPen != null)
                    return;

                DisposeRenderCache();
                _cachedSize = new Size(w, h);

                // Match grimoire.swf's exact 960x550 stage geometry (pixel-verified 1:1 against live Ruffle output)
                float scale = Math.Min(w / 960f, h / 550f);
                float cx = w * 0.5f - (30.3f * scale);
                float cy = h * 0.5f - (0.4f * scale);

                float outerStroke = Math.Max(6f, 49.8f * scale);
                float outerR = 163.5f * scale;
                _outerPen = new Pen(Color.FromArgb(153, 0, 0), outerStroke);
                _outerRect = new RectangleF(cx - outerR, cy - outerR, outerR * 2f, outerR * 2f);

                float innerStroke = Math.Max(4f, 16.5f * scale);
                float innerR = 68.5f * scale;
                _innerPen = new Pen(Color.FromArgb(153, 0, 0), innerStroke);
                _innerRect = new RectangleF(cx - innerR, cy - innerR, innerR * 2f, innerR * 2f);

                float pad = outerR + (outerStroke * 0.5f) + 6f;
                int dx = Math.Max(0, (int)Math.Floor(cx - pad));
                int dy = Math.Max(0, (int)Math.Floor(cy - pad));
                int dr = Math.Min(w, (int)Math.Ceiling(cx + pad));
                int db = Math.Min(h, (int)Math.Ceiling(cy + pad));
                _dirtyRect = Rectangle.FromLTRB(dx, dy, Math.Max(dx, dr), Math.Max(dy, db));

                // Pre-render static logo + gold underline + "Loading..." into a premultiplied ARGB bitmap
                float logoW = 258f * scale;
                float logoH = 84f * scale;
                float logoX = cx - (logoW * 0.5f) - (1.0f * scale);
                float logoY = cy - (73.5f * scale);
                float lineY = cy + (10.5f * scale);
                float lineHalfW = 127f * scale;

                int fgLeft = Math.Max(0, (int)Math.Floor(Math.Min(logoX, cx - lineHalfW) - 4f));
                int fgTop = Math.Max(0, (int)Math.Floor(logoY - 2f));
                int fgRight = Math.Min(w, (int)Math.Ceiling(Math.Max(logoX + logoW, cx + lineHalfW) + 4f));
                int fgBottom = Math.Min(h, (int)Math.Ceiling(lineY + 34f * scale));
                int fgW = Math.Max(1, fgRight - fgLeft);
                int fgH = Math.Max(1, fgBottom - fgTop);
                _fgPos = new Point(fgLeft, fgTop);

                _fgCache = new Bitmap(fgW, fgH, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                using (var fg = Graphics.FromImage(_fgCache))
                {
                    fg.Clear(Color.Transparent);
                    fg.SmoothingMode = SmoothingMode.AntiAlias;
                    fg.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    fg.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    fg.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;

                    if (_logoImage != null)
                    {
                        fg.DrawImage(_logoImage, new RectangleF(logoX - fgLeft, logoY - fgTop, logoW, logoH));
                    }

                    using (var linePen = new Pen(Color.FromArgb(182, 176, 36), Math.Max(1f, 1.3f * scale)))
                    {
                        fg.DrawLine(linePen, cx - lineHalfW - fgLeft, lineY - fgTop, cx + lineHalfW - fgLeft, lineY - fgTop);
                    }

                    float fontSize = Math.Max(9f, 13.5f * scale);
                    using (var font = new Font("Arial", fontSize, FontStyle.Bold, GraphicsUnit.Pixel))
                    using (var brush = new SolidBrush(Color.White))
                    using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Near })
                    {
                        fg.DrawString("Codex Initializing...", font, brush,
                            new RectangleF(cx - 125f * scale - fgLeft, lineY + 9.0f * scale - fgTop, 250f * scale, 26f * scale), sf);
                    }
                }
            }

            private void DisposeRenderCache()
            {
                try { _fgCache?.Dispose(); } catch { }
                try { _outerPen?.Dispose(); } catch { }
                try { _innerPen?.Dispose(); } catch { }
                _fgCache = null;
                _outerPen = null;
                _innerPen = null;
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                g.Clear(Color.Black);

                int w = ClientSize.Width;
                int h = ClientSize.Height;
                if (w <= 10 || h <= 10)
                    return;

                EnsureCache(w, h);

                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.DrawArc(_outerPen, _outerRect, _outerAngle, 135.5f);
                g.DrawArc(_outerPen, _outerRect, _outerAngle + 180f, 135.5f);
                g.DrawArc(_innerPen, _innerRect, _innerAngle, 235f);

                if (_fgCache != null)
                {
                    g.DrawImageUnscaled(_fgCache, _fgPos);
                }
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing)
                {
                    try { _animTimer?.Stop(); _animTimer?.Dispose(); } catch { }
                    DisposeRenderCache();
                    try { _logoImage?.Dispose(); } catch { }
                }
                base.Dispose(disposing);
            }
        }
    }
}
