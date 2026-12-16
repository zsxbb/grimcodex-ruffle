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

		public static List<string> GetSkillPresetClasses()
		{
			var list = new List<string>();
			try
			{
				foreach (string key in Config.Contents.Keys)
				{
					if (key != null && key.StartsWith(C_SKILL_PRESET_PREFIX, StringComparison.OrdinalIgnoreCase))
					{
						string cls = key.Substring(C_SKILL_PRESET_PREFIX.Length).Trim();
						if (!string.IsNullOrEmpty(cls))
							list.Add(cls);
					}
				}
				list.Sort(StringComparer.OrdinalIgnoreCase);
			}
			catch { }
			return list;
		}
	}
}
