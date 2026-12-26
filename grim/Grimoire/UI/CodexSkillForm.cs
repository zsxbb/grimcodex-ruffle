using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using DarkUI.Forms;
using Grimoire.Game;
using Grimoire.Networking;
using Grimoire.Tools;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Grimoire.UI
{
    public partial class CodexSkillForm : GrimDarkForm
    {
        private static CodexSkillForm _instance;
        public static CodexSkillForm Instance => (_instance == null || _instance.IsDisposed) ? (_instance = new CodexSkillForm()) : _instance;

        public static bool IsActive => _isEnabled;

        private static volatile bool _isEnabled;
        private static int _priorityCastDepth;

        /// <summary>
        /// True while Skill Moment is actively waiting for GCD / executing a priority skill,
        /// allowing Auto Attack and Maid to yield the Global Cooldown cleanly.
        /// </summary>
        public static bool IsCastingPrioritySkill => Volatile.Read(ref _priorityCastDepth) > 0;

        private readonly object _rulesLock = new object();
        private List<SkillMomentRule> _rules = new List<SkillMomentRule>();

        private CodexSkillForm()
        {
            InitializeComponent();
            this.TopMost = true;
            this.timerUpdate.Enabled = false;
        }

        private void SyncTimerState()
        {
            if (this.IsDisposed || timerUpdate == null)
                return;
            bool shouldRun = this.Visible || _isEnabled;
            if (timerUpdate.Enabled != shouldRun)
                timerUpdate.Enabled = shouldRun;
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            SyncTimerState();
        }

        private void CodexSkillForm_Load(object sender, EventArgs e)
        {
            // Initialize Skill Moment defaults
            cmbTriggerType.SelectedIndex = 0;
            cmbSkill1.SelectedIndex = 4;
            cmbOccurrence.SelectedIndex = 0;
            cmbHpType.SelectedIndex = 0;
            txtHpValue.Text = "70, 50, 30";
            txtDelay.Text = "0";
            SyncTimerState();
        }

        private void ResetAllRuleStates()
        {
            lock (_rulesLock)
            {
                foreach (var rule in _rules)
                {
                    rule.MatchCount = 0;
                    rule.TriggeredThresholds?.Clear();
                    rule.LastTargetName = null;
                }
            }
        }

        /// <summary>
        /// Resets match counters and HP threshold tracking when changing rooms/maps so
        /// Odd/Even rules and thresholds always start fresh on the next encounter.
        /// </summary>
        public static void NotifyAreaChanged()
        {
            if (!_isEnabled)
                return;
            try
            {
                Instance.ResetAllRuleStates();
            }
            catch { }
        }

        private void chkEnableSkillMoment_CheckedChanged(object sender, EventArgs e)
        {
            _isEnabled = chkEnableSkillMoment.Checked;
            Flash.FlashCall2 -= SkillMomentAnimsHandler;
            if (_isEnabled)
            {
                ResetAllRuleStates();
                Flash.FlashCall2 += SkillMomentAnimsHandler;
            }
            SyncTimerState();
        }

        private void cmbTriggerType_SelectedIndexChanged(object sender, EventArgs e)
        {
            bool isMsg = cmbTriggerType.SelectedIndex == 0;

            lblKeyword.Visible = isMsg;
            txtKeyword.Visible = isMsg;
            lblOccurrence.Visible = isMsg;
            cmbOccurrence.Visible = isMsg;

            lblHpType.Visible = !isMsg;
            cmbHpType.Visible = !isMsg;
            lblHpValue.Visible = !isMsg;
            txtHpValue.Visible = !isMsg;
        }

        private void btnAddRule_Click(object sender, EventArgs e)
        {
            if (cmbTriggerType.SelectedIndex < 0)
            {
                MessageBox.Show("Please select a trigger type!", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            if (cmbSkill1.SelectedIndex < 0)
            {
                MessageBox.Show("Please select a skill action!", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            string triggerType = cmbTriggerType.SelectedItem.ToString();
            string skill1 = cmbSkill1.SelectedItem.ToString();

            string keyword = "";
            string occurrence = "";
            string hpType = "";
            string hpValueStr = "";

            if (triggerType == "By Message")
            {
                keyword = txtKeyword.Text.Trim();
                if (string.IsNullOrEmpty(keyword))
                {
                    MessageBox.Show("Keyword cannot be empty for By Message trigger!", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
                occurrence = cmbOccurrence.SelectedIndex >= 0 ? cmbOccurrence.SelectedItem.ToString() : "All Matches";
            }
            else // By HP Monster
            {
                hpType = cmbHpType.SelectedIndex >= 0 ? cmbHpType.SelectedItem.ToString() : "Percentage (%)";
                hpValueStr = txtHpValue.Text.Trim();
                if (string.IsNullOrEmpty(hpValueStr))
                {
                    MessageBox.Show("Thresholds cannot be empty for By HP Monster trigger!", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
            }

            int delaySeconds = 0;
            if (!int.TryParse(txtDelay.Text.Trim(), out delaySeconds) || delaySeconds < 0)
            {
                delaySeconds = 0;
            }

            var rule = new SkillMomentRule
            {
                TriggerType = triggerType,
                Keyword = keyword,
                Skill1 = skill1,
                Occurrence = occurrence,
                HpType = hpType,
                HpValueString = hpValueStr,
                DelaySeconds = delaySeconds
            };

            lock (_rulesLock)
            {
                _rules.Add(rule);
            }
            lstRules.Items.Add(rule, true);

            // Reset inputs
            txtKeyword.Clear();
            txtDelay.Text = "0";
        }

        private void lstRules_ItemCheck(object sender, ItemCheckEventArgs e)
        {
            lock (_rulesLock)
            {
                if (e.Index >= 0 && e.Index < _rules.Count)
                {
                    _rules[e.Index].IsEnabled = (e.NewValue == CheckState.Checked);
                }
            }
        }

        private void btnRemoveRule_Click(object sender, EventArgs e)
        {
            if (lstRules.SelectedIndex >= 0)
            {
                int idx = lstRules.SelectedIndex;
                lock (_rulesLock)
                {
                    if (idx < _rules.Count)
                        _rules.RemoveAt(idx);
                }
                lstRules.Items.RemoveAt(idx);
            }
            else
            {
                MessageBox.Show("Please select a rule to remove!", "Warning", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void btnSaveRules_Click(object sender, EventArgs e)
        {
            string configFolder = Path.Combine(Application.StartupPath, "Config");
            if (!Directory.Exists(configFolder))
                Directory.CreateDirectory(configFolder);

            using (SaveFileDialog saveFileDialog = new SaveFileDialog())
            {
                saveFileDialog.Title = "Save Skill Moment Rules";
                saveFileDialog.InitialDirectory = configFolder;
                saveFileDialog.Filter = "Skill Moment Config|*.json";
                saveFileDialog.DefaultExt = ".json";
                if (saveFileDialog.ShowDialog() == DialogResult.OK)
                {
                    try
                    {
                        List<SkillMomentRule> snapshot;
                        lock (_rulesLock)
                        {
                            for (int i = 0; i < _rules.Count && i < lstRules.Items.Count; i++)
                            {
                                _rules[i].IsEnabled = lstRules.GetItemChecked(i);
                            }
                            snapshot = _rules.ToList();
                        }
                        File.WriteAllText(saveFileDialog.FileName, JsonConvert.SerializeObject(snapshot, Formatting.Indented));
                        MessageBox.Show("Rules saved successfully!", "Info", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show("Unable to save rules: " + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                }
            }
        }

        private void btnLoadRules_Click(object sender, EventArgs e)
        {
            string configFolder = Path.Combine(Application.StartupPath, "Config");
            if (!Directory.Exists(configFolder))
                Directory.CreateDirectory(configFolder);

            using (OpenFileDialog openFileDialog = new OpenFileDialog())
            {
                openFileDialog.Title = "Load Skill Moment Rules";
                openFileDialog.InitialDirectory = configFolder;
                openFileDialog.Filter = "Skill Moment Config|*.json";
                openFileDialog.DefaultExt = ".json";
                if (openFileDialog.ShowDialog() == DialogResult.OK)
                {
                    try
                    {
                        string json = File.ReadAllText(openFileDialog.FileName);
                        var loadedRules = JsonConvert.DeserializeObject<List<SkillMomentRule>>(json);
                        if (loadedRules != null)
                        {
                            lock (_rulesLock)
                            {
                                _rules = loadedRules;
                            }
                            lstRules.Items.Clear();
                            foreach (var rule in loadedRules)
                            {
                                lstRules.Items.Add(rule, rule.IsEnabled);
                            }
                            MessageBox.Show("Rules loaded successfully!", "Info", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        }
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show("Unable to load rules: " + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                }
            }
        }

        private void timerUpdate_Tick(object sender, EventArgs e)
        {
            if (!this.Visible && !_isEnabled)
            {
                timerUpdate.Enabled = false;
                return;
            }

            if (!Player.IsLoggedIn)
            {
                if (this.Visible)
                    lblCurrentTarget.Text = "Target: None";
                return;
            }

            if (!Player.IsAlive)
            {
                if (this.Visible)
                    lblCurrentTarget.Text = "Target: None";
                ResetAllRuleStates();
                return;
            }

            string rawTargetName = Player.GetTargetName;
            if (this.Visible)
            {
                if (string.IsNullOrEmpty(rawTargetName) || rawTargetName == "null")
                    lblCurrentTarget.Text = "Target: None";
                else
                    lblCurrentTarget.Text = "Target: " + rawTargetName.Replace("\"", "");
            }

            if (!_isEnabled)
                return;

            SkillMomentRule[] hpRules;
            lock (_rulesLock)
            {
                hpRules = _rules.Where(r => r.IsEnabled && r.TriggerType == "By HP Monster").ToArray();
            }
            if (hpRules.Length == 0)
                return;

            try
            {
                if (string.IsNullOrEmpty(rawTargetName) || rawTargetName == "null")
                    return;

                string currentTargetName = rawTargetName.Replace("\"", "");

                int currentMaxHp = 0;
                try
                {
                    string maxHpStr = Flash.GetGameObject("world.myAvatar.target.objData.intHPMax");
                    if (!string.IsNullOrEmpty(maxHpStr))
                        LenientIntConverter.TryParse(maxHpStr, out currentMaxHp);
                }
                catch { }

                string currentTargetKey = $"{currentTargetName}_{currentMaxHp}";

                foreach (var rule in hpRules)
                {
                    if (rule.LastTargetName != currentTargetKey)
                    {
                        rule.LastTargetName = currentTargetKey;
                        if (rule.TriggeredThresholds == null)
                            rule.TriggeredThresholds = new HashSet<int>();
                        else
                            rule.TriggeredThresholds.Clear();
                    }

                    int currentHpVal = (rule.HpType == "Percentage (%)") ? GetTargetHealthPercent() : GetTargetHealthActual();
                    if (currentHpVal < 0) continue;

                    // Remove any triggered thresholds that the monster's HP has now exceeded (e.g., due to reset or heal)
                    if (rule.TriggeredThresholds != null)
                    {
                        rule.TriggeredThresholds.RemoveWhere(th => currentHpVal > th);
                    }

                    var thresholds = rule.ParseThresholds();
                    bool thresholdMatched = false;
                    int matchedThreshold = -1;
                    foreach (int th in thresholds)
                    {
                        if (currentHpVal <= th)
                        {
                            if (rule.TriggeredThresholds == null)
                                rule.TriggeredThresholds = new HashSet<int>();

                            if (!rule.TriggeredThresholds.Contains(th))
                            {
                                rule.TriggeredThresholds.Add(th);
                                thresholdMatched = true;
                                matchedThreshold = th;
                                break;
                            }
                        }
                    }

                    if (thresholdMatched)
                    {
                        string skillToUse = rule.Skill1;
                        int delaySec = rule.DelaySeconds;
                        _ = Task.Run(() => TriggerSkillMomentAsync(rule, matchedThreshold, skillToUse, delaySec));
                    }
                }
            }
            catch { }
        }

        private async Task TriggerSkillMomentAsync(SkillMomentRule rule, int th, string skillToUse, int delaySec)
        {
            try
            {
                bool success = await ExecuteSkillWithWait(skillToUse, delaySec).ConfigureAwait(false);
                if (!success && _isEnabled && rule.TriggeredThresholds != null && Player.IsAlive)
                {
                    lock (_rulesLock)
                    {
                        rule.TriggeredThresholds.Remove(th);
                    }
                }
            }
            catch { }
        }

        private int GetTargetHealthPercent()
        {
            try
            {
                string hpStr = Flash.GetGameObject("world.myAvatar.target.objData.intHP");
                string maxHpStr = Flash.GetGameObject("world.myAvatar.target.objData.intHPMax");
                if (!string.IsNullOrEmpty(hpStr) && !string.IsNullOrEmpty(maxHpStr))
                {
                    if (LenientIntConverter.TryParse(hpStr, out int hp) &&
                        LenientIntConverter.TryParse(maxHpStr, out int maxHp) &&
                        maxHp > 0)
                    {
                        return (int)(((double)hp / maxHp) * 100);
                    }
                }
            }
            catch { }
            return -1;
        }

        private int GetTargetHealthActual()
        {
            try
            {
                string hpStr = Flash.GetGameObject("world.myAvatar.target.objData.intHP");
                if (!string.IsNullOrEmpty(hpStr) &&
                    LenientIntConverter.TryParse(hpStr, out int hp))
                {
                    return hp;
                }
            }
            catch { }
            return -1;
        }

        private async Task<bool> ExecuteSkillWithWait(string index, int delaySeconds)
        {
            try
            {
                if (delaySeconds > 0)
                {
                    await Task.Delay(delaySeconds * 1000).ConfigureAwait(false);
                }

                if (!_isEnabled || !Player.IsLoggedIn || !Player.IsAlive)
                    return false;

                Interlocked.Increment(ref _priorityCastDepth);
                try
                {
                    // Wait until skill is actually off GCD/cooldown (up to 3.5s) while Auto Attack / Maid yield.
                    int waitedMs = 0;
                    const int maxReadyWaitMs = 3500;
                    while (waitedMs < maxReadyWaitMs)
                    {
                        if (!_isEnabled || !Player.IsLoggedIn || !Player.IsAlive)
                            return false;

                        int cd = Player.SkillAvailable(index);
                        if (cd <= 0)
                            break;

                        int step = Math.Min(cd, 120);
                        if (step < 40) step = 40;
                        await Task.Delay(step).ConfigureAwait(false);
                        waitedMs += step;
                    }

                    if (!_isEnabled || !Player.IsLoggedIn || !Player.IsAlive)
                        return false;

                    // Ensure we have a valid target before casting.
                    if (!Player.HasTarget)
                    {
                        Player.AttackMonster("*");
                        await Task.Delay(80).ConfigureAwait(false);
                    }

                    // Only trust SkillAvailable(index) > 0 as cast confirmation once we saw it ready (<= 0) first.
                    bool wasReadyBeforeCast = Player.SkillAvailable(index) <= 0;
                    for (int attempt = 0; attempt < 12; attempt++)
                    {
                        if (!_isEnabled || !Player.IsLoggedIn || !Player.IsAlive)
                            return false;

                        if (!wasReadyBeforeCast)
                        {
                            int cd = Player.SkillAvailable(index);
                            if (cd > 0)
                            {
                                await Task.Delay(Math.Min(cd, 100)).ConfigureAwait(false);
                                continue;
                            }
                            wasReadyBeforeCast = true;
                        }

                        if (!Player.HasTarget)
                        {
                            Player.AttackMonster("*");
                        }

                        Player.ForceUseSkill(index);
                        await Task.Delay(100).ConfigureAwait(false);

                        if (Player.SkillAvailable(index) > 0)
                            return true;
                    }
                }
                finally
                {
                    Interlocked.Decrement(ref _priorityCastDepth);
                }
            }
            catch { }
            return false;
        }

        private static List<string> ExtractServerMessages(string rawPacket)
        {
            var messages = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            void AddUnique(string text)
            {
                if (string.IsNullOrWhiteSpace(text))
                    return;
                string normalized = text.Trim();
                if (seen.Add(normalized))
                    messages.Add(normalized);
            }

            string trimmed = rawPacket.TrimStart();
            if (trimmed.StartsWith("{"))
            {
                JObject json = JObject.Parse(trimmed);
                JObject bigObj = json["b"]?["o"] as JObject;
                if (bigObj == null)
                    return messages;

                if (bigObj["anims"] is JArray anims)
                {
                    foreach (JToken animToken in anims)
                    {
                        if (animToken is JObject anim)
                            AddUnique(anim["msg"]?.ToString());
                    }
                }

                if (bigObj["a"] is JArray actions)
                {
                    foreach (JToken actionToken in actions)
                    {
                        if (!(actionToken is JObject action))
                            continue;

                        if (action["auras"] is JArray auras)
                        {
                            foreach (JToken auraToken in auras)
                            {
                                if (auraToken is JObject aura)
                                    AddUnique(aura["msgOn"]?.ToString());
                            }
                        }

                        if (action["aura"] is JObject singleAura)
                        {
                            AddUnique(singleAura["msgOn"]?.ToString());
                        }
                    }
                }
            }
            else if (trimmed.StartsWith("%xt%warning%", StringComparison.OrdinalIgnoreCase))
            {
                string[] parts = trimmed.Split('%');
                if (parts.Length > 4)
                    AddUnique(parts[4]);
            }

            return messages;
        }

        private static bool MatchesKeyword(string msg, string keywordSpec)
        {
            if (string.IsNullOrWhiteSpace(msg) || string.IsNullOrWhiteSpace(keywordSpec))
                return false;

            if (keywordSpec.IndexOf(',') < 0)
                return msg.IndexOf(keywordSpec.Trim(), StringComparison.OrdinalIgnoreCase) >= 0;

            string[] terms = keywordSpec.Split(',');
            foreach (string rawTerm in terms)
            {
                string term = rawTerm.Trim();
                if (term.Length > 0 && msg.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
            return false;
        }

        private void SkillMomentAnimsHandler(string function, params object[] args)
        {
            if (function != "packetFromServer" || !_isEnabled) return;
            if (args == null || args.Length == 0 || !(args[0] is string rawPacket) || string.IsNullOrEmpty(rawPacket))
                return;

            try
            {
                List<string> messages = ExtractServerMessages(rawPacket);
                if (messages.Count == 0)
                    return;

                SkillMomentRule[] rulesSnapshot;
                lock (_rulesLock)
                {
                    rulesSnapshot = _rules.ToArray();
                }

                foreach (var rule in rulesSnapshot)
                {
                    if (!rule.IsEnabled) continue;

                    string triggerType = rule.TriggerType ?? "By Message";
                    if (triggerType != "By Message") continue;
                    if (string.IsNullOrWhiteSpace(rule.Keyword)) continue;

                    // Deduplicate per packet: at most 1 match increment per rule per server packet.
                    bool matched = false;
                    foreach (string msg in messages)
                    {
                        if (MatchesKeyword(msg, rule.Keyword))
                        {
                            matched = true;
                            break;
                        }
                    }

                    if (!matched)
                        continue;

                    int count;
                    lock (_rulesLock)
                    {
                        rule.MatchCount++;
                        count = rule.MatchCount;
                    }

                    if (rule.Occurrence == "Odd Matches (1, 3, 5...)")
                    {
                        if (count % 2 == 0) continue;
                    }
                    else if (rule.Occurrence == "Even Matches (2, 4, 6...)")
                    {
                        if (count % 2 != 0) continue;
                    }

                    string skillToUse = rule.Skill1;
                    int delaySec = rule.DelaySeconds;
                    _ = Task.Run(() => ExecuteSkillWithWait(skillToUse, delaySec));
                }
            }
            catch { }
        }

        private void CodexSkillForm_FormClosing(object sender, FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing || e.CloseReason == CloseReason.TaskManagerClosing)
            {
                e.Cancel = true;
                Hide();
                SyncTimerState();
            }
        }
    }

    public class SkillMomentRule
    {
        public bool IsEnabled { get; set; } = true;
        public string TriggerType { get; set; }
        public string Keyword { get; set; }
        public string Skill1 { get; set; }
        public string Occurrence { get; set; }
        public string HpType { get; set; }
        public string HpValueString { get; set; }
        public int DelaySeconds { get; set; } = 0;

        [JsonIgnore]
        public int MatchCount { get; set; }

        [JsonIgnore]
        public string LastTargetName { get; set; }

        [JsonIgnore]
        public HashSet<int> TriggeredThresholds { get; set; } = new HashSet<int>();

        public List<int> ParseThresholds()
        {
            var list = new List<int>();
            if (string.IsNullOrEmpty(HpValueString)) return list;
            try
            {
                var parts = HpValueString.Split(',');
                foreach (var part in parts)
                {
                    if (int.TryParse(part.Trim(), out int val))
                    {
                        list.Add(val);
                    }
                }
            }
            catch { }
            return list.OrderByDescending(x => x).ToList();
        }

        public override string ToString()
        {
            string triggerType = TriggerType ?? "By Message";
            string skillAction = $"Skill {Skill1}";
            string delayStr = DelaySeconds > 0 ? $" [{DelaySeconds}s]" : "";

            if (triggerType == "By Message")
            {
                string occStr = "";
                if (Occurrence == "Odd Matches (1, 3, 5...)") occStr = " (Odd)";
                else if (Occurrence == "Even Matches (2, 4, 6...)") occStr = " (Even)";

                return $"[Msg] \"{Keyword}\"{occStr}{delayStr} -> {skillAction}";
            }
            else // By HP Monster
            {
                string hpTypeSuffix = HpType == "Percentage (%)" ? "%" : "";
                return $"[HP] <= {HpValueString}{hpTypeSuffix}{delayStr} -> {skillAction}";
            }
        }
    }
}
