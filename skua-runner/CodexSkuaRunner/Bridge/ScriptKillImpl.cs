using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Skua.Core.Interfaces;
using Skua.Core.Models.Items;
using Skua.Core.Models.Monsters;

namespace CodexSkuaRunner.Bridge
{
	public sealed class ScriptKillImpl(ScriptInterfaceImpl bot) : IScriptKill
	{
		public void Player(string name)
		{
			bot.Combat.AttackPlayer(name);
		}

		public void Monster(Monster monster)
		{
			Monster(monster.MapID, null);
		}

		public void Monster(Monster monster, CancellationToken? token)
		{
			Monster(monster.MapID, token);
		}

		public void Monster(string name)
		{
			Monster(name, null);
		}

		public void Monster(string name, CancellationToken? token)
		{
			bot.Skills.Start();
			while (!bot.ShouldExit && (!token.HasValue || !token.GetValueOrDefault().IsCancellationRequested) && bot.Monsters.Exists(name))
			{
				if (!bot.Player.HasTarget)
				{
					bot.Combat.Attack(name);
				}
				bot.Sleep(250);
			}
		}

		public void Monster(int id)
		{
			Monster(id, null);
		}

		public void Monster(int id, CancellationToken? token)
		{
			bot.Skills.Start();
			while (!bot.ShouldExit && (!token.HasValue || !token.GetValueOrDefault().IsCancellationRequested) && bot.Monsters.Exists(id))
			{
				if (!bot.Player.HasTarget)
				{
					bot.Combat.Attack(id);
				}
				bot.Sleep(250);
			}
		}

		private bool HasItem(string item, int qty, bool temp)
		{
			if (!temp)
			{
				return bot.Inventory.Items.Any((InventoryItem i) => string.Equals(i.Name, item, StringComparison.OrdinalIgnoreCase) && i.Quantity >= qty);
			}
			return bot.TempInv.Items.Any((ItemBase i) => string.Equals(i.Name, item, StringComparison.OrdinalIgnoreCase) && i.Quantity >= qty);
		}

		public void ForItem(string name, string item, int quantity, bool tempItem = false)
		{
			while (!bot.ShouldExit && !HasItem(item, quantity, tempItem))
			{
				Monster(name);
				if (!tempItem && bot.Drops.Exists(item))
				{
					bot.Drops.Pickup(item);
				}
				bot.Sleep(200);
			}
		}

		public void ForItem(IEnumerable<string> names, string item, int quantity, bool tempItem = false)
		{
			List<string> list = names.ToList();
			while (!bot.ShouldExit && !HasItem(item, quantity, tempItem))
			{
				foreach (string item2 in list)
				{
					if (HasItem(item, quantity, tempItem))
					{
						break;
					}
					Monster(item2);
				}
				if (!tempItem && bot.Drops.Exists(item))
				{
					bot.Drops.Pickup(item);
				}
				bot.Sleep(200);
			}
		}

		public void ForItems(string name, IEnumerable<string> items, IEnumerable<int> quantities, bool tempItems = false)
		{
			ForItems(new[] { name }, items, quantities, items.Select((string _) => tempItems));
		}

		public void ForItems(string name, IEnumerable<string> items, IEnumerable<int> quantities, IEnumerable<bool> tempItems)
		{
			ForItems(new[] { name }, items, quantities, tempItems);
		}

		public void ForItems(IEnumerable<string> names, IEnumerable<string> items, IEnumerable<int> quantities, bool tempItems = false)
		{
			ForItems(names, items, quantities, items.Select((string _) => tempItems));
		}

		public void ForItems(IEnumerable<string> names, IEnumerable<string> items, IEnumerable<int> quantities, IEnumerable<bool> tempItems)
		{
			List<string> list = names.ToList();
			List<(string, int, bool)> source = items.Zip(quantities, (string i, int q) => (i: i, q: q)).Zip(tempItems, ((string i, int q) iq, bool t) => (i: iq.i, q: iq.q, t: t)).ToList();
			while (!bot.ShouldExit && source.Any(((string i, int q, bool t) r) => !HasItem(r.i, r.q, r.t)))
			{
				foreach (string item in list)
				{
					if (bot.Monsters.Exists(item))
					{
						Monster(item);
					}
				}
				foreach (var item2 in source.Where(((string i, int q, bool t) r) => !r.t))
				{
					if (bot.Drops.Exists(item2.Item1))
					{
						bot.Drops.Pickup(item2.Item1);
					}
				}
				bot.Sleep(200);
			}
		}
	}
}
