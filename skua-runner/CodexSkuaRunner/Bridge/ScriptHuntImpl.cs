using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Skua.Core.Interfaces;
using Skua.Core.Models;
using Skua.Core.Models.Monsters;

namespace CodexSkuaRunner.Bridge
{
	public sealed class ScriptHuntImpl(ScriptInterfaceImpl bot) : IScriptHunt
	{
		private void HuntOnce(string name, CancellationToken? token)
		{
			List<string> livingMonsterCells = bot.Monsters.GetLivingMonsterCells(name);
			if (livingMonsterCells.Count > 0 && !livingMonsterCells.Contains(bot.Player.Cell, StringComparer.OrdinalIgnoreCase))
			{
				bot.Map.Jump(livingMonsterCells[0], "Left");
			}
			bot.Kill.Monster(name, token);
		}

		public void Monster(string name)
		{
			HuntOnce(name, null);
		}

		public void Monster(string name, CancellationToken? token)
		{
			HuntOnce(name, token);
		}

		public void Monster(int id)
		{
			bot.Kill.Monster(id);
		}

		public void Monster(int id, CancellationToken? token)
		{
			bot.Kill.Monster(id, token);
		}

		public void Monster(Monster monster)
		{
			bot.Kill.Monster(monster);
		}

		public void Monster(Monster monster, CancellationToken? token)
		{
			bot.Kill.Monster(monster, token);
		}

		public void ForItem(string name, string item, int quantity, bool tempItem = false)
		{
			bot.Kill.ForItem(name, item, quantity, tempItem);
		}

		public void ForItem(IEnumerable<string> names, string item, int quantity, bool tempItem = false)
		{
			bot.Kill.ForItem(names, item, quantity, tempItem);
		}

		public void ForItems(string name, IEnumerable<string> items, IEnumerable<int> quantities, bool tempItems = false)
		{
			bot.Kill.ForItems(name, items, quantities, tempItems);
		}

		public void ForItems(string name, IEnumerable<string> items, IEnumerable<int> quantities, IEnumerable<bool> tempItems)
		{
			bot.Kill.ForItems(name, items, quantities, tempItems);
		}

		public void ForItems(IEnumerable<string> names, IEnumerable<string> items, IEnumerable<int> quantities, bool tempItems = false)
		{
			bot.Kill.ForItems(names, items, quantities, tempItems);
		}

		public void ForItems(IEnumerable<string> names, IEnumerable<string> items, IEnumerable<int> quantities, IEnumerable<bool> tempItems)
		{
			bot.Kill.ForItems(names, items, quantities, tempItems);
		}

		public void WithPriority(string name, HuntPriorities priority)
		{
			HuntOnce(name, null);
		}

		public void WithPriority(string name, HuntPriorities priority, CancellationToken? token)
		{
			HuntOnce(name, token);
		}

		public void WithPriority(Monster monster, HuntPriorities priority)
		{
			bot.Kill.Monster(monster);
		}

		public void WithPriority(Monster monster, HuntPriorities priority, CancellationToken? token)
		{
			bot.Kill.Monster(monster, token);
		}

		public void WithPriority(int id, HuntPriorities priority)
		{
			bot.Kill.Monster(id);
		}

		public void WithPriority(int id, HuntPriorities priority, CancellationToken? token)
		{
			bot.Kill.Monster(id, token);
		}
	}
}
