using System;
using Skua.Core.Interfaces;
using Skua.Core.Models.Items;

namespace CodexSkuaRunner.Bridge
{
	public sealed class ScriptEventsImpl : IScriptEvent
	{
		public event LogoutEventHandler? Logout;

		public event PlayerDeathEventHandler? PlayerDeath;

		public event MonsterKilledEventHandler? MonsterKilled;

		public event QuestAcceptedEventHandler? QuestAccepted;

		public event QuestTurnInEventHandler? QuestTurnedIn;

		public event MapChangedEventHandler? MapChanged;

		public event CellChangedEventHandler? CellChanged;

		public event ReloginTriggeredEventHandler? ReloginTriggered;

		public event ExtensionPacketEventHandler? ExtensionPacketReceived;

		public event AFKEventHandler? PlayerAFK;

		public event TryBuyItemHandler? TryBuyItem;

		public event CounterAttackHandler? CounterAttack;

		public event ItemDroppedHandler? ItemDropped;

		public event ItemSoldHandler? ItemSold;

		public event ItemBoughtHandler? ItemBought;

		public event ItemAddedToBankHandler? ItemAddedToBank;

		public event ScriptStoppingHandler? ScriptStopping;

		public event RunToAreaHandler? RunToArea;

		internal bool HasExtensionPacket => ExtensionPacketReceived != null;

		internal bool HasMapChanged => MapChanged != null;

		internal bool HasCellChanged => CellChanged != null;

		internal bool HasMonsterKilled => MonsterKilled != null;

		internal bool HasPlayerDeath => PlayerDeath != null;

		internal bool HasQuestAccepted => QuestAccepted != null;

		internal bool HasQuestTurnedIn => QuestTurnedIn != null;

		internal bool HasCounterAttack => CounterAttack != null;

		internal bool HasItemDropped => ItemDropped != null;

		internal bool HasRunToArea => RunToArea != null;

		internal bool HasPlayerAFK => PlayerAFK != null;

		internal bool HasJsonPacketListeners =>
			ExtensionPacketReceived != null ||
			MapChanged != null ||
			MonsterKilled != null ||
			PlayerDeath != null ||
			QuestAccepted != null ||
			QuestTurnedIn != null ||
			CounterAttack != null ||
			ItemDropped != null ||
			RunToArea != null;

		internal void RaiseExtensionPacket(dynamic packet)
		{
			try { ExtensionPacketReceived?.Invoke(packet); } catch { }
		}

		internal void RaiseMapChanged(string map)
		{
			try { MapChanged?.Invoke(map); } catch { }
		}

		internal void RaiseCellChanged(string map, string cell, string pad)
		{
			try { CellChanged?.Invoke(map, cell, pad); } catch { }
		}

		internal void RaiseMonsterKilled(int mapId)
		{
			try { MonsterKilled?.Invoke(mapId); } catch { }
		}

		internal void RaisePlayerDeath()
		{
			try { PlayerDeath?.Invoke(); } catch { }
		}

		internal void RaiseQuestAccepted(int questId)
		{
			try { QuestAccepted?.Invoke(questId); } catch { }
		}

		internal void RaiseQuestTurnedIn(int questId)
		{
			try { QuestTurnedIn?.Invoke(questId); } catch { }
		}

		internal void RaiseCounterAttack(bool faded)
		{
			try { CounterAttack?.Invoke(faded); } catch { }
		}

		internal void RaiseItemDropped(ItemBase item, bool addedToInv, int quantityNow)
		{
			try { ItemDropped?.Invoke(item, addedToInv, quantityNow); } catch { }
		}

		internal void RaiseRunToArea(string zone)
		{
			try { RunToArea?.Invoke(zone); } catch { }
		}

		internal void RaisePlayerAFK()
		{
			try { PlayerAFK?.Invoke(); } catch { }
		}

		internal void RaiseScriptStopping(Exception? ex)
		{
			try { ScriptStopping?.Invoke(ex); } catch { }
		}

		public void ClearHandlers()
		{
			Logout = null;
			PlayerDeath = null;
			MonsterKilled = null;
			QuestAccepted = null;
			QuestTurnedIn = null;
			MapChanged = null;
			CellChanged = null;
			ReloginTriggered = null;
			ExtensionPacketReceived = null;
			PlayerAFK = null;
			TryBuyItem = null;
			CounterAttack = null;
			ItemDropped = null;
			ItemSold = null;
			ItemBought = null;
			ItemAddedToBank = null;
			ScriptStopping = null;
			RunToArea = null;
		}
	}
}
