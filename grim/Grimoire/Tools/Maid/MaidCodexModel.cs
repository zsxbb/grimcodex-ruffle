using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Forms;
using Newtonsoft.Json;

namespace Grimoire.Tools.Maid
{
    public class MaidCodexAccountConfig
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string Username { get; set; } = "";
        public string Password { get; set; } = "";
        public string ClassName { get; set; } = "";
        public string MasterIgn { get; set; } = "";
        public string ServerName { get; set; } = "";
        public string SkillCombo { get; set; } = DefaultSkillCombo;
        [JsonIgnore]
        public string JoinMap { get; set; } = "";
        public bool WaitSkill { get; set; } = false;
        public bool AntiCounter { get; set; } = true;
        public bool CopyWalk { get; set; } = false;
        public bool UseHeal { get; set; } = false;
        public string HealSkills { get; set; } = DefaultHealSkills;
        public int HealHealthPercent { get; set; } = DefaultHealHealthPercent;
        public bool AttackPriorityEnabled { get; set; } = false;
        public string AttackPriority { get; set; } = "";
        public bool StartHidden { get; set; } = true;

        public const string AutoServerOption = "With Master";
        public const string LegacyAutoServerOption = "Auto (Follow Main)";
        public const string DefaultSkillCombo = "1,2,3,4";
        public const string DefaultHealSkills = "1,2";
        public const int DefaultHealHealthPercent = 40;

        public static bool IsWithMasterServer(string serverName)
        {
            return string.IsNullOrWhiteSpace(serverName) ||
                   serverName.Equals(AutoServerOption, StringComparison.OrdinalIgnoreCase) ||
                   serverName.Equals(LegacyAutoServerOption, StringComparison.OrdinalIgnoreCase);
        }

        public string GetDisplayTitle(int fallbackIndex)
        {
            return string.IsNullOrWhiteSpace(Username)
                ? $"Account {fallbackIndex}"
                : Username.Trim();
        }
    }

    public class MaidCodexIpcStatus
    {
        /// <summary>
        /// "status" or "log"
        /// </summary>
        public string Type { get; set; } = "status";
        public string State { get; set; } = "Starting";
        public string Detail { get; set; } = "";
        public string Server { get; set; } = "";
        public string Map { get; set; } = "";
        public string Cell { get; set; } = "";
        public string EquippedClass { get; set; } = "";
        public bool IsLoggedIn { get; set; }
        public bool IsWindowVisible { get; set; }
        public string LogMessage { get; set; }
    }

    public static class MaidCodexStore
    {
        public static readonly string[] DefaultServers = new[]
        {
            "Artix",
            "Yorumi",
            "Gravelyn",
            "Twilly",
            "Safiria",
            "Galanoth",
            "Espada",
            "Alteon",
            "Swordhaven",
            "Twig",
            "Sir Ver",
            "Sepulchure"
        };

        public static readonly string[] PopularClasses = new[]
        {
            "Lord of Order",
            "Legion Revenant",
            "ArchPaladin",
            "StoneCrusher",
            "Chaos Avenger",
            "Void HighLord",
            "Verus DoomKnight",
            "Chrono ShadowSlayer",
            "Chrono ShadowHunter",
            "Arcana Invoker",
            "ArchMage",
            "LightCaster",
            "Dragon of Time",
            "Quantum Chronomancer",
            "Frostval Barbarian",
            "Infinity Knight",
            "Lich",
            "Blaze Binder",
            "Master Ranger"
        };

        private const string EncryptedPrefix = "MAIDCODEX_DPAPI_V1:";
        private static readonly byte[] DpapiEntropy = Encoding.UTF8.GetBytes("GrimCodex.MaidCodex.AccountStore.v1");

        public static string ConfigPath => Path.Combine(Application.StartupPath, "data", "MaidCodex.json");
        private static string LegacyConfigPath => Path.Combine(Application.StartupPath, "MaidCodex.json");

        public static List<MaidCodexAccountConfig> Load()
        {
            string sourcePath = null;
            bool loadedFromLegacy = false;

            if (File.Exists(ConfigPath))
            {
                sourcePath = ConfigPath;
            }
            else if (File.Exists(LegacyConfigPath))
            {
                sourcePath = LegacyConfigPath;
                loadedFromLegacy = true;
            }

            if (sourcePath != null)
            {
                try
                {
                    string raw = File.ReadAllText(sourcePath, Encoding.UTF8);
                    bool wasEncrypted;
                    string json = UnprotectPayload(raw, out wasEncrypted);
                    if (!string.IsNullOrWhiteSpace(json))
                    {
                        var list = JsonConvert.DeserializeObject<List<MaidCodexAccountConfig>>(json);
                        if (list != null && list.Count > 0)
                        {
                            foreach (var item in list)
                            {
                                if (string.IsNullOrWhiteSpace(item.Id))
                                    item.Id = Guid.NewGuid().ToString("N");
                                if (MaidCodexAccountConfig.IsWithMasterServer(item.ServerName))
                                    item.ServerName = "";
                                if (string.IsNullOrWhiteSpace(item.SkillCombo))
                                    item.SkillCombo = MaidCodexAccountConfig.DefaultSkillCombo;
                                if (item.HealSkills == null)
                                    item.HealSkills = MaidCodexAccountConfig.DefaultHealSkills;
                                if (item.HealHealthPercent < 1 || item.HealHealthPercent > 99)
                                    item.HealHealthPercent = MaidCodexAccountConfig.DefaultHealHealthPercent;
                                if (item.AttackPriority == null)
                                    item.AttackPriority = "";
                                item.JoinMap = "";
                                item.StartHidden = true;
                            }

                            // Auto-migrate legacy plaintext or root-folder file into encrypted data\MaidCodex.json.
                            if (loadedFromLegacy || !wasEncrypted)
                            {
                                if (Save(list) && loadedFromLegacy && File.Exists(ConfigPath))
                                {
                                    try { File.Delete(LegacyConfigPath); } catch { }
                                }
                            }

                            return list;
                        }
                    }
                }
                catch { }
            }

            return new List<MaidCodexAccountConfig>
            {
                new MaidCodexAccountConfig()
            };
        }

        public static bool Save(List<MaidCodexAccountConfig> accounts)
        {
            try
            {
                if (accounts == null) return false;
                string dir = Path.GetDirectoryName(ConfigPath);
                if (!string.IsNullOrEmpty(dir))
                    Directory.CreateDirectory(dir);

                string json = JsonConvert.SerializeObject(accounts, Formatting.Indented);
                string payload = ProtectPayload(json);

                string tempPath = ConfigPath + ".tmp";
                File.WriteAllText(tempPath, payload, Encoding.UTF8);
                if (File.Exists(ConfigPath))
                {
                    File.Replace(tempPath, ConfigPath, null);
                }
                else
                {
                    File.Move(tempPath, ConfigPath);
                }
                return true;
            }
            catch
            {
                try
                {
                    string tempPath = ConfigPath + ".tmp";
                    if (File.Exists(tempPath)) File.Delete(tempPath);
                }
                catch { }
                return false;
            }
        }

        private static string ProtectPayload(string json)
        {
            byte[] plainBytes = Encoding.UTF8.GetBytes(json);
            byte[] cipherBytes = ProtectedData.Protect(plainBytes, DpapiEntropy, DataProtectionScope.CurrentUser);
            return EncryptedPrefix + Convert.ToBase64String(cipherBytes);
        }

        private static string UnprotectPayload(string raw, out bool wasEncrypted)
        {
            wasEncrypted = false;
            if (string.IsNullOrWhiteSpace(raw))
                return null;

            string trimmed = raw.Trim();
            if (trimmed.StartsWith(EncryptedPrefix, StringComparison.Ordinal))
            {
                wasEncrypted = true;
                string b64 = trimmed.Substring(EncryptedPrefix.Length);
                byte[] cipherBytes = Convert.FromBase64String(b64);
                byte[] plainBytes = ProtectedData.Unprotect(cipherBytes, DpapiEntropy, DataProtectionScope.CurrentUser);
                return Encoding.UTF8.GetString(plainBytes);
            }

            return trimmed;
        }
    }
}

