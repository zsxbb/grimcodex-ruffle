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

        public static bool ProvokeMonsters
        {
            get;
            set;
        }

        public static bool RespawnProvokeEnabled
        {
            get;
            set;
        }

        public static bool EnemyMagnet
        {
            get;
            set;
        }

        public static bool LagKiller
        {
            get;
            set;
        }

        public static bool SkipCutscenes
        {
            get;
            set;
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
                _hidePlayers = value;
                if (_hidePlayers)
                    DestroyPlayers();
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

        public static void SetSkipCutscenes() => Flash.Call("SetSkipCutscenes", empty);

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
                StateChanged?.Invoke(false);
        }

        public static bool RespawnProvoke => IsRunning &&
            RespawnProvokeEnabled &&
            BotData.notBusy && Player.IsAlive;

        private static async Task ApplySettings(CancellationTokenSource cts)
        {
            CancellationToken ct = cts.Token;
            try
            {
                int timer = 0;
                BotData.BotState = BotData.State.Combat;
                while (!ct.IsCancellationRequested && IsRunning)
                {
                    bool needsLoopWork = (ProvokeMonsters && !RespawnProvokeEnabled)
                        || EnemyMagnet
                        || SkipCutscenes
                        || HidePlayers
                        || LagKiller
                        || (_lastLagKillerState.HasValue && _lastLagKillerState.Value != LagKiller);

                    if (!needsLoopWork)
                    {
                        timer = 0;
                        await Task.Delay(1000, ct).ConfigureAwait(false);
                        continue;
                    }

                    if (!Player.IsLoggedIn)
                    {
                        await Task.Delay(1000, ct).ConfigureAwait(false);
                        continue;
                    }

                    bool flagprovoke = ProvokeMonsters && BotData.notBusy && Player.IsAlive
                                       && !RespawnProvokeEnabled;
                    if (flagprovoke)
                        SetProvokeMonsters();

                    int delay = Math.Max(100, Timer);
                    await Task.Delay(delay, ct).ConfigureAwait(false);
                    timer += delay;
                    if (ct.IsCancellationRequested || !IsRunning || timer < 2000)
                        continue;
                    timer = 0;
                    if (EnemyMagnet && Player.IsAlive)
                        SetEnemyMagnet();
                    if (SkipCutscenes)
                        SetSkipCutscenes();
                    if (HidePlayers)
                        DestroyPlayers();
                    SetLagKiller(LagKiller);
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
                    StateChanged?.Invoke(false);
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