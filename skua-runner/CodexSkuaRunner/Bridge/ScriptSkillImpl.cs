using System;
using System.Threading;
using Skua.Core.Interfaces;
using Skua.Core.Models.Skills;

namespace CodexSkuaRunner.Bridge
{
	public sealed class ScriptSkillImpl(ScriptInterfaceImpl bot) : IScriptSkill, IDisposable
	{
		private sealed class DefaultSkillProvider : ISkillProvider
		{
			public bool ResetOnTarget { get; set; } = true;

			public int SkillCount { get; } = 4;

			public (int, int) GetNextSkill()
			{
				return (1, 0);
			}

			public void OnPlayerDeath()
			{
			}

			public bool OnTargetReset()
			{
				return false;
			}

			public bool? ShouldUseSkill(int index, bool canUse)
			{
				return canUse;
			}

			public void Stop()
			{
			}

			public void Load(string skills)
			{
			}

			public void Save(string file)
			{
			}
		}

		private Timer? _timer;

		private int _skillIndex = 1;

		private volatile bool _paused;

		private int _skillTickBusy;

		public ISkillProvider BaseProvider { get; } = new DefaultSkillProvider();

		public ISkillProvider? OverrideProvider { get; set; }

		public int SkillTimeoutMs { get; set; } = -1;

		public int SkillTimeout { get; set; } = -1;

		public int SkillInterval { get; set; } = 150;

		public bool TimerRunning
		{
			get
			{
				if (_timer != null)
				{
					return !_paused;
				}
				return false;
			}
		}

		public SkillUseMode SkillUseMode { get; set; }

		public bool CanUseSkill(int index)
		{
			return bot.Flash.Call<bool>("canUseSkill", new object[1] { index });
		}

		public int SkillCooldownRemaining(int index)
		{
			return 0;
		}

		public int GlobalCooldownRemaining()
		{
			return 0;
		}

		public bool UseSkill(int index)
		{
			if (!CanUseSkill(index))
			{
				return false;
			}
			bot.Flash.Call("useSkill", index);
			return true;
		}

		public void Start()
		{
			_paused = false;
			if (_timer != null)
			{
				return;
			}
			_timer = new Timer((object? _) =>
			{
				if (Interlocked.Exchange(ref _skillTickBusy, 1) == 0)
				{
					try
					{
						if (!_paused && !bot.ShouldExit && bot.Player.HasTarget)
						{
							UseSkill(_skillIndex);
							_skillIndex = ((_skillIndex >= 4) ? 1 : (_skillIndex + 1));
						}
					}
					catch (OperationCanceledException)
					{
						Console.WriteLine("[Skua] Skill tick cancelled; retrying on next interval.");
					}
					finally
					{
						Interlocked.Exchange(ref _skillTickBusy, 0);
					}
				}
			}, null, 0, Math.Max(100, SkillInterval));
		}

		public void Stop()
		{
			_paused = true;
			_timer?.Dispose();
			_timer = null;
		}

		public void Pause()
		{
			_paused = true;
		}

		public void Resume()
		{
			_paused = false;
		}

		public void LoadAdvanced(string skills, int skillTimeout = -1, SkillUseMode skillMode = SkillUseMode.UseIfAvailable)
		{
			SkillTimeout = skillTimeout;
			SkillUseMode = skillMode;
		}

		public void LoadAdvanced(string className, bool autoEquip, ClassUseMode useMode = ClassUseMode.Base)
		{
			if (autoEquip)
			{
				bot.Inventory.EquipItem(className);
			}
		}

		public void LoadAdvanced(string className, string mode, bool autoEquip = true)
		{
			if (autoEquip)
			{
				bot.Inventory.EquipItem(className);
			}
		}

		public void SetProvider(ISkillProvider provider)
		{
			OverrideProvider = provider;
		}

		public void UseBaseProvider()
		{
			OverrideProvider = null;
		}

		public void Dispose()
		{
			Stop();
		}
	}
}
