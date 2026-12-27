using System.ComponentModel;
using System.Threading.Tasks;
using Skua.Core.Interfaces;
using Skua.Core.Models.Skills;

namespace CodexSkuaRunner.Bridge
{
	public sealed class ScriptAutoImpl(ScriptInterfaceImpl bot) : IScriptAuto, INotifyPropertyChanged
	{
		public bool IsRunning => bot.Skills.TimerRunning;

		public event PropertyChangedEventHandler? PropertyChanged;

		public void StartAutoAttack(string? className = null, ClassUseMode classUseMode = ClassUseMode.Base, int[]? manualMapIDs = null)
		{
			bot.Skills.Start();
		}

		public void StartAutoHunt(string? className = null, ClassUseMode classUseMode = ClassUseMode.Base, int[]? manualMapIDs = null)
		{
			bot.Skills.Start();
		}

		public void Stop()
		{
			bot.Skills.Stop();
		}

		public ValueTask StopAsync()
		{
			Stop();
			return ValueTask.CompletedTask;
		}
	}
}
