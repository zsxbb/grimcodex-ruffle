using System.ComponentModel;
using Skua.Core.Interfaces;

namespace CodexSkuaRunner.Bridge
{
	public sealed class ScriptBotStatsImpl(ScriptInterfaceImpl bot) : IScriptBotStats, INotifyPropertyChanged
	{
		public int Deaths { get; set; }

		public int Drops { get; set; }

		public int Kills { get; set; }

		public int QuestsAccepted { get; set; }

		public int QuestsCompleted { get; set; }

		public int Relogins { get; set; }

		public int InventorySpace => bot.Inventory.Slots;

		public int InventoryFilledSpace => bot.Inventory.UsedSlots;

		public int InventoryFreeSpace => bot.Inventory.FreeSlots;

		public int BankSpace => bot.Bank.Slots;

		public int BankFilledSpace => bot.Bank.UsedSlots;

		public int BankFreeSpace => bot.Bank.FreeSlots;

		public event PropertyChangedEventHandler? PropertyChanged;

		public void Reset()
		{
			int num = (Relogins = 0);
			int num3 = (QuestsCompleted = num);
			int num5 = (QuestsAccepted = num3);
			int num7 = (Kills = num5);
			int deaths = (Drops = num7);
			Deaths = deaths;
		}

		public void GetSpace()
		{
		}
	}
}
