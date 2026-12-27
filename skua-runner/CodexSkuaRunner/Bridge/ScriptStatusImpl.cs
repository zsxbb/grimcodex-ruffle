using System;
using System.Threading.Tasks;
using Skua.Core.Interfaces;

namespace CodexSkuaRunner.Bridge
{
	public sealed class ScriptStatusImpl(ScriptInterfaceImpl bot) : IScriptStatus
	{
		public bool ShouldExit => bot.ShouldExit;

		public bool ScriptRunning => !bot.ShouldExit;

		public string LoadedScript { get; private set; } = bot.EntryPath;

		public string CompiledScript => bot.EntryPath;

		public IScriptOptionContainer? Config { get; set; }

		public Task RestartScriptAsync()
		{
			return Task.CompletedTask;
		}

		public Task<Exception?> StartScript()
		{
			return Task.FromResult<Exception>(null);
		}

		public void SetLoadedScript(string path)
		{
			LoadedScript = path;
		}

		public ValueTask StopScript(bool runScriptStoppingEvent = true)
		{
			if (runScriptStoppingEvent)
			{
				bot.EventsImpl.RaiseScriptStopping(null);
			}
			bot.RequestStop();
			return ValueTask.CompletedTask;
		}
	}
}
