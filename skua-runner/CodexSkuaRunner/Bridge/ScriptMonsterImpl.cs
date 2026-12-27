using System;
using System.Collections.Generic;
using System.Linq;
using Skua.Core.Interfaces;
using Skua.Core.Models.Monsters;

namespace CodexSkuaRunner.Bridge
{
	public sealed class ScriptMonsterImpl(ScriptInterfaceImpl bot) : IScriptMonster
	{
		private readonly object _cacheLock = new object();

		private List<Monster> _cachedMonsters = new List<Monster>();

		private long _cacheTick;

		public List<Monster> MapMonsters
		{
			get
			{
				lock (_cacheLock)
				{
					if (_cachedMonsters.Count > 0 && Environment.TickCount64 - _cacheTick < 300)
					{
						return _cachedMonsters;
					}
				}
				List<Monster> list = JsonHelper.DeserializeList<Monster>(bot.Flash.Call("getMapMonsters"));
				lock (_cacheLock)
				{
					_cachedMonsters = list;
					_cacheTick = Environment.TickCount64;
					return list;
				}
			}
		}

		public List<Monster> CurrentMonsters => MapMonsters.Where((Monster m) => string.Equals(m.Cell, bot.Player.Cell, StringComparison.OrdinalIgnoreCase)).ToList();

		public List<Monster> CurrentAvailableMonsters => CurrentMonsters.Where((Monster m) => m.Alive).ToList();

		internal void InvalidateCache()
		{
			lock (_cacheLock)
			{
				_cacheTick = 0L;
			}
		}

		public Dictionary<string, List<Monster>> GetCellMonsters()
		{
			return MapMonsters.GroupBy((Monster m) => m.Cell, StringComparer.OrdinalIgnoreCase).ToDictionary((IGrouping<string, Monster> g) => g.Key, (IGrouping<string, Monster> g) => g.ToList(), StringComparer.OrdinalIgnoreCase);
		}

		public Monster? GetMonster(string name)
		{
			return CurrentAvailableMonsters.FirstOrDefault((Monster m) => name == "*" || string.Equals(m.Name.Trim(), name.Trim(), StringComparison.OrdinalIgnoreCase)) ?? MapMonsters.FirstOrDefault((Monster m) => name == "*" || string.Equals(m.Name.Trim(), name.Trim(), StringComparison.OrdinalIgnoreCase));
		}

		public Monster? GetMonster(int id)
		{
			return CurrentAvailableMonsters.FirstOrDefault((Monster m) => m.MapID == id || m.ID == id) ?? MapMonsters.FirstOrDefault((Monster m) => m.MapID == id || m.ID == id);
		}

		public bool TryGetMonster(string name, out Monster? monster)
		{
			return (monster = GetMonster(name)) != null;
		}

		public bool TryGetMonster(int id, out Monster? monster)
		{
			return (monster = GetMonster(id)) != null;
		}

		public string GetMonsterAura(string name)
		{
			return string.Empty;
		}

		public string GetMonsterAura(int id)
		{
			return string.Empty;
		}

		public List<Monster> GetMonstersByCell(string cell)
		{
			return MapMonsters.Where((Monster m) => string.Equals(m.Cell, cell, StringComparison.OrdinalIgnoreCase)).ToList();
		}

		public List<Monster> GetMonstersByName(string name)
		{
			return MapMonsters.Where((Monster m) => name == "*" || string.Equals(m.Name.Trim(), name.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();
		}
	}
}
