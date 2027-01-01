using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using Grimoire.Botting;
using Grimoire.UI;

namespace Grimoire.Tools
{
	public static class ClientConfig
	{
		public static Config Config = Config.Load(Application.StartupPath + "\\ClientConfig.cfg");
		public const string C_SKILL_PRESET_PREFIX = "SS.";
		public const string C_SKILL_RULES_PREFIX = "SSR.";
		public const string C_BOTS_DIR = "botsDir";
		public const string C_FLASH = "flash";
		public const string C_LOG_DEBUG_SWF = "logDebugSwf";
		public const string C_SAFE_CELL = "safeCell";
		public const string C_QUEST_LIST_DELAY = "questListDelay";
		public const string C_ACCESS_LEVEL = "accessLevel";
		public const string C_NAME_COLOR = "nameColor";
		public const string C_FPS = "fps";
		public const string C_QUALITY = "quality";
		public const string C_RUFFLE_PATH = "rufflePath";
		public const string C_SPOOF_URL = "spoofUrl";
		public static bool AutoCorrect => BotManager.Instance.chkCorrection.Checked;
		public static bool ProtectFavorites
		{
			get
			{
				string val = GetValue("protectFavorites");
				return val == null || val.Equals("true", System.StringComparison.OrdinalIgnoreCase);
			}
			set
			{
				SetValue("protectFavorites", value.ToString().ToLower());
			}
		}
		public static bool PreviewOnAvatar
		{
			get
			{
				string val = GetValue("previewOnAvatar");
				return val != null && (val.Equals("true", System.StringComparison.OrdinalIgnoreCase) || val == "1");
			}
			set
			{
				SetValue("previewOnAvatar", value.ToString().ToLower());
			}
		}
		public static bool AutoAttackAntiCounter
		{
			get
			{
				string val = GetValue("autoAttackAntiCounter");
				if (val == null) return true;
				return val.Equals("true", System.StringComparison.OrdinalIgnoreCase) || val == "1";
			}
			set
			{
				SetValue("autoAttackAntiCounter", value.ToString().ToLower());
			}
		}
		//public const string C_REPLACESKILLONLOAD = "replaceSkillOnLoadCmd";

		public static string GetValue(string key)
		{
			string value;
			try
			{
				value = Config.Get(key);
			}
			catch
			{
				value = null;
			}
			return value;
		}

		public static void SetValue(string key, string value)
		{
			Config.Set(key, value);
			Config.Save();
		}

		public static bool RemoveValue(string key)
		{
			bool removed = Config.Remove(key);
			if (removed)
				Config.Save();
			return removed;
		}

		public static bool PresetKeyMatchesClass(string keySuffix, string className)
		{
			if (string.IsNullOrWhiteSpace(keySuffix) || string.IsNullOrWhiteSpace(className))
				return false;

			string target = className.Trim();
			if (string.Equals(keySuffix.Trim(), target, StringComparison.OrdinalIgnoreCase))
				return true;

			if (keySuffix.IndexOf('|') >= 0)
			{
				foreach (string part in keySuffix.Split('|'))
				{
					if (string.Equals(part.Trim(), target, StringComparison.OrdinalIgnoreCase))
						return true;
				}
			}
			return false;
		}

		public static bool TryGetSkillPreset(string className, out string matchedKey, out string rawPreset)
		{
			matchedKey = null;
			rawPreset = null;
			if (string.IsNullOrWhiteSpace(className))
				return false;

			string target = className.Trim();
			try
			{
				// 1. Exact match takes priority so a single class can override a shared alias preset.
				string exactKey = $"{C_SKILL_PRESET_PREFIX}{target.ToUpperInvariant()}";
				if (Config.Contents.TryGetValue(exactKey, out string exactVal))
				{
					matchedKey = exactKey;
					rawPreset = exactVal;
					return true;
				}

				// Case-insensitive exact fallback (in case user manually wrote mixed/lowercase key).
				foreach (var kv in Config.Contents)
				{
					if (kv.Key == null || !kv.Key.StartsWith(C_SKILL_PRESET_PREFIX, StringComparison.OrdinalIgnoreCase))
						continue;
					string suffix = kv.Key.Substring(C_SKILL_PRESET_PREFIX.Length).Trim();
					if (string.Equals(suffix, target, StringComparison.OrdinalIgnoreCase))
					{
						matchedKey = kv.Key;
						rawPreset = kv.Value;
						return true;
					}
				}

				// 2. Shared alias key: SS.CLASS A|CLASS B|CLASS C=...
				foreach (var kv in Config.Contents)
				{
					if (kv.Key == null || !kv.Key.StartsWith(C_SKILL_PRESET_PREFIX, StringComparison.OrdinalIgnoreCase))
						continue;
					string suffix = kv.Key.Substring(C_SKILL_PRESET_PREFIX.Length);
					if (suffix.IndexOf('|') >= 0 && PresetKeyMatchesClass(suffix, target))
					{
						matchedKey = kv.Key;
						rawPreset = kv.Value;
						return true;
					}
				}
			}
			catch { }
			return false;
		}

		public static string GetSkillPreset(string className)
		{
			return TryGetSkillPreset(className, out _, out string val) ? val : null;
		}

		public static List<string> GetSkillPresetClasses()
		{
			var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			try
			{
				foreach (string key in Config.Contents.Keys)
				{
					if (key != null && key.StartsWith(C_SKILL_PRESET_PREFIX, StringComparison.OrdinalIgnoreCase))
					{
						string suffix = key.Substring(C_SKILL_PRESET_PREFIX.Length);
						foreach (string part in suffix.Split('|'))
						{
							string cls = part.Trim();
							if (!string.IsNullOrEmpty(cls))
								set.Add(cls);
						}
					}
				}
			}
			catch { }
			var list = set.ToList();
			list.Sort(StringComparer.OrdinalIgnoreCase);
			return list;
		}

		public static List<string> GetSkillPresetEntries()
		{
			var list = new List<string>();
			try
			{
				foreach (string key in Config.Contents.Keys)
				{
					if (key != null && key.StartsWith(C_SKILL_PRESET_PREFIX, StringComparison.OrdinalIgnoreCase))
					{
						string suffix = key.Substring(C_SKILL_PRESET_PREFIX.Length).Trim();
						if (!string.IsNullOrEmpty(suffix))
							list.Add(suffix);
					}
				}
				list.Sort(StringComparer.OrdinalIgnoreCase);
			}
			catch { }
			return list;
		}

		public static bool TryGetSkillRulePresetPath(string className, out string matchedKey, out string filePath)
		{
			matchedKey = null;
			filePath = null;
			if (string.IsNullOrWhiteSpace(className))
				return false;

			string target = className.Trim();
			try
			{
				string exactKey = $"{C_SKILL_RULES_PREFIX}{target.ToUpperInvariant()}";
				if (Config.Contents.TryGetValue(exactKey, out string exactVal))
				{
					matchedKey = exactKey;
					filePath = ResolveRulePath(exactVal);
					return !string.IsNullOrWhiteSpace(filePath);
				}

				foreach (var kv in Config.Contents)
				{
					if (kv.Key == null || !kv.Key.StartsWith(C_SKILL_RULES_PREFIX, StringComparison.OrdinalIgnoreCase))
						continue;
					string suffix = kv.Key.Substring(C_SKILL_RULES_PREFIX.Length);
					if (PresetKeyMatchesClass(suffix, target))
					{
						matchedKey = kv.Key;
						filePath = ResolveRulePath(kv.Value);
						return !string.IsNullOrWhiteSpace(filePath);
					}
				}
			}
			catch { }
			return false;
		}

		public static void SetSkillRulePresetPath(string classKeySuffix, string fullOrRelativePath)
		{
			if (string.IsNullOrWhiteSpace(classKeySuffix) || string.IsNullOrWhiteSpace(fullOrRelativePath))
				return;
			string normalized = string.Join("|",
				classKeySuffix.Split('|').Select(p => p.Trim().ToUpperInvariant()).Where(p => !string.IsNullOrEmpty(p)).Distinct(StringComparer.OrdinalIgnoreCase));
			if (string.IsNullOrEmpty(normalized)) return;
			SetValue($"{C_SKILL_RULES_PREFIX}{normalized}", fullOrRelativePath.Trim());
		}

		public static void ReloadFromDisk()
		{
			try
			{
				string path = Application.StartupPath + "\\ClientConfig.cfg";
				Config = Config.Load(path);
			}
			catch { }
		}

		public static List<string> GetSkillRuleEntries()
		{
			var list = new List<string>();
			try
			{
				foreach (string key in Config.Contents.Keys)
				{
					if (key != null && key.StartsWith(C_SKILL_RULES_PREFIX, StringComparison.OrdinalIgnoreCase))
					{
						string suffix = key.Substring(C_SKILL_RULES_PREFIX.Length).Trim();
						if (!string.IsNullOrEmpty(suffix))
							list.Add(suffix);
					}
				}
				list.Sort(StringComparer.OrdinalIgnoreCase);
			}
			catch { }
			return list;
		}

		private static string ResolveRulePath(string rawPath)
		{
			if (string.IsNullOrWhiteSpace(rawPath)) return null;
			string trimmed = rawPath.Trim();
			if (System.IO.Path.IsPathRooted(trimmed)) return trimmed;
			return System.IO.Path.Combine(Application.StartupPath, trimmed);
		}
	}
}
