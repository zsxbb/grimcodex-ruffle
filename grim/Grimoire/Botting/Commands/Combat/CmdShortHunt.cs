using Grimoire.Botting.Commands.Map;
using Grimoire.Game;
using Grimoire.Tools;
using Grimoire.UI;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace Grimoire.Botting.Commands.Combat
{
    class CmdShortHunt : IBotCommand
    {
        public string Map { get; set; }
        public string Cell { get; set; }
        public string Pad { get; set; }
        public string Monster { get; set; }
        public string ItemName { get; set; }
        public ItemType ItemType { get; set; }
        public string Quantity { get; set; }
        public string KillPriority { get; set; } = "";
        public bool AntiCounter { get; set; } = false;
        public string QuestId { get; set; }
        public int DelayAfterKill { get; set; } = 50;
        public bool BlankFirst { get; set; }

        public async Task Execute(IBotEngine instance)
        {
            string _Items = instance.ResolveVars(ItemName);
            string _Qty = instance.ResolveVars(Quantity);
            string _Map = instance.ResolveVars(Map.ToLower());
            string mapBase = _Map.Split('-')[0];
            string[] _Cells = instance.ResolveVars(Cell).Split(',');
            string[] _pad = instance.ResolveVars(Pad).Split(',');
            if (_Cells.Length == 0)
                return;
            string firstPad = _pad.Length > 0 && !string.IsNullOrWhiteSpace(_pad[0]) ? _pad[0] : "Left";

            if (itemcollected(_Items, _Qty))
                return;

            CmdJoin join = new CmdJoin
            {
                Map = _Map,
                Cell = _Cells[0],
                Pad = firstPad
            };
            while (!Player.Map.Equals(mapBase, System.StringComparison.OrdinalIgnoreCase) && instance.IsRunning)
            {
                if (BlankFirst)
                {
                    string[] safeCell = ClientConfig.GetValue(ClientConfig.C_SAFE_CELL).Split(',');
                    Player.MoveToCell(safeCell[0], safeCell.Length > 1 ? safeCell[1] : "Left");
                    await instance.WaitUntil(() => Player.CurrentState != Player.State.InCombat, timeout: 12, interval: 250);
                    await Task.Delay(500);
                }
                await join.Execute(instance);
            }
            CmdKillFor killFor = new CmdKillFor
            {
                Monster = Monster,
                ItemName = _Items,
                ItemType = ItemType,
                Quantity = _Qty,
                QuestId = QuestId,
                DelayAfterKill = DelayAfterKill,
                KillPriority = KillPriority,
                AntiCounter = AntiCounter
            };

            CancellationTokenSource cts = new CancellationTokenSource();
            bool running = true;
            var monitorTask = Task.Run(async () =>
            {
                int i = 0;
                string initPad = (i < _pad.Length && !string.IsNullOrWhiteSpace(_pad[i])) ? _pad[i] : "Left";
                Player.MoveToCell(_Cells[i], initPad);
                while (running && instance.IsRunning && !cts.Token.IsCancellationRequested)
                {
                    if (!Player.Map.Equals(mapBase, System.StringComparison.OrdinalIgnoreCase))
                    {
                        LogForm.Instance.devDebug($"Map change detected, Lock cell stopped");
                        return;
                    }

                    if (World.IsMonsterAvailable(Monster))
                    {
                        await instance.WaitUntil(
                            () => cts.Token.IsCancellationRequested || !World.IsMonsterAvailable(Monster),
                            prerequisite: () => running && instance.IsRunning && Player.IsLoggedIn && !cts.Token.IsCancellationRequested,
                            timeout: 50,
                            interval: 150);
                        continue;
                    }

                    if (!string.Equals(Player.Cell, _Cells[i], System.StringComparison.OrdinalIgnoreCase))
                    {
                        string pad = (i < _pad.Length && !string.IsNullOrWhiteSpace(_pad[i])) ? _pad[i] : "Left";
                        Player.MoveToCell(_Cells[i], pad);
                    }

                    // Brief wait for client-side monster load before rotating to next cell.
                    await instance.WaitUntil(
                        () => cts.Token.IsCancellationRequested || World.IsMonsterAvailable(Monster),
                        prerequisite: () => running && instance.IsRunning && Player.IsLoggedIn && !cts.Token.IsCancellationRequested,
                        timeout: 7,
                        interval: 120);
                    if (++i >= _Cells.Length)
                        i = 0;
                }
            });
            var watcherTask = Task.Run(async () =>
            {
                while (running && !cts.Token.IsCancellationRequested && instance.IsRunning && Player.IsLoggedIn)
                {
                    if (itemcollected(_Items, _Qty))
                    {
                        cts.Cancel();
                        return;
                    }
                    try
                    {
                        await Task.Delay(250, cts.Token);
                    }
                    catch (OperationCanceledException)
                    {
                        return;
                    }
                }
            });
            try
            {
                await killFor.Execute(instance, cts.Token);
            }
            finally
            {
                running = false;
                cts.Cancel();
                try { await Task.WhenAll(monitorTask, watcherTask); } catch { }
                cts.Dispose();
            }
        }

        private bool itemcollected(string item, string qty)
        {
            if (ItemType == ItemType.Items)
                return Player.Inventory.ContainsItem(item, qty);
            else
                return Player.TempInventory.ContainsItem(item, qty);
        }

        public override string ToString()
        {
			string shortmap = Shorten(Map,5);
            if (int.TryParse(QuestId, out _))
            {
                return $"Quest [{QuestId}]: {shortmap}, [{Monster}]";
            }
            string itemType = ItemType == ItemType.Items ? "Items" : "Temps";
            return $"Hunt {itemType}: {shortmap}, {Quantity}x {ItemName}";
        }
		
		private string Shorten(string text, int max)
		{
			if (string.IsNullOrEmpty(text))
				return text;
		
			return text.Length > max
				? text.Substring(0, max) + "..."
				: text;
		}
    }
}
