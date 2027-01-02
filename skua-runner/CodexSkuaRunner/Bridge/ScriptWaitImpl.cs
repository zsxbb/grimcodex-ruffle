using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Skua.Core.Interfaces;
using Skua.Core.Models;
using Skua.Core.Models.Items;
using Skua.Core.Models.Quests;

namespace CodexSkuaRunner.Bridge
{
	public sealed class ScriptWaitImpl(ScriptInterfaceImpl bot) : IScriptWait
	{
		public int WAIT_SLEEP { get; set; } = 200;

		public bool OverrideTimeout { get; set; }

		public int PlayerActionTimeout { get; set; } = 10;

		public int DropActionTimeout { get; set; } = 10;

		public int GameActionTimeout { get; set; } = 10;

		public int ItemActionTimeout { get; set; } = 10;

		public int MapActionTimeout { get; set; } = 20;

		public int MonsterActionTimeout { get; set; } = 10;

		public int QuestActionTimeout { get; set; } = 14;

		public bool For(Func<object> function, object value, int timeout = 10)
		{
			return ForTrue(() => object.Equals(function(), value), timeout);
		}

		public async ValueTask<bool> ForAsync(Func<object> function, object value, int timeout = 10, CancellationToken token = default(CancellationToken))
		{
			return await ForTrueAsync(() => object.Equals(function(), value), timeout, -1, token).ConfigureAwait(continueOnCapturedContext: false);
		}

		public bool ForActionCooldown(GameActions action, int timeout = 40)
		{
			return ForTrue(() => IsActionAvailable(action), timeout);
		}

		public bool ForActionCooldown(string action, int timeout = 40)
		{
			return ForTrue(() => IsActionAvailable(action), timeout);
		}

		public bool ForBankLoad(int timeout = 20)
		{
			return ForTrue(() => bot.Bank.Loaded, timeout);
		}

		public bool ForBankToInventory(string name, int timeout = 14)
		{
			return ForTrue(() => bot.Inventory.Items.Any((InventoryItem i) => string.Equals(i.Name, name, StringComparison.OrdinalIgnoreCase)), timeout);
		}

		public bool ForBankToInventory(int id, int timeout = 14)
		{
			return ForTrue(() => bot.Inventory.Items.Any((InventoryItem i) => i.ID == id), timeout);
		}

		public bool ForBankToHouseInventory(string name, int timeout = 14)
		{
			return ForTrue(() => bot.House.Items.Any((InventoryItem i) => string.Equals(i.Name, name, StringComparison.OrdinalIgnoreCase)), timeout);
		}

		public bool ForBankToHouseInventory(int id, int timeout = 14)
		{
			return ForTrue(() => bot.House.Items.Any((InventoryItem i) => i.ID == id), timeout);
		}

		public bool ForCellChange(string name)
		{
			return ForTrue(() => string.Equals(bot.Player.Cell, name, StringComparison.OrdinalIgnoreCase), 6);
		}

		public bool ForCombatExit(int timeout = 10)
		{
			return ForTrue(() => !bot.Player.InCombat, timeout);
		}

		public bool ForDrop(string name, int timeout = 10)
		{
			return ForTrue(() => bot.Drops.Exists(name), timeout);
		}

		public bool ForDrop(int id, int timeout = 10)
		{
			return ForTrue(() => bot.Drops.Exists(id), timeout);
		}

		public bool ForFullyRested(int timeout = -1)
		{
			return ForTrue(() => bot.Player.Health >= bot.Player.MaxHealth && bot.Player.Mana >= bot.Player.MaxMana, (timeout < 0) ? 15 : timeout);
		}

		public bool ForInventoryToBank(string name, int timeout = 14)
		{
			return ForTrue(() => !bot.Inventory.Items.Any((InventoryItem i) => string.Equals(i.Name, name, StringComparison.OrdinalIgnoreCase)), timeout);
		}

		public bool ForInventoryToBank(int id, int timeout = 14)
		{
			return ForTrue(() => !bot.Inventory.Items.Any((InventoryItem i) => i.ID == id), timeout);
		}

		public bool ForHouseInventoryToBank(string name, int timeout = 14)
		{
			return ForTrue(() => !bot.House.Items.Any((InventoryItem i) => string.Equals(i.Name, name, StringComparison.OrdinalIgnoreCase)), timeout);
		}

		public bool ForHouseInventoryToBank(int id, int timeout = 14)
		{
			return ForTrue(() => !bot.House.Items.Any((InventoryItem i) => i.ID == id), timeout);
		}

		public bool ForItemBuy(int timeout = 10)
		{
			bot.Sleep(Math.Min(500, timeout * 100));
			return true;
		}

		public bool ForItemEquip(string name, int timeout = 10)
		{
			return ForTrue(() => bot.Inventory.Items.Any((InventoryItem i) => string.Equals(i.Name, name, StringComparison.OrdinalIgnoreCase) && i.Equipped), timeout);
		}

		public bool ForItemEquip(int id, int timeout = 10)
		{
			return ForTrue(() => bot.Inventory.Items.Any((InventoryItem i) => i.ID == id && i.Equipped), timeout);
		}

		public bool ForItemSell(int timeout = 10)
		{
			bot.Sleep(Math.Min(500, timeout * 100));
			return true;
		}

		public bool ForMapLoad(string name, int timeout = 20)
		{
			string target = name.Split('-')[0];
			return ForTrue(() => bot.Map.Loaded && string.Equals(bot.Map.Name, target, StringComparison.OrdinalIgnoreCase), timeout, 250);
		}

		public bool ForMonsterDeath(int timeout = -1)
		{
			return ForTrue(() => !bot.Player.HasTarget, (timeout < 0) ? 30 : timeout, 200);
		}

		public bool ForMonsterSpawn(string name, int timeout = 10)
		{
			return ForTrue(() => bot.Monsters.Exists(name), timeout);
		}

		public bool ForMonsterSpawn(int id, int timeout = 10)
		{
			return ForTrue(() => bot.Monsters.Exists(id), timeout);
		}

		public bool ForPickup(string name, int timeout = 10)
		{
			return ForTrue(() => !bot.Drops.Exists(name), timeout);
		}

		public bool ForPickup(int id, int timeout = 10)
		{
			return ForTrue(() => !bot.Drops.Exists(id), timeout);
		}

		public bool ForPlayerPosition(int x, int y, int timeout = 10)
		{
			return ForTrue(() => Math.Abs(bot.Player.X - x) < 30 && Math.Abs(bot.Player.Y - y) < 30, timeout);
		}

		public bool ForQuestAccept(int id, int timeout = 14)
		{
			return ForTrue(() => bot.Quests.IsInProgress(id), timeout);
		}

		public bool ForQuestComplete(int id, int timeout = 10)
		{
			return ForTrue(() => !bot.Quests.IsInProgress(id), timeout);
		}

		public bool ForQuestLoad(int id, int timeout = 20)
		{
			return ForTrue(() => bot.Quests.Tree.Any((Quest q) => q.ID == id), timeout);
		}

		public bool ForQuestLoad(int startId, int endId, int timeout = 20)
		{
			return ForTrue(() => bot.Quests.Tree.Any((Quest q) => q.ID >= startId && q.ID <= endId), timeout);
		}

		public bool ForSkillCooldown(int index, int timeout = 50)
		{
			return ForTrue(() => bot.Skills.CanUseSkill(index), timeout);
		}

		public bool ForTrue(Func<bool> predicate, Action? loopFunction, int timeout, int sleepOverride = -1)
		{
			int ms = ((sleepOverride > 0) ? sleepOverride : WAIT_SLEEP);
			Stopwatch stopwatch = Stopwatch.StartNew();
			long num = ((timeout < 0) ? long.MaxValue : ((long)timeout * 1000L));
			while (!bot.ShouldExit)
			{
				if (predicate())
				{
					return true;
				}
				if (stopwatch.ElapsedMilliseconds >= num)
				{
					return false;
				}
				loopFunction?.Invoke();
				bot.Sleep(ms);
			}
			return false;
		}

		public async ValueTask<bool> ForTrueAsync(Func<bool> predicate, Action? loopFunction, int timeout, int sleepOverride = -1, CancellationToken token = default(CancellationToken))
		{
			int sleep = ((sleepOverride > 0) ? sleepOverride : WAIT_SLEEP);
			Stopwatch sw = Stopwatch.StartNew();
			long limitMs = ((timeout < 0) ? long.MaxValue : ((long)timeout * 1000L));
			while (!bot.ShouldExit && !token.IsCancellationRequested)
			{
				if (predicate())
				{
					return true;
				}
				if (sw.ElapsedMilliseconds >= limitMs)
				{
					return false;
				}
				loopFunction?.Invoke();
				await Task.Delay(sleep, token).ConfigureAwait(continueOnCapturedContext: false);
			}
			return false;
		}

		public bool ForTrue(Func<bool> predicate, int timeout, int sleepOverride = -1)
		{
			return ForTrue(predicate, null, timeout, sleepOverride);
		}

		public ValueTask<bool> ForTrueAsync(Func<bool> predicate, int timeout, int sleepOverride = -1, CancellationToken token = default(CancellationToken))
		{
			return ForTrueAsync(predicate, null, timeout, sleepOverride, token);
		}

		public bool ForTrue(Func<bool> predicate, Action? loopFunction, int sleepOverride, CancellationToken token)
		{
			int ms = ((sleepOverride > 0) ? sleepOverride : WAIT_SLEEP);
			while (!bot.ShouldExit && !token.IsCancellationRequested)
			{
				if (predicate())
				{
					return true;
				}
				loopFunction?.Invoke();
				bot.Sleep(ms);
			}
			return false;
		}

		public bool IsActionAvailable(GameActions action)
		{
			string key = action.ToString();
            return IsActionAvailable(action == GameActions.Transfer ? "tfer" : char.ToLowerInvariant(key[0]) + key.Substring(1));
		}

		public bool IsActionAvailable(string action)
        {
            if (string.IsNullOrWhiteSpace(action)) return false;
            var raw = bot.Flash.Call("IsActionAvailable", action);
            return bool.TryParse(raw?.Trim('"'), out var available) && available;
		}
	}
}
