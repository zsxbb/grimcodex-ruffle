using System;

namespace Grimoire.Botting.Commands.Misc.Statements
{
    public class StatementCommand
    {
        public string Tag
        {
            get;
            set;
        }

        public string Text
        {
            get;
            set;
        }

        public string Value1
        {
            get;
            set;
        }

        public string Value2
        {
            get;
            set;
        }

        public string Description1
        {
            get;
            set;
        }

        public string Description2
        {
            get;
            set;
        }

        protected static string NormalizeVarKey(string rawKey)
        {
            if (string.IsNullOrWhiteSpace(rawKey))
                return string.Empty;

            string key = rawKey.Trim();
            if (key.Length >= 2 && key[0] == '[' && key[key.Length - 1] == ']')
                key = key.Substring(1, key.Length - 2).Trim();
            return key;
        }

        protected static bool TryResolveVariable(string rawKey, out string value)
        {
            string key = NormalizeVarKey(rawKey);
            if (string.IsNullOrEmpty(key))
            {
                value = null;
                return false;
            }

            if (Configuration.Tempvariable.TryGetValue(key, out string strVal))
            {
                value = strVal ?? string.Empty;
                return true;
            }

            if (Configuration.Tempvalues.TryGetValue(key, out int intVal))
            {
                value = intVal.ToString();
                return true;
            }

            value = null;
            return false;
        }

        protected static string ResolveLiteralOrVar(IBotEngine instance, string raw)
        {
            if (string.IsNullOrEmpty(raw))
                return string.Empty;

            if (instance != null && (raw.IndexOf('[') >= 0 || raw.IndexOf("{PLAYERNAME}", StringComparison.Ordinal) >= 0))
                return instance.ResolveVars(raw);

            return raw;
        }

        protected static bool TryResolveVarComparisonOperands(
            IBotEngine instance,
            string raw1,
            string raw2,
            out string val1,
            out string val2)
        {
            bool r1 = TryResolveSingleVarOperand(instance, raw1, out string v1, out bool missingBracket1);
            bool r2 = TryResolveSingleVarOperand(instance, raw2, out string v2, out bool missingBracket2);

            if (missingBracket1 || missingBracket2 || (!r1 && !r2))
            {
                val1 = null;
                val2 = null;
                return false;
            }

            val1 = v1;
            val2 = v2;
            return true;
        }

        private static bool TryResolveSingleVarOperand(
            IBotEngine instance,
            string raw,
            out string value,
            out bool missingBracketVar)
        {
            missingBracketVar = false;
            if (raw == null)
            {
                value = string.Empty;
                return false;
            }

            string trimmed = raw.Trim();
            if (trimmed.IndexOf('[') >= 0 || trimmed.IndexOf("{PLAYERNAME}", StringComparison.Ordinal) >= 0)
            {
                if (trimmed.Length >= 2 && trimmed[0] == '[' && trimmed[trimmed.Length - 1] == ']' && trimmed.IndexOf('[', 1) < 0)
                {
                    if (TryResolveVariable(trimmed, out value))
                        return true;

                    missingBracketVar = true;
                    value = null;
                    return false;
                }

                value = instance != null ? instance.ResolveVars(raw) : raw;
                return true;
            }

            if (TryResolveVariable(trimmed, out value))
                return true;

            value = raw;
            return false;
        }

        protected static bool TryResolveIntValue(IBotEngine instance, string rawKey, out int value)
        {
            string key = ResolveIntKey(instance, rawKey);
            if (!string.IsNullOrEmpty(key) && Configuration.Tempvalues.TryGetValue(key, out value))
                return true;

            value = 0;
            return false;
        }

        protected static bool TryParseIntOperand(IBotEngine instance, string raw, out int value)
        {
            string resolved = ResolveIntKey(instance, raw);
            return int.TryParse(resolved, out value);
        }

        private static string ResolveIntKey(IBotEngine instance, string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
                return string.Empty;

            if (instance != null && instance.IsVar(raw))
            {
                string varKey = instance.GetVar(raw);
                if (Configuration.Tempvariable.TryGetValue(varKey, out string varVal))
                    return varVal ?? string.Empty;
                if (Configuration.Tempvalues.TryGetValue(varKey, out int intVal))
                    return intVal.ToString();
                return string.Empty;
            }

            return raw.Trim();
        }
    }
}