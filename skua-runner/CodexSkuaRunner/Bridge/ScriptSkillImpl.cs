using System;
using System.Threading;
using Skua.Core.Interfaces;
using Skua.Core.Models.Skills;

namespace CodexSkuaRunner.Bridge
{
	public sealed class ScriptSkillImpl(ScriptInterfaceImpl bot) : IScriptSkill, IDisposable
	{
        private sealed class DefaultSkillProvider(ScriptInterfaceImpl owner) : ISkillProvider
        {
            private readonly object gate = new();
            private string[] steps = { "1", "2", "3", "4" };
            private int cursor;
            private string current = "";
            public bool Configured { get; private set; }
            public bool ResetOnTarget { get; set; } = true;
            public int SkillCount { get { lock (gate) return steps.Length; } }

            public (int, int) GetNextSkill()
            {
                lock (gate)
                {
                    current = steps[cursor];
                    cursor = (cursor + 1) % steps.Length;
                    return (current[0] - '0', 0);
                }
            }

            public void OnPlayerDeath() => Stop();
            public bool OnTargetReset() { if (ResetOnTarget) Stop(); return ResetOnTarget; }
            public void Stop() { lock (gate) cursor = 0; }

            public bool? ShouldUseSkill(int index, bool canUse)
            {
                string step;
                lock (gate) step = current;
                if (step.Length <= 1) return canUse;
                bool hp = step[1] == 'H';
                int max = hp ? owner.Player.MaxHealth : owner.Player.MaxMana;
                int value = hp ? owner.Player.Health : owner.Player.Mana;
                if (max <= 0) return null;
                double percent = 100.0 * value / max;
                int threshold = int.Parse(step.Substring(3));
                if (step[2] == '<' ? percent >= threshold : percent <= threshold) return null;
                return canUse;
            }

            public void Load(string skills)
            {
                if (System.IO.File.Exists(skills)) skills = System.IO.File.ReadAllText(skills);
                var parsed = System.Text.RegularExpressions.Regex.Replace(skills.ToUpperInvariant(), @"\s+", "")
                    .Split(new[] { '|', ',' }, StringSplitOptions.RemoveEmptyEntries);
                if (parsed.Length == 0 || Array.Exists(parsed, s =>
                    !System.Text.RegularExpressions.Regex.IsMatch(s, @"^[0-5]([HM][<>][0-9]{1,3})?$")))
                {
                    Console.WriteLine("[Skua] Unsupported rotation. Keeping previous provider.");
                    return;
                }
                lock (gate) { steps = parsed; cursor = 0; current = ""; Configured = true; }
            }

            public void Save(string file)
            {
                string text;
                lock (gate) text = string.Join(" | ", steps);
                System.IO.File.WriteAllText(file, text);
            }
        }

		private Timer? _timer;

		private ISkillProvider? _active;
        private bool _hadTarget;
        private bool _dead;
        private long _waitingSince;
        private int? _waiting;
        private int _timeout = -1;
        private bool _milliseconds;
        private bool Custom => OverrideProvider != null || ((DefaultSkillProvider)BaseProvider).Configured;

		private volatile bool _paused;

		private int _skillTickBusy;

		public ISkillProvider BaseProvider { get; } = new DefaultSkillProvider(bot);

		public ISkillProvider? OverrideProvider { get; set; }

		public int SkillTimeoutMs
        {
            get => _milliseconds || _timeout <= 0 ? _timeout : (int)Math.Min(int.MaxValue, (long)_timeout * Math.Max(1, SkillInterval));
            set { _milliseconds = true; _timeout = value; }
        }

        public int SkillTimeout
        {
            get => !_milliseconds || _timeout <= 0 ? _timeout : (int)Math.Ceiling(_timeout / (double)Math.Max(1, SkillInterval));
            set { _milliseconds = false; _timeout = value; }
        }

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
			return Math.Max(0, bot.Flash.Call<int>("SkillAvailable", index));
		}

		public int GlobalCooldownRemaining()
        {
            return Math.Max(0, bot.Flash.Call<int>("globalCooldownRemaining"));
		}

		public bool UseSkill(int index)
		{
			if (!CanUseSkill(index))
			{
				return false;
			}
			return bot.Flash.Call<bool>("castSelectedSkill", index);
		}

        private void Tick()
        {
            var provider = OverrideProvider ?? BaseProvider;
            if (_active != provider)
            {
                _active = provider;
                _waiting = null;
                _hadTarget = false;
            }
            if (!bot.Player.Alive)
            {
                if (!_dead) provider.OnPlayerDeath();
                _dead = true;
                _waiting = null;
                _hadTarget = false;
                return;
            }
            _dead = false;
            if (!bot.Player.HasTarget)
            {
                if (_hadTarget && provider.ResetOnTarget) provider.OnTargetReset();
                _hadTarget = false;
                _waiting = null;
                return;
            }
            _hadTarget = true;
            int count = Math.Min(provider.SkillCount, 32);
            for (int step = 0; step < count && !_paused && !bot.ShouldExit; step++)
            {
                int index = _waiting ?? provider.GetNextSkill().Item1;
                if (index < 0 || index > 5) { _waiting = null; continue; }
                bool ready = CanUseSkill(index);
                bool? use = provider.ShouldUseSkill(index, ready);
                if (use == false && !ready && SkillUseMode == SkillUseMode.WaitForCooldown)
                {
                    if (_waiting == null) _waitingSince = Environment.TickCount64;
                    _waiting = index;
                    if (SkillTimeoutMs <= 0 || Environment.TickCount64 - _waitingSince < SkillTimeoutMs) return;
                }
                _waiting = null;
                if (use == true && !_paused && !bot.ShouldExit)
                {
                    bot.Flash.Call(Custom ? "castSelectedSkill" : "useSkill", index);
                    return;
                }
                if (!Custom) return;
            }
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
                        if (!_paused && !bot.ShouldExit) Tick();
                    }
                    catch (OperationCanceledException) { }
                    catch (Exception ex) { Console.WriteLine("[Skua] Skill provider: " + ex.Message); }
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
            _waiting = null;
            _active?.Stop();
            _active = null;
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
            BaseProvider.Load(skills);
            _waiting = null;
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
