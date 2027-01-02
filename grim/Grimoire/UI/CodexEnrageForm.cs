using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using DarkUI.Forms;
using Grimoire.Game;
using Grimoire.Tools;
using Newtonsoft.Json.Linq;

namespace Grimoire.UI
{
    public partial class CodexEnrageForm : GrimDarkForm
    {
        private static CodexEnrageForm _instance;
        public static CodexEnrageForm Instance => (_instance == null || _instance.IsDisposed) ? (_instance = new CodexEnrageForm()) : _instance;

        public static bool IsActive => _isEnabled;

        private static volatile bool _isEnabled;
        private static int _priorityCastDepth;

        /// <summary>
        /// True while Loop Enrage is actively waiting for GCD / casting Scroll of Enrage,
        /// allowing Auto Attack and Maid to yield the Global Cooldown cleanly.
        /// </summary>
        public static bool IsCastingPrioritySkill => Volatile.Read(ref _priorityCastDepth) > 0;

        private const string TauntSkill = "5";
        private const string TargetAura = "Focus";
        private const double TriggerSeconds = 4.6;
        private const double WatchdogSeconds = 10.5;

        private enum TauntState
        {
            Idle,
            WaitingForManualStart,
            WaitingForPartner,
            CountingDown,
            Casting
        }

        private readonly object _stateLock = new object();
        private TauntState _state = TauntState.Idle;
        private DateTime _turnStartTime = DateTime.MinValue;
        private DateTime _lastMyCastTime = DateTime.MinValue;
        private bool _isCasting = false;
        private volatile bool _isTaunt1 = true;

        private CodexEnrageForm()
        {
            InitializeComponent();
            Disposed += (s, e) =>
            {
                Grimoire.Networking.Proxy.Instance.ReceivedFromServer -= LoopTauntPacketHandler;
            };
            this.TopMost = true;
            this.timerUpdate.Enabled = false;
            _isTaunt1 = rbTaunt1.Checked;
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

        private void CodexEnrageForm_Load(object sender, EventArgs e)
        {
            _isTaunt1 = rbTaunt1.Checked;
            SyncTimerState();
        }

        public static void NotifyAreaChanged()
        {
            if (!_isEnabled)
                return;
            try
            {
                Instance.ResetCycleThreadSafe();
            }
            catch { }
        }

        private void rbTaunt_CheckedChanged(object sender, EventArgs e)
        {
            _isTaunt1 = rbTaunt1.Checked;
            if (_isEnabled)
            {
                ResetCycle();
            }
        }

        private void chkEnableLoopEnrage_CheckedChanged(object sender, EventArgs e)
        {
            _isTaunt1 = rbTaunt1.Checked;
            _isEnabled = chkEnableLoopEnrage.Checked;
            Grimoire.Networking.Proxy.Instance.ReceivedFromServer -= LoopTauntPacketHandler;
            if (_isEnabled)
            {
                ResetCycle();
                Grimoire.Networking.Proxy.Instance.ReceivedFromServer += LoopTauntPacketHandler;
            }
            else
            {
                lock (_stateLock)
                {
                    _state = TauntState.Idle;
                    _turnStartTime = DateTime.MinValue;
                    _lastMyCastTime = DateTime.MinValue;
                    _isCasting = false;
                }
                lblStatus.Text = "Status: Idle";
            }
            SyncTimerState();
        }

        private void ResetCycleThreadSafe()
        {
            lock (_stateLock)
            {
                _turnStartTime = DateTime.MinValue;
                _lastMyCastTime = DateTime.MinValue;
                _isCasting = false;
                _state = _isTaunt1 ? TauntState.WaitingForManualStart : TauntState.WaitingForPartner;
            }
        }

        private void ResetCycle()
        {
            ResetCycleThreadSafe();
            if (_isTaunt1)
            {
                lblStatus.Text = "Status: Opening: Trigger Manual";
            }
            else
            {
                lblStatus.Text = "Status: Waiting for Taunt 1...";
            }
        }

        private void LoopTauntPacketHandler(Grimoire.Networking.Message message)
        {
            if (!_isEnabled) return;
            try
            {
                if (message is Grimoire.Networking.JsonMessage packet && packet.DataObject is JObject bigObj)
                {
                    if (bigObj["a"] is JArray actions)
                    {
                        foreach (JToken actionToken in actions)
                        {
                            if (!(actionToken is JObject action))
                                continue;

                            string cmd = action["cmd"]?.ToString();
                            if (cmd != "aura+" && cmd != "auraUpdate")
                                continue;

                            string tInf = action["tInf"]?.ToString();
                            if (!string.IsNullOrEmpty(tInf) && tInf.StartsWith("p:", StringComparison.OrdinalIgnoreCase))
                                continue;

                            bool focusFound = false;

                            // Check multiple auras array
                            if (action["auras"] is JArray auras)
                            {
                                foreach (JToken auraToken in auras)
                                {
                                    if (auraToken is JObject aura &&
                                        string.Equals(aura["nam"]?.ToString(), TargetAura, StringComparison.OrdinalIgnoreCase))
                                    {
                                        focusFound = true;
                                        break;
                                    }
                                }
                            }

                            // Check single aura object
                            if (!focusFound && action["aura"] is JObject singleAura &&
                                string.Equals(singleAura["nam"]?.ToString(), TargetAura, StringComparison.OrdinalIgnoreCase))
                            {
                                focusFound = true;
                            }

                            if (focusFound)
                            {
                                OnFocusDetected();
                                break;
                            }
                        }
                    }
                }
            }
            catch { }
        }

        private void OnFocusDetected()
        {
            DateTime now = DateTime.UtcNow;

            lock (_stateLock)
            {
                // 1. If Taunt 1 is waiting for the user's manual opening cast
                if (_state == TauntState.WaitingForManualStart)
                {
                    // User just casted manual opening! Focus is now on the boss.
                    _lastMyCastTime = now;
                    _state = TauntState.WaitingForPartner;
                    return;
                }

                // 2. If we just casted within the last 2.0s, this packet is our own Focus confirmation
                if (_lastMyCastTime != DateTime.MinValue && (now - _lastMyCastTime).TotalSeconds < 2.0)
                {
                    _state = TauntState.WaitingForPartner;
                    return;
                }

                // 3. New Focus aura from partner / another player!
                // Always start or reset the 4.6-second countdown (including if already CountingDown).
                if (_state == TauntState.WaitingForPartner ||
                    _state == TauntState.Idle ||
                    _state == TauntState.CountingDown)
                {
                    _turnStartTime = now;
                    _state = TauntState.CountingDown;
                }
            }
        }

        private bool _polling;

        private void timerUpdate_Tick(object sender, EventArgs e) =>
            _ = Grimoire.UI.UiTasks.Observe(timerUpdate_TickAsync(sender, e), nameof(timerUpdate_Tick));

        private async System.Threading.Tasks.Task timerUpdate_TickAsync(object sender, EventArgs e)
        {
            if (_polling || IsDisposed || Disposing || (!Visible && !_isEnabled)) return;
            _polling = true;
            try
            {
                var live = await Task.Run(Player.CombatStatus);
                if (!IsDisposed && !Disposing && (Visible || _isEnabled)) ApplyCombatStatus(live);
            }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex); }
            finally { _polling = false; }
        }

        private void ApplyCombatStatus(JObject live)
        {
            if (!live.Value<bool>("loggedIn"))
            {
                if (this.Visible)
                {
                    lblCurrentTarget.Text = "Target: None";
                    if (_isEnabled)
                        lblStatus.Text = "Status: Waiting for login...";
                }
                return;
            }

            if (live.Value<int>("hp") <= 0)
            {
                if (this.Visible)
                {
                    lblStatus.Text = "Status: Dead (Waiting respawn)";
                    lblCurrentTarget.Text = "Target: None";
                }
                return;
            }

            if (this.Visible)
            {
                string rawTargetName = live.Value<string>("target");
                bool hasTarget = !string.IsNullOrEmpty(rawTargetName) && rawTargetName != "null";
                lblCurrentTarget.Text = hasTarget
                    ? "Target: " + rawTargetName.Replace("\"", "")
                    : "Target: None";
            }

            if (!_isEnabled) return;

            DateTime now = DateTime.UtcNow;
            TauntState stateSnapshot;
            DateTime turnStartSnapshot;
            DateTime lastMyCastSnapshot;
            bool isCastingSnapshot;
            bool triggerNormalCast = false;
            bool triggerWatchdogCast = false;

            lock (_stateLock)
            {
                stateSnapshot = _state;
                turnStartSnapshot = _turnStartTime;
                lastMyCastSnapshot = _lastMyCastTime;
                isCastingSnapshot = _isCasting;

                if (_state == TauntState.CountingDown)
                {
                    double elapsed = (now - _turnStartTime).TotalSeconds;
                    if (elapsed >= TriggerSeconds && !_isCasting)
                    {
                        _state = TauntState.Casting;
                        _isCasting = true;
                        triggerNormalCast = true;
                    }
                }
                else if (_state == TauntState.WaitingForPartner &&
                         _lastMyCastTime != DateTime.MinValue &&
                         (now - _lastMyCastTime).TotalSeconds >= WatchdogSeconds &&
                         !_isCasting)
                {
                    _state = TauntState.Casting;
                    _isCasting = true;
                    triggerWatchdogCast = true;
                }
            }

            if (triggerNormalCast)
            {
                if (this.Visible)
                    lblStatus.Text = "Status: Casting Taunt!";
                _ = Task.Run(() => TriggerTauntCastAsync());
                return;
            }

            if (triggerWatchdogCast)
            {
                if (this.Visible)
                    lblStatus.Text = "Status: Watchdog Emergency Taunt!";
                _ = Task.Run(() => TriggerTauntCastAsync());
                return;
            }

            if (!this.Visible)
                return;

            // Update UI status safely on UI thread
            switch (stateSnapshot)
            {
                case TauntState.WaitingForManualStart:
                    lblStatus.Text = "Status: Opening: Trigger Manual";
                    break;
                case TauntState.CountingDown:
                    double remain = Math.Max(0, TriggerSeconds - (now - turnStartSnapshot).TotalSeconds);
                    lblStatus.Text = $"Status: Taunt in {remain:F1}s";
                    break;
                case TauntState.Casting:
                    lblStatus.Text = "Status: Casting Taunt!";
                    break;
                case TauntState.WaitingForPartner:
                    if (lastMyCastSnapshot == DateTime.MinValue)
                    {
                        lblStatus.Text = "Status: Waiting for Taunt 1...";
                    }
                    else
                    {
                        double timeSinceMyCast = (now - lastMyCastSnapshot).TotalSeconds;
                        string partnerLabel = _isTaunt1 ? "Taunt 2" : "Taunt 1";
                        lblStatus.Text = $"Status: {partnerLabel}'s Turn ({timeSinceMyCast:F1}s)";
                    }
                    break;
                default:
                    lblStatus.Text = "Status: Idle";
                    break;
            }
        }

        private async Task TriggerTauntCastAsync()
        {
            try
            {
                bool success = await ExecuteSkillWithRetry(TauntSkill).ConfigureAwait(false);
                lock (_stateLock)
                {
                    _lastMyCastTime = success
                        ? DateTime.UtcNow
                        : DateTime.UtcNow.AddSeconds(-(WatchdogSeconds - 2.0));
                    if (_isEnabled && _state == TauntState.Casting)
                        _state = TauntState.WaitingForPartner;
                }
            }
            catch { }
            finally
            {
                lock (_stateLock)
                {
                    _isCasting = false;
                }
            }
        }

        private async Task<bool> ExecuteSkillWithRetry(string index)
        {
            try
            {
                if (!_isEnabled || !Player.IsLoggedIn || !Player.IsAlive)
                    return false;

                Interlocked.Increment(ref _priorityCastDepth);
                try
                {
                    // Ensure monster is targeted
                    if (!Player.HasTarget)
                    {
                        try { Flash.Call("AttackMonster", "*"); } catch { }
                        await Task.Delay(100).ConfigureAwait(false);
                    }

                    // Wait until Scroll of Enrage is actually off GCD/cooldown (up to 3.5s) while Auto Attack / Maid yield.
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

                    bool wasReadyBeforeCast = Player.SkillAvailable(index) <= 0;

                    // Cast and verify cooldown after confirming ready state
                    for (int i = 0; i < 10; i++)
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
                            try { Flash.Call("AttackMonster", "*"); } catch { }
                        }

                        Player.ForceUseSkill(index);
                        await Task.Delay(120).ConfigureAwait(false);

                        if (Player.SkillAvailable(index) > 0)
                        {
                            return true;
                        }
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

        private void CodexEnrageForm_FormClosing(object sender, FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing || e.CloseReason == CloseReason.TaskManagerClosing)
            {
                e.Cancel = true;
                Hide();
                SyncTimerState();
            }
        }
    }
}
