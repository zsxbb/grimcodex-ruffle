using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Grimoire.Tools.AutoAttackRules
{
    public static class RuleParserValidator
    {
        // Fields supported natively by the live Flash runtime snapshot.
        private static readonly HashSet<string> SupportedFields = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "self.hp", "self.hp_max", "self.hp_pct",
            "self.mp", "self.mp_max", "self.mp_pct",
            "self.alive", "self.in_combat",
            "target.available", "target.alive", "target.id", "target.name",
            "target.hp", "target.hp_max", "target.hp_pct",
            "slot.exists", "slot.usable", "slot.ready", "slot.locked",
            "slot.cooldown_ms", "slot.cooldown_sec", "slot.mp_cost", "slot.resource_required",
            "aura.active", "aura.stacks", "aura.duration_sec", "aura.remaining_sec", "aura.remaining_pct",
            "counter.value",
            "timer.elapsed_sec", "timer.running",
            "phase.id",
            "lock.active"
        };

        // Fields valid in the rule grammar, but NOT reliably readable from AQW's current live runtime.
        private static readonly Dictionary<string, string> ValidButUnsupportedFields =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["self.resource"] = "Runtime AQW hanya menyediakan MP (self.mp / self.mp_pct); resource khusus class belum terbaca.",
                ["target.mp"] = "Runtime AQW tidak menyediakan MP monster/target secara konsisten.",
                ["target.mp_pct"] = "Runtime AQW tidak menyediakan MP monster/target secara konsisten.",
                ["target.resource"] = "Runtime AQW tidak menyediakan resource target.",
                ["self.haste"] = "Nilai haste ($tha) belum terekspos stabil ke kondisi aturan.",
                ["event.damage"] = "Payload damage per-cast belum diikat ke evaluator kondisi aturan.",
                ["party.alive_count"] = "Status party belum dihubungkan ke snapshot Auto Attack."
            };

        public static ValidationResult ParseAndValidate(string json)
        {
            var result = new ValidationResult();
            if (string.IsNullOrWhiteSpace(json))
            {
                result.AddError("root", "Isi JSON preset kosong.");
                return result;
            }

            JObject rootObj;
            try
            {
                rootObj = JObject.Parse(json);
            }
            catch (JsonException ex)
            {
                result.AddError("root", $"JSON tidak valid: {ex.Message}");
                return result;
            }

            var verToken = rootObj["schemaVersion"];
            if (verToken == null || verToken.Type != JTokenType.Integer)
            {
                result.AddError("schemaVersion", "Field wajib 'schemaVersion' harus berupa bilangan bulat (saat ini: 1).");
                return result;
            }

            int ver = verToken.Value<int>();
            if (ver != RuleConstants.CurrentSchemaVersion)
            {
                result.AddError("schemaVersion", $"Versi skema {ver} tidak didukung (didukung: {RuleConstants.CurrentSchemaVersion}).");
                return result;
            }

            AutoAttackRulePreset preset;
            try
            {
                preset = rootObj.ToObject<AutoAttackRulePreset>();
            }
            catch (Exception ex)
            {
                result.AddError("root", $"Gagal mem-parse struktur preset: {ex.Message}");
                return result;
            }

            if (preset == null)
            {
                result.AddError("root", "Preset bernilai null setelah parse.");
                return result;
            }

            Validate(preset, result);
            result.Preset = preset;
            return result;
        }

        public static ValidationResult Validate(AutoAttackRulePreset preset)
        {
            var result = new ValidationResult { Preset = preset };
            if (preset == null)
            {
                result.AddError("root", "Preset null.");
                return result;
            }
            Validate(preset, result);
            return result;
        }

        public static string Serialize(AutoAttackRulePreset preset)
        {
            return JsonConvert.SerializeObject(preset, Formatting.Indented, new JsonSerializerSettings
            {
                NullValueHandling = NullValueHandling.Ignore
            });
        }

        private static void Validate(AutoAttackRulePreset preset, ValidationResult res)
        {
            if (preset.SchemaVersion != RuleConstants.CurrentSchemaVersion)
                res.AddError("schemaVersion", $"Versi skema {preset.SchemaVersion} tidak didukung (harus {RuleConstants.CurrentSchemaVersion}).");

            if (string.IsNullOrWhiteSpace(preset.Name))
                res.AddWarning("name", "Nama preset kosong.");

            var phaseIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (preset.Phases != null)
            {
                for (int i = 0; i < preset.Phases.Count; i++)
                {
                    var p = preset.Phases[i];
                    string loc = $"phases[{i}]";
                    if (p == null || string.IsNullOrWhiteSpace(p.Id))
                    {
                        res.AddError(loc, "Setiap fase wajib memiliki 'id'.");
                        continue;
                    }
                    if (!phaseIds.Add(p.Id.Trim()))
                        res.AddError($"phase:{p.Id}", $"ID fase '{p.Id}' duplikat.");
                }
            }

            if (!string.IsNullOrWhiteSpace(preset.DefaultPhase) && !phaseIds.Contains(preset.DefaultPhase.Trim()))
                res.AddError("defaultPhase", $"Fase default '{preset.DefaultPhase}' tidak ditemukan di daftar phases.");

            var counterNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (preset.Counters != null)
            {
                for (int i = 0; i < preset.Counters.Count; i++)
                {
                    var c = preset.Counters[i];
                    string loc = $"counters[{i}]";
                    if (c == null || string.IsNullOrWhiteSpace(c.Name))
                    {
                        res.AddError(loc, "Counter wajib memiliki 'name'.");
                        continue;
                    }
                    loc = $"counter:{c.Name}";
                    counterNames.Add(c.Name.Trim());
                    if (!RuleConstants.ValidScopes.Contains(c.Scope ?? "self"))
                        res.AddError(loc, $"Scope '{c.Scope}' tidak valid (gunakan self, target, atau phase).");
                    if (!string.IsNullOrWhiteSpace(c.IncrementOnEvent) && !RuleConstants.ValidEvents.Contains(c.IncrementOnEvent))
                        res.AddError(loc, $"incrementOnEvent '{c.IncrementOnEvent}' tidak dikenal.");
                    if (!string.IsNullOrWhiteSpace(c.ResetOnEvent) && !RuleConstants.ValidEvents.Contains(c.ResetOnEvent))
                        res.AddError(loc, $"resetOnEvent '{c.ResetOnEvent}' tidak dikenal.");
                    if (c.EventSlot.HasValue && (c.EventSlot.Value < 1 || c.EventSlot.Value > 6))
                        res.AddError(loc, $"eventSlot {c.EventSlot} di luar rentang 1..6.");
                }
            }

            var timerNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (preset.Timers != null)
            {
                for (int i = 0; i < preset.Timers.Count; i++)
                {
                    var t = preset.Timers[i];
                    string loc = $"timers[{i}]";
                    if (t == null || string.IsNullOrWhiteSpace(t.Name))
                    {
                        res.AddError(loc, "Timer wajib memiliki 'name'.");
                        continue;
                    }
                    loc = $"timer:{t.Name}";
                    timerNames.Add(t.Name.Trim());
                    if (!RuleConstants.ValidScopes.Contains(t.Scope ?? "self"))
                        res.AddError(loc, $"Scope '{t.Scope}' tidak valid (gunakan self, target, atau phase).");
                    if (!string.IsNullOrWhiteSpace(t.StartOnEvent) && !RuleConstants.ValidEvents.Contains(t.StartOnEvent))
                        res.AddError(loc, $"startOnEvent '{t.StartOnEvent}' tidak dikenal.");
                    if (!string.IsNullOrWhiteSpace(t.ResetOnEvent) && !RuleConstants.ValidEvents.Contains(t.ResetOnEvent))
                        res.AddError(loc, $"resetOnEvent '{t.ResetOnEvent}' tidak dikenal.");
                    if (t.EventSlot.HasValue && (t.EventSlot.Value < 1 || t.EventSlot.Value > 6))
                        res.AddError(loc, $"eventSlot {t.EventSlot} di luar rentang 1..6.");
                }
            }

            if (preset.RuntimeOptions != null)
            {
                if (preset.RuntimeOptions.TickMs < 50)
                    res.AddWarning("runtimeOptions.tickMs", "tickMs < 50ms terlalu agresif; runtime akan menormalkan ke minimal 50ms.");
                if (preset.RuntimeOptions.MaxRetries < 0)
                    res.AddError("runtimeOptions.maxRetries", "maxRetries tidak boleh negatif.");
            }

            bool allowSlot1 = preset.RuntimeOptions == null || preset.RuntimeOptions.AllowSlot1AsSkill;

            if (preset.InitialPhaseRules != null)
            {
                for (int i = 0; i < preset.InitialPhaseRules.Count; i++)
                {
                    var ir = preset.InitialPhaseRules[i];
                    string loc = !string.IsNullOrWhiteSpace(ir?.Id) ? $"initialPhaseRule:{ir.Id}" : $"initialPhaseRules[{i}]";
                    if (ir == null)
                    {
                        res.AddError(loc, "InitialPhaseRule bernilai null.");
                        continue;
                    }
                    if (string.IsNullOrWhiteSpace(ir.Phase) || !phaseIds.Contains(ir.Phase.Trim()))
                        res.AddError(loc, $"Fase tujuan '{ir.Phase}' tidak ditemukan.");
                    if (ir.When == null)
                        res.AddError(loc, "InitialPhaseRule wajib memiliki kondisi 'when'.");
                    else
                        ValidateCondition(ir.When, $"{loc}.when", counterNames, timerNames, phaseIds, res);
                }
            }

            var seenRuleIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (preset.GlobalRules != null)
            {
                for (int i = 0; i < preset.GlobalRules.Count; i++)
                {
                    ValidateRule(preset.GlobalRules[i], $"globalRules[{i}]", seenRuleIds, phaseIds, counterNames, timerNames, allowSlot1, res);
                }
            }

            if (preset.Phases != null)
            {
                for (int i = 0; i < preset.Phases.Count; i++)
                {
                    var p = preset.Phases[i];
                    if (p == null || string.IsNullOrWhiteSpace(p.Id)) continue;
                    string ploc = $"phase:{p.Id}";

                    if (p.EnterWhen != null)
                        ValidateCondition(p.EnterWhen, $"{ploc}.enterWhen", counterNames, timerNames, phaseIds, res);
                    if (p.ExitWhen != null)
                        ValidateCondition(p.ExitWhen, $"{ploc}.exitWhen", counterNames, timerNames, phaseIds, res);
                    if (!string.IsNullOrWhiteSpace(p.NextPhase) && !phaseIds.Contains(p.NextPhase.Trim()))
                        res.AddError($"{ploc}.nextPhase", $"Fase tujuan '{p.NextPhase}' tidak ditemukan.");

                    if (p.OnEnter != null)
                        for (int j = 0; j < p.OnEnter.Count; j++)
                            ValidateAction(p.OnEnter[j], $"{ploc}.onEnter[{j}]", phaseIds, counterNames, timerNames, allowSlot1, res);
                    if (p.OnExit != null)
                        for (int j = 0; j < p.OnExit.Count; j++)
                            ValidateAction(p.OnExit[j], $"{ploc}.onExit[{j}]", phaseIds, counterNames, timerNames, allowSlot1, res);
                    if (p.Rules != null)
                        for (int j = 0; j < p.Rules.Count; j++)
                            ValidateRule(p.Rules[j], $"{ploc}.rules[{j}]", seenRuleIds, phaseIds, counterNames, timerNames, allowSlot1, res);
                }
            }

            if ((preset.GlobalRules == null || preset.GlobalRules.Count == 0) &&
                (preset.Phases == null || preset.Phases.All(p => p == null || p.Rules == null || p.Rules.Count == 0)))
            {
                res.AddError("root", "Preset tidak memiliki aturan di 'globalRules' maupun 'phases'.");
            }
        }

        private static void ValidateRule(
            RuleDefinition rule,
            string fallbackLoc,
            HashSet<string> seenRuleIds,
            HashSet<string> phaseIds,
            HashSet<string> counterNames,
            HashSet<string> timerNames,
            bool allowSlot1,
            ValidationResult res)
        {
            if (rule == null)
            {
                res.AddError(fallbackLoc, "Aturan bernilai null.");
                return;
            }

            string loc = !string.IsNullOrWhiteSpace(rule.Id) ? $"rule:{rule.Id}" : fallbackLoc;
            if (string.IsNullOrWhiteSpace(rule.Id))
                res.AddWarning(loc, "Disarankan memberi 'id' unik pada aturan agar log & error mudah dilacak.");
            else if (!seenRuleIds.Add(rule.Id.Trim()))
                res.AddError(loc, $"ID aturan '{rule.Id}' duplikat.");

            if (!string.IsNullOrWhiteSpace(rule.OnEvent) && !RuleConstants.ValidEvents.Contains(rule.OnEvent))
                res.AddError($"{loc}.onEvent", $"Event '{rule.OnEvent}' tidak dikenal.");
            if (rule.EventSlot.HasValue && (rule.EventSlot.Value < 1 || rule.EventSlot.Value > 6))
                res.AddError($"{loc}.eventSlot", $"eventSlot {rule.EventSlot} di luar rentang 1..6.");

            if (rule.When != null)
                ValidateCondition(rule.When, $"{loc}.when", counterNames, timerNames, phaseIds, res);

            var actions = rule.GetActions();
            if (actions.Count == 0)
            {
                res.AddError(loc, "Aturan tidak memiliki 'action' atau 'actions'.");
                return;
            }

            for (int i = 0; i < actions.Count; i++)
            {
                string aloc = actions.Count == 1 ? $"{loc}.action" : $"{loc}.actions[{i}]";
                ValidateAction(actions[i], aloc, phaseIds, counterNames, timerNames, allowSlot1, res);
            }
        }

        private static void ValidateCondition(
            ConditionNode node,
            string loc,
            HashSet<string> counterNames,
            HashSet<string> timerNames,
            HashSet<string> phaseIds,
            ValidationResult res)
        {
            if (node == null)
            {
                res.AddError(loc, "Kondisi bernilai null.");
                return;
            }

            bool hasAll = node.All != null;
            bool hasAny = node.Any != null;
            bool hasNot = node.Not != null;
            bool hasLeaf = !string.IsNullOrWhiteSpace(node.Field) || !string.IsNullOrWhiteSpace(node.Event);

            int modes = (hasAll ? 1 : 0) + (hasAny ? 1 : 0) + (hasNot ? 1 : 0) + (hasLeaf ? 1 : 0);
            if (modes == 0)
            {
                res.AddError(loc, "Node kondisi kosong (gunakan all, any, not, field, atau event).");
                return;
            }
            if (modes > 1)
            {
                res.AddError(loc, "Node kondisi tidak boleh mencampur lebih dari satu jenis (all/any/not/field).");
                return;
            }

            if (hasAll)
            {
                if (node.All.Count == 0) res.AddError(loc, "Daftar 'all' tidak boleh kosong.");
                for (int i = 0; i < node.All.Count; i++)
                    ValidateCondition(node.All[i], $"{loc}.all[{i}]", counterNames, timerNames, phaseIds, res);
                return;
            }
            if (hasAny)
            {
                if (node.Any.Count == 0) res.AddError(loc, "Daftar 'any' tidak boleh kosong.");
                for (int i = 0; i < node.Any.Count; i++)
                    ValidateCondition(node.Any[i], $"{loc}.any[{i}]", counterNames, timerNames, phaseIds, res);
                return;
            }
            if (hasNot)
            {
                ValidateCondition(node.Not, $"{loc}.not", counterNames, timerNames, phaseIds, res);
                return;
            }

            if (!string.IsNullOrWhiteSpace(node.Event))
            {
                if (!RuleConstants.ValidEvents.Contains(node.Event))
                    res.AddError(loc, $"Event '{node.Event}' tidak dikenal.");
                return;
            }

            string field = node.Field.Trim();
            if (ValidButUnsupportedFields.TryGetValue(field, out string reason))
            {
                res.AddUnsupported(loc, $"Field '{field}' valid secara format tetapi belum didukung runtime: {reason}");
            }
            else if (!SupportedFields.Contains(field))
            {
                res.AddError(loc, $"Field kondisi '{field}' tidak dikenal.");
                return;
            }

            string op = string.IsNullOrWhiteSpace(node.Op) ? "=" : node.Op.Trim();
            if (!RuleConstants.ValidOperators.Contains(op))
                res.AddError(loc, $"Operator '{op}' tidak valid.");

            if (!string.IsNullOrWhiteSpace(node.Unit) && !RuleConstants.ValidUnits.Contains(node.Unit.Trim()))
                res.AddError(loc, $"Satuan '{node.Unit}' tidak valid (gunakan raw, pct, sec, ms).");

            if (!string.IsNullOrWhiteSpace(node.Subject) && !RuleConstants.ValidScopes.Contains(node.Subject.Trim()))
                res.AddError(loc, $"Subject '{node.Subject}' tidak valid (gunakan self, target, phase).");

            if (field.StartsWith("slot.", StringComparison.OrdinalIgnoreCase))
            {
                if (!node.Slot.HasValue || node.Slot.Value < 1 || node.Slot.Value > 6)
                    res.AddError(loc, $"Kondisi '{field}' wajib menyertakan 'slot' antara 1 dan 6.");
            }
            if (field.StartsWith("aura.", StringComparison.OrdinalIgnoreCase))
            {
                if (string.IsNullOrWhiteSpace(node.Aura))
                    res.AddError(loc, $"Kondisi '{field}' wajib menyertakan nama 'aura'.");
            }
            if (field.StartsWith("counter.", StringComparison.OrdinalIgnoreCase))
            {
                if (string.IsNullOrWhiteSpace(node.Name))
                    res.AddError(loc, $"Kondisi '{field}' wajib menyertakan 'name' counter.");
                else if (counterNames.Count > 0 && !counterNames.Contains(node.Name.Trim()))
                    res.AddWarning(loc, $"Counter '{node.Name}' belum dideklarasikan di 'counters' (nilai awal akan dianggap 0).");
            }
            if (field.StartsWith("timer.", StringComparison.OrdinalIgnoreCase))
            {
                if (string.IsNullOrWhiteSpace(node.Name))
                    res.AddError(loc, $"Kondisi '{field}' wajib menyertakan 'name' timer.");
                else if (timerNames.Count > 0 && !timerNames.Contains(node.Name.Trim()))
                    res.AddWarning(loc, $"Timer '{node.Name}' belum dideklarasikan di 'timers'.");
            }
            if (string.Equals(field, "phase.id", StringComparison.OrdinalIgnoreCase) &&
                node.Value is string pv && !string.IsNullOrWhiteSpace(pv) &&
                phaseIds.Count > 0 && !phaseIds.Contains(pv.Trim()))
            {
                res.AddWarning(loc, $"ID fase '{pv}' pada perbandingan tidak ditemukan di 'phases'.");
            }

            bool unaryOp = op.Equals("active", StringComparison.OrdinalIgnoreCase)
                || op.Equals("inactive", StringComparison.OrdinalIgnoreCase)
                || op.Equals("unknown", StringComparison.OrdinalIgnoreCase)
                || op.Equals("known", StringComparison.OrdinalIgnoreCase);
            if (!unaryOp && node.Value == null)
                res.AddError(loc, $"Operator '{op}' pada '{field}' membutuhkan 'value'.");
        }

        private static void ValidateAction(
            RuleAction act,
            string loc,
            HashSet<string> phaseIds,
            HashSet<string> counterNames,
            HashSet<string> timerNames,
            bool allowSlot1,
            ValidationResult res)
        {
            if (act == null || string.IsNullOrWhiteSpace(act.Type))
            {
                res.AddError(loc, "Aksi wajib memiliki 'type'.");
                return;
            }

            string t = act.Type.Trim().ToLowerInvariant();
            if (!RuleConstants.ValidActions.Contains(t))
            {
                res.AddError(loc, $"Tipe aksi '{act.Type}' tidak dikenal.");
                return;
            }

            if (!string.IsNullOrWhiteSpace(act.OnFail) && !RuleConstants.ValidFailPolicies.Contains(act.OnFail))
                res.AddError(loc, $"onFail '{act.OnFail}' tidak dikenal.");

            if (act.FallbackSlot.HasValue && (act.FallbackSlot.Value < 1 || act.FallbackSlot.Value > 6))
                res.AddError(loc, $"fallbackSlot {act.FallbackSlot} di luar rentang 1..6.");
            if (!string.IsNullOrWhiteSpace(act.FallbackPhase) && !phaseIds.Contains(act.FallbackPhase.Trim()))
                res.AddError(loc, $"fallbackPhase '{act.FallbackPhase}' tidak ditemukan di 'phases'.");

            switch (t)
            {
                case "cast":
                    ValidateSlot(act.Slot, loc, allowSlot1, res);
                    if (act.LockNext != null)
                        ValidateLock(act.LockNext, $"{loc}.lockNext", counterNames, timerNames, phaseIds, allowSlot1, res);
                    break;

                case "sequence":
                    if (act.Steps == null || act.Steps.Count == 0)
                    {
                        res.AddError(loc, "Aksi 'sequence' wajib memiliki minimal 1 item di 'steps'.");
                    }
                    else
                    {
                        for (int i = 0; i < act.Steps.Count; i++)
                        {
                            var s = act.Steps[i];
                            string sloc = $"{loc}.steps[{i}]";
                            if (s == null)
                            {
                                res.AddError(sloc, "Step bernilai null.");
                                continue;
                            }
                            ValidateSlot(s.Slot, sloc, allowSlot1, res);
                            if (s.When != null)
                                ValidateCondition(s.When, $"{sloc}.when", counterNames, timerNames, phaseIds, res);
                            if (!string.IsNullOrWhiteSpace(s.OnFail) && !RuleConstants.ValidFailPolicies.Contains(s.OnFail))
                                res.AddError(sloc, $"onFail '{s.OnFail}' tidak dikenal.");
                            if (s.FallbackSlot.HasValue && (s.FallbackSlot.Value < 1 || s.FallbackSlot.Value > 6))
                                res.AddError(sloc, $"fallbackSlot {s.FallbackSlot} di luar rentang 1..6.");
                            if (!string.IsNullOrWhiteSpace(s.FallbackPhase) && !phaseIds.Contains(s.FallbackPhase.Trim()))
                                res.AddError(sloc, $"fallbackPhase '{s.FallbackPhase}' tidak ditemukan.");
                            if (s.LockNext != null)
                                ValidateLock(s.LockNext, $"{sloc}.lockNext", counterNames, timerNames, phaseIds, allowSlot1, res);
                        }
                    }
                    if (act.RepeatWhile != null)
                        ValidateCondition(act.RepeatWhile, $"{loc}.repeatWhile", counterNames, timerNames, phaseIds, res);
                    if (act.RepeatUntil != null)
                        ValidateCondition(act.RepeatUntil, $"{loc}.repeatUntil", counterNames, timerNames, phaseIds, res);
                    if (act.FinishAction != null)
                        ValidateAction(act.FinishAction, $"{loc}.finishAction", phaseIds, counterNames, timerNames, allowSlot1, res);
                    break;

                case "set_phase":
                    if (string.IsNullOrWhiteSpace(act.Phase) || !phaseIds.Contains(act.Phase.Trim()))
                        res.AddError(loc, $"Fase '{act.Phase}' tidak ditemukan di 'phases'.");
                    break;

                case "lock_next":
                    ValidateSlot(act.Slot, loc, allowSlot1, res);
                    if (act.CancelWhen != null)
                        ValidateCondition(act.CancelWhen, $"{loc}.cancelWhen", counterNames, timerNames, phaseIds, res);
                    break;

                case "counter_add":
                case "counter_set":
                case "counter_reset":
                    if (string.IsNullOrWhiteSpace(act.Name))
                        res.AddError(loc, $"Aksi '{t}' wajib memiliki 'name'.");
                    break;

                case "timer_start":
                case "timer_reset":
                    if (string.IsNullOrWhiteSpace(act.Name))
                        res.AddError(loc, $"Aksi '{t}' wajib memiliki 'name'.");
                    break;

                case "wait":
                    if (!act.Ms.HasValue || act.Ms.Value < 0)
                        res.AddError(loc, "Aksi 'wait' wajib memiliki 'ms' >= 0.");
                    break;
            }
        }

        private static void ValidateSlot(int? slot, string loc, bool allowSlot1, ValidationResult res)
        {
            if (!slot.HasValue || slot.Value < 1 || slot.Value > 6)
            {
                res.AddError(loc, $"Slot '{slot}' tidak valid (gunakan angka 1..6; slot 1 = active[0]).");
                return;
            }
            if (slot.Value == 1 && !allowSlot1)
            {
                res.AddUnsupported(loc, "Slot 1 digunakan tetapi runtimeOptions.allowSlot1AsSkill = false.");
            }
        }

        private static void ValidateLock(
            ActionLockSpec lockSpec,
            string loc,
            HashSet<string> counterNames,
            HashSet<string> timerNames,
            HashSet<string> phaseIds,
            bool allowSlot1,
            ValidationResult res)
        {
            ValidateSlot(lockSpec.Slot, loc, allowSlot1, res);
            if (lockSpec.CancelWhen != null)
                ValidateCondition(lockSpec.CancelWhen, $"{loc}.cancelWhen", counterNames, timerNames, phaseIds, res);
            if (!string.IsNullOrWhiteSpace(lockSpec.OnFail) && !RuleConstants.ValidFailPolicies.Contains(lockSpec.OnFail))
                res.AddError(loc, $"onFail '{lockSpec.OnFail}' tidak dikenal.");
        }

        public static LegacyExportReport CheckAndExportLegacy(AutoAttackRulePreset preset)
        {
            var report = new LegacyExportReport();
            if (preset == null)
            {
                report.CanConvert = false;
                report.LostFeatures.Add("Preset null.");
                return report;
            }

            string keySuffix = preset.Classes != null && preset.Classes.Count > 0
                ? string.Join("|", preset.Classes.Select(c => c.Trim().ToUpperInvariant()).Where(c => !string.IsNullOrEmpty(c)).Distinct())
                : (!string.IsNullOrWhiteSpace(preset.Name) ? preset.Name.Trim().ToUpperInvariant() : "CLASS");
            report.LegacyKey = $"SS.{keySuffix}";

            if (preset.Phases != null && preset.Phases.Count > 0)
                report.LostFeatures.Add($"Fase ({preset.Phases.Count} fase beserta syarat masuk/keluar & transisi)");
            if (preset.InitialPhaseRules != null && preset.InitialPhaseRules.Count > 0)
                report.LostFeatures.Add("Deteksi fase awal otomatis saat mulai di tengah pertarungan");
            if (preset.Counters != null && preset.Counters.Count > 0)
                report.LostFeatures.Add($"Counter berbasis event ({preset.Counters.Count} counter)");
            if (preset.Timers != null && preset.Timers.Count > 0)
                report.LostFeatures.Add($"Timer berbasis event ({preset.Timers.Count} timer)");

            var legacyTokens = new List<string>();
            var allRules = new List<RuleDefinition>();
            if (preset.GlobalRules != null) allRules.AddRange(preset.GlobalRules);
            if (preset.Phases != null)
                foreach (var p in preset.Phases)
                    if (p?.Rules != null) allRules.AddRange(p.Rules);

            foreach (var r in allRules.OrderByDescending(x => x.Priority))
            {
                if (r == null || !r.Enabled) continue;
                if (!string.IsNullOrWhiteSpace(r.OnEvent))
                    report.LostFeatures.Add($"Aturan '{r.Id}': pemicu event '{r.OnEvent}'");

                string condPrefix = ExtractLegacyCondition(r.When, r.Id, report);
                foreach (var act in r.GetActions())
                {
                    if (act == null) continue;
                    string t = (act.Type ?? string.Empty).ToLowerInvariant();
                    if (t == "cast" && act.Slot.HasValue)
                    {
                        if (act.Slot.Value == 1)
                        {
                            report.LostFeatures.Add($"Aturan '{r.Id}': slot 1 (tidak didukung format SS. lama)");
                            continue;
                        }
                        if (act.LockNext != null)
                            report.LostFeatures.Add($"Aturan '{r.Id}': kunci aksi berikutnya (lockNext -> slot {act.LockNext.Slot})");
                        if (!string.IsNullOrWhiteSpace(act.OnFail) && act.OnFail != "skip")
                            report.LostFeatures.Add($"Aturan '{r.Id}': strategi gagal '{act.OnFail}'");

                        int grimIdx = act.Slot.Value - 1;
                        legacyTokens.Add(string.IsNullOrEmpty(condPrefix) ? grimIdx.ToString() : $"{grimIdx}:{condPrefix}");
                    }
                    else if (t == "sequence" && act.Steps != null)
                    {
                        if (act.RepeatWhile != null || act.RepeatUntil != null)
                            report.LostFeatures.Add($"Aturan '{r.Id}': pengulangan sequence (repeatWhile/repeatUntil)");
                        if (act.FinishAction != null)
                            report.LostFeatures.Add($"Aturan '{r.Id}': aksi penutup (finishAction)");
                        foreach (var s in act.Steps)
                        {
                            if (s == null) continue;
                            if (s.Slot == 1)
                            {
                                report.LostFeatures.Add($"Aturan '{r.Id}': slot 1 pada sequence (tidak didukung format SS.)");
                                continue;
                            }
                            if (s.When != null)
                                report.LostFeatures.Add($"Aturan '{r.Id}': syarat khusus pada langkah slot {s.Slot}");
                            if (s.LockNext != null)
                                report.LostFeatures.Add($"Aturan '{r.Id}': lockNext pada langkah slot {s.Slot}");
                            legacyTokens.Add((s.Slot - 1).ToString());
                        }
                    }
                    else if (t != "none")
                    {
                        report.LostFeatures.Add($"Aturan '{r.Id}': aksi '{act.Type}' tidak didukung format SS. lama");
                    }
                }
            }

            if (legacyTokens.Count == 0)
            {
                report.CanConvert = false;
                report.LegacyValue = string.Empty;
                return report;
            }

            bool wait = preset.RuntimeOptions != null && preset.RuntimeOptions.WaitCooldown;
            report.LegacyValue = string.Join(";", legacyTokens) + (wait ? "wait" : string.Empty);
            report.CanConvert = true;

            // Deduplicate messages preserving order
            var uniqueLost = report.LostFeatures.Distinct().ToList();
            report.LostFeatures.Clear();
            report.LostFeatures.AddRange(uniqueLost);
            return report;
        }

        private static string ExtractLegacyCondition(ConditionNode node, string ruleId, LegacyExportReport report)
        {
            if (node == null) return string.Empty;
            if (node.All != null || node.Any != null || node.Not != null)
            {
                report.LostFeatures.Add($"Aturan '{ruleId}': kondisi gabungan AND/OR/NOT");
                return string.Empty;
            }
            if (!string.IsNullOrWhiteSpace(node.Event))
            {
                report.LostFeatures.Add($"Aturan '{ruleId}': kondisi event '{node.Event}'");
                return string.Empty;
            }

            string f = (node.Field ?? string.Empty).ToLowerInvariant();
            string op = node.Op ?? "=";
            if ((f == "self.hp_pct" || f == "self.mp_pct") &&
                (op == "<" || op == "<=" || op == ">" || op == ">=") &&
                node.Value != null && double.TryParse(node.Value.ToString(), out double pct))
            {
                string prefix = f == "self.mp_pct" ? "SM" : "SH";
                string lOp = (op == ">" || op == ">=") ? ">" : "<";
                return $"{prefix}{lOp}{Math.Max(0, Math.Min(100, (int)Math.Round(pct)))}";
            }

            report.LostFeatures.Add($"Aturan '{ruleId}': kondisi '{node.Field} {op} {node.Value}'");
            return string.Empty;
        }
    }
}
