using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Grimoire.Game;

namespace Grimoire.Tools.CodexInterface
{
    public static class CodexInterfaceManager
    {
        private const string StorePrefix = "params.";
        private static readonly object LockObj = new object();
        private static CancellationTokenSource _cts;
        private static Task _loopTask;
        private static Task _voiceLoopTask;

        private static int _csRev = 1;
        private static int _lastSeenAsRev = -1;

        private static volatile bool _driverConnected = false;
        private static volatile bool _inGame = false;
        private static volatile bool _voiceUiOpen = false;
        private static readonly object VoicePushLock = new object();
        private static readonly object VoiceCmdLock = new object();
        private static int _lastVoiceCmdSeq = 0;
        private static string _lastVoiceLivePayload = string.Empty;
        private static int _voiceRev = 0;

        private static int _earlyInjectStarted = 0;

        public static void Start()
        {
            lock (LockObj)
            {
                if (_loopTask != null && !_loopTask.IsCompleted)
                    return;
                Interlocked.Exchange(ref _earlyInjectStarted, 0);
                if (_cts != null) Stop();
                _cts = new CancellationTokenSource();
                var ct = _cts.Token;
                _loopTask = Task.Run(() => WorkerLoop(ct), ct);
                _voiceLoopTask = Task.Run(() => VoiceSyncLoop(ct), ct);
                VoiceChatManager.Instance.VoiceStateChanged -= OnVoiceStateChanged;
                VoiceChatManager.Instance.VoiceStateChanged += OnVoiceStateChanged;
            }
        }

        /// <summary>
        /// Fired the exact moment grimoire.swf reaches 100% so we suppress default Generic2.swf
        /// and inject the driver immediately (0-frame transition to random map + character).
        /// </summary>
        public static void NotifyGameSwfLoaded()
        {
            if (Interlocked.Exchange(ref _earlyInjectStarted, 1) != 0)
                return;

            Task.Run(async () =>
            {
                try
                {
                    CodexInterfacePayload.EnsureDriverSwfAndOverride();
                    // Poll rapidly (every 40ms, up to 2s) for Game.OnComplete -> mcLogin to appear
                    for (int i = 0; i < 50; i++)
                    {
                        if (Flash.Bridge == null || !Flash.Bridge.IsReady)
                            return;
                        if (Player.IsLoggedIn)
                            return;
                        if (IsLoginScreenVisible())
                        {
                            // Hide default mcTitle synchronously before Generic2.swf finishes loading
                            Flash.SetGameObject("mcLogin.mcTitle.alpha", 0);
                            if (!IsDriverReady())
                            {
                                PushSavedPreference();
                                Flash.CallGameFunction(
                                    "ldrMC.loadFile",
                                    null,
                                    CodexInterfacePayload.DriverSwfKey,
                                    "Inline Asset",
                                    false);
                            }
                            return;
                        }
                        await Task.Delay(40);
                    }
                }
                catch { }
            });
        }

        private static void OnVoiceStateChanged()
        {
            PushVoiceLiveState(force: false, includeMics: false);
        }

        public static void Stop()
        {
            lock (LockObj)
            {
                var source = _cts;
                if (source != null)
                {
                    VoiceChatManager.Instance.VoiceStateChanged -= OnVoiceStateChanged;
                    try { source.Cancel(); } catch (AggregateException ex) { System.Diagnostics.Debug.WriteLine(ex); }
                    _ = Task.WhenAll(_loopTask ?? Task.CompletedTask, _voiceLoopTask ?? Task.CompletedTask)
                        .ContinueWith(t => source.Dispose(), TaskScheduler.Default);
                }
                _cts = null;
                _loopTask = null;
                _voiceLoopTask = null;
                _driverConnected = false;
                _inGame = false;
                _voiceUiOpen = false;
                _lastVoiceCmdSeq = 0;
                _lastVoiceLivePayload = string.Empty;
                Interlocked.Exchange(ref _earlyInjectStarted, 0);
            }
        }

        public static string HandleVoiceCall(object[] args)
        {
            try
            {
                string raw = (args != null && args.Length > 0 ? args[0]?.ToString() : null) ?? string.Empty;
                string fallbackVal = (args != null && args.Length > 1 ? args[1]?.ToString() : null) ?? string.Empty;
                return ProcessRawVoiceCommand(raw, fallbackVal);
            }
            catch
            {
                return string.Empty;
            }
        }

        private static string ProcessRawVoiceCommand(string raw, string fallbackVal)
        {
            if (string.IsNullOrEmpty(raw))
                return string.Empty;

            int seq = 0;
            string action = raw;
            string val = fallbackVal ?? string.Empty;

            int firstPipe = raw.IndexOf('|');
            if (firstPipe >= 0)
            {
                string part0 = raw.Substring(0, firstPipe);
                string rest = raw.Substring(firstPipe + 1);
                int secondPipe = rest.IndexOf('|');
                if (secondPipe >= 0 && int.TryParse(part0, out int parsedSeq))
                {
                    seq = parsedSeq;
                    action = rest.Substring(0, secondPipe);
                    val = rest.Substring(secondPipe + 1);
                }
                else
                {
                    action = part0;
                    val = rest;
                }
            }

            return ExecuteVoiceCommand(action, val, seq);
        }

        private static string ExecuteVoiceCommand(string action, string val, int seq)
        {
            var mgr = VoiceChatManager.Instance;
            lock (VoiceCmdLock)
            {
                if (seq > 0)
                {
                    if (seq <= _lastVoiceCmdSeq)
                    {
                        return string.Empty;
                    }
                    _lastVoiceCmdSeq = seq;
                }

                switch (action)
                {
                    case "uiOpen":
                        _voiceUiOpen = val == "1" || val.Equals("true", StringComparison.OrdinalIgnoreCase);
                        PushVoiceLiveState(force: true, includeMics: _voiceUiOpen);
                        return BuildVoiceStatePayload(includeMics: true, includeLevel: true);

                    case "getState":
                        PushVoiceLiveState(force: true, includeMics: true);
                        return BuildVoiceStatePayload(includeMics: true, includeLevel: true);

                    case "setEnabled":
                        bool en = val == "1" || val.Equals("true", StringComparison.OrdinalIgnoreCase);
                        mgr.voiceEnabled = en;
                        Task.Run(() =>
                        {
                            try
                            {
                                mgr.ApplyRequestedState();
                            }
                            catch { }
                            PushVoiceLiveState(force: true, includeMics: true);
                        });
                        PushVoiceLiveState(force: true, includeMics: true);
                        return BuildVoiceStatePayload(includeMics: true, includeLevel: true);

                    case "setMuted":
                        mgr.SetMuted(val == "1" || val.Equals("true", StringComparison.OrdinalIgnoreCase));
                        PushVoiceLiveState(force: true, includeMics: false);
                        return BuildVoiceStatePayload(includeMics: false, includeLevel: true);

                    case "setDeafened":
                        mgr.SetDeafened(val == "1" || val.Equals("true", StringComparison.OrdinalIgnoreCase));
                        PushVoiceLiveState(force: true, includeMics: false);
                        return BuildVoiceStatePayload(includeMics: false, includeLevel: true);

                    case "setLoopback":
                        bool lpb = val == "1" || val.Equals("true", StringComparison.OrdinalIgnoreCase);
                        mgr.SetLoopback(lpb);
                        PushVoiceLiveState(force: true, includeMics: false);
                        return BuildVoiceStatePayload(includeMics: false, includeLevel: true);

                    case "setNoiseSuppress":
                        bool ns = val == "1" || val.Equals("true", StringComparison.OrdinalIgnoreCase);
                        mgr.SetNoiseSuppression(ns);
                        PushVoiceLiveState(force: true, includeMics: false);
                        return BuildVoiceStatePayload(includeMics: false, includeLevel: true);

                    case "setMic":
                        if (int.TryParse(val, out int micIdx) && micIdx >= 0)
                        {
                            Task.Run(() =>
                            {
                                try { mgr.ChangeMicrophone(micIdx); } catch { }
                                PushVoiceLiveState(force: true, includeMics: true);
                            });
                        }
                        PushVoiceLiveState(force: true, includeMics: true);
                        return BuildVoiceStatePayload(includeMics: true, includeLevel: true);

                    case "setBoost":
                        if (int.TryParse(val, out int bstPct))
                        {
                            mgr.SetVoiceBoost(Math.Max(0, Math.Min(300, bstPct)) / 100f);
                        }
                        PushVoiceLiveState(force: false, includeMics: false);
                        return BuildVoiceStatePayload(includeMics: false, includeLevel: true);

                    case "setVolume":
                        if (int.TryParse(val, out int volPct))
                        {
                            mgr.SetVoiceVolume(Math.Max(0, Math.Min(300, volPct)) / 100f);
                        }
                        PushVoiceLiveState(force: false, includeMics: false);
                        return BuildVoiceStatePayload(includeMics: false, includeLevel: true);

                    default:
                        return BuildVoiceStatePayload(includeMics: _voiceUiOpen, includeLevel: _voiceUiOpen);
                }
            }
        }

        private static void PollVoiceCommandsFromGame()
        {
            if (!_driverConnected || Flash.Bridge == null || !Flash.Bridge.IsReady)
                return;

            try
            {
                string revStr = (Flash.GetGameObject(StorePrefix + "__grimCodexVoiceCmdRev") ?? string.Empty).Trim().Trim('"');
                if (!int.TryParse(revStr, out int cmdRev) || cmdRev <= 0)
                    return;

                int seen;
                lock (VoiceCmdLock)
                {
                    // Driver reloaded with a fresh sequence starting back at 1
                    if (cmdRev < _lastVoiceCmdSeq)
                    {
                        _lastVoiceCmdSeq = 0;
                    }
                    seen = _lastVoiceCmdSeq;
                }

                if (cmdRev <= seen)
                    return;

                string rawQ = Flash.GetGameObject(StorePrefix + "__grimCodexVoiceCmdQ") ?? string.Empty;
                if (rawQ.Length >= 2 && rawQ[0] == '"' && rawQ[rawQ.Length - 1] == '"')
                {
                    try { rawQ = Newtonsoft.Json.JsonConvert.DeserializeObject<string>(rawQ) ?? string.Empty; }
                    catch { rawQ = rawQ.Trim('"'); }
                }
                if (string.IsNullOrEmpty(rawQ))
                    return;

                string[] lines = rawQ.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                for (int i = 0; i < lines.Length; i++)
                {
                    ProcessRawVoiceCommand(lines[i], string.Empty);
                }
            }
            catch { }
        }

        private static string BuildVoiceStatePayload(bool includeMics, bool includeLevel)
        {
            var mgr = VoiceChatManager.Instance;
            bool running = mgr.isRunning;
            bool enabled = mgr.voiceEnabled;
            bool muted = mgr.isMuted;
            bool deafened = mgr.isDeafened;
            bool loopback = mgr.isLoopback;
            bool noiseSup = mgr.noiseSuppression;
            int boostPct = Math.Max(0, Math.Min(300, (int)Math.Round(mgr.voiceBoost * 100f)));
            int volPct = Math.Max(0, Math.Min(300, (int)Math.Round(mgr.voiceVolume * 100f)));
            int micIdx = Math.Max(0, mgr.selectedMicIndex);
            int micLvl = (includeLevel && running && enabled && !muted)
                ? Math.Max(0, Math.Min(100, (int)Math.Round(mgr.micLevel * 100f)))
                : 0;
            bool selfSpeaking = running && enabled && mgr.IsSelfSpeaking;

            string status = (mgr.connectionStatus ?? "Disconnected").Replace("\r", "").Replace("\n", " ");
            string cell = (mgr.CurrentCell ?? string.Empty).Replace("\r", "").Replace("\n", " ");

            List<string> peers = running && enabled ? mgr.GetActivePeerNames() : new List<string>();
            peers.Sort(StringComparer.OrdinalIgnoreCase);

            var speakingPeers = new List<string>();
            var mutedPeers = new List<string>();
            var deafPeers = new List<string>();
            if (running && enabled)
            {
                for (int i = 0; i < peers.Count; i++)
                {
                    if (mgr.IsPeerDeafened(peers[i]))
                    {
                        deafPeers.Add(peers[i]);
                    }
                    else if (mgr.IsPeerMuted(peers[i]))
                    {
                        mutedPeers.Add(peers[i]);
                    }
                    else if (mgr.IsPeerSpeaking(peers[i]))
                    {
                        speakingPeers.Add(peers[i]);
                    }
                }
            }

            var sb = new StringBuilder(256);
            sb.Append("en=").Append(enabled ? '1' : '0').Append('\n');
            sb.Append("run=").Append(running ? '1' : '0').Append('\n');
            sb.Append("mut=").Append(muted ? '1' : '0').Append('\n');
            sb.Append("def=").Append(deafened ? '1' : '0').Append('\n');
            sb.Append("lpb=").Append(loopback ? '1' : '0').Append('\n');
            sb.Append("ns=").Append(noiseSup ? '1' : '0').Append('\n');
            sb.Append("bst=").Append(boostPct).Append('\n');
            sb.Append("vol=").Append(volPct).Append('\n');
            sb.Append("mic=").Append(micIdx).Append('\n');
            sb.Append("lvl=").Append(micLvl).Append('\n');
            sb.Append("self=").Append(selfSpeaking ? '1' : '0').Append('\n');
            sb.Append("st=").Append(status).Append('\n');
            sb.Append("cell=").Append(cell).Append('\n');
            sb.Append("peers=").Append(string.Join(",", peers)).Append('\n');
            sb.Append("speak=").Append(string.Join(",", speakingPeers)).Append('\n');
            sb.Append("muted=").Append(string.Join(",", mutedPeers)).Append('\n');
            sb.Append("deaf=").Append(string.Join(",", deafPeers));

            if (includeMics)
            {
                var mics = VoiceChatManager.GetMicrophoneDevices();
                for (int i = 0; i < mics.Count; i++)
                {
                    mics[i] = (mics[i] ?? $"Microphone {i}").Replace("\t", " ").Replace("\r", "").Replace("\n", " ");
                }
                sb.Append('\n').Append("mics=").Append(string.Join("\t", mics));
            }

            return sb.ToString();
        }

        private static void PushVoiceLiveState(bool force, bool includeMics = false)
        {
            if (!_driverConnected || Flash.Bridge == null || !Flash.Bridge.IsReady)
                return;

            string payloadToPush = null;
            int revToPush = 0;

            lock (VoicePushLock)
            {
                try
                {
                    string payload = BuildVoiceStatePayload(includeMics: includeMics, includeLevel: _voiceUiOpen);
                    if (!force && payload == _lastVoiceLivePayload)
                        return;

                    _lastVoiceLivePayload = payload;
                    _voiceRev++;
                    payloadToPush = payload;
                    revToPush = _voiceRev;
                }
                catch { return; }
            }

            try
            {
                Flash.SetGameObject(StorePrefix + "__grimCodexVoiceLive", payloadToPush);
                Flash.SetGameObject(StorePrefix + "__grimCodexVoiceRev", revToPush);
            }
            catch { }
        }

        private static async Task VoiceSyncLoop(CancellationToken ct)
        {
            try { await Task.Delay(2000, ct); } catch { return; }

            bool lastWsConn = false;
            bool lastSentMuted = false;
            bool lastSentDeaf = false;

            while (!ct.IsCancellationRequested)
            {
                try
                {
                    // Poll guaranteed _store command queue so AS3 clicks never drop even if ExternalInterface misses
                    if (_driverConnected && _inGame)
                    {
                        PollVoiceCommandsFromGame();
                    }

                    var mgr = VoiceChatManager.Instance;
                    bool wsConn = mgr.isRunning && mgr.voiceEnabled && mgr.isWsConnected;
                    if (wsConn)
                    {
                        if (!lastWsConn || mgr.isMuted != lastSentMuted || mgr.isDeafened != lastSentDeaf || mgr.HasPendingStatusSync)
                        {
                            lastWsConn = true;
                            lastSentMuted = mgr.isMuted;
                            lastSentDeaf = mgr.isDeafened;
                            mgr.BroadcastVoiceStatusPacket();
                        }
                    }
                    else
                    {
                        lastWsConn = false;
                    }

                    bool active = _driverConnected && _inGame && (mgr.isRunning || _voiceUiOpen);
                    if (active)
                    {
                        PushVoiceLiveState(force: false);
                        await Task.Delay(120, ct);
                    }
                    else
                    {
                        // Flush once when voice stops so overhead icons clear immediately
                        if (_driverConnected && _inGame && !string.IsNullOrEmpty(_lastVoiceLivePayload))
                        {
                            PushVoiceLiveState(force: false);
                        }
                        await Task.Delay((_driverConnected && _inGame) ? 1200 : 2000, ct);
                    }
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch
                {
                    try { await Task.Delay(1000, ct); } catch { break; }
                }
            }
        }

        private static async Task WorkerLoop(CancellationToken ct)
        {
            string lastBeat = string.Empty;
            int staleBeatTicks = 0;
            bool initialPushed = false;
            bool connected = false;

            // Give the engine/login a brief head start
            try { await Task.Delay(1500, ct); } catch { return; }

            while (!ct.IsCancellationRequested)
            {
                try
                {
                    // Wait until Game.swf finishes downloading (zero FFI calls while loading to avoid startup contention)
                    if (Flash.Bridge == null || !Flash.Bridge.IsReady || Flash.LastSwfLoadProgress < 100)
                    {
                        lastBeat = string.Empty;
                        staleBeatTicks = 0;
                        connected = false;
                        _driverConnected = false;
                        _inGame = false;
                        _voiceUiOpen = false;
                        lock (VoiceCmdLock) { _lastVoiceCmdSeq = 0; }
                        await Task.Delay(500, ct);
                        continue;
                    }

                    // Ensure Game.swf OnComplete has finished and either mcLogin or in-game world is active
                    bool loggedIn = Player.IsLoggedIn;
                    _inGame = loggedIn;
                    bool sceneReady = loggedIn || IsLoginScreenVisible();
                    if (!sceneReady)
                    {
                        await Task.Delay(400, ct);
                        continue;
                    }

                    // When already connected, a single ReadDriverBeat() verifies liveness without extra FFI calls.
                    bool ready = connected ? true : IsDriverReady();
                    if (ready)
                    {
                        string beat = ReadDriverBeat();
                        if (string.IsNullOrEmpty(beat) || beat == lastBeat)
                        {
                            staleBeatTicks++;
                            if (staleBeatTicks >= 3)
                            {
                                ready = false;
                                connected = false;
                                initialPushed = false;
                                staleBeatTicks = 0;
                            }
                        }
                        else
                        {
                            lastBeat = beat;
                            staleBeatTicks = 0;
                            connected = true;
                        }
                    }

                    if (!ready)
                    {
                        initialPushed = false;
                        connected = false;
                        CodexInterfacePayload.EnsureDriverSwfAndOverride();
                        PushSavedPreference();
                        initialPushed = true;
                        Flash.CallGameFunction(
                            "ldrMC.loadFile",
                            null,
                            CodexInterfacePayload.DriverSwfKey,
                            "Inline Asset",
                            false);

                        for (int w = 0; w < 6 && !ct.IsCancellationRequested; w++)
                        {
                            await Task.Delay(400, ct);
                            if (IsDriverReady())
                            {
                                lastBeat = ReadDriverBeat();
                                staleBeatTicks = 0;
                                connected = true;
                                _driverConnected = true;
                                lock (VoiceCmdLock) { _lastVoiceCmdSeq = 0; }
                                PushSavedPreference();
                                PushVoiceLiveState(force: true, includeMics: true);
                                break;
                            }
                        }
                    }
                    else
                    {
                        _driverConnected = true;
                        PullPreferenceFromGame();
                        if (!initialPushed)
                        {
                            PushSavedPreference();
                            PushVoiceLiveState(force: true, includeMics: true);
                            initialPushed = true;
                        }
                    }
                    _driverConnected = connected;
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch { }

                // Back off to 10s when healthy to minimize Rust engine FFI wakeups during gameplay
                int sleepMs = connected ? 10000 : 1200;
                try { await Task.Delay(sleepMs, ct); } catch { break; }
            }
        }

        private static void PushSavedPreference()
        {
            try
            {
                bool saved = ClientConfig.PreviewOnAvatar;
                _csRev++;
                Flash.SetGameObject(StorePrefix + "__grimCodexUiPrevEnabled", saved ? "1" : "0");
                Flash.SetGameObject(StorePrefix + "__grimCodexUiCsRev", _csRev);
            }
            catch { }
        }

        private static void PullPreferenceFromGame()
        {
            try
            {
                string revStr = (Flash.GetGameObject(StorePrefix + "__grimCodexUiAsRev") ?? string.Empty).Trim().Trim('"');
                if (!int.TryParse(revStr, out int asRev) || asRev <= 0 || asRev == _lastSeenAsRev)
                    return;

                string enabledRaw = (Flash.GetGameObject(StorePrefix + "__grimCodexUiPrevEnabled") ?? string.Empty).Trim().Trim('"');
                bool enabled = enabledRaw == "1" || enabledRaw.Equals("true", StringComparison.OrdinalIgnoreCase);

                _lastSeenAsRev = asRev;
                if (ClientConfig.PreviewOnAvatar != enabled)
                {
                    ClientConfig.PreviewOnAvatar = enabled;
                }
            }
            catch { }
        }

        private static string ReadDriverBeat()
        {
            try
            {
                string raw = (Flash.GetGameObject(StorePrefix + "__grimCodexUiBeat") ?? string.Empty).Trim().Trim('"');
                return raw.Equals("null", StringComparison.OrdinalIgnoreCase) ? string.Empty : raw;
            }
            catch { return string.Empty; }
        }

        private static bool IsLoginScreenVisible()
        {
            try
            {
                string raw = (Flash.GetGameObject("mcLogin.visible") ?? string.Empty).Trim().Trim('"');
                return raw.Equals("true", StringComparison.OrdinalIgnoreCase);
            }
            catch { return false; }
        }

        private static bool IsDriverReady()
        {
            try
            {
                string raw = (Flash.GetGameObject(StorePrefix + "__grimCodexUiReady") ?? string.Empty).Trim().Trim('"');
                return raw.Equals("true", StringComparison.OrdinalIgnoreCase) || raw == "1";
            }
            catch { return false; }
        }
    }
}

