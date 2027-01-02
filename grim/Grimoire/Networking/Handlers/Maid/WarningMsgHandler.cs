using Grimoire.Game;
using Grimoire.Networking;
using MaidRemake.LockedMapHandle;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace Grimoire.Networking.Handlers.Maid
{
    public class WarningMsgHandler : IXtMessageHandler
    {
        private int _joiningMap;

        public string[] HandledCommands { get; } = { "warning" };
        public string targetUsername => UI.Maid.MaidRemake.Instance.cmbGotoUsername.Text.ToLower();
        public bool isLockedMapHandlerEnabled => UI.Maid.MaidRemake.Instance.cbHandleLockedMap.Checked;

        public void Handle(XtMessage message)
        {
            /*
               %xt%warning%-1%Cannot goto to player in a Locked zone.%
                0 =
                1 = xt
                2 = warning
                3 = -1
                4 = Cannot goto to player in a Locked zone.
             */

            string warnMsg = message?.Arguments != null && message.Arguments.Length > 4
                ? message.Arguments[4] ?? string.Empty
                : string.Empty;

            bool isLockedZone = warnMsg.IndexOf("locked zone", StringComparison.OrdinalIgnoreCase) >= 0;

            if (isLockedZone)
            {
                UI.LogForm.Instance.AppendDebug($"[Maid] {warnMsg}", doAnyway: true);
            }

            if (isLockedMapHandlerEnabled && isLockedZone && Player.IsLoggedIn)
            {
                JoinAltMap();
            }
            else if (Player.IsLoggedIn && Player.Map != "whitemap")
            {
                if (isLockedZone && Player.IsLoggedIn)
                {
                    GotoSafeMap();
                }
                else if (warnMsg.IndexOf("destination room is full", StringComparison.OrdinalIgnoreCase) >= 0 && Player.IsLoggedIn)
                {
                    GotoSafeMap();
                }
                else if (!string.IsNullOrEmpty(targetUsername) &&
                         warnMsg.IndexOf($"Player '{targetUsername}' could not be found.", StringComparison.OrdinalIgnoreCase) >= 0 &&
                         Player.IsLoggedIn)
                {
                    GotoSafeMap();
                }
            }
        }

        public void JoinAltMap() =>
            _ = Grimoire.UI.UiTasks.Observe(JoinAltMapAsync(), nameof(JoinAltMap));

        private async System.Threading.Tasks.Task JoinAltMapAsync()
        {
            if (Interlocked.CompareExchange(ref _joiningMap, 1, 0) != 0)
                return;

            try
            {
                await Task.Delay(new Random().Next(750, 1300));
                if (!Player.IsLoggedIn)
                    return;

                for (int i = 0; i < 20 && World.IsMapLoading && Player.IsLoggedIn; i++)
                    await Task.Delay(250);

                if (!Player.IsLoggedIn)
                    return;

                string next = AlternativeMap.GetNext();
                if (string.IsNullOrWhiteSpace(next))
                {
                    UI.LogForm.Instance.AppendDebug("[Maid] Locked Zone Handler: alternative map list is empty.", doAnyway: true);
                    return;
                }

                string[] mapInfo = next.Split(';');
                string map = mapInfo[0];
                string cell = mapInfo.Length > 1 && !string.IsNullOrWhiteSpace(mapInfo[1]) ? mapInfo[1] : "Enter";
                string pad = mapInfo.Length > 2 && !string.IsNullOrWhiteSpace(mapInfo[2]) ? mapInfo[2] : "Spawn";

                UI.Maid.MaidRemake.Instance.PauseBattle();
                await Player.StopBattleForTravel();

                UI.LogForm.Instance.AppendDebug($"[Maid] Locked Zone Handler -> joining {map} ({cell}, {pad})", doAnyway: true);
                Player.JoinMap(map, cell, pad);
            }
            catch (Exception ex)
            {
                try { UI.LogForm.Instance.AppendDebug($"[Maid] JoinAltMap error: {ex.Message}", doAnyway: true); } catch { }
            }
            finally
            {
                Interlocked.Exchange(ref _joiningMap, 0);
            }
        }

        public void GotoSafeMap() =>
            _ = Grimoire.UI.UiTasks.Observe(GotoSafeMapAsync(), nameof(GotoSafeMap));

        private async System.Threading.Tasks.Task GotoSafeMapAsync()
        {
            if (Interlocked.CompareExchange(ref _joiningMap, 1, 0) != 0)
                return;

            try
            {
                await Task.Delay(new Random().Next(750, 1300));
                if (!Player.IsLoggedIn)
                    return;
                UI.Maid.MaidRemake.Instance.PauseBattle();
                await Player.StopBattleForTravel();
                Player.JoinMap($"whitemap-{new Random().Next(9999, 99999)}", "Enter", "Spawn");
            }
            catch { }
            finally
            {
                Interlocked.Exchange(ref _joiningMap, 0);
            }
        }
    }
}
