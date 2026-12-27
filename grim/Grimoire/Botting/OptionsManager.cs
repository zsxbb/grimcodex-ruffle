using Grimoire.Game;
using Grimoire.Networking;
using Grimoire.Networking.Handlers;
using Grimoire.Tools;
using Grimoire.UI;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Timers;

namespace Grimoire.Botting
{
    public static class OptionsManager
    {
        private static bool _isRunning;

        private static bool _disableAnimations;

        private static bool _hidePlayers;

        private static bool _infRange;

        private static bool _afk;

        private static bool _infMana;

        public static String LoginUsername
        {
            get;
            set;
        }

        public static String LoginPassword
        {
            get;
            set;
        }

        public static bool InfMana
        {
            get => _infMana;
            set
            {
                _infMana = value;
            }
        }

        public static bool IsRunning
        {
            get
            {
                return _isRunning;
            }
            private set
            {
                _isRunning = value;
                StateChanged?.Invoke(value);
            }
        }

        public static bool Buff
        {
            get;
            set;
        }

        private static readonly object _loopLock = new object();
        private static CancellationTokenSource _loopCts;
        private static readonly SemaphoreSlim _wakeSignal = new SemaphoreSlim(0, int.MaxValue);

        private static int _cutscenesDirty = 1;
        private static int _monstersDirty = 1;
        private static int _playersDirty = 1;

        private static bool _provokeMonsters;
        private static bool _respawnProvokeEnabled;
        private static bool _enemyMagnet;
        private static bool _lagKiller;
        private static volatile bool _skipCutscenes;

        public static bool ProvokeMonsters
        {
            get => _provokeMonsters;
            set
            {
                if (_provokeMonsters != value)
                {
                    _provokeMonsters = value;
                    WakeLoop();
                }
            }
        }

        public static bool RespawnProvokeEnabled
        {
            get => _respawnProvokeEnabled;
            set
            {
                if (_respawnProvokeEnabled != value)
                {
                    _respawnProvokeEnabled = value;
                    WakeLoop();
                }
            }
        }

        public static bool EnemyMagnet
        {
            get => _enemyMagnet;
            set
            {
                if (_enemyMagnet != value)
                {
                    _enemyMagnet = value;
                    if (value)
                        Volatile.Write(ref _monstersDirty, 1);
                    WakeLoop();
                }
            }
        }

        public static bool LagKiller
        {
            get => _lagKiller;
            set
            {
                if (_lagKiller != value)
                {
                    _lagKiller = value;
                    WakeLoop();
                }
            }
        }

        public static bool SkipCutscenes
        {
            get => _skipCutscenes;
            set
            {
                if (_skipCutscenes != value)
                {
                    _skipCutscenes = value;
                    if (!value) DisableSceneSkip();
                    if (value)
                        Volatile.Write(ref _cutscenesDirty, 1);
                    WakeLoop();
                }
            }
        }

        public static void WakeLoop()
        {
            try
            {
                if (_wakeSignal.CurrentCount == 0)
                    _wakeSignal.Release();
            }
            catch { }
        }

        public static void NotifyAreaChanged()
        {
            Volatile.Write(ref _cutscenesDirty, 1);
            Volatile.Write(ref _monstersDirty, 1);
            Volatile.Write(ref _playersDirty, 1);
            WakeLoop();
        }

        public static void NotifyCellChanged()
        {
            Volatile.Write(ref _monstersDirty, 1);
            Volatile.Write(ref _playersDirty, 1);
            WakeLoop();
        }

        public static void NotifyMonstersChanged()
        {
            Volatile.Write(ref _monstersDirty, 1);
            WakeLoop();
        }

        public static void NotifyPlayersChanged()
        {
            Volatile.Write(ref _playersDirty, 1);
            WakeLoop();
        }

        public static bool AFK
        {
            get => _afk;
            set
            {
                _afk = value;
            }
        }

        public static bool DisableAnimations
        {
            get => _disableAnimations;
            set
            {
                _disableAnimations = value;
                if (value)
                    Proxy.Instance.RegisterHandler(HandlerDisableAnimations);
                else
                    Proxy.Instance.UnregisterHandler(HandlerDisableAnimations);
            }
        }

        public static bool HidePlayers
        {
            get => _hidePlayers;
            set
            {
                bool changed = _hidePlayers != value;
                _hidePlayers = value;
                if (_hidePlayers && changed)
                {
                    DestroyPlayers();
                    Volatile.Write(ref _playersDirty, 0);
                }
                if (changed)
                    WakeLoop();
            }
        }

        public static bool InfiniteRange
        {
            get => _infRange;
            set
            {
                _infRange = value;
                if (_infRange)
                    SetInfiniteRange();
            }
        }

        public static int WalkSpeed
        {
            get;
            set;
        }

        public static int Timer
        {
            get;
            set;
        } = 1000;

        public static bool Packet
        {
            get;
            set;
        }

        private static readonly string[] empty = new string[0];

        public static event Action<bool> StateChanged;

        public static void SetInfiniteRange() => Flash.Call("SetInfiniteRange", empty);

        public static void SetProvokeMonsters() => Flash.Call("SetProvokeMonsters", empty);

        private static void SetEnemyMagnet() => Flash.Call("SetEnemyMagnet", empty);

        private static bool? _lastLagKillerState = null;
        public static void SetLagKiller(bool lagkiller)
        {
            if (_lastLagKillerState != lagkiller)
            {
                _lastLagKillerState = lagkiller;
                Flash.Call("SetLagKiller", lagkiller ? bool.TrueString : bool.FalseString);
            }
        }

        public static void DestroyPlayers() => Flash.Call("DestroyPlayers", empty);

        private const string SceneDriver = "grim_scene_skip_v1.swf";
        private static int _sceneActive;

        private static void DisableSceneSkip()
        {
            if (Interlocked.Exchange(ref _sceneActive, 0) == 0) return;
            try { Flash.SetGameObject("params.__grimSceneOn", "0"); }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex); }
        }

        // The old loader callback empties mcExtSWF without running the scene's exit frame.
        // Use the same local Inline Asset mechanism as the Codex interface driver instead.
        public static void SetSkipCutscenes()
        {
            if (!IsRunning || !SkipCutscenes) return;
            try
            {
                string owner = Flash.GetGameObject("params.__grimSceneOwner")?.Trim().Trim('"');
                if (owner != null && owner.Contains("_") && Volatile.Read(ref _sceneActive) != 0) return;
                string mods = System.IO.Path.Combine(System.Windows.Forms.Application.StartupPath, "Mods");
                string config = System.IO.Path.Combine(mods, "overrides.cfg");
                if (!System.IO.File.Exists(config) || !Array.Exists(System.IO.File.ReadAllLines(config),
                    line => line.Trim().Equals("enabled=1", StringComparison.OrdinalIgnoreCase))) return;
                string path = System.IO.Path.Combine(mods, SceneDriver);
                using (var resource = typeof(OptionsManager).Assembly.GetManifestResourceStream(SceneDriver))
                {
                    if (resource == null) return;
                    var bytes = new System.IO.BinaryReader(resource).ReadBytes((int)resource.Length);
                    if (!System.IO.File.Exists(path) || !System.Linq.Enumerable.SequenceEqual(bytes, System.IO.File.ReadAllBytes(path)))
                        System.IO.File.WriteAllBytes(path, bytes);
                }
                if (!SkipCutscenes || !IsRunning) return;
                Flash.SetGameObject("params.__grimSceneOn", "1");
                Volatile.Write(ref _sceneActive, 1);
                if (!SkipCutscenes || !IsRunning) { DisableSceneSkip(); return; }
                if (owner == null || !owner.Contains("_"))
                    Flash.CallGameFunction("ldrMC.loadFile", null, SceneDriver, "Inline Asset", false);
            }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex); }
        }

        public static void SetWalkSpeed() => Flash.Call("SetWalkSpeed", WalkSpeed.ToString());

        public static void Start()
        {
            CancellationTokenSource cts;
            lock (_loopLock)
            {
                if (_isRunning && _loopCts != null && !_loopCts.IsCancellationRequested)
                    return;

                if (_loopCts != null)
                {
                    try { _loopCts.Cancel(); } catch { }
                }

                _loopCts = new CancellationTokenSource();
                cts = _loopCts;
                _isRunning = true;
                Volatile.Write(ref _cutscenesDirty, 1);
                Volatile.Write(ref _monstersDirty, 1);
                Volatile.Write(ref _playersDirty, 1);
            }

            StateChanged?.Invoke(true);
            _ = Task.Run(() => ApplySettings(cts));
        }

        public static void Stop()
        {
            bool changed = false;
            lock (_loopLock)
            {
                if (_isRunning)
                {
                    _isRunning = false;
                    changed = true;
                }
                if (_loopCts != null)
                {
                    try { _loopCts.Cancel(); } catch { }
                    _loopCts = null;
                }
            }

            if (changed)
            {
                DisableSceneSkip();
                StateChanged?.Invoke(false);
            }
        }

        public static bool RespawnProvoke => IsRunning &&
            RespawnProvokeEnabled &&
            BotData.notBusy && Player.IsAlive;

        private static async Task ApplySettings(CancellationTokenSource cts)
        {
            CancellationToken ct = cts.Token;
            try
            {
                const int EnemyMagnetFallbackMs = 5000;
                int lastSceneTick = Environment.TickCount - 5000;
                int lastMagnetTick = 0;
                bool hasMagnetTick = false;
                BotData.BotState = BotData.State.Combat;
                while (!ct.IsCancellationRequested && IsRunning)
                {
                    bool needsProvokeLoop = ProvokeMonsters && !RespawnProvokeEnabled;
                    bool needLagSync = _lastLagKillerState != LagKiller;
                    bool needCutscenes = SkipCutscenes && (Volatile.Read(ref _cutscenesDirty) != 0 ||
                        unchecked((uint)(Environment.TickCount - lastSceneTick)) >= 5000);
                    bool needPlayers = HidePlayers && Volatile.Read(ref _playersDirty) != 0;
                    int nowTick = Environment.TickCount;
                    bool magnetFallbackDue = EnemyMagnet
                        && (!hasMagnetTick || unchecked((uint)(nowTick - lastMagnetTick)) >= EnemyMagnetFallbackMs);
                    bool needMagnet = EnemyMagnet && (Volatile.Read(ref _monstersDirty) != 0 || magnetFallbackDue);

                    if (!needsProvokeLoop && !needLagSync && !needCutscenes && !needPlayers && !needMagnet)
                    {
                        int waitMs = (EnemyMagnet || SkipCutscenes) ? EnemyMagnetFallbackMs : Timeout.Infinite;
                        await _wakeSignal.WaitAsync(waitMs, ct).ConfigureAwait(false);
                        continue;
                    }

                    if (!Player.IsLoggedIn)
                    {
                        await _wakeSignal.WaitAsync(1500, ct).ConfigureAwait(false);
                        continue;
                    }

                    // LagKiller can be applied directly without extra Player.IsAlive checks
                    if (needLagSync)
                        SetLagKiller(LagKiller);

                    if (needCutscenes)
                    {
                        Interlocked.Exchange(ref _cutscenesDirty, 0);
                        lastSceneTick = Environment.TickCount;
                        SetSkipCutscenes();
                    }

                    if (needPlayers && Interlocked.Exchange(ref _playersDirty, 0) != 0)
                        DestroyPlayers();

                    bool checkProvoke = needsProvokeLoop && BotData.notBusy;
                    if (checkProvoke || needMagnet)
                    {
                        bool isAlive = Player.IsAlive;
                        if (isAlive)
                        {
                            if (checkProvoke)
                                SetProvokeMonsters();

                            if (needMagnet)
                            {
                                Volatile.Write(ref _monstersDirty, 0);
                                lastMagnetTick = Environment.TickCount;
                                hasMagnetTick = true;
                                SetEnemyMagnet();
                            }
                        }
                    }

                    if (needsProvokeLoop)
                    {
                        int delay = Math.Max(100, Timer);
                        await _wakeSignal.WaitAsync(delay, ct).ConfigureAwait(false);
                    }
                    else if (EnemyMagnet)
                    {
                        await _wakeSignal.WaitAsync(EnemyMagnetFallbackMs, ct).ConfigureAwait(false);
                    }
                }
            }
            catch (OperationCanceledException) { }
            catch { }
            finally
            {
                bool notifyStopped = false;
                lock (_loopLock)
                {
                    if (ReferenceEquals(_loopCts, cts))
                    {
                        _loopCts = null;
                        if (_isRunning)
                        {
                            _isRunning = false;
                            notifyStopped = true;
                        }
                    }
                }
                if (notifyStopped)
                {
                    DisableSceneSkip();
                    StateChanged?.Invoke(false);
                }
                try { cts.Dispose(); } catch { }
            }
        }

        private static IJsonMessageHandler HandlerDisableAnimations
        {
            get;
        } = new HandlerAnimations();

        private static IXtMessageHandler HandlerHidePlayers
        {
            get;
        } = new HandlerPlayers();

        //public static IJsonMessageHandler HandlerRange
        //{
        //    get;
        //} = new HandlerSkills();

        private static IXtMessageHandler HandlerAFK1
        {
            get;
        } = new HandlerAFK();

        static OptionsManager()
        {
            HandlerDisableAnimations = new HandlerAnimations();
            HandlerHidePlayers = new HandlerPlayers();
            //HandlerRange = new HandlerSkills();
            HandlerAFK1 = new HandlerAFK();
            WalkSpeed = 8;
        }

    }
}