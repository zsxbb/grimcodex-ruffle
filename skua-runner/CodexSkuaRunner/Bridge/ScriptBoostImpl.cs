using System;
using System.ComponentModel;
using System.Threading.Tasks;
using Skua.Core.Interfaces;
using Skua.Core.Models.Items;

namespace CodexSkuaRunner.Bridge
{
	public sealed class ScriptBoostImpl(ScriptInterfaceImpl bot) : IScriptBoost, INotifyPropertyChanged, IDisposable
	{
		public bool Enabled { get; private set; }

		public int ClassBoostID { get; set; }

		public int ExperienceBoostID { get; set; }

		public int GoldBoostID { get; set; }

		public int ReputationBoostID { get; set; }

		public bool UseClassBoost { get; set; }

		public bool UseExperienceBoost { get; set; }

		public bool UseGoldBoost { get; set; }

		public bool UseReputationBoost { get; set; }

		public event PropertyChangedEventHandler? PropertyChanged;

		public int GetBoostID(BoostType boostType, bool searchBank = true)
		{
			return 0;
		}

		public bool IsBoostActive(BoostType boost)
		{
			return false;
		}

		public void Start()
		{
			Enabled = true;
		}

		public void Stop()
		{
			Enabled = false;
		}

		public ValueTask StopAsync()
		{
			Enabled = false;
			return ValueTask.CompletedTask;
		}

		public void UseBoost(int id)
		{
			bot.Send.Packet($"%xt%zm%serverUseItem%{bot.Map.RoomID}%+%{id}%");
		}

		public void Dispose()
		{
			Stop();
		}
	}
}
