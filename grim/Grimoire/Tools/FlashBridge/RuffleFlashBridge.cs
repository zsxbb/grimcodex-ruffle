using Grimoire.UI;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Drawing;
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
        private Control _hostContainer;
        private int _uiThreadId;
        private IntPtr _dllModule = IntPtr.Zero;
        private IntPtr _engineHandle = IntPtr.Zero;
        private IntPtr _childHwnd = IntPtr.Zero;

        private readonly object _handleLock = new object();
        private readonly BlockingCollection<ExtCallItem> _extCallQueue = new BlockingCollection<ExtCallItem>();

        // Keep callback delegates rooted for the entire lifetime of the engine handle.
        private ReadyCallbackDelegate _readyDelegate;
        private ExtCallCallbackDelegate _extCallDelegate;

        private CancellationTokenSource _cts;
        private volatile bool _ready;
        private volatile bool _disposed;
        private string _pendingQuality;
        private bool _pendingLowResource;

        public string EngineName => "ruffle";
        public bool IsReady => !_disposed && _ready && _engineHandle != IntPtr.Zero;

        public event Func<string, object[], string> ExternalCallReceived;

        private sealed class ExtCallItem
        {
            public string Name;
            public string ArgsJson;
        }

        #region Native Interop (In-Process grimcodex_engine.dll)

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate void ReadyCallbackDelegate(UIntPtr userData, ulong hwnd);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate IntPtr ExtCallCallbackDelegate(UIntPtr userData, IntPtr namePtr, IntPtr argsJsonPtr, byte needsReturn);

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
            _cts = new CancellationTokenSource();

            _embedHost = new Panel
            {
                Name = "ruffleHost",
                Dock = DockStyle.Fill,
                BackColor = UISkinManager.BaseColor,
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

            hostContainer.Controls.Clear();
            hostContainer.Controls.Add(_embedHost);

            IntPtr parentHwnd = _embedHost.Handle;
            int width = Math.Max(1, _embedHost.ClientSize.Width);
            int height = Math.Max(1, _embedHost.ClientSize.Height);

            string fullSwfPath = Path.GetFullPath(swfPath);
            string spoofUrl = ClientConfig.GetValue(ClientConfig.C_SPOOF_URL);
            if (string.IsNullOrWhiteSpace(spoofUrl))
                spoofUrl = "https://game.aq.com/game/";

            string workingDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location) ?? Environment.CurrentDirectory;
            string baseUri = new Uri(workingDir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar).AbsoluteUri;

            _readyDelegate = OnEngineReady;
            _extCallDelegate = OnEngineExternalCall;

            Task.Run(() => ExternalCallWorkerLoop(_cts.Token));

            // Start the native Ruffle engine off the UI thread so the WinForms window
            // paints immediately with its dark Codex theme instead of freezing/flashing white blocks.
            Task.Run(() => StartEngineAsync(dllPath, parentHwnd, fullSwfPath, baseUri, spoofUrl, width, height));
        }

        private void StartEngineAsync(
            string dllPath,
            IntPtr parentHwnd,
            string fullSwfPath,
            string baseUri,
            string spoofUrl,
            int width,
            int height)
        {
            if (_disposed)
                return;

            IntPtr swfPtr = IntPtr.Zero;
            IntPtr basePtr = IntPtr.Zero;
            IntPtr spoofPtr = IntPtr.Zero;
            try
            {
                // Preload from explicit path so P/Invoke binds to runtime\grimcodex_engine.dll directly.
                _dllModule = LoadLibraryW(dllPath);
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
                    UIntPtr.Zero);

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
            finally
            {
                FreeUtf8(swfPtr);
                FreeUtf8(basePtr);
                FreeUtf8(spoofPtr);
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

            if (!_extCallQueue.IsAddingCompleted)
            {
                try
                {
                    _extCallQueue.Add(new ExtCallItem { Name = name, ArgsJson = argsJson });
                }
                catch { }
            }

            return IntPtr.Zero;
        }

        private void ExternalCallWorkerLoop(CancellationToken ct)
        {
            try
            {
                foreach (ExtCallItem item in _extCallQueue.GetConsumingEnumerable(ct))
                {
                    try
                    {
                        JArray rawArgs = string.IsNullOrEmpty(item.ArgsJson)
                            ? new JArray()
                            : JArray.Parse(item.ArgsJson);
                        object[] args = BuildExternalCallArgs(rawArgs);
                        InvokeExternalCallHandler(item.Name, args, marshalToUi: true);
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
            }
            catch { }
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

        public string CallFunctionJson(string functionName, params object[] args)
        {
            IntPtr handle = GetLiveHandle();
            if (!IsReady || handle == IntPtr.Zero || string.IsNullOrEmpty(functionName))
                return null;

            try
            {
                string argsJson = SerializeArgsJson(args);
                return (_uiThreadId != 0 && Thread.CurrentThread.ManagedThreadId == _uiThreadId)
                    ? InvokeEngineCallFromUiThread(handle, functionName, argsJson)
                    : InvokeEngineCallDirect(handle, functionName, argsJson);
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
                namePtr = AllocUtf8(functionName);
                argsPtr = AllocUtf8(argsJson);

                resPtr = grim_engine_call(handle, namePtr, argsPtr, CallTimeoutMs);
                if (resPtr == IntPtr.Zero)
                    return null;

                return ReadUtf8(resPtr) ?? string.Empty;
            }
            finally
            {
                if (resPtr != IntPtr.Zero)
                    grim_engine_free_string(resPtr);
                FreeUtf8(namePtr);
                FreeUtf8(argsPtr);
            }
        }

        /// <summary>
        /// Runs <see cref="grim_engine_call"/> on a worker thread while the WinForms UI thread waits
        /// with <c>QS_SENDMESSAGE</c> pumping. Because the embedded Ruffle HWND is a cross-thread
        /// <c>WS_CHILD</c> of the WinForms panel, blocking the UI thread directly would deadlock
        /// whenever the engine thread sends a synchronous Win32 message (focus/cursor/activation)
        /// to its parent HWND.
        /// </summary>
        private string InvokeEngineCallFromUiThread(IntPtr handle, string functionName, string argsJson)
        {
            var pending = new PendingUiCall();
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    pending.JsonResult = InvokeEngineCallDirect(handle, functionName, argsJson);
                    pending.HasResult = true;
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

            bool addedRef = false;
            try
            {
                pending.Done.SafeWaitHandle.DangerousAddRef(ref addedRef);
                IntPtr[] waitHandles = new[] { pending.Done.SafeWaitHandle.DangerousGetHandle() };
                int startTick = Environment.TickCount;

                while (true)
                {
                    int elapsed = unchecked(Environment.TickCount - startTick);
                    int remaining = CallTimeoutMs - elapsed;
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
                if (addedRef)
                    pending.Done.SafeWaitHandle.DangerousRelease();
                pending.Release();
            }
        }

        public void CallFunctionFireAndForget(string functionName, params object[] args)
        {
            IntPtr handle = GetLiveHandle();
            if (!IsReady || handle == IntPtr.Zero || string.IsNullOrEmpty(functionName))
                return;

            IntPtr namePtr = IntPtr.Zero;
            IntPtr argsPtr = IntPtr.Zero;
            try
            {
                string argsJson = SerializeArgsJson(args);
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
        }

        public void SetQuality(string quality)
        {
            if (string.IsNullOrEmpty(quality))
                return;

            _pendingQuality = quality;
            IntPtr handle = GetLiveHandle();
            if (handle == IntPtr.Zero)
                return;

            IntPtr qPtr = IntPtr.Zero;
            try
            {
                qPtr = AllocUtf8(quality.ToLowerInvariant());
                grim_engine_set_quality(handle, qPtr);
            }
            catch { }
            finally
            {
                FreeUtf8(qPtr);
            }
        }

        public void SetLowResourceMode(bool enabled)
        {
            _pendingLowResource = enabled;
            IntPtr handle = GetLiveHandle();
            if (handle == IntPtr.Zero)
                return;

            try
            {
                grim_engine_set_low_resource(handle, (byte)(enabled ? 1 : 0));
            }
            catch { }
        }

        public void Resize(int width, int height)
        {
            if (width <= 0 || height <= 0)
                return;

            IntPtr handle = GetLiveHandle();
            if (handle != IntPtr.Zero)
            {
                try
                {
                    grim_engine_resize(handle, (uint)width, (uint)height);
                }
                catch { }
            }
        }

        private IntPtr GetLiveHandle()
        {
            if (_disposed)
                return IntPtr.Zero;
            lock (_handleLock)
            {
                return _engineHandle;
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

        private static string ReadUtf8(IntPtr ptr)
        {
            if (ptr == IntPtr.Zero)
                return null;
            int len = 0;
            while (Marshal.ReadByte(ptr, len) != 0)
                len++;
            if (len == 0)
                return string.Empty;
            byte[] bytes = new byte[len];
            Marshal.Copy(ptr, bytes, 0, len);
            return Encoding.UTF8.GetString(bytes);
        }

        private static object[] BuildExternalCallArgs(JArray rawArgs)
        {
            if (rawArgs == null || rawArgs.Count == 0)
                return new object[0];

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
            if (_disposed)
                return;
            _disposed = true;
            _ready = false;

            try { _extCallQueue.CompleteAdding(); } catch { }
            try { _cts?.Cancel(); } catch { }

            IntPtr handle;
            lock (_handleLock)
            {
                handle = _engineHandle;
                _engineHandle = IntPtr.Zero;
            }

            if (handle != IntPtr.Zero)
            {
                try { grim_engine_shutdown(handle); }
                catch { }
            }

            try { _cts?.Dispose(); } catch { }
            try { _extCallQueue.Dispose(); } catch { }

            if (_embedHost != null)
            {
                try { _embedHost.SizeChanged -= EmbedHost_SizeChanged; } catch { }
                try { _embedHost.Dispose(); } catch { }
                _embedHost = null;
            }
        }
    }
}
