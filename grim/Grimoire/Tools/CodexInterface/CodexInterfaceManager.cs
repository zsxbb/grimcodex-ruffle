using System;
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

        private static int _csRev = 1;
        private static int _lastSeenAsRev = -1;

        public static void Start()
        {
            lock (LockObj)
            {
                if (_loopTask != null && !_loopTask.IsCompleted)
                    return;
                _cts?.Cancel();
                _cts?.Dispose();
                _cts = new CancellationTokenSource();
                var ct = _cts.Token;
                _loopTask = Task.Run(() => WorkerLoop(ct), ct);
            }
        }

        public static void Stop()
        {
            lock (LockObj)
            {
                try { _cts?.Cancel(); } catch { }
                try { _cts?.Dispose(); } catch { }
                _cts = null;
                _loopTask = null;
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
                    if (Flash.Bridge == null || !Player.IsLoggedIn)
                    {
                        lastBeat = string.Empty;
                        staleBeatTicks = 0;
                        connected = false;
                        await Task.Delay(1500, ct);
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
                                PushSavedPreference();
                                break;
                            }
                        }
                    }
                    else
                    {
                        PullPreferenceFromGame();
                        if (!initialPushed)
                        {
                            PushSavedPreference();
                            initialPushed = true;
                        }
                    }
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch { }

                // Back off to 2.5s when healthy to minimize Rust engine FFI wakeups during gameplay
                int sleepMs = connected ? 2500 : 900;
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

