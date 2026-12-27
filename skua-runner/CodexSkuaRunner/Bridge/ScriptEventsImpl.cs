using System;
using Skua.Core.Interfaces;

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

		internal void RaiseExtensionPacket(dynamic packet)
		{
			try
			{
				ExtensionPacketReceived?.Invoke(packet);
			}
			catch
			{
			}
		}

		internal void RaiseScriptStopping(Exception? ex)
		{
			try
			{
				ScriptStopping?.Invoke(ex);
			}
			catch
			{
			}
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
