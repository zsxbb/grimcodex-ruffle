using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using CodexSkuaRunner.Ipc;
using CodexSkuaRunner.Runtime;
using GrimCodex.Skua;
using Newtonsoft.Json.Linq;
using Skua.Core.Interfaces;
using Skua.Core.Interfaces.Services;
using Skua.Core.Models;
using Skua.Core.Options;

namespace CodexSkuaRunner.Bridge
{
	public sealed class ScriptInterfaceImpl : IScriptInterface, IDisposable
	{
		private readonly IpcClient _ipc;

		private readonly RunnerLogService _log;

		private readonly CancellationTokenSource _cts;

		private readonly Timer _handlerTimer;

		private readonly object _snapshotLock = new object();

		private JObject? _cachedSnapshot;

		private long _snapshotTick;

		private int _disposed;

		public string ScriptsRoot { get; }

		public string EntryPath { get; }

		internal CancellationToken Token => _cts.Token;

		internal IpcClient Ipc => _ipc;

		public IFlashUtil Flash { get; }

		public IScriptStatus Manager { get; }

		public IScriptAuto Auto { get; }

		public IScriptBoost Boosts { get; }

		public IScriptBotStats Stats { get; }

		public IScriptSelfAuras Self { get; }

		public IScriptTargetAuras Target { get; }

		public IAuraMonitorService AuraMonitor { get; }

		public IUltraBossHelper UltraBossHelper { get; }

		public IScriptCombat Combat { get; }

		public IScriptKill Kill { get; }

		public IScriptHunt Hunt { get; }

		public IScriptDrop Drops { get; }

		public IScriptEvent Events { get; }

		public IScriptFaction Reputation { get; }

		public IScriptHouseInv House { get; }

		public IScriptInventory Inventory { get; }

		public IScriptTempInv TempInv { get; }

		public IScriptBank Bank { get; }

		public IScriptInventoryHelper InvHelper { get; }

		public IScriptLite Lite { get; }

		public IScriptOption Options { get; }

		public IScriptMap Map { get; }

		public IScriptMonster Monsters { get; }

		public IScriptPlayer Player { get; }

		public IScriptQuest Quests { get; }

		public IScriptSend Send { get; }

		public IScriptShop Shops { get; }

		public IScriptSkill Skills { get; }

		public IScriptWait Wait { get; }

		public IScriptServers Servers { get; }

		public IScriptHandlers Handlers { get; }

		public ICaptureProxy GameProxy { get; }

		public IScriptAccounts Accounts { get; }

		public IScriptOptionContainer? Config { get; internal set; }

		public bool ShouldExit
		{
			get
			{
				if (!_cts.IsCancellationRequested)
				{
					return Volatile.Read(in _disposed) != 0;
				}
				return true;
			}
		}

		public Version Version { get; } = new Version(99, 0, 0, 0);

		public Random Random { get; set; } = new Random();

		internal ScriptEventsImpl EventsImpl { get; }

		internal ScriptHandlersImpl HandlersImpl { get; }

		internal FlashUtilImpl FlashImpl { get; }

		internal ScriptMonsterImpl MonstersImpl { get; }

		internal ScriptInventoryImpl InventoryImpl { get; }

		internal ScriptMapImpl MapImpl { get; }

		internal ScriptPlayerImpl PlayerImpl { get; }

		internal ScriptDropImpl DropsImpl { get; }

		internal ScriptQuestImpl QuestsImpl { get; }

		internal ScriptSkillImpl SkillsImpl { get; }

		public ScriptInterfaceImpl(IpcClient ipc, RunnerLogService log, string scriptsRoot, string entryPath, CancellationTokenSource cts)
		{
			_ipc = ipc;
			_log = log;
			_cts = cts;
			ScriptsRoot = scriptsRoot;
			EntryPath = entryPath;
			FlashImpl = new FlashUtilImpl(ipc);
			Flash = FlashImpl;
			EventsImpl = new ScriptEventsImpl();
			Events = EventsImpl;
			HandlersImpl = new ScriptHandlersImpl(this);
			Handlers = HandlersImpl;
			Options = new ScriptOptionImpl(ipc);
			Lite = new ScriptLiteImpl(Flash);
			Stats = new ScriptBotStatsImpl(this);
			Manager = new ScriptStatusImpl(this);
			Send = new ScriptSendImpl(ipc, this);
			Wait = new ScriptWaitImpl(this);
			MapImpl = new ScriptMapImpl(this);
			Map = MapImpl;
			PlayerImpl = new ScriptPlayerImpl(this);
			Player = PlayerImpl;
			MonstersImpl = new ScriptMonsterImpl(this);
			Monsters = MonstersImpl;
			InventoryImpl = new ScriptInventoryImpl(this);
			Inventory = InventoryImpl;
			Bank = new ScriptBankImpl(this);
			House = new ScriptHouseInvImpl(this);
			TempInv = new ScriptTempInvImpl(this);
			InvHelper = new ScriptInventoryHelperImpl(this);
			Shops = new ScriptShopImpl(this);
			Reputation = new ScriptFactionImpl(this);
			QuestsImpl = new ScriptQuestImpl(this);
			Quests = QuestsImpl;
			DropsImpl = new ScriptDropImpl(this);
			Drops = DropsImpl;
			SkillsImpl = new ScriptSkillImpl(this);
			Skills = SkillsImpl;
			Combat = new ScriptCombatImpl(this);
			Kill = new ScriptKillImpl(this);
			Hunt = new ScriptHuntImpl(this);
			Boosts = new ScriptBoostImpl(this);
			Auto = new ScriptAutoImpl(this);
			Servers = new ScriptServersImpl(this);
			Self = new ScriptSelfAurasImpl(this);
			Target = new ScriptTargetAurasImpl(this);
			AuraMonitor = new AuraMonitorServiceImpl();
			UltraBossHelper = new UltraBossHelperImpl(this);
			GameProxy = new CaptureProxyImpl();
			Accounts = new ScriptAccountsImpl();
			_handlerTimer = new Timer((object? _) =>
			{
				QuestFlow.Tick(this);
				if (!ShouldExit)
				{
					HandlersImpl.Tick();
				}
			}, null, 250, 250);
		}

		internal JObject? GetSnapshot(bool force = false)
		{
			if (!force)
			{
				lock (_snapshotLock)
				{
					if (_cachedSnapshot != null && Environment.TickCount64 - _snapshotTick < 250)
					{
						return _cachedSnapshot;
					}
				}
			}
			try
			{
				JObject jObject = _ipc.Call("state.snapshot", null, 5000) as JObject;
				if (jObject != null)
				{
					lock (_snapshotLock)
					{
						_cachedSnapshot = jObject;
						_snapshotTick = Environment.TickCount64;
					}
				}
				return jObject;
			}
			catch (OperationCanceledException)
			{
				throw;
			}
			catch
			{
				return null;
			}
		}

		internal void InvalidateSnapshot()
		{
			lock (_snapshotLock)
			{
				_cachedSnapshot = null;
				_snapshotTick = 0L;
			}
			MonstersImpl?.InvalidateCache();
		}

		internal void LoadScriptOptions(object? instance, string scriptsRoot, string entryPath)
		{
			if (instance != null)
			{
				Type type = instance.GetType();
				if (type.GetField("Options", BindingFlags.Instance | BindingFlags.Public)?.GetValue(instance) is List<IOption> { Count: not 0 } list)
				{
					string text = (type.GetField("OptionsStorage", BindingFlags.Instance | BindingFlags.Public)?.GetValue(instance) as string) ?? Path.GetFileNameWithoutExtension(entryPath);
					ScriptOptionContainer scriptOptionContainer = new ScriptOptionContainer
					{
						Storage = text,
						Options = list,
						OptionsFile = Path.Combine(scriptsRoot, ".options", text + ".json")
					};
					scriptOptionContainer.SetDefaults();
					scriptOptionContainer.Load();
					Config = scriptOptionContainer;
					((ScriptStatusImpl)Manager).Config = scriptOptionContainer;
				}
			}
		}

		internal void RequestStop()
		{
			if (!_cts.IsCancellationRequested)
			{
				try
				{
					_cts.Cancel();
				}
				catch
				{
				}
			}
		}

		internal void DispatchServerPacket(string packet)
		{
			try
			{
				if (packet.Length > 0 && packet[0] == '{')
				{
					JObject value = JObject.Parse(packet);
					JObject packet2 = new JObject { ["params"] = new JObject
					{
						["type"] = "json",
						["dataObj"] = value
					} };
					EventsImpl.RaiseExtensionPacket(packet2);
				}
			}
			catch
			{
			}
		}

		internal void DispatchClientPacket(string packet)
		{
		}

		internal void DispatchFlashCall(string json)
		{
			try
			{
				JObject jObject = JObject.Parse(json);
				JToken? jToken = jObject["function"];
				string function = ((jToken != null) ? jToken.Value<string>() : null) ?? "";
				object[] args = jObject["args"]?.ToObject<object[]>() ?? Array.Empty<object>();
				FlashImpl.RaiseFlashCall(function, args);
			}
			catch
			{
			}
		}

		public void SellJunk()
		{
		}

		public void Sleep(int ms)
		{
			if (ms <= 0 || !_cts.Token.WaitHandle.WaitOne(ms))
			{
				return;
			}
			throw new OperationCanceledException(_cts.Token);
		}

		public async Task SleepAsync(int ms)
		{
			if (ms > 0)
			{
				await Task.Delay(ms, _cts.Token).ConfigureAwait(continueOnCapturedContext: false);
			}
		}

		[Obsolete("Use StopAsync instead for proper async/await pattern.")]
		public void Stop(bool runScriptStoppingEvent = true)
		{
			if (runScriptStoppingEvent)
			{
				EventsImpl.RaiseScriptStopping(null);
			}
			RequestStop();
		}

		public Task StopAsync(bool runScriptStoppingEvent = true)
		{
			if (runScriptStoppingEvent)
			{
				EventsImpl.RaiseScriptStopping(null);
			}
			RequestStop();
			return Task.CompletedTask;
		}

		public void Log(string message)
		{
			_log.ScriptLog(message);
		}

		public Task Schedule(int delay, Action<IScriptInterface> action)
		{
			return Task.Run(async () =>
			{
				try
				{
					await Task.Delay(delay, _cts.Token).ConfigureAwait(continueOnCapturedContext: false);
					action(this);
				}
				catch (OperationCanceledException)
				{
				}
			}, _cts.Token);
		}

		public Task Schedule(int delay, Func<IScriptInterface, Task> function)
		{
			return Task.Run(async () =>
			{
				_ = 1;
				try
				{
					await Task.Delay(delay, _cts.Token).ConfigureAwait(continueOnCapturedContext: false);
					await function(this).ConfigureAwait(continueOnCapturedContext: false);
				}
				catch (OperationCanceledException)
				{
				}
			}, _cts.Token);
		}

		public bool? ShowMessageBox(string message, string caption, bool yesAndNo = false)
		{
			Log("[" + caption + "] " + message);
			return !yesAndNo;
		}

		public DialogResult ShowMessageBox(string message, string caption, params string[] buttons)
		{
			Log("[" + caption + "] " + message);
			if (buttons.Length == 0)
			{
				return new DialogResult("", -1);
			}
			int num = ((buttons.Length > 1) ? (buttons.Length - 1) : 0);
			return new DialogResult(buttons[num], num);
		}

		public void Dispose()
		{
			if (Interlocked.Exchange(ref _disposed, 1) == 0)
			{
				try
				{
					_handlerTimer.Dispose();
				}
				catch
				{
				}
				SkillsImpl.Dispose();
				((ScriptBoostImpl)Boosts).Dispose();
				FlashImpl.Dispose();
				EventsImpl.ClearHandlers();
				HandlersImpl.Clear();
			}
		}
	}
}
