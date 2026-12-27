using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using GrimCodex.Skua;
using Skua.Core.Interfaces;
using Skua.Core.Models.Quests;

namespace CodexSkuaRunner.Bridge
{
	public sealed class ScriptQuestImpl(ScriptInterfaceImpl bot) : IScriptQuest, INotifyPropertyChanged
	{
		private readonly HashSet<int> _registered = new HashSet<int>();

		private readonly Dictionary<int, int> _registeredRewards = new Dictionary<int, int>();

		private readonly object _questCacheLock = new object();

		private List<Quest> _cachedTree = new List<Quest>();

		private long _treeCacheTick;

		private readonly Dictionary<string, long> _lastLoadSent = new Dictionary<string, long>(StringComparer.Ordinal);

		public int RegisterCompleteInterval { get; set; } = 1000;

		internal void InvalidateTreeCache()
		{
			lock (_questCacheLock)
			{
				_treeCacheTick = 0;
			}
		}

		public List<Quest> Tree
		{
			get
			{
				lock (_questCacheLock)
				{
					if (_cachedTree.Count > 0 && Environment.TickCount64 - _treeCacheTick < 300)
					{
						return _cachedTree;
					}
				}
				List<Quest> list = JsonHelper.DeserializeList<Quest>(bot.Flash.Call("getQuestTree"));
				if (list.Count == 0)
				{
					list = JsonHelper.DeserializeList<Quest>(bot.Flash.GetGameObject("world.questTree"));
				}
				lock (_questCacheLock)
				{
					_cachedTree = list;
					_treeCacheTick = Environment.TickCount64;
					return list;
				}
			}
		}

		public List<Quest> Active => Tree.Where((Quest q) => q.Active).ToList();

		public List<Quest> Completed => Tree.Where((Quest q) => q.Status == "c").ToList();

		public Dictionary<int, QuestData> CachedDictionary { get; set; } = new Dictionary<int, QuestData>();

		public List<QuestData> Cached { get; set; } = new List<QuestData>();

		public IEnumerable<int> Registered => _registered.ToList();

		public IReadOnlyDictionary<int, int> RegisteredRewards => _registeredRewards;

		public event PropertyChangedEventHandler? PropertyChanged;

		public void RegisterQuests(params int[] ids)
		{
			foreach (int item in ids)
			{
				_registered.Add(item);
			}
			QuestFlow.Wake();
		}

		public void RegisterQuests(params (int questId, int rewardId)[] quests)
		{
			for (int i = 0; i < quests.Length; i++)
			{
				var (num, value) = quests[i];
				_registered.Add(num);
				_registeredRewards[num] = value;
			}
			QuestFlow.Wake();
		}

		public void UnregisterQuests(params int[] ids)
		{
			foreach (int num in ids)
			{
				_registered.Remove(num);
				_registeredRewards.Remove(num);
			}
		}

		public void UnregisterAllQuests()
		{
			_registered.Clear();
			_registeredRewards.Clear();
		}

		public bool Accept(int id)
		{
			return QuestFlow.Accept(bot, id);
		}

		public void Accept(params int[] ids)
		{
			foreach (int id in ids)
			{
				Accept(id);
			}
		}

		public bool EnsureAccept(int id)
		{
			return QuestFlow.EnsureAccept(bot, id);
		}

		public void EnsureAccept(params int[] ids)
		{
			foreach (int id in ids)
			{
				EnsureAccept(id);
			}
		}

		public bool CanComplete(int id)
		{
			return bot.Flash.Call<bool>("canComplete", new object[1] { id });
		}

		public bool CanCompleteFullCheck(int id)
		{
			return CanComplete(id);
		}

		public bool Complete(int id, int itemId = -1, bool special = false)
		{
			return QuestFlow.Complete(bot, id, itemId, special);
		}

		public void Complete(params int[] ids)
		{
			foreach (int id in ids)
			{
				Complete(id);
			}
		}

		public bool EnsureComplete(int id, int itemId = -1, bool special = false)
		{
			return QuestFlow.EnsureComplete(bot, id, itemId, special);
		}

		public void EnsureComplete(params int[] ids)
		{
			foreach (int id in ids)
			{
				EnsureComplete(id);
			}
		}

		public bool IsAvailable(int id)
		{
			return QuestFlow.IsAvailable(bot, id);
		}

		public bool IsDailyComplete(int id)
		{
			return QuestFlow.IsDailyComplete(bot, id);
		}

		public bool IsDailyComplete(Quest quest)
		{
			return QuestFlow.IsDailyComplete(bot, quest);
		}

		public bool IsInProgress(int id)
		{
			return QuestFlow.IsInProgress(bot, id);
		}

		public bool IsUnlocked(int id)
		{
			return QuestFlow.IsUnlocked(bot, id);
		}

		public bool IsUnlocked(Quest quest)
		{
			return QuestFlow.IsUnlocked(bot, quest);
		}

		public bool HasBeenCompleted(int id)
		{
			return QuestFlow.HasBeenCompleted(bot, id);
		}

		public bool HasBeenCompleted(Quest quest)
		{
			return QuestFlow.HasBeenCompleted(bot, quest);
		}

		public void Load(params int[] ids)
		{
			QuestFlow.Load(bot, ids);
		}

		public Quest? EnsureLoad(int id)
		{
			return QuestFlow.EnsureLoad(bot, id);
		}

		public bool TryGetQuest(int id, out Quest? quest)
		{
			return (quest = Tree.FirstOrDefault((Quest q) => q.ID == id)) != null;
		}

		public bool UpdateQuest(int id)
		{
			Quest quest = EnsureLoad(id);
			if (quest == null)
			{
				return false;
			}
			UpdateQuest(quest.Value, quest.Slot);
			return true;
		}

		public void UpdateQuest(int value, int slot)
		{
			bot.Send.Packet($"%xt%zm%updateQuest%{bot.Map.RoomID}%{slot}%{value}%");
		}

		public void LoadCachedQuests()
		{
		}

		public List<QuestData> GetCachedQuests(int start, int count)
		{
			return Cached.Skip(start).Take(count).ToList();
		}

		public List<QuestData> GetCachedQuests(params int[] ids)
		{
			return Cached.Where((QuestData q) => ids.Contains(q.ID)).ToList();
		}
	}
}
