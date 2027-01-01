using System;
using System.Collections.Generic;
using System.Globalization;
using Newtonsoft.Json;

namespace Grimoire.Tools.AutoAttackRules
{
    public enum ValueState
    {
        Known = 0,
        Inactive = 1,
        Unknown = 2
    }

    public readonly struct RuntimeValue
    {
        public ValueState State { get; }
        public double NumberValue { get; }
        public bool? BoolValue { get; }
        public string StringValue { get; }

        public bool IsKnown => State == ValueState.Known;
        public bool IsInactive => State == ValueState.Inactive;
        public bool IsUnknown => State == ValueState.Unknown;

        private RuntimeValue(ValueState state, double num, bool? b, string s)
        {
            State = state;
            NumberValue = num;
            BoolValue = b;
            StringValue = s;
        }

        public static RuntimeValue FromNumber(double v) => new RuntimeValue(ValueState.Known, v, null, null);
        public static RuntimeValue FromBool(bool v) => new RuntimeValue(ValueState.Known, v ? 1.0 : 0.0, v, v ? "true" : "false");
        public static RuntimeValue FromString(string v) => new RuntimeValue(ValueState.Known, 0.0, null, v ?? string.Empty);
        public static RuntimeValue Inactive() => new RuntimeValue(ValueState.Inactive, 0.0, false, null);
        public static RuntimeValue Unknown() => new RuntimeValue(ValueState.Unknown, 0.0, null, null);

        public string Describe()
        {
            if (State == ValueState.Unknown) return "unknown";
            if (State == ValueState.Inactive) return "inactive";
            if (BoolValue.HasValue) return BoolValue.Value ? "true" : "false";
            if (StringValue != null) return StringValue;
            return NumberValue.ToString("0.##", CultureInfo.InvariantCulture);
        }
    }

    public static class RuleConstants
    {
        public const int CurrentSchemaVersion = 1;

        public static readonly HashSet<string> ValidOperators = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ">", ">=", "<", "<=", "=", "==", "!=", "active", "inactive", "unknown", "known"
        };

        public static readonly HashSet<string> ValidUnits = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "raw", "pct", "sec", "ms"
        };

        public static readonly HashSet<string> ValidScopes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "self", "target", "phase"
        };

        public static readonly HashSet<string> ValidEvents = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "auto_started",
            "cast_succeeded",
            "cast_failed",
            "target_changed",
            "aura_started",
            "aura_ended",
            "phase_entered",
            "phase_exited"
        };

        public static readonly HashSet<string> ValidActions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "cast",
            "sequence",
            "set_phase",
            "lock_next",
            "clear_lock",
            "counter_add",
            "counter_set",
            "counter_reset",
            "timer_start",
            "timer_reset",
            "wait",
            "log",
            "none"
        };

        public static readonly HashSet<string> ValidFailPolicies = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "retry",
            "skip",
            "fallback_slot",
            "fallback_phase",
            "hold"
        };
    }

    public sealed class AutoAttackRulePreset
    {
        [JsonProperty("schemaVersion")]
        public int SchemaVersion { get; set; } = RuleConstants.CurrentSchemaVersion;

        [JsonProperty("name")]
        public string Name { get; set; } = string.Empty;

        [JsonProperty("description")]
        public string Description { get; set; } = string.Empty;

        [JsonProperty("classes")]
        public List<string> Classes { get; set; } = new List<string>();

        [JsonProperty("defaultPhase")]
        public string DefaultPhase { get; set; } = string.Empty;

        [JsonProperty("runtimeOptions")]
        public RuntimeOptions RuntimeOptions { get; set; } = new RuntimeOptions();

        [JsonProperty("initialPhaseRules")]
        public List<InitialPhaseRule> InitialPhaseRules { get; set; } = new List<InitialPhaseRule>();

        [JsonProperty("counters")]
        public List<CounterDefinition> Counters { get; set; } = new List<CounterDefinition>();

        [JsonProperty("timers")]
        public List<TimerDefinition> Timers { get; set; } = new List<TimerDefinition>();

        [JsonProperty("globalRules")]
        public List<RuleDefinition> GlobalRules { get; set; } = new List<RuleDefinition>();

        [JsonProperty("phases")]
        public List<PhaseDefinition> Phases { get; set; } = new List<PhaseDefinition>();
    }

    public sealed class RuntimeOptions
    {
        [JsonProperty("tickMs")]
        public int TickMs { get; set; } = 150;

        [JsonProperty("castConfirmTimeoutMs")]
        public int CastConfirmTimeoutMs { get; set; } = 600;

        [JsonProperty("maxRetries")]
        public int MaxRetries { get; set; } = 2;

        [JsonProperty("retryDelayMs")]
        public int RetryDelayMs { get; set; } = 200;

        [JsonProperty("allowSlot1AsSkill")]
        public bool AllowSlot1AsSkill { get; set; } = true;

        [JsonProperty("waitCooldown")]
        public bool WaitCooldown { get; set; } = false;
    }

    public sealed class InitialPhaseRule
    {
        [JsonProperty("id")]
        public string Id { get; set; } = string.Empty;

        [JsonProperty("phase")]
        public string Phase { get; set; } = string.Empty;

        [JsonProperty("priority")]
        public int Priority { get; set; } = 0;

        [JsonProperty("when")]
        public ConditionNode When { get; set; }
    }

    public sealed class CounterDefinition
    {
        [JsonProperty("name")]
        public string Name { get; set; } = string.Empty;

        [JsonProperty("scope")]
        public string Scope { get; set; } = "self";

        [JsonProperty("initial")]
        public int Initial { get; set; } = 0;

        [JsonProperty("max")]
        public int? Max { get; set; }

        [JsonProperty("incrementOnEvent")]
        public string IncrementOnEvent { get; set; }

        [JsonProperty("eventSlot")]
        public int? EventSlot { get; set; }

        [JsonProperty("eventAura")]
        public string EventAura { get; set; }

        [JsonProperty("resetOnEvent")]
        public string ResetOnEvent { get; set; }
    }

    public sealed class TimerDefinition
    {
        [JsonProperty("name")]
        public string Name { get; set; } = string.Empty;

        [JsonProperty("scope")]
        public string Scope { get; set; } = "self";

        [JsonProperty("startOnEvent")]
        public string StartOnEvent { get; set; }

        [JsonProperty("eventSlot")]
        public int? EventSlot { get; set; }

        [JsonProperty("eventAura")]
        public string EventAura { get; set; }

        [JsonProperty("resetOnEvent")]
        public string ResetOnEvent { get; set; }
    }

    public sealed class PhaseDefinition
    {
        [JsonProperty("id")]
        public string Id { get; set; } = string.Empty;

        [JsonProperty("name")]
        public string Name { get; set; } = string.Empty;

        [JsonProperty("enterWhen")]
        public ConditionNode EnterWhen { get; set; }

        [JsonProperty("exitWhen")]
        public ConditionNode ExitWhen { get; set; }

        [JsonProperty("nextPhase")]
        public string NextPhase { get; set; }

        [JsonProperty("onEnter")]
        public List<RuleAction> OnEnter { get; set; } = new List<RuleAction>();

        [JsonProperty("onExit")]
        public List<RuleAction> OnExit { get; set; } = new List<RuleAction>();

        [JsonProperty("rules")]
        public List<RuleDefinition> Rules { get; set; } = new List<RuleDefinition>();
    }

    public sealed class RuleDefinition
    {
        [JsonProperty("id")]
        public string Id { get; set; } = string.Empty;

        [JsonProperty("name")]
        public string Name { get; set; } = string.Empty;

        [JsonProperty("enabled")]
        public bool Enabled { get; set; } = true;

        [JsonProperty("priority")]
        public int Priority { get; set; } = 0;

        [JsonProperty("onEvent")]
        public string OnEvent { get; set; }

        [JsonProperty("eventSlot")]
        public int? EventSlot { get; set; }

        [JsonProperty("eventAura")]
        public string EventAura { get; set; }

        [JsonProperty("when")]
        public ConditionNode When { get; set; }

        [JsonProperty("action")]
        public RuleAction Action { get; set; }

        [JsonProperty("actions")]
        public List<RuleAction> Actions { get; set; }

        public List<RuleAction> GetActions()
        {
            if (Actions != null && Actions.Count > 0)
                return Actions;
            if (Action != null)
                return new List<RuleAction> { Action };
            return new List<RuleAction>();
        }
    }

    public sealed class ConditionNode
    {
        [JsonProperty("all")]
        public List<ConditionNode> All { get; set; }

        [JsonProperty("any")]
        public List<ConditionNode> Any { get; set; }

        [JsonProperty("not")]
        public ConditionNode Not { get; set; }

        [JsonProperty("field")]
        public string Field { get; set; }

        [JsonProperty("op")]
        public string Op { get; set; }

        [JsonProperty("value")]
        public object Value { get; set; }

        [JsonProperty("unit")]
        public string Unit { get; set; }

        [JsonProperty("subject")]
        public string Subject { get; set; } // self | target | phase

        [JsonProperty("aura")]
        public string Aura { get; set; }

        [JsonProperty("slot")]
        public int? Slot { get; set; } // 1..6 (maps to active[slot-1])

        [JsonProperty("name")]
        public string Name { get; set; } // counter or timer name

        [JsonProperty("event")]
        public string Event { get; set; }
    }

    public sealed class RuleAction
    {
        [JsonProperty("type")]
        public string Type { get; set; } = string.Empty;

        [JsonProperty("slot")]
        public int? Slot { get; set; }

        [JsonProperty("onFail")]
        public string OnFail { get; set; }

        [JsonProperty("maxRetries")]
        public int? MaxRetries { get; set; }

        [JsonProperty("retryDelayMs")]
        public int? RetryDelayMs { get; set; }

        [JsonProperty("fallbackSlot")]
        public int? FallbackSlot { get; set; }

        [JsonProperty("fallbackPhase")]
        public string FallbackPhase { get; set; }

        [JsonProperty("lockNext")]
        public ActionLockSpec LockNext { get; set; }

        [JsonProperty("steps")]
        public List<SequenceStep> Steps { get; set; }

        [JsonProperty("repeatWhile")]
        public ConditionNode RepeatWhile { get; set; }

        [JsonProperty("repeatUntil")]
        public ConditionNode RepeatUntil { get; set; }

        [JsonProperty("maxRepeats")]
        public int? MaxRepeats { get; set; }

        [JsonProperty("finishAction")]
        public RuleAction FinishAction { get; set; }

        [JsonProperty("advanceOnlyOnConfirm")]
        public bool AdvanceOnlyOnConfirm { get; set; } = true;

        [JsonProperty("resetOnFinish")]
        public bool ResetOnFinish { get; set; } = true;

        [JsonProperty("phase")]
        public string Phase { get; set; }

        [JsonProperty("name")]
        public string Name { get; set; }

        [JsonProperty("scope")]
        public string Scope { get; set; }

        [JsonProperty("value")]
        public int? Value { get; set; }

        [JsonProperty("ms")]
        public int? Ms { get; set; }

        [JsonProperty("expireAfterSec")]
        public double? ExpireAfterSec { get; set; }

        [JsonProperty("cancelWhen")]
        public ConditionNode CancelWhen { get; set; }

        [JsonProperty("message")]
        public string Message { get; set; }

        [JsonProperty("note")]
        public string Note { get; set; }
    }

    public sealed class SequenceStep
    {
        [JsonProperty("slot")]
        public int Slot { get; set; }

        [JsonProperty("label")]
        public string Label { get; set; }

        [JsonProperty("when")]
        public ConditionNode When { get; set; }

        [JsonProperty("onFail")]
        public string OnFail { get; set; }

        [JsonProperty("maxRetries")]
        public int? MaxRetries { get; set; }

        [JsonProperty("fallbackSlot")]
        public int? FallbackSlot { get; set; }

        [JsonProperty("fallbackPhase")]
        public string FallbackPhase { get; set; }

        [JsonProperty("lockNext")]
        public ActionLockSpec LockNext { get; set; }
    }

    public sealed class ActionLockSpec
    {
        [JsonProperty("name")]
        public string Name { get; set; }

        [JsonProperty("slot")]
        public int Slot { get; set; }

        [JsonProperty("expireAfterSec")]
        public double? ExpireAfterSec { get; set; }

        [JsonProperty("cancelWhen")]
        public ConditionNode CancelWhen { get; set; }

        [JsonProperty("clearOnComplete")]
        public bool ClearOnComplete { get; set; } = true;

        [JsonProperty("onFail")]
        public string OnFail { get; set; }

        [JsonProperty("maxRetries")]
        public int? MaxRetries { get; set; }
    }

    public enum ValidationSeverity
    {
        Error = 0,
        Warning = 1,
        UnsupportedByRuntime = 2
    }

    public sealed class ValidationIssue
    {
        public ValidationSeverity Severity { get; set; }
        public string Location { get; set; }
        public string Message { get; set; }

        public override string ToString()
        {
            string tag = Severity == ValidationSeverity.Error
                ? "ERROR"
                : Severity == ValidationSeverity.UnsupportedByRuntime
                    ? "RUNTIME-UNSUPPORTED"
                    : "WARNING";
            return $"[{tag}] {Location}: {Message}";
        }
    }

    public sealed class ValidationResult
    {
        public AutoAttackRulePreset Preset { get; set; }
        public List<ValidationIssue> Issues { get; } = new List<ValidationIssue>();

        public bool IsValid
        {
            get
            {
                foreach (var i in Issues)
                    if (i.Severity == ValidationSeverity.Error) return false;
                return true;
            }
        }

        public bool HasRuntimeWarnings
        {
            get
            {
                foreach (var i in Issues)
                    if (i.Severity == ValidationSeverity.UnsupportedByRuntime) return true;
                return false;
            }
        }

        public void AddError(string location, string message) =>
            Issues.Add(new ValidationIssue { Severity = ValidationSeverity.Error, Location = location, Message = message });

        public void AddWarning(string location, string message) =>
            Issues.Add(new ValidationIssue { Severity = ValidationSeverity.Warning, Location = location, Message = message });

        public void AddUnsupported(string location, string message) =>
            Issues.Add(new ValidationIssue { Severity = ValidationSeverity.UnsupportedByRuntime, Location = location, Message = message });
    }

    public sealed class LegacyExportReport
    {
        public bool CanConvert { get; set; }
        public string LegacyKey { get; set; } = string.Empty;
        public string LegacyValue { get; set; } = string.Empty;
        public List<string> LostFeatures { get; } = new List<string>();
        public bool IsLossless => LostFeatures.Count == 0;
    }
}
