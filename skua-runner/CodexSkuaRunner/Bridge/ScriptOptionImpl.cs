using System;
using System.Collections.Immutable;
using System.ComponentModel;
using CodexSkuaRunner.Ipc;
using Skua.Core.Interfaces;
using Skua.Core.Models;

namespace CodexSkuaRunner.Bridge
{
	public sealed class ScriptOptionImpl : IScriptOption, INotifyPropertyChanged
	{
		private readonly IpcClient _ipc;

		private bool _infRange;

		private bool _provoke;

		private bool _aggroAll;

		private bool _magnet;

		private bool _lagKiller;

		private bool _hidePlayers;

		private bool _skipCutscenes;

		private bool _disableFx;

		public ImmutableDictionary<string, Func<object>> OptionDictionary { get; }

		public int ReloginTryDelay { get; set; } = 3000;

		public int LoginTimeout { get; set; } = 15000;

		public bool AcceptACDrops { get; set; }

		public bool AcceptAllDrops { get; set; }

		public bool RejectAllDrops { get; set; }

		public bool AggroAllMonsters
		{
			get
			{
				return _aggroAll;
			}
			set
			{
				_aggroAll = value;
				Sync("AggroAll", value);
			}
		}

		public bool AggroMonsters
		{
			get
			{
				return _provoke;
			}
			set
			{
				_provoke = value;
				Sync("Provoke", value);
			}
		}

		public bool AttackWithoutTarget { get; set; }

		public bool AutoRelogin { get; set; }

		public bool AutoReloginAny { get; set; }

		public bool RetryRelogin { get; set; }

		public string CustomGuild { get; set; } = string.Empty;

		public string CustomName { get; set; } = string.Empty;

		public bool DisableCollisions { get; set; }

		public bool DisableDeathAds { get; set; } = true;

		public bool DisableFX
		{
			get
			{
				return _disableFx;
			}
			set
			{
				_disableFx = value;
				Sync("DisableAnimations", value);
			}
		}

		public int MaximumTries { get; set; } = 20;

		public int ActionDelay { get; set; } = 700;

		public int GuildColor { get; set; }

		public bool HidePlayers
		{
			get
			{
				return _hidePlayers;
			}
			set
			{
				_hidePlayers = value;
				Sync("HidePlayers", value);
			}
		}

		public int HuntBuffer { get; set; } = 1;

		public int HuntDelay { get; set; } = 1000;

		public bool InfiniteRange
		{
			get
			{
				return _infRange;
			}
			set
			{
				_infRange = value;
				Sync("InfiniteRange", value);
			}
		}

		public bool LagKiller
		{
			get
			{
				return _lagKiller;
			}
			set
			{
				_lagKiller = value;
				Sync("LagKiller", value);
			}
		}

		public int LoadTimeout { get; set; } = 16000;

		public string? ReloginServer { get; set; }

		public bool Magnetise
		{
			get
			{
				return _magnet;
			}
			set
			{
				_magnet = value;
				Sync("EnemyMagnet", value);
			}
		}

		public int NameColor { get; set; }

		public bool PrivateRooms { get; set; }

		public bool LogServerWarnings { get; set; } = true;

		public bool LogServerMessages { get; set; }

		public bool RestPackets { get; set; }

		public bool SafeRelogin { get; set; }

		public bool SafeTimings { get; set; } = true;

		public int SetFPS { get; set; } = 60;

		public bool ShowFPS { get; set; }

		public bool SkipCutscenes
		{
			get
			{
				return _skipCutscenes;
			}
			set
			{
				_skipCutscenes = value;
				Sync("SkipCutscenes", value);
			}
		}

		public int WalkSpeed { get; set; } = 8;

		public int PrivateNumber { get; set; } = 100000;

		public int JoinMapTries { get; set; } = 3;

		public int QuestAcceptAndCompleteTries { get; set; } = 20;

		public int ReloginTries { get; set; } = 3;

		public HuntPriorities HuntPriority { get; set; }

		public event PropertyChangedEventHandler? PropertyChanged;

		public ScriptOptionImpl(IpcClient ipc)
		{
			_ipc = ipc;
			OptionDictionary = ImmutableDictionary<string, Func<object>>.Empty;
		}

		private void Sync(string key, object value)
		{
			_ipc.TrySendFireAndForget("options.set", new { key, value });
		}

		public void Reset()
		{
			ResetToDefault();
		}

		public void ResetToDefault()
		{
			InfiniteRange = false;
			AggroMonsters = false;
			AggroAllMonsters = false;
			Magnetise = false;
			LagKiller = false;
			HidePlayers = false;
			SkipCutscenes = false;
			DisableFX = false;
			ActionDelay = 700;
		}

		public void Save()
		{
		}
	}
}
