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

		private int _joinWarningSeq;

		internal int JoinWarningSeq => Volatile.Read(ref _joinWarningSeq);

		internal bool HasJoinWarningSince(int seq) => Volatile.Read(ref _joinWarningSeq) != seq;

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
				if (string.IsNullOrWhiteSpace(packet))
				{
					return;
				}
				packet = packet.Trim();
				if (packet[0] == '{')
				{
					if (!EventsImpl.HasJsonPacketListeners)
					{
						return;
					}
					JObject value = JObject.Parse(packet);
					if (EventsImpl.HasExtensionPacket)
					{
						JObject packet2 = new JObject { ["params"] = new JObject
						{
							["type"] = "json",
							["dataObj"] = value
						} };
						ThreadPool.QueueUserWorkItem(_ => EventsImpl.RaiseExtensionPacket(packet2));
					}
					DispatchTypedJsonEvents(value);
				}
				else if (packet.StartsWith("%xt%", StringComparison.Ordinal))
				{
					string[] parts = packet.Trim('%').Split('%');
					if (parts.Length >= 2)
					{
						string cmd = parts[1];
						if (parts.Length >= 4 && string.Equals(cmd, "warning", StringComparison.OrdinalIgnoreCase))
						{
							string msg = parts[3].ToLowerInvariant();
							if (msg.Contains("is not available") ||
								msg.Contains("locked until") ||
								msg.Contains("membership-only") ||
								msg.Contains("cannot join") ||
								msg.Contains("does not exist") ||
								msg.Contains("not allowed") ||
								msg.Contains("house item from") ||
								msg.Contains("room is full") ||
								msg.Contains("cannot travel"))
							{
								Interlocked.Increment(ref _joinWarningSeq);
							}
							if (EventsImpl.HasCounterAttack && msg.Contains("counter attack"))
							{
								bool faded = msg.Contains("fade") || msg.Contains("no longer");
								ThreadPool.QueueUserWorkItem(_ => EventsImpl.RaiseCounterAttack(faded));
							}
						}
						else if (parts.Length >= 4 && EventsImpl.HasPlayerAFK &&
							string.Equals(cmd, "server", StringComparison.OrdinalIgnoreCase) &&
							parts[3].IndexOf("away from keyboard", StringComparison.OrdinalIgnoreCase) >= 0)
						{
							ThreadPool.QueueUserWorkItem(_ => EventsImpl.RaisePlayerAFK());
						}

						if (EventsImpl.HasExtensionPacket)
						{
							JArray dataObj = new JArray();
							for (int i = 1; i < parts.Length; i++)
							{
								dataObj.Add(parts[i]);
							}
							JObject packet2 = new JObject { ["params"] = new JObject
							{
								["type"] = "str",
								["dataObj"] = dataObj
							} };
							ThreadPool.QueueUserWorkItem(_ => EventsImpl.RaiseExtensionPacket(packet2));
						}
					}
				}
			}
			catch
			{
			}
		}

		private void DispatchTypedJsonEvents(JObject root)
		{
			JObject? o = root["b"]?["o"] as JObject ?? root;
			string? cmd = o["cmd"]?.Value<string>();
			if (string.IsNullOrEmpty(cmd))
			{
				return;
			}
			switch (cmd)
			{
				case "moveToArea":
					if (EventsImpl.HasMapChanged)
					{
						string? mapName = o["strMapName"]?.Value<string>();
						if (!string.IsNullOrEmpty(mapName))
						{
							ThreadPool.QueueUserWorkItem(_ => EventsImpl.RaiseMapChanged(mapName));
						}
					}
					break;
				case "event":
					if (EventsImpl.HasRunToArea)
					{
						string? zone = o["args"]?["zoneSet"]?.Value<string>();
						if (zone != null)
						{
							ThreadPool.QueueUserWorkItem(_ => EventsImpl.RaiseRunToArea(zone));
						}
					}
					break;
				case "acceptQuest":
					if (EventsImpl.HasQuestAccepted && o["bSuccess"]?.Value<int>() == 1 &&
						int.TryParse(o["QuestID"]?.ToString(), out int acceptedId))
					{
						ThreadPool.QueueUserWorkItem(_ => EventsImpl.RaiseQuestAccepted(acceptedId));
					}
					break;
				case "ccqr":
					if (EventsImpl.HasQuestTurnedIn && o["bSuccess"]?.Value<int>() == 1 &&
						int.TryParse(o["QuestID"]?.ToString(), out int completedId))
					{
						ThreadPool.QueueUserWorkItem(_ => EventsImpl.RaiseQuestTurnedIn(completedId));
					}
					break;
				case "dropItem":
					if (EventsImpl.HasItemDropped && o["items"] is JObject items)
					{
						foreach (JProperty prop in items.Properties())
						{
							Skua.Core.Models.Items.ItemBase? item = prop.Value.ToObject<Skua.Core.Models.Items.ItemBase>();
							if (item != null)
							{
								ThreadPool.QueueUserWorkItem(_ => EventsImpl.RaiseItemDropped(item, false, item.Quantity));
							}
						}
					}
					break;
				case "ct":
					if (EventsImpl.HasMonsterKilled && o["m"] is JObject monsters)
					{
						foreach (JProperty prop in monsters.Properties())
						{
							if (int.TryParse(prop.Name, out int monMapId) &&
								prop.Value?["intHP"] != null &&
								prop.Value["intHP"]!.Value<int>() == 0)
							{
								ThreadPool.QueueUserWorkItem(_ => EventsImpl.RaiseMonsterKilled(monMapId));
							}
						}
					}
					if (EventsImpl.HasPlayerDeath && o["p"] is JObject players)
					{
						string? myName = null;
						lock (_snapshotLock)
						{
							myName = _cachedSnapshot?["username"]?.Value<string>();
						}
						if (!string.IsNullOrEmpty(myName))
						{
							foreach (JProperty prop in players.Properties())
							{
								if (string.Equals(prop.Name, myName, StringComparison.OrdinalIgnoreCase))
								{
									JToken? hp = prop.Value?["intHP"];
									JToken? state = prop.Value?["intState"];
									if ((hp != null && hp.Value<int>() == 0) || (state != null && state.Value<int>() == 0))
									{
										ThreadPool.QueueUserWorkItem(_ => EventsImpl.RaisePlayerDeath());
									}
									break;
								}
							}
						}
					}
					if (EventsImpl.HasCounterAttack)
					{
						if (o["anims"] is JArray anims)
						{
							foreach (JToken anim in anims)
							{
								string? msg = anim?["msg"]?.Value<string>();
								if (!string.IsNullOrEmpty(msg) && msg.IndexOf("counter attack", StringComparison.OrdinalIgnoreCase) >= 0)
								{
									bool faded = msg.IndexOf("fade", StringComparison.OrdinalIgnoreCase) >= 0 ||
										msg.IndexOf("no longer", StringComparison.OrdinalIgnoreCase) >= 0;
									ThreadPool.QueueUserWorkItem(_ => EventsImpl.RaiseCounterAttack(faded));
								}
							}
						}
						if (o["a"] is JArray auras)
						{
							foreach (JToken aura in auras)
							{
								string? auraName = aura?["aura"]?["nam"]?.Value<string>() ?? aura?["auras"]?.First?["nam"]?.Value<string>();
								if (!string.IsNullOrEmpty(auraName) && auraName.IndexOf("counter", StringComparison.OrdinalIgnoreCase) >= 0)
								{
									bool faded = string.Equals(aura?["cmd"]?.Value<string>(), "aura-", StringComparison.OrdinalIgnoreCase);
									ThreadPool.QueueUserWorkItem(_ => EventsImpl.RaiseCounterAttack(faded));
								}
							}
						}
					}
					break;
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
