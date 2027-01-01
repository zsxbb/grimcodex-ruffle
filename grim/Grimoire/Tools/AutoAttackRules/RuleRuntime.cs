using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Grimoire.Tools.AutoAttackRules
{
    public sealed class AuraData
    {
        public string Name { get; set; } = string.Empty;
        public bool Active { get; set; }
        public double? Stacks { get; set; }
        public double? DurationSec { get; set; }
        public double? RemainingSec { get; set; }
        public double? RemainingPct { get; set; }
        public bool Known { get; set; } = true;
    }

    public sealed class SlotSnapshot
    {
        /// <summary>1-based in-game slot number (1..6; slot 1 = active[0]).</summary>
        public int Slot { get; set; }
        public bool Exists { get; set; }
        public bool Usable { get; set; }
        public bool Ready { get; set; }
        public bool Locked { get; set; }
        public double? CooldownMs { get; set; }
        public double? ManaCost { get; set; }
        public string Name { get; set; } = string.Empty;
        public string TargetType { get; set; } = string.Empty;
        public bool Known { get; set; } = true;
    }

    public sealed class RuntimeSnapshot
    {
        public long TimestampMs { get; set; }

        public bool SelfKnown { get; set; } = true;
        public double? SelfHp { get; set; }
        public double? SelfHpMax { get; set; }
        public double? SelfMp { get; set; }
        public double? SelfMpMax { get; set; }
        public bool? SelfAlive { get; set; }
        public bool? SelfInCombat { get; set; }

        public bool TargetAvailable { get; set; }
        public bool TargetKnown { get; set; } = true;
        public string TargetId { get; set; } = string.Empty;
        public string TargetName { get; set; } = string.Empty;
        public double? TargetHp { get; set; }
        public double? TargetHpMax { get; set; }
        public bool? TargetAlive { get; set; }

        public bool SelfAurasAvailable { get; set; } = true;
        public bool TargetAurasAvailable { get; set; } = true;
        public Dictionary<string, AuraData> SelfAuras { get; set; } = new Dictionary<string, AuraData>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, AuraData> TargetAuras { get; set; } = new Dictionary<string, AuraData>(StringComparer.OrdinalIgnoreCase);

        public Dictionary<int, SlotSnapshot> Slots { get; set; } = new Dictionary<int, SlotSnapshot>();

        public double? SelfHpPct => (SelfHp.HasValue && SelfHpMax.HasValue && SelfHpMax.Value > 0)
            ? Math.Max(0, Math.Min(100, SelfHp.Value / SelfHpMax.Value * 100.0))
            : (double?)null;

        public double? SelfMpPct => (SelfMp.HasValue && SelfMpMax.HasValue && SelfMpMax.Value > 0)
            ? Math.Max(0, Math.Min(100, SelfMp.Value / SelfMpMax.Value * 100.0))
            : (double?)null;

        public double? TargetHpPct => (TargetHp.HasValue && TargetHpMax.HasValue && TargetHpMax.Value > 0)
            ? Math.Max(0, Math.Min(100, TargetHp.Value / TargetHpMax.Value * 100.0))
            : (double?)null;

        public SlotSnapshot GetSlot(int slot)
        {
            return Slots != null && Slots.TryGetValue(slot, out var s) ? s : null;
        }

        public AuraData FindAura(bool isSelf, string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return null;
            var dict = isSelf ? SelfAuras : TargetAuras;
            if (dict == null) return null;
            if (dict.TryGetValue(name, out var exact)) return exact;
            string needle = name.Replace(" ", string.Empty).ToLowerInvariant();
            foreach (var kv in dict)
            {
                if (kv.Key != null && kv.Key.Replace(" ", string.Empty).ToLowerInvariant() == needle)
                    return kv.Value;
            }
            return null;
        }
    }

    public sealed class CastAttemptResult
    {
        public bool Succeeded { get; set; }
        public string Reason { get; set; } = string.Empty;

        public static CastAttemptResult Ok() => new CastAttemptResult { Succeeded = true };
        public static CastAttemptResult Fail(string reason) => new CastAttemptResult { Succeeded = false, Reason = reason ?? "cast gagal" };
    }

    public interface IRuntimeCastAdapter
    {
        CastAttemptResult TryCast(int slot, RuntimeSnapshot snapshot);
    }

    public enum EvalState
    {
        False = 0,
        True = 1,
        Unknown = 2
    }

    public sealed class EvalResult
    {
        public EvalState State { get; set; }
        public string Reason { get; set; } = string.Empty;
        public string AuraName { get; set; }
        public double? ActualValue { get; set; }
        public double? ThresholdValue { get; set; }
        public string Unit { get; set; }

        public bool IsTrue => State == EvalState.True;
        public bool IsUnknown => State == EvalState.Unknown;

        public static EvalResult True() => new EvalResult { State = EvalState.True };
        public static EvalResult False(string reason = "") => new EvalResult { State = EvalState.False, Reason = reason };
        public static EvalResult Unknown(string reason) => new EvalResult { State = EvalState.Unknown, Reason = reason };
    }

    public sealed class RuleEvent
    {
        public string Type { get; set; }
        public int? Slot { get; set; }
        public string Aura { get; set; }
        public string Phase { get; set; }
        public string Detail { get; set; }
    }

    public sealed class StepDecision
    {
        public string ActivePhase { get; set; } = string.Empty;
        public string SelectedRule { get; set; } = string.Empty;
        public int? CastSlot { get; set; }
        public bool? CastSucceeded { get; set; }
        public string HoldReason { get; set; } = string.Empty;
        public string ActiveLock { get; set; } = string.Empty;
        public int? SuggestedDelayMs { get; set; }
        public List<string> Logs { get; } = new List<string>();
        public List<RuleEvent> Events { get; } = new List<RuleEvent>();
    }

    public sealed class RuleEngine
    {
        private sealed class ActiveLockState
        {
            public string Name { get; set; }
            public int Slot { get; set; }
            public long CreatedAtMs { get; set; }
            public double? ExpireAfterSec { get; set; }
            public ConditionNode CancelWhen { get; set; }
            public bool ClearOnComplete { get; set; } = true;
            public string OnFail { get; set; } = "retry";
            public int MaxRetries { get; set; } = 2;
            public int RetriesUsed { get; set; }
            public long NextRetryAtMs { get; set; }
        }

        private sealed class SequenceState
        {
            public string RuleId { get; set; }
            public int StepIndex { get; set; }
            public int RepeatsDone { get; set; }
            public bool InFinishAction { get; set; }
            public int RetriesUsed { get; set; }
            public long NextRetryAtMs { get; set; }
            public int FinishRetriesUsed { get; set; }
            public long FinishNextRetryAtMs { get; set; }
        }

        private sealed class TimerState
        {
            public bool Running { get; set; }
            public long StartedAtMs { get; set; }
        }

        private readonly AutoAttackRulePreset _preset;
        private readonly Dictionary<string, PhaseDefinition> _phaseMap = new Dictionary<string, PhaseDefinition>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, int> _counters = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, TimerState> _timers = new Dictionary<string, TimerState>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, int> _ruleRetries = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, long> _ruleNextRetryAt = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, SequenceState> _sequences = new Dictionary<string, SequenceState>(StringComparer.OrdinalIgnoreCase);

        private readonly Dictionary<string, bool> _prevSelfActive = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, bool> _prevTargetActive = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        private bool _hadSelfAurasAvailable;
        private bool _hadTargetAurasAvailable;
        private bool _started;
        private string _lastTargetKey = string.Empty;
        private ActiveLockState _activeLock;
        private long _waitUntilMs;

        public string ActivePhaseId { get; private set; } = string.Empty;
        public string LastSelectedRule { get; private set; } = string.Empty;
        public string LastHoldReason { get; private set; } = string.Empty;
        public string ActiveLockSummary => _activeLock != null ? $"{_activeLock.Name ?? "lock"} -> slot {_activeLock.Slot}" : string.Empty;

        public RuleEngine(AutoAttackRulePreset preset)
        {
            _preset = preset ?? throw new ArgumentNullException(nameof(preset));
            if (_preset.Phases != null)
            {
                foreach (var p in _preset.Phases)
                {
                    if (p != null && !string.IsNullOrWhiteSpace(p.Id))
                        _phaseMap[p.Id.Trim()] = p;
                }
            }

            if (_preset.Counters != null)
            {
                foreach (var c in _preset.Counters)
                    if (c != null && !string.IsNullOrWhiteSpace(c.Name))
                        _counters[c.Name.Trim()] = c.Initial;
            }
            if (_preset.Timers != null)
            {
                foreach (var t in _preset.Timers)
                    if (t != null && !string.IsNullOrWhiteSpace(t.Name))
                        _timers[t.Name.Trim()] = new TimerState();
            }
        }

        public int GetCounterValue(string name)
        {
            return !string.IsNullOrWhiteSpace(name) && _counters.TryGetValue(name.Trim(), out int v) ? v : 0;
        }

        public bool IsTimerRunning(string name)
        {
            return !string.IsNullOrWhiteSpace(name) && _timers.TryGetValue(name.Trim(), out var t) && t.Running;
        }

        public double GetTimerElapsedSec(string name, long nowMs)
        {
            if (string.IsNullOrWhiteSpace(name) || !_timers.TryGetValue(name.Trim(), out var t) || !t.Running)
                return 0;
            return Math.Max(0, (nowMs - t.StartedAtMs) / 1000.0);
        }

        public StepDecision Start(RuntimeSnapshot snapshot)
        {
            var dec = new StepDecision();
            _started = true;
            _lastTargetKey = MakeTargetKey(snapshot);
            SeedPreviousAuras(snapshot);

            string chosen = ChooseInitialPhase(snapshot);
            if (!string.IsNullOrEmpty(chosen))
            {
                TransitionToPhase(chosen, snapshot, dec, "fase awal dari kondisi aktual");
            }
            else if (!string.IsNullOrWhiteSpace(_preset.DefaultPhase) && _phaseMap.ContainsKey(_preset.DefaultPhase.Trim()))
            {
                TransitionToPhase(_preset.DefaultPhase.Trim(), snapshot, dec, "fase default");
            }
            else if (_preset.Phases != null && _preset.Phases.Count > 0)
            {
                TransitionToPhase(_preset.Phases[0].Id.Trim(), snapshot, dec, "fase pertama");
            }

            DispatchEvent(new RuleEvent { Type = "auto_started", Phase = ActivePhaseId }, snapshot, dec);
            dec.ActivePhase = ActivePhaseId;
            dec.ActiveLock = ActiveLockSummary;
            return dec;
        }

        public StepDecision Step(RuntimeSnapshot snapshot, IRuntimeCastAdapter adapter)
        {
            if (snapshot == null) throw new ArgumentNullException(nameof(snapshot));
            if (adapter == null) throw new ArgumentNullException(nameof(adapter));

            if (!_started)
            {
                var startDec = Start(snapshot);
                var nextDec = StepInternal(snapshot, adapter);
                nextDec.Logs.InsertRange(0, startDec.Logs);
                nextDec.Events.InsertRange(0, startDec.Events);
                return nextDec;
            }
            return StepInternal(snapshot, adapter);
        }

        private StepDecision StepInternal(RuntimeSnapshot snapshot, IRuntimeCastAdapter adapter)
        {
            var dec = new StepDecision();
            long now = snapshot.TimestampMs;

            // 1. Target-change detection: reset target-scoped state only, preserve self state.
            string curTargetKey = MakeTargetKey(snapshot);
            if (snapshot.TargetAvailable && !string.IsNullOrEmpty(curTargetKey) && curTargetKey != _lastTargetKey)
            {
                string prev = _lastTargetKey;
                _lastTargetKey = curTargetKey;
                ResetScope("target", now);
                _prevTargetActive.Clear();
                _hadTargetAurasAvailable = false;
                if (!string.IsNullOrEmpty(prev))
                {
                    dec.Logs.Add($"Target berganti ({prev} -> {curTargetKey}); state milik target di-reset, status diri sendiri dipertahankan.");
                    DispatchEvent(new RuleEvent { Type = "target_changed", Detail = curTargetKey }, snapshot, dec);
                }
            }
            else if (!snapshot.TargetAvailable)
            {
                _prevTargetActive.Clear();
                _hadTargetAurasAvailable = false;
            }

            // 2. Aura started/ended detection (only when BOTH previous & current reads succeeded).
            DetectAuraEvents(snapshot, true, dec);
            DetectAuraEvents(snapshot, false, dec);

            // 3. Respect explicit wait timer.
            if (now < _waitUntilMs)
            {
                dec.ActivePhase = ActivePhaseId;
                dec.ActiveLock = ActiveLockSummary;
                dec.HoldReason = $"Menunggu jeda {(_waitUntilMs - now)} ms.";
                dec.SuggestedDelayMs = (int)Math.Min(250, _waitUntilMs - now);
                LastHoldReason = dec.HoldReason;
                return dec;
            }

            // 4. Phase exit / enter checks.
            EvaluatePhaseTransitions(snapshot, dec);

            // 5. Evaluate active lock expiration / cancellation before acting.
            if (_activeLock != null)
            {
                double elapsedSec = Math.Max(0, (now - _activeLock.CreatedAtMs) / 1000.0);
                if (_activeLock.ExpireAfterSec.HasValue && elapsedSec >= _activeLock.ExpireAfterSec.Value)
                {
                    dec.Logs.Add($"Kunci aksi slot {_activeLock.Slot} dilepas (kedaluwarsa {elapsedSec:0.#} dtk).");
                    _activeLock = null;
                }
                else if (_activeLock.CancelWhen != null && EvaluateCondition(_activeLock.CancelWhen, snapshot, now).IsTrue)
                {
                    dec.Logs.Add($"Kunci aksi slot {_activeLock.Slot} dilepas (syarat batal terpenuhi).");
                    _activeLock = null;
                }
            }

            // 6. If an action lock is active, run its paired slot before normal filler rules.
            if (_activeLock != null)
            {
                bool handledLock = TryExecuteLock(snapshot, adapter, dec);
                if (handledLock)
                {
                    FinalizeDecision(dec);
                    return dec;
                }
            }

            // 7. Gather candidate rules (global + active phase) ordered by highest priority first.
            var candidates = new List<RuleDefinition>();
            if (_preset.GlobalRules != null)
                candidates.AddRange(_preset.GlobalRules.Where(r => r != null && r.Enabled));
            if (!string.IsNullOrEmpty(ActivePhaseId) && _phaseMap.TryGetValue(ActivePhaseId, out var curPhase) && curPhase.Rules != null)
                candidates.AddRange(curPhase.Rules.Where(r => r != null && r.Enabled));

            var holdNotes = new List<string>();
            foreach (var rule in candidates.OrderByDescending(r => r.Priority))
            {
                // Event-only rules fire via DispatchEvent, not tick polling.
                if (!string.IsNullOrWhiteSpace(rule.OnEvent))
                    continue;

                if (rule.When != null)
                {
                    var cond = EvaluateCondition(rule.When, snapshot, now);
                    if (cond.IsUnknown)
                    {
                        holdNotes.Add($"Aturan '{LabelOf(rule)}' ditahan: {cond.Reason}");
                        continue;
                    }
                    if (!cond.IsTrue)
                        continue;
                }

                // Rule condition passed: try executing its actions.
                var execOutcome = TryExecuteRule(rule, snapshot, adapter, dec);
                if (execOutcome == ExecOutcome.Acted)
                {
                    dec.SelectedRule = LabelOf(rule);
                    LastSelectedRule = dec.SelectedRule;
                    FinalizeDecision(dec);
                    return dec;
                }
                if (execOutcome == ExecOutcome.Held)
                {
                    if (!string.IsNullOrEmpty(dec.HoldReason))
                        holdNotes.Add(dec.HoldReason);
                    dec.HoldReason = string.Empty;
                }
            }

            dec.HoldReason = holdNotes.Count > 0 ? holdNotes[0] : "Tidak ada aturan yang memenuhi syarat saat ini.";
            LastHoldReason = dec.HoldReason;
            FinalizeDecision(dec);
            return dec;
        }

        private enum ExecOutcome
        {
            Skipped = 0,
            Held = 1,
            Acted = 2
        }

        private bool TryExecuteLock(RuntimeSnapshot snapshot, IRuntimeCastAdapter adapter, StepDecision dec)
        {
            var lk = _activeLock;
            long now = snapshot.TimestampMs;
            if (now < lk.NextRetryAtMs)
            {
                dec.HoldReason = $"Kunci slot {lk.Slot} menunggu jeda coba ulang ({lk.NextRetryAtMs - now} ms).";
                dec.SelectedRule = $"lock:{lk.Slot}";
                return true;
            }

            // Re-check cancel condition right before casting.
            if (lk.CancelWhen != null && EvaluateCondition(lk.CancelWhen, snapshot, now).IsTrue)
            {
                dec.Logs.Add($"Kunci aksi slot {lk.Slot} dilepas tepat sebelum cast (syarat batal).");
                _activeLock = null;
                return false;
            }

            var slotCheck = CheckSlotCastable(lk.Slot, snapshot);
            if (slotCheck != null)
            {
                dec.HoldReason = $"Kunci aksi slot {lk.Slot} ditahan: {slotCheck}";
                dec.SelectedRule = $"lock:{lk.Slot}";
                return true;
            }

            dec.CastSlot = lk.Slot;
            var res = adapter.TryCast(lk.Slot, snapshot);
            dec.CastSucceeded = res.Succeeded;
            dec.SelectedRule = $"lock:{lk.Slot}";

            if (res.Succeeded)
            {
                dec.Logs.Add($"Kunci aksi slot {lk.Slot} berhasil dicast.");
                DispatchEvent(new RuleEvent { Type = "cast_succeeded", Slot = lk.Slot }, snapshot, dec);
                if (lk.ClearOnComplete)
                    _activeLock = null;
                return true;
            }

            lk.RetriesUsed++;
            dec.Logs.Add($"Kunci aksi slot {lk.Slot} gagal dicast ({lk.RetriesUsed}/{lk.MaxRetries}): {res.Reason}");
            DispatchEvent(new RuleEvent { Type = "cast_failed", Slot = lk.Slot, Detail = res.Reason }, snapshot, dec);
            if (lk.RetriesUsed >= lk.MaxRetries)
            {
                dec.Logs.Add($"Kunci aksi slot {lk.Slot} dilepas setelah melewati batas coba ulang.");
                _activeLock = null;
            }
            else
            {
                lk.NextRetryAtMs = now + GetRetryDelayMs(null);
            }
            return true;
        }

        private ExecOutcome TryExecuteRule(RuleDefinition rule, RuntimeSnapshot snapshot, IRuntimeCastAdapter adapter, StepDecision dec)
        {
            long now = snapshot.TimestampMs;
            var actions = rule.GetActions();
            bool didAnything = false;
            bool didCast = false;

            foreach (var act in actions)
            {
                if (act == null || string.IsNullOrWhiteSpace(act.Type)) continue;
                string t = act.Type.Trim().ToLowerInvariant();

                // After a successful cast in an `actions` array, run trailing side effects
                // (e.g. `lock_next`, `counter_*`, `timer_*`, `set_phase`, `log`) before returning.
                if (didCast && (t == "cast" || t == "sequence"))
                    return ExecOutcome.Acted;

                switch (t)
                {
                    case "none":
                        continue;

                    case "log":
                        if (!string.IsNullOrEmpty(act.Message))
                            dec.Logs.Add(act.Message);
                        didAnything = true;
                        break;

                    case "wait":
                        _waitUntilMs = now + Math.Max(0, act.Ms ?? 0);
                        dec.SuggestedDelayMs = Math.Max(0, act.Ms ?? 0);
                        return ExecOutcome.Acted;

                    case "set_phase":
                        if (!string.IsNullOrWhiteSpace(act.Phase) && _phaseMap.ContainsKey(act.Phase.Trim()))
                        {
                            TransitionToPhase(act.Phase.Trim(), snapshot, dec, $"aturan '{LabelOf(rule)}'");
                            didAnything = true;
                        }
                        break;

                    case "counter_add":
                        if (!string.IsNullOrWhiteSpace(act.Name))
                        {
                            int cur = GetCounterValue(act.Name);
                            _counters[act.Name.Trim()] = cur + (act.Value ?? 1);
                            didAnything = true;
                        }
                        break;

                    case "counter_set":
                        if (!string.IsNullOrWhiteSpace(act.Name))
                        {
                            _counters[act.Name.Trim()] = act.Value ?? 0;
                            didAnything = true;
                        }
                        break;

                    case "counter_reset":
                        if (!string.IsNullOrWhiteSpace(act.Name))
                        {
                            _counters[act.Name.Trim()] = 0;
                            didAnything = true;
                        }
                        break;

                    case "timer_start":
                        if (!string.IsNullOrWhiteSpace(act.Name))
                        {
                            _timers[act.Name.Trim()] = new TimerState { Running = true, StartedAtMs = now };
                            didAnything = true;
                        }
                        break;

                    case "timer_reset":
                        if (!string.IsNullOrWhiteSpace(act.Name))
                        {
                            _timers[act.Name.Trim()] = new TimerState { Running = false, StartedAtMs = 0 };
                            didAnything = true;
                        }
                        break;

                    case "clear_lock":
                        if (_activeLock != null && (string.IsNullOrWhiteSpace(act.Name) || string.Equals(_activeLock.Name, act.Name, StringComparison.OrdinalIgnoreCase)))
                        {
                            _activeLock = null;
                            didAnything = true;
                        }
                        break;

                    case "lock_next":
                        if (act.Slot.HasValue)
                        {
                            ActivateLock(new ActionLockSpec
                            {
                                Name = act.Name,
                                Slot = act.Slot.Value,
                                ExpireAfterSec = act.ExpireAfterSec,
                                CancelWhen = act.CancelWhen,
                                ClearOnComplete = true,
                                OnFail = act.OnFail,
                                MaxRetries = act.MaxRetries
                            }, now, dec);
                            didAnything = true;
                        }
                        break;

                    case "cast":
                        {
                            var res = ExecuteCastAction(rule, act, snapshot, adapter, dec);
                            if (res == ExecOutcome.Held) return ExecOutcome.Held;
                            if (res == ExecOutcome.Acted)
                            {
                                // Only run following side effects (like lock_next) when the cast actually succeeded!
                                if (dec.CastSucceeded != true) return ExecOutcome.Acted;
                                didAnything = true;
                                didCast = true;
                            }
                            break;
                        }

                    case "sequence":
                        {
                            var res = ExecuteSequenceAction(rule, act, snapshot, adapter, dec);
                            if (res == ExecOutcome.Held) return ExecOutcome.Held;
                            if (res == ExecOutcome.Acted)
                            {
                                if (dec.CastSucceeded != true) return ExecOutcome.Acted;
                                didAnything = true;
                                didCast = true;
                            }
                            break;
                        }
                }
            }

            return didAnything ? ExecOutcome.Acted : ExecOutcome.Skipped;
        }

        private ExecOutcome ExecuteCastAction(RuleDefinition rule, RuleAction act, RuntimeSnapshot snapshot, IRuntimeCastAdapter adapter, StepDecision dec)
        {
            if (!act.Slot.HasValue) return ExecOutcome.Skipped;
            int slot = act.Slot.Value;
            long now = snapshot.TimestampMs;
            string rKey = !string.IsNullOrWhiteSpace(rule.Id)
                ? rule.Id
                : (!string.IsNullOrWhiteSpace(rule.Name) ? rule.Name : $"slot:{slot}");

            if (_ruleNextRetryAt.TryGetValue(rKey, out long nextRetry) && now < nextRetry)
            {
                dec.HoldReason = $"Aksi slot {slot} menunggu coba ulang ({nextRetry - now} ms).";
                return ExecOutcome.Held;
            }

            // Re-check rule condition immediately before cast.
            if (rule.When != null)
            {
                var recheck = EvaluateCondition(rule.When, snapshot, now);
                if (!recheck.IsTrue)
                {
                    dec.HoldReason = $"Aksi slot {slot} ditahan saat cek ulang: {recheck.Reason}";
                    return ExecOutcome.Held;
                }
            }

            string slotErr = CheckSlotCastable(slot, snapshot);
            if (slotErr != null)
            {
                dec.HoldReason = $"Aksi slot {slot} ditahan: {slotErr}";
                return ExecOutcome.Held;
            }

            dec.CastSlot = slot;
            var castRes = adapter.TryCast(slot, snapshot);
            dec.CastSucceeded = castRes.Succeeded;

            if (castRes.Succeeded)
            {
                _ruleRetries.Remove(rKey);
                _ruleNextRetryAt.Remove(rKey);
                dec.Logs.Add($"Aturan '{LabelOf(rule)}' berhasil cast slot {slot}.");
                DispatchEvent(new RuleEvent { Type = "cast_succeeded", Slot = slot }, snapshot, dec);
                if (act.LockNext != null)
                    ActivateLock(act.LockNext, now, dec);
                return ExecOutcome.Acted;
            }

            int maxRetries = act.MaxRetries ?? (_preset.RuntimeOptions?.MaxRetries ?? 2);
            int used = (_ruleRetries.TryGetValue(rKey, out int u) ? u : 0) + 1;
            _ruleRetries[rKey] = used;
            dec.Logs.Add($"Aturan '{LabelOf(rule)}' gagal cast slot {slot} (percobaan {used}/{Math.Max(1, maxRetries)}): {castRes.Reason}");
            DispatchEvent(new RuleEvent { Type = "cast_failed", Slot = slot, Detail = castRes.Reason }, snapshot, dec);

            if (used < maxRetries)
            {
                _ruleNextRetryAt[rKey] = now + GetRetryDelayMs(act.RetryDelayMs);
                dec.HoldReason = $"Slot {slot} gagal dicast ({used}/{maxRetries}), akan dicoba ulang.";
                return ExecOutcome.Acted;
            }

            _ruleRetries.Remove(rKey);
            _ruleNextRetryAt.Remove(rKey);
            ApplyFailPolicy(act.OnFail, act.FallbackSlot, act.FallbackPhase, snapshot, adapter, dec, $"slot {slot}");
            return ExecOutcome.Acted;
        }

        private ExecOutcome ExecuteSequenceAction(RuleDefinition rule, RuleAction act, RuntimeSnapshot snapshot, IRuntimeCastAdapter adapter, StepDecision dec)
        {
            if (act.Steps == null || act.Steps.Count == 0) return ExecOutcome.Skipped;
            long now = snapshot.TimestampMs;
            string seqKey = !string.IsNullOrWhiteSpace(rule.Id) ? rule.Id : $"seq:{rule.GetHashCode()}";

            if (!_sequences.TryGetValue(seqKey, out var st))
            {
                st = new SequenceState { RuleId = seqKey };
                _sequences[seqKey] = st;
            }

            // Decide if loop condition says it's time to run finishAction.
            bool shouldFinish = false;
            string finishHoldReason = string.Empty;
            if (!st.InFinishAction)
            {
                if (act.RepeatUntil != null)
                {
                    var u = EvaluateCondition(act.RepeatUntil, snapshot, now);
                    if (u.IsUnknown)
                    {
                        dec.HoldReason = $"Aksi penutup ditahan karena data tidak tersedia: {u.Reason}";
                        return ExecOutcome.Held;
                    }
                    if (u.IsTrue)
                    {
                        shouldFinish = true;
                    }
                    else
                    {
                        finishHoldReason = BuildFinishHoldReason(u);
                    }
                }
                else if (act.RepeatWhile != null)
                {
                    var w = EvaluateCondition(act.RepeatWhile, snapshot, now);
                    if (w.IsUnknown)
                    {
                        dec.HoldReason = $"Pengulangan/penutup ditahan karena data tidak tersedia: {w.Reason}";
                        return ExecOutcome.Held;
                    }
                    if (!w.IsTrue)
                    {
                        shouldFinish = true;
                    }
                    else
                    {
                        finishHoldReason = BuildFinishHoldReason(w);
                    }
                }
                else if (act.MaxRepeats.HasValue && st.RepeatsDone >= act.MaxRepeats.Value)
                {
                    shouldFinish = true;
                }
            }

            if (shouldFinish)
                st.InFinishAction = true;

            if (st.InFinishAction)
            {
                if (act.FinishAction == null)
                {
                    if (act.ResetOnFinish) _sequences.Remove(seqKey);
                    return ExecOutcome.Skipped;
                }

                if (act.FinishAction.Type.Equals("cast", StringComparison.OrdinalIgnoreCase) && act.FinishAction.Slot.HasValue)
                {
                    int fSlot = act.FinishAction.Slot.Value;
                    if (now < st.FinishNextRetryAtMs)
                    {
                        dec.HoldReason = $"Aksi penutup slot {fSlot} menunggu coba ulang ({st.FinishNextRetryAtMs - now} ms).";
                        return ExecOutcome.Held;
                    }
                    string err = CheckSlotCastable(fSlot, snapshot);
                    if (err != null)
                    {
                        dec.HoldReason = $"Aksi penutup slot {fSlot} ditahan: {err}";
                        return ExecOutcome.Held;
                    }

                    dec.CastSlot = fSlot;
                    var fres = adapter.TryCast(fSlot, snapshot);
                    dec.CastSucceeded = fres.Succeeded;
                    if (fres.Succeeded)
                    {
                        dec.Logs.Add($"Aksi penutup '{LabelOf(rule)}' berhasil cast slot {fSlot}.");
                        DispatchEvent(new RuleEvent { Type = "cast_succeeded", Slot = fSlot }, snapshot, dec);
                        if (act.FinishAction.LockNext != null)
                            ActivateLock(act.FinishAction.LockNext, now, dec);
                        if (act.ResetOnFinish)
                            _sequences.Remove(seqKey);
                        return ExecOutcome.Acted;
                    }

                    int fMax = act.FinishAction.MaxRetries ?? (_preset.RuntimeOptions?.MaxRetries ?? 2);
                    st.FinishRetriesUsed++;
                    dec.Logs.Add($"Aksi penutup slot {fSlot} gagal ({st.FinishRetriesUsed}/{Math.Max(1, fMax)}): {fres.Reason}");
                    DispatchEvent(new RuleEvent { Type = "cast_failed", Slot = fSlot, Detail = fres.Reason }, snapshot, dec);
                    if (st.FinishRetriesUsed < fMax)
                    {
                        st.FinishNextRetryAtMs = now + GetRetryDelayMs(act.FinishAction.RetryDelayMs);
                        return ExecOutcome.Acted;
                    }
                    ApplyFailPolicy(act.FinishAction.OnFail, act.FinishAction.FallbackSlot, act.FinishAction.FallbackPhase, snapshot, adapter, dec, $"penutup slot {fSlot}");
                    if (act.ResetOnFinish) _sequences.Remove(seqKey);
                    return ExecOutcome.Acted;
                }

                // Non-cast finish action (e.g., set_phase)
                if (act.FinishAction.Type.Equals("set_phase", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(act.FinishAction.Phase))
                {
                    TransitionToPhase(act.FinishAction.Phase.Trim(), snapshot, dec, $"penutup aturan '{LabelOf(rule)}'");
                    if (act.ResetOnFinish) _sequences.Remove(seqKey);
                    return ExecOutcome.Acted;
                }
            }

            // Record informative hold message for finish action while loop continues.
            if (!string.IsNullOrEmpty(finishHoldReason))
                dec.Logs.Add(finishHoldReason);

            // Advance past any step whose own `when` is currently false.
            int checkedCount = 0;
            while (checkedCount < act.Steps.Count)
            {
                if (st.StepIndex >= act.Steps.Count)
                {
                    st.StepIndex = 0;
                    st.RepeatsDone++;
                }

                var step = act.Steps[st.StepIndex];
                if (step.When != null)
                {
                    var sCond = EvaluateCondition(step.When, snapshot, now);
                    if (sCond.IsUnknown)
                    {
                        dec.HoldReason = $"Langkah slot {step.Slot} ditahan: {sCond.Reason}";
                        return ExecOutcome.Held;
                    }
                    if (!sCond.IsTrue)
                    {
                        st.StepIndex++;
                        checkedCount++;
                        continue;
                    }
                }

                if (now < st.NextRetryAtMs)
                {
                    dec.HoldReason = $"Langkah slot {step.Slot} menunggu coba ulang ({st.NextRetryAtMs - now} ms).";
                    return ExecOutcome.Held;
                }

                string slotErr = CheckSlotCastable(step.Slot, snapshot);
                if (slotErr != null)
                {
                    dec.HoldReason = $"Langkah slot {step.Slot} ditahan: {slotErr}";
                    return ExecOutcome.Held;
                }

                dec.CastSlot = step.Slot;
                var res = adapter.TryCast(step.Slot, snapshot);
                dec.CastSucceeded = res.Succeeded;

                if (res.Succeeded)
                {
                    st.RetriesUsed = 0;
                    st.NextRetryAtMs = 0;
                    dec.Logs.Add($"Urutan '{LabelOf(rule)}' langkah {st.StepIndex + 1}/{act.Steps.Count} berhasil cast slot {step.Slot}.");
                    DispatchEvent(new RuleEvent { Type = "cast_succeeded", Slot = step.Slot }, snapshot, dec);
                    if (step.LockNext != null)
                        ActivateLock(step.LockNext, now, dec);

                    st.StepIndex++;
                    if (st.StepIndex >= act.Steps.Count)
                    {
                        st.StepIndex = 0;
                        st.RepeatsDone++;
                    }
                    return ExecOutcome.Acted;
                }

                // Cast failed: DO NOT advance when advanceOnlyOnConfirm == true.
                int maxRetries = step.MaxRetries ?? act.MaxRetries ?? (_preset.RuntimeOptions?.MaxRetries ?? 2);
                st.RetriesUsed++;
                dec.Logs.Add($"Urutan '{LabelOf(rule)}' slot {step.Slot} gagal ({st.RetriesUsed}/{Math.Max(1, maxRetries)}): {res.Reason}");
                DispatchEvent(new RuleEvent { Type = "cast_failed", Slot = step.Slot, Detail = res.Reason }, snapshot, dec);

                if (!act.AdvanceOnlyOnConfirm)
                {
                    st.RetriesUsed = 0;
                    st.StepIndex++;
                    if (st.StepIndex >= act.Steps.Count) { st.StepIndex = 0; st.RepeatsDone++; }
                    return ExecOutcome.Acted;
                }

                if (st.RetriesUsed < maxRetries)
                {
                    st.NextRetryAtMs = now + GetRetryDelayMs(act.RetryDelayMs);
                    return ExecOutcome.Acted;
                }

                st.RetriesUsed = 0;
                st.NextRetryAtMs = 0;
                string policy = (step.OnFail ?? act.OnFail ?? "skip").ToLowerInvariant();
                if (policy == "skip")
                {
                    st.StepIndex++;
                    if (st.StepIndex >= act.Steps.Count) { st.StepIndex = 0; st.RepeatsDone++; }
                }
                else
                {
                    ApplyFailPolicy(policy, step.FallbackSlot ?? act.FallbackSlot, step.FallbackPhase ?? act.FallbackPhase, snapshot, adapter, dec, $"urutan slot {step.Slot}");
                }
                return ExecOutcome.Acted;
            }

            return ExecOutcome.Held;
        }

        private void ApplyFailPolicy(string policy, int? fallbackSlot, string fallbackPhase, RuntimeSnapshot snapshot, IRuntimeCastAdapter adapter, StepDecision dec, string label)
        {
            string p = (policy ?? "skip").ToLowerInvariant();
            if (p == "fallback_slot" && fallbackSlot.HasValue && CheckSlotCastable(fallbackSlot.Value, snapshot) == null)
            {
                dec.CastSlot = fallbackSlot.Value;
                var fb = adapter.TryCast(fallbackSlot.Value, snapshot);
                dec.CastSucceeded = fb.Succeeded;
                dec.Logs.Add($"Pemulihan {label}: fallback ke slot {fallbackSlot.Value} ({(fb.Succeeded ? "berhasil" : "gagal")}).");
                DispatchEvent(new RuleEvent { Type = fb.Succeeded ? "cast_succeeded" : "cast_failed", Slot = fallbackSlot.Value }, snapshot, dec);
            }
            else if (p == "fallback_phase" && !string.IsNullOrWhiteSpace(fallbackPhase) && _phaseMap.ContainsKey(fallbackPhase.Trim()))
            {
                TransitionToPhase(fallbackPhase.Trim(), snapshot, dec, $"pemulihan kegagalan {label}");
            }
            else
            {
                dec.Logs.Add($"Pemulihan {label}: melewati langkah (policy={p}).");
            }
        }

        private void ActivateLock(ActionLockSpec spec, long nowMs, StepDecision dec)
        {
            _activeLock = new ActiveLockState
            {
                Name = spec.Name,
                Slot = spec.Slot,
                CreatedAtMs = nowMs,
                ExpireAfterSec = spec.ExpireAfterSec,
                CancelWhen = spec.CancelWhen,
                ClearOnComplete = spec.ClearOnComplete,
                OnFail = spec.OnFail ?? "retry",
                MaxRetries = spec.MaxRetries ?? (_preset.RuntimeOptions?.MaxRetries ?? 2)
            };
            dec.Logs.Add($"Kunci aksi aktif: slot {spec.Slot} diprioritaskan sebelum filler.");
        }

        private string BuildFinishHoldReason(EvalResult res)
        {
            if (!string.IsNullOrEmpty(res.AuraName) && res.ActualValue.HasValue && res.ThresholdValue.HasValue)
            {
                string unit = res.Unit == "sec" ? " dtk" : "%";
                return $"Aksi penutup ditahan karena status '{res.AuraName}' masih tersisa {res.ActualValue.Value:0.#}{unit}; ambang yang diminta <= {res.ThresholdValue.Value:0.#}{unit}.";
            }
            return $"Aksi penutup ditahan: {res.Reason}";
        }

        private string CheckSlotCastable(int slot, RuntimeSnapshot snapshot)
        {
            if (slot == 1 && _preset.RuntimeOptions != null && !_preset.RuntimeOptions.AllowSlot1AsSkill)
                return "slot 1 dinonaktifkan pada runtimeOptions.allowSlot1AsSkill.";

            var s = snapshot.GetSlot(slot);
            if (s == null || !s.Known)
                return $"data slot {slot} belum tersedia (unknown).";
            if (!s.Exists)
                return $"slot {slot} tidak ada.";
            if (s.Locked)
                return $"slot {slot} sedang terkunci (skillLock).";
            if (!s.Usable)
                return $"slot {slot} tidak dapat digunakan.";
            if (!s.Ready)
                return $"slot {slot} masih cooldown ({(s.CooldownMs ?? 0):0} ms).";
            if (s.ManaCost.HasValue && snapshot.SelfMp.HasValue && snapshot.SelfMp.Value < s.ManaCost.Value)
                return $"MP tidak cukup untuk slot {slot} (butuh {s.ManaCost.Value:0}, punya {snapshot.SelfMp.Value:0}).";
            return null;
        }

        private void EvaluatePhaseTransitions(RuntimeSnapshot snapshot, StepDecision dec)
        {
            if (string.IsNullOrEmpty(ActivePhaseId) || !_phaseMap.TryGetValue(ActivePhaseId, out var cur))
                return;

            if (cur.ExitWhen != null)
            {
                var ex = EvaluateCondition(cur.ExitWhen, snapshot, snapshot.TimestampMs);
                if (ex.IsTrue && !string.IsNullOrWhiteSpace(cur.NextPhase) && _phaseMap.ContainsKey(cur.NextPhase.Trim()))
                {
                    TransitionToPhase(cur.NextPhase.Trim(), snapshot, dec, $"exitWhen fase '{cur.Id}' terpenuhi");
                    return;
                }
            }

            if (_preset.Phases != null)
            {
                foreach (var p in _preset.Phases)
                {
                    if (p == null || string.IsNullOrWhiteSpace(p.Id)) continue;
                    if (string.Equals(p.Id, ActivePhaseId, StringComparison.OrdinalIgnoreCase)) continue;
                    if (p.EnterWhen != null && EvaluateCondition(p.EnterWhen, snapshot, snapshot.TimestampMs).IsTrue)
                    {
                        TransitionToPhase(p.Id.Trim(), snapshot, dec, $"enterWhen fase '{p.Id}' terpenuhi");
                        return;
                    }
                }
            }
        }

        private void TransitionToPhase(string nextId, RuntimeSnapshot snapshot, StepDecision dec, string reason)
        {
            string prevId = ActivePhaseId;
            if (!string.IsNullOrEmpty(prevId) && string.Equals(prevId, nextId, StringComparison.OrdinalIgnoreCase))
                return;

            if (!string.IsNullOrEmpty(prevId) && _phaseMap.TryGetValue(prevId, out var prevPhase))
            {
                RunSideEffectActions(prevPhase.OnExit, snapshot, dec);
                DispatchEvent(new RuleEvent { Type = "phase_exited", Phase = prevId }, snapshot, dec);
            }

            ActivePhaseId = nextId;
            ResetScope("phase", snapshot.TimestampMs);
            dec.Logs.Add($"Fase aktif: '{(string.IsNullOrEmpty(prevId) ? "-" : prevId)}' -> '{nextId}' ({reason}).");

            if (_phaseMap.TryGetValue(nextId, out var nextPhase))
                RunSideEffectActions(nextPhase.OnEnter, snapshot, dec);
            DispatchEvent(new RuleEvent { Type = "phase_entered", Phase = nextId }, snapshot, dec);
        }

        private void RunSideEffectActions(List<RuleAction> actions, RuntimeSnapshot snapshot, StepDecision dec)
        {
            if (actions == null) return;
            long now = snapshot.TimestampMs;
            foreach (var act in actions)
            {
                if (act == null || string.IsNullOrWhiteSpace(act.Type)) continue;
                switch (act.Type.Trim().ToLowerInvariant())
                {
                    case "counter_set":
                        if (!string.IsNullOrWhiteSpace(act.Name)) _counters[act.Name.Trim()] = act.Value ?? 0;
                        break;
                    case "counter_add":
                        if (!string.IsNullOrWhiteSpace(act.Name)) _counters[act.Name.Trim()] = GetCounterValue(act.Name) + (act.Value ?? 1);
                        break;
                    case "counter_reset":
                        if (!string.IsNullOrWhiteSpace(act.Name)) _counters[act.Name.Trim()] = 0;
                        break;
                    case "timer_start":
                        if (!string.IsNullOrWhiteSpace(act.Name)) _timers[act.Name.Trim()] = new TimerState { Running = true, StartedAtMs = now };
                        break;
                    case "timer_reset":
                        if (!string.IsNullOrWhiteSpace(act.Name)) _timers[act.Name.Trim()] = new TimerState();
                        break;
                    case "clear_lock":
                        _activeLock = null;
                        break;
                    case "log":
                        if (!string.IsNullOrEmpty(act.Message)) dec.Logs.Add(act.Message);
                        break;
                }
            }
        }

        private string ChooseInitialPhase(RuntimeSnapshot snapshot)
        {
            if (_preset.InitialPhaseRules != null)
            {
                foreach (var ir in _preset.InitialPhaseRules.OrderByDescending(x => x.Priority))
                {
                    if (ir == null || string.IsNullOrWhiteSpace(ir.Phase) || !_phaseMap.ContainsKey(ir.Phase.Trim()))
                        continue;
                    if (ir.When != null && EvaluateCondition(ir.When, snapshot, snapshot.TimestampMs).IsTrue)
                        return ir.Phase.Trim();
                }
            }

            if (_preset.Phases != null)
            {
                foreach (var p in _preset.Phases)
                {
                    if (p != null && !string.IsNullOrWhiteSpace(p.Id) && p.EnterWhen != null)
                    {
                        if (EvaluateCondition(p.EnterWhen, snapshot, snapshot.TimestampMs).IsTrue)
                            return p.Id.Trim();
                    }
                }
            }
            return string.Empty;
        }

        private void ResetScope(string scope, long nowMs)
        {
            if (_preset.Counters != null)
            {
                foreach (var c in _preset.Counters)
                    if (c != null && !string.IsNullOrWhiteSpace(c.Name) && string.Equals(c.Scope ?? "self", scope, StringComparison.OrdinalIgnoreCase))
                        _counters[c.Name.Trim()] = c.Initial;
            }
            if (_preset.Timers != null)
            {
                foreach (var t in _preset.Timers)
                    if (t != null && !string.IsNullOrWhiteSpace(t.Name) && string.Equals(t.Scope ?? "self", scope, StringComparison.OrdinalIgnoreCase))
                        _timers[t.Name.Trim()] = new TimerState();
            }
            if (scope.Equals("phase", StringComparison.OrdinalIgnoreCase))
            {
                _sequences.Clear();
            }
        }

        private void SeedPreviousAuras(RuntimeSnapshot snapshot)
        {
            _prevSelfActive.Clear();
            _prevTargetActive.Clear();
            _hadSelfAurasAvailable = snapshot.SelfAurasAvailable;
            _hadTargetAurasAvailable = snapshot.TargetAurasAvailable;
            if (snapshot.SelfAurasAvailable && snapshot.SelfAuras != null)
                foreach (var kv in snapshot.SelfAuras)
                    if (kv.Value != null && kv.Value.Active) _prevSelfActive[kv.Key] = true;
            if (snapshot.TargetAurasAvailable && snapshot.TargetAuras != null)
                foreach (var kv in snapshot.TargetAuras)
                    if (kv.Value != null && kv.Value.Active) _prevTargetActive[kv.Key] = true;
        }

        private void DetectAuraEvents(RuntimeSnapshot snapshot, bool isSelf, StepDecision dec)
        {
            bool avail = isSelf ? snapshot.SelfAurasAvailable : snapshot.TargetAurasAvailable;
            bool hadAvail = isSelf ? _hadSelfAurasAvailable : _hadTargetAurasAvailable;
            var prev = isSelf ? _prevSelfActive : _prevTargetActive;
            var curDict = isSelf ? snapshot.SelfAuras : snapshot.TargetAuras;

            if (!avail)
            {
                if (isSelf) _hadSelfAurasAvailable = false;
                else _hadTargetAurasAvailable = false;
                return;
            }

            var curActive = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
            if (curDict != null)
                foreach (var kv in curDict)
                    if (kv.Value != null && kv.Value.Active) curActive[kv.Key] = true;

            if (hadAvail)
            {
                foreach (var name in curActive.Keys)
                    if (!prev.ContainsKey(name))
                        DispatchEvent(new RuleEvent { Type = "aura_started", Aura = name }, snapshot, dec);

                foreach (var name in prev.Keys.ToList())
                    if (!curActive.ContainsKey(name))
                        DispatchEvent(new RuleEvent { Type = "aura_ended", Aura = name }, snapshot, dec);
            }

            prev.Clear();
            foreach (var kv in curActive) prev[kv.Key] = true;
            if (isSelf) _hadSelfAurasAvailable = true;
            else _hadTargetAurasAvailable = true;
        }

        private void DispatchEvent(RuleEvent ev, RuntimeSnapshot snapshot, StepDecision dec)
        {
            dec.Events.Add(ev);
            long now = snapshot.TimestampMs;

            if (_preset.Counters != null)
            {
                foreach (var c in _preset.Counters)
                {
                    if (c == null || string.IsNullOrWhiteSpace(c.Name)) continue;
                    if (!string.IsNullOrWhiteSpace(c.ResetOnEvent) && string.Equals(c.ResetOnEvent, ev.Type, StringComparison.OrdinalIgnoreCase))
                        _counters[c.Name.Trim()] = c.Initial;
                    if (!string.IsNullOrWhiteSpace(c.IncrementOnEvent) && EventMatches(c.IncrementOnEvent, c.EventSlot, c.EventAura, ev))
                    {
                        int next = GetCounterValue(c.Name) + 1;
                        if (c.Max.HasValue && next > c.Max.Value) next = c.Max.Value;
                        _counters[c.Name.Trim()] = next;
                    }
                }
            }

            if (_preset.Timers != null)
            {
                foreach (var t in _preset.Timers)
                {
                    if (t == null || string.IsNullOrWhiteSpace(t.Name)) continue;
                    if (!string.IsNullOrWhiteSpace(t.ResetOnEvent) && string.Equals(t.ResetOnEvent, ev.Type, StringComparison.OrdinalIgnoreCase))
                        _timers[t.Name.Trim()] = new TimerState();
                    if (!string.IsNullOrWhiteSpace(t.StartOnEvent) && EventMatches(t.StartOnEvent, t.EventSlot, t.EventAura, ev))
                        _timers[t.Name.Trim()] = new TimerState { Running = true, StartedAtMs = now };
                }
            }
        }

        private static bool EventMatches(string expectedType, int? expectedSlot, string expectedAura, RuleEvent ev)
        {
            if (!string.Equals(expectedType, ev.Type, StringComparison.OrdinalIgnoreCase))
                return false;
            if (expectedSlot.HasValue && ev.Slot != expectedSlot.Value)
                return false;
            if (!string.IsNullOrWhiteSpace(expectedAura) &&
                !string.Equals(expectedAura.Replace(" ", string.Empty), (ev.Aura ?? string.Empty).Replace(" ", string.Empty), StringComparison.OrdinalIgnoreCase))
                return false;
            return true;
        }

        public EvalResult EvaluateCondition(ConditionNode node, RuntimeSnapshot snapshot, long nowMs)
        {
            if (node == null) return EvalResult.True();

            if (node.All != null)
            {
                bool sawUnknown = false;
                string unknownReason = string.Empty;
                foreach (var child in node.All)
                {
                    var r = EvaluateCondition(child, snapshot, nowMs);
                    if (r.State == EvalState.False) return r;
                    if (r.State == EvalState.Unknown) { sawUnknown = true; unknownReason = r.Reason; }
                }
                return sawUnknown ? EvalResult.Unknown(unknownReason) : EvalResult.True();
            }

            if (node.Any != null)
            {
                bool sawUnknown = false;
                string unknownReason = string.Empty;
                string lastFalse = string.Empty;
                foreach (var child in node.Any)
                {
                    var r = EvaluateCondition(child, snapshot, nowMs);
                    if (r.State == EvalState.True) return r;
                    if (r.State == EvalState.Unknown) { sawUnknown = true; unknownReason = r.Reason; }
                    else lastFalse = r.Reason;
                }
                return sawUnknown ? EvalResult.Unknown(unknownReason) : EvalResult.False(lastFalse);
            }

            if (node.Not != null)
            {
                var r = EvaluateCondition(node.Not, snapshot, nowMs);
                if (r.State == EvalState.Unknown) return r;
                return r.State == EvalState.True ? EvalResult.False($"NOT({r.Reason})") : EvalResult.True();
            }

            string field = (node.Field ?? string.Empty).Trim().ToLowerInvariant();
            string op = string.IsNullOrWhiteSpace(node.Op) ? "=" : node.Op.Trim().ToLowerInvariant();
            RuntimeValue val = ReadField(field, node, snapshot, nowMs);

            if (op == "unknown") return val.IsUnknown ? EvalResult.True() : EvalResult.False($"{field} diketahui ({val.Describe()})");
            if (op == "known") return !val.IsUnknown ? EvalResult.True() : EvalResult.False($"{field} tidak diketahui");

            if (val.IsUnknown)
                return EvalResult.Unknown($"data '{field}' tidak tersedia{(string.IsNullOrWhiteSpace(node.Aura) ? "" : $" untuk status '{node.Aura}'")}");

            if (op == "active")
                return (val.IsKnown && (val.BoolValue ?? (val.NumberValue > 0)))
                    ? EvalResult.True()
                    : EvalResult.False($"{field} tidak aktif ({val.Describe()})");

            if (op == "inactive")
                return (val.IsInactive || (val.IsKnown && val.BoolValue.HasValue && !val.BoolValue.Value))
                    ? EvalResult.True()
                    : EvalResult.False($"{field} masih aktif ({val.Describe()})");

            // Distinguish Inactive from numeric 0!
            if (val.IsInactive)
                return EvalResult.False($"{field} berstatus tidak aktif (bukan nilai 0)");

            if (node.Value is bool targetBool || val.BoolValue.HasValue)
            {
                bool expected = ConvertToBool(node.Value);
                bool actual = val.BoolValue ?? (val.NumberValue != 0);
                if (op == "=" || op == "==") return actual == expected ? EvalResult.True() : EvalResult.False($"{field}={actual}, diminta {expected}");
                if (op == "!=") return actual != expected ? EvalResult.True() : EvalResult.False($"{field}={actual}, diminta !={expected}");
            }

            if (val.StringValue != null)
            {
                string expected = node.Value?.ToString() ?? string.Empty;
                if (op == "=" || op == "==") return string.Equals(val.StringValue, expected, StringComparison.OrdinalIgnoreCase) ? EvalResult.True() : EvalResult.False($"{field}='{val.StringValue}', diminta '{expected}'");
                if (op == "!=") return !string.Equals(val.StringValue, expected, StringComparison.OrdinalIgnoreCase) ? EvalResult.True() : EvalResult.False($"{field}='{val.StringValue}', diminta !='{expected}'");
                return EvalResult.False($"operator '{op}' tidak berlaku untuk teks");
            }

            if (!TryConvertToDouble(node.Value, out double rhs))
                return EvalResult.False($"nilai pembanding '{node.Value}' bukan angka");

            double lhs = val.NumberValue;
            bool ok = false;
            switch (op)
            {
                case ">": ok = lhs > rhs; break;
                case ">=": ok = lhs >= rhs; break;
                case "<": ok = lhs < rhs; break;
                case "<=": ok = lhs <= rhs; break;
                case "=":
                case "==": ok = Math.Abs(lhs - rhs) < 1e-6; break;
                case "!=": ok = Math.Abs(lhs - rhs) >= 1e-6; break;
            }

            string unit = field.EndsWith("_pct") ? "pct" : (field.EndsWith("_sec") ? "sec" : node.Unit);
            return new EvalResult
            {
                State = ok ? EvalState.True : EvalState.False,
                AuraName = node.Aura,
                ActualValue = lhs,
                ThresholdValue = rhs,
                Unit = unit,
                Reason = ok ? string.Empty : $"{field} = {lhs.ToString("0.#", CultureInfo.InvariantCulture)}; syarat {op} {rhs.ToString("0.#", CultureInfo.InvariantCulture)}"
            };
        }

        private RuntimeValue ReadField(string field, ConditionNode node, RuntimeSnapshot snapshot, long nowMs)
        {
            bool isSelf = !string.Equals(node.Subject, "target", StringComparison.OrdinalIgnoreCase);

            switch (field)
            {
                case "self.hp": return snapshot.SelfKnown && snapshot.SelfHp.HasValue ? RuntimeValue.FromNumber(snapshot.SelfHp.Value) : RuntimeValue.Unknown();
                case "self.hp_max": return snapshot.SelfKnown && snapshot.SelfHpMax.HasValue ? RuntimeValue.FromNumber(snapshot.SelfHpMax.Value) : RuntimeValue.Unknown();
                case "self.hp_pct": return snapshot.SelfKnown && snapshot.SelfHpPct.HasValue ? RuntimeValue.FromNumber(snapshot.SelfHpPct.Value) : RuntimeValue.Unknown();
                case "self.mp": return snapshot.SelfKnown && snapshot.SelfMp.HasValue ? RuntimeValue.FromNumber(snapshot.SelfMp.Value) : RuntimeValue.Unknown();
                case "self.mp_max": return snapshot.SelfKnown && snapshot.SelfMpMax.HasValue ? RuntimeValue.FromNumber(snapshot.SelfMpMax.Value) : RuntimeValue.Unknown();
                case "self.mp_pct": return snapshot.SelfKnown && snapshot.SelfMpPct.HasValue ? RuntimeValue.FromNumber(snapshot.SelfMpPct.Value) : RuntimeValue.Unknown();
                case "self.alive": return snapshot.SelfKnown && snapshot.SelfAlive.HasValue ? RuntimeValue.FromBool(snapshot.SelfAlive.Value) : RuntimeValue.Unknown();
                case "self.in_combat": return snapshot.SelfKnown && snapshot.SelfInCombat.HasValue ? RuntimeValue.FromBool(snapshot.SelfInCombat.Value) : RuntimeValue.Unknown();

                case "target.available": return snapshot.TargetKnown ? RuntimeValue.FromBool(snapshot.TargetAvailable) : RuntimeValue.Unknown();
                case "target.alive": return snapshot.TargetKnown && snapshot.TargetAvailable && snapshot.TargetAlive.HasValue ? RuntimeValue.FromBool(snapshot.TargetAlive.Value) : (snapshot.TargetAvailable ? RuntimeValue.Unknown() : RuntimeValue.Inactive());
                case "target.id": return snapshot.TargetAvailable ? RuntimeValue.FromString(snapshot.TargetId) : RuntimeValue.Inactive();
                case "target.name": return snapshot.TargetAvailable ? RuntimeValue.FromString(snapshot.TargetName) : RuntimeValue.Inactive();
                case "target.hp": return snapshot.TargetKnown && snapshot.TargetAvailable && snapshot.TargetHp.HasValue ? RuntimeValue.FromNumber(snapshot.TargetHp.Value) : (snapshot.TargetAvailable ? RuntimeValue.Unknown() : RuntimeValue.Inactive());
                case "target.hp_max": return snapshot.TargetKnown && snapshot.TargetAvailable && snapshot.TargetHpMax.HasValue ? RuntimeValue.FromNumber(snapshot.TargetHpMax.Value) : (snapshot.TargetAvailable ? RuntimeValue.Unknown() : RuntimeValue.Inactive());
                case "target.hp_pct": return snapshot.TargetKnown && snapshot.TargetAvailable && snapshot.TargetHpPct.HasValue ? RuntimeValue.FromNumber(snapshot.TargetHpPct.Value) : (snapshot.TargetAvailable ? RuntimeValue.Unknown() : RuntimeValue.Inactive());

                case "slot.exists":
                case "slot.usable":
                case "slot.ready":
                case "slot.locked":
                case "slot.cooldown_ms":
                case "slot.cooldown_sec":
                case "slot.mp_cost":
                case "slot.resource_required":
                    {
                        if (!node.Slot.HasValue) return RuntimeValue.Unknown();
                        var sl = snapshot.GetSlot(node.Slot.Value);
                        if (sl == null || !sl.Known) return RuntimeValue.Unknown();
                        if (field == "slot.exists") return RuntimeValue.FromBool(sl.Exists);
                        if (!sl.Exists) return RuntimeValue.Inactive();
                        if (field == "slot.usable") return RuntimeValue.FromBool(sl.Usable);
                        if (field == "slot.ready") return RuntimeValue.FromBool(sl.Ready);
                        if (field == "slot.locked") return RuntimeValue.FromBool(sl.Locked);
                        if (field == "slot.cooldown_ms") return sl.CooldownMs.HasValue ? RuntimeValue.FromNumber(sl.CooldownMs.Value) : RuntimeValue.Unknown();
                        if (field == "slot.cooldown_sec") return sl.CooldownMs.HasValue ? RuntimeValue.FromNumber(sl.CooldownMs.Value / 1000.0) : RuntimeValue.Unknown();
                        return sl.ManaCost.HasValue ? RuntimeValue.FromNumber(sl.ManaCost.Value) : RuntimeValue.Unknown();
                    }

                case "aura.active":
                case "aura.stacks":
                case "aura.duration_sec":
                case "aura.remaining_sec":
                case "aura.remaining_pct":
                    {
                        bool avail = isSelf ? snapshot.SelfAurasAvailable : (snapshot.TargetAvailable && snapshot.TargetAurasAvailable);
                        if (!avail) return RuntimeValue.Unknown();
                        var a = snapshot.FindAura(isSelf, node.Aura);
                        if (a != null && !a.Known) return RuntimeValue.Unknown();
                        if (a == null || !a.Active)
                            return field == "aura.active" ? RuntimeValue.FromBool(false) : RuntimeValue.Inactive();
                        if (field == "aura.active") return RuntimeValue.FromBool(true);
                        if (field == "aura.stacks") return a.Stacks.HasValue ? RuntimeValue.FromNumber(a.Stacks.Value) : RuntimeValue.Unknown();
                        if (field == "aura.duration_sec") return a.DurationSec.HasValue ? RuntimeValue.FromNumber(a.DurationSec.Value) : RuntimeValue.Unknown();
                        if (field == "aura.remaining_sec") return a.RemainingSec.HasValue ? RuntimeValue.FromNumber(a.RemainingSec.Value) : RuntimeValue.Unknown();
                        if (a.RemainingPct.HasValue) return RuntimeValue.FromNumber(a.RemainingPct.Value);
                        if (a.RemainingSec.HasValue && a.DurationSec.HasValue && a.DurationSec.Value > 0)
                            return RuntimeValue.FromNumber(Math.Max(0, Math.Min(100, a.RemainingSec.Value / a.DurationSec.Value * 100.0)));
                        return RuntimeValue.Unknown();
                    }

                case "counter.value":
                    return RuntimeValue.FromNumber(GetCounterValue(node.Name));

                case "timer.elapsed_sec":
                    return IsTimerRunning(node.Name) ? RuntimeValue.FromNumber(GetTimerElapsedSec(node.Name, nowMs)) : RuntimeValue.Inactive();

                case "timer.running":
                    return RuntimeValue.FromBool(IsTimerRunning(node.Name));

                case "phase.id":
                    return RuntimeValue.FromString(ActivePhaseId);

                case "lock.active":
                    return RuntimeValue.FromBool(_activeLock != null);
            }

            return RuntimeValue.Unknown();
        }

        private int GetRetryDelayMs(int? overrideMs) => overrideMs ?? (_preset.RuntimeOptions?.RetryDelayMs ?? 200);

        private void FinalizeDecision(StepDecision dec)
        {
            dec.ActivePhase = ActivePhaseId;
            dec.ActiveLock = ActiveLockSummary;
        }

        private static string MakeTargetKey(RuntimeSnapshot s)
        {
            if (s == null || !s.TargetAvailable) return string.Empty;
            if (!string.IsNullOrWhiteSpace(s.TargetId)) return s.TargetId.Trim();
            return s.TargetName?.Trim() ?? string.Empty;
        }

        private static string LabelOf(RuleDefinition r) => !string.IsNullOrWhiteSpace(r.Name) ? r.Name : (!string.IsNullOrWhiteSpace(r.Id) ? r.Id : "(tanpa nama)");

        private static bool TryConvertToDouble(object v, out double d)
        {
            d = 0;
            if (v == null) return false;
            if (v is double dv) { d = dv; return true; }
            if (v is int iv) { d = iv; return true; }
            if (v is long lv) { d = lv; return true; }
            if (v is float fv) { d = fv; return true; }
            if (v is decimal mv) { d = (double)mv; return true; }
            return double.TryParse(v.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out d);
        }

        private static bool ConvertToBool(object v)
        {
            if (v is bool b) return b;
            if (v == null) return false;
            if (bool.TryParse(v.ToString(), out bool parsed)) return parsed;
            return TryConvertToDouble(v, out double d) && d != 0;
        }
    }
}
