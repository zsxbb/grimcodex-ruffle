using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Grimoire.Tools.Maid
{
    /// <summary>
    /// Ultra-lightweight Pure C# headless AQW SmartFoxServer socket client.
    /// Runs in-process (~5-10 MB RAM per account, 0% GPU, ~1-2s login).
    /// Protocol aligned with Froztt13/aqw-python.
    /// </summary>
    public sealed class MaidCodexSocketClient : IDisposable
    {
        private const string LoginApiUrl = "https://game.aq.com/game/api/login/now?";
        private const double MaxCooldownReduction = 0.5;
        private const int AutoAttackMinGapMs = 300;
        private const int ActiveSkillMinGapMs = 700;
        private const int CooldownStartDelayMs = 200;

        private static readonly HttpClient SharedHttp = CreateHttpClient();
        private static readonly Random Rng = new Random();

        private static HttpClient CreateHttpClient()
        {
            try
            {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            }
            catch { }

            var handler = new HttpClientHandler
            {
                AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate
            };
            var client = new HttpClient(handler)
            {
                Timeout = TimeSpan.FromSeconds(18)
            };
            client.DefaultRequestHeaders.TryAddWithoutValidation(
                "User-Agent",
                "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36");
            return client;
        }

        private sealed class PlayerEntry
        {
            public int UserId;
            public string Username;
            public string Cell = "Enter";
            public string Pad = "Spawn";
            public int State = 1;
            public int Hp = 100;
            public int HpMax = 100;
            public int Tx;
            public int Ty;
        }

        private sealed class MonsterEntry
        {
            public int MonMapId;
            public string MonId = "";
            public string Name = "";
            public string Cell = "Enter";
            public int State = 1;
            public int Hp = 1;
            public int HpMax = 1;
        }

        private sealed class ItemEntry
        {
            public int ItemId;
            public int CharItemId;
            public string Name;
            public string Slot; // "ar" = Class
            public bool Equipped;
        }

        private sealed class SkillEntry
        {
            public string Ref; // "aa", "a1", "a2", "a3", "a4"
            public string Name;
            public int CooldownMs;
            public int ManaCost; // signed: auto-attack may be negative (restores mana)
            public string TargetType; // "h", "f", "s"
            public int MaxTargets;
            public DateTime NextReadyUtc = DateTime.MinValue;
        }

        private sealed class AuthResult
        {
            public bool Success;
            public string ErrorMessage;
            public string Username;
            public string Token;
            public string ServerName;
            public string ServerIp;
            public int ServerPort;
        }

        private readonly object _configLock = new object();
        private readonly object _stateLock = new object();
        private readonly object _sendLock = new object();

        private readonly Action<MaidCodexIpcStatus> _onStatus;
        private readonly Action<string> _onLog;

        private string _username;
        private string _password;
        private string _className;
        private string _masterIgn;
        private string _requestedServer;
        private string _skillComboText;
        private List<string> _skillComboRefs;
        private bool _waitSkill;
        private bool _antiCounter;
        private bool _copyWalk;
        private bool _useHeal;
        private List<string> _healSkillRefs;
        private int _healHealthPercent = MaidCodexAccountConfig.DefaultHealHealthPercent;
        private int _healCycleIdx;
        private bool _attackPriorityEnabled;
        private List<string> _attackPriorityList;
        private volatile bool _counterAttackActive;
        private int _counterAttackSeq;
        private string _pendingJoinMap;

        private CancellationTokenSource _cts;
        private TcpClient _tcp;
        private NetworkStream _stream;

        private volatile bool _isRunning;
        private volatile bool _isConnected;
        private volatile bool _isLoggedIn;
        private volatile bool _policyOk;
        private volatile bool _inventoryLoaded;
        private volatile bool _bankLoaded;
        private volatile bool _bankLoadingStarted;
        private volatile bool _classNeedsEquip;
        private volatile bool _isAlive = true;
        private volatile bool _autoGoto = true;
        private volatile bool _autoAttack = true;

        private TaskCompletionSource<bool> _policyTcs;
        private TaskCompletionSource<bool> _loginRespTcs;
        private string _loginRespError;

        private int _sfsUserId;
        private int _charId;
        private string _authToken = "";
        private string _canonicalUsername = "";
        private string _activeServerName = "";
        private int _roomId = 1;
        private string _mapName = "";
        private string _myCell = "Enter";
        private string _myPad = "Spawn";
        private int _myX;
        private int _myY;
        private int _myHp = 100;
        private int _myHpMax = 100;
        private int _myMp = 100;
        private int _myMpMax = 100;
        private double _cdReduction = 0.0;
        private double _manaCostMult = 1.0;
        private int _spamBackoffMs = 0;
        private DateTime _lastSpamTimeUtc = DateTime.MinValue;
        private string _equippedClass = "";
        private DateTime _deathTimeUtc = DateTime.MinValue;
        private DateTime _lastAnyCastUtc = DateTime.MinValue;

        private readonly Dictionary<string, PlayerEntry> _players = new Dictionary<string, PlayerEntry>(StringComparer.OrdinalIgnoreCase);
        private readonly List<int> _roomUserIds = new List<int>();
        private readonly Dictionary<int, string> _roomUserNames = new Dictionary<int, string>();
        private readonly Dictionary<int, MonsterEntry> _monsters = new Dictionary<int, MonsterEntry>();
        private readonly List<ItemEntry> _inventory = new List<ItemEntry>();
        private readonly List<ItemEntry> _bank = new List<ItemEntry>();
        private readonly List<SkillEntry> _skills = new List<SkillEntry>();

        private string _lastWarnText = "";
        private int _lastWarnTick;

        public bool IsRunning => _isRunning;

        public MaidCodexSocketClient(
            string username,
            string password,
            string className,
            string masterIgn,
            string serverName,
            string skillCombo,
            bool waitSkill,
            string joinMap,
            Action<MaidCodexIpcStatus> onStatus,
            Action<string> onLog,
            bool autoGoto = true,
            bool autoAttack = true,
            bool antiCounter = true,
            bool copyWalk = false,
            bool useHeal = false,
            string healSkills = MaidCodexAccountConfig.DefaultHealSkills,
            int healHealthPercent = MaidCodexAccountConfig.DefaultHealHealthPercent,
            bool attackPriorityEnabled = false,
            string attackPriority = "")
        {
            _username = (username ?? "").Trim();
            _password = password ?? "";
            _className = (className ?? "").Trim();
            _masterIgn = (masterIgn ?? "").Trim();
            _requestedServer = (serverName ?? "").Trim();
            _skillComboText = string.IsNullOrWhiteSpace(skillCombo)
                ? MaidCodexAccountConfig.DefaultSkillCombo
                : skillCombo.Trim();
            _skillComboRefs = ParseSkillCombo(_skillComboText);
            _waitSkill = waitSkill;
            _antiCounter = antiCounter;
            _copyWalk = copyWalk;
            _useHeal = useHeal;
            _healSkillRefs = ParseSkillCombo(healSkills, allowEmptyDefault: true);
            _healHealthPercent = ClampHealthPercent(healHealthPercent);
            _attackPriorityEnabled = attackPriorityEnabled;
            _attackPriorityList = ParseAttackPriority(attackPriority);
            _autoGoto = autoGoto;
            _autoAttack = autoAttack;
            _onStatus = onStatus;
            _onLog = onLog;
            _classNeedsEquip = !string.IsNullOrWhiteSpace(_className);
        }

        public void SetAutomationModes(bool autoGoto, bool autoAttack)
        {
            bool changed = (_autoGoto != autoGoto) || (_autoAttack != autoAttack);
            _autoGoto = autoGoto;
            _autoAttack = autoAttack;
            if (changed)
            {
                Log($"Mode -> Auto Goto: {(autoGoto ? "ON" : "OFF")}, Auto-Attack: {(autoAttack ? "ON" : "OFF")}");
            }
        }

        private static string NormalizeMapSpec(string mapSpec)
        {
            if (string.IsNullOrWhiteSpace(mapSpec))
                return "";
            string s = mapSpec.Trim();
            if (s.StartsWith("/join ", StringComparison.OrdinalIgnoreCase))
                s = s.Substring(6).Trim();
            else if (s.StartsWith("join ", StringComparison.OrdinalIgnoreCase))
                s = s.Substring(5).Trim();
            return s;
        }

        public void RequestManualJoin(string mapSpec)
        {
            string normalized = NormalizeMapSpec(mapSpec);
            if (string.IsNullOrWhiteSpace(normalized))
                return;

            lock (_configLock)
            {
                _pendingJoinMap = normalized;
            }
            Log($"Joining {normalized}...");
        }

        private static int ClampHealthPercent(int pct)
        {
            if (pct < 1) return 1;
            if (pct > 99) return 99;
            return pct;
        }

        private static List<string> ParseAttackPriority(string raw)
        {
            var result = new List<string>();
            if (!string.IsNullOrWhiteSpace(raw))
            {
                string[] parts = raw.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries);
                foreach (string part in parts)
                {
                    string t = part.Trim();
                    if (!string.IsNullOrEmpty(t))
                        result.Add(t);
                }
            }
            return result;
        }

        private static List<string> ParseSkillCombo(string comboText, bool allowEmptyDefault = false)
        {
            var result = new List<string>();
            if (!string.IsNullOrWhiteSpace(comboText))
            {
                string[] tokens = comboText.Split(new[] { ',', ';', ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                foreach (string raw in tokens)
                {
                    string t = raw.Trim().ToLowerInvariant();
                    switch (t)
                    {
                        case "0":
                        case "a":
                        case "aa":
                            result.Add("aa");
                            break;
                        case "1":
                        case "a1":
                            result.Add("a1");
                            break;
                        case "2":
                        case "a2":
                            result.Add("a2");
                            break;
                        case "3":
                        case "a3":
                            result.Add("a3");
                            break;
                        case "4":
                        case "a4":
                            result.Add("a4");
                            break;
                        case "5":
                        case "i1":
                            result.Add("i1");
                            break;
                    }
                }
            }

            if (result.Count == 0 && !allowEmptyDefault)
            {
                result.Add("a1");
                result.Add("a2");
                result.Add("a3");
                result.Add("a4");
            }
            return result;
        }

        public void SetHealAndPriorityOptions(
            bool useHeal,
            string healSkills,
            int healHealthPercent,
            bool attackPriorityEnabled,
            string attackPriority)
        {
            lock (_configLock)
            {
                _useHeal = useHeal;
                _healSkillRefs = ParseSkillCombo(healSkills, allowEmptyDefault: true);
                _healHealthPercent = ClampHealthPercent(healHealthPercent);
                _attackPriorityEnabled = attackPriorityEnabled;
                _attackPriorityList = ParseAttackPriority(attackPriority);
            }
        }

        public List<string> GetDetectedClasses()
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var others = new List<string>();
            string equipped;

            lock (_stateLock)
            {
                equipped = (_equippedClass ?? "").Trim();
                foreach (var item in _inventory)
                {
                    if (!string.IsNullOrWhiteSpace(item.Name) &&
                        string.Equals(item.Slot, "ar", StringComparison.OrdinalIgnoreCase) &&
                        seen.Add(item.Name.Trim()))
                    {
                        others.Add(item.Name.Trim());
                    }
                }
                foreach (var item in _bank)
                {
                    if (!string.IsNullOrWhiteSpace(item.Name) &&
                        string.Equals(item.Slot, "ar", StringComparison.OrdinalIgnoreCase) &&
                        seen.Add(item.Name.Trim()))
                    {
                        others.Add(item.Name.Trim());
                    }
                }
            }

            others.Sort(StringComparer.OrdinalIgnoreCase);
            if (!string.IsNullOrWhiteSpace(equipped))
            {
                others.RemoveAll(c => c.Equals(equipped, StringComparison.OrdinalIgnoreCase));
                others.Insert(0, equipped);
            }
            return others;
        }

        public async Task<List<string>> WaitAndGetDetectedClassesAsync(int waitBankMs, CancellationToken ct)
        {
            int waited = 0;
            while (!ct.IsCancellationRequested && _isRunning && !_inventoryLoaded && waited < 6000)
            {
                await SafeDelay(150, ct).ConfigureAwait(false);
                waited += 150;
            }
            int bankWait = 0;
            while (!ct.IsCancellationRequested && _isRunning && !_bankLoaded && bankWait < waitBankMs)
            {
                await SafeDelay(150, ct).ConfigureAwait(false);
                bankWait += 150;
            }
            return GetDetectedClasses();
        }

        public static async Task<(List<string> Classes, string Error)> DetectClassesHeadlessAsync(
            string username,
            string password,
            string serverName,
            CancellationToken ct)
        {
            using (var probe = new MaidCodexSocketClient(
                username,
                password,
                className: "",
                masterIgn: "",
                serverName: serverName,
                skillCombo: MaidCodexAccountConfig.DefaultSkillCombo,
                waitSkill: false,
                joinMap: "",
                onStatus: null,
                onLog: null,
                autoGoto: false,
                autoAttack: false))
            {
                probe._isRunning = true;
                probe._cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                var pct = probe._cts.Token;

                try
                {
                    AuthResult auth = await probe.AuthenticateHttpAsync(
                        probe._username,
                        probe._password,
                        probe._requestedServer,
                        pct).ConfigureAwait(false);
                    if (!auth.Success)
                        return (new List<string>(), auth.ErrorMessage ?? "Login failed");

                    probe._canonicalUsername = auth.Username;
                    probe._authToken = auth.Token;
                    probe._activeServerName = auth.ServerName;

                    bool connected = await probe.ConnectAndLoginSfsAsync(auth, pct).ConfigureAwait(false);
                    if (!connected)
                        return (new List<string>(), "Failed to connect to server");

                    int waited = 0;
                    bool retriedInv = false;
                    while (!pct.IsCancellationRequested && probe._isConnected && !probe._inventoryLoaded && waited < 8000)
                    {
                        if (!retriedInv && waited >= 2500 && probe._sfsUserId > 0 && probe._roomId > 0)
                        {
                            retriedInv = true;
                            probe.SendRaw($"%xt%zm%retrieveUserDatas%{probe._roomId}%{probe._sfsUserId}%");
                            probe.SendRaw($"%xt%zm%retrieveInventory%{probe._roomId}%{probe._sfsUserId}%");
                        }
                        await SafeDelay(150, pct).ConfigureAwait(false);
                        waited += 150;
                    }

                    int bankWait = 0;
                    while (!pct.IsCancellationRequested && probe._isConnected && !probe._bankLoaded && bankWait < 4000)
                    {
                        await SafeDelay(150, pct).ConfigureAwait(false);
                        bankWait += 150;
                    }

                    var classes = probe.GetDetectedClasses();
                    if (classes.Count == 0 && !probe._inventoryLoaded)
                        return (classes, "Timed out waiting for inventory");

                    return (classes, null);
                }
                catch (OperationCanceledException)
                {
                    return (new List<string>(), "Detect cancelled");
                }
                catch (Exception ex)
                {
                    return (new List<string>(), ex.Message);
                }
                finally
                {
                    probe._isRunning = false;
                    try
                    {
                        if (probe._isConnected && probe._isLoggedIn)
                        {
                            probe.SendRaw("<msg t='sys'><body action='logout' r='-1'></body></msg>");
                            await Task.Delay(150).ConfigureAwait(false);
                        }
                    }
                    catch { }
                    probe.CloseSocket();
                }
            }
        }

        public void SetCombatAndFollowOptions(bool antiCounter, bool copyWalk)
        {
            bool changed;
            lock (_configLock)
            {
                changed = (_antiCounter != antiCounter) || (_copyWalk != copyWalk);
                _antiCounter = antiCounter;
                _copyWalk = copyWalk;
            }
            if (!antiCounter)
            {
                _counterAttackActive = false;
            }
            if (changed)
            {
                Log($"Options -> Anti Counter: {(antiCounter ? "ON" : "OFF")}, Copy Walk: {(copyWalk ? "ON" : "OFF")}");
            }
            if (copyWalk && _isConnected && _isAlive)
            {
                SyncExactPositionToMaster();
            }
        }

        private void SyncExactPositionToMaster()
        {
            string master;
            bool copyWalk;
            lock (_configLock)
            {
                master = _masterIgn;
                copyWalk = _copyWalk;
            }
            if (!copyWalk || string.IsNullOrWhiteSpace(master) || !_isAlive)
                return;

            int targetX = 0;
            int targetY = 0;
            bool sameCell = false;
            lock (_stateLock)
            {
                if (_players.TryGetValue(master, out var mp) &&
                    mp.Cell.Equals(_myCell, StringComparison.OrdinalIgnoreCase) &&
                    (mp.Tx != 0 || mp.Ty != 0))
                {
                    sameCell = true;
                    targetX = mp.Tx;
                    targetY = mp.Ty;
                }
            }

            if (sameCell && (_myX != targetX || _myY != targetY))
            {
                _myX = targetX;
                _myY = targetY;
                SendRaw($"%xt%zm%mv%{_roomId}%{targetX}%{targetY}%8%");
            }
        }

        public void UpdateLiveConfig(
            string className,
            string masterIgn,
            string serverName,
            string skillCombo,
            bool waitSkill,
            string joinMap,
            bool antiCounter = true,
            bool copyWalk = false,
            bool useHeal = false,
            string healSkills = MaidCodexAccountConfig.DefaultHealSkills,
            int healHealthPercent = MaidCodexAccountConfig.DefaultHealHealthPercent,
            bool attackPriorityEnabled = false,
            string attackPriority = "")
        {
            string newClass = (className ?? "").Trim();
            string newMaster = (masterIgn ?? "").Trim();
            string newCombo = string.IsNullOrWhiteSpace(skillCombo)
                ? MaidCodexAccountConfig.DefaultSkillCombo
                : skillCombo.Trim();
            bool classChanged = false;

            lock (_configLock)
            {
                if (!string.Equals(_className, newClass, StringComparison.OrdinalIgnoreCase))
                    classChanged = true;
                _className = newClass;
                _masterIgn = newMaster;
                if (!string.IsNullOrWhiteSpace(serverName))
                    _requestedServer = serverName.Trim();
                _skillComboText = newCombo;
                _skillComboRefs = ParseSkillCombo(newCombo);
                _waitSkill = waitSkill;
                _antiCounter = antiCounter;
                _copyWalk = copyWalk;
                _useHeal = useHeal;
                _healSkillRefs = ParseSkillCombo(healSkills, allowEmptyDefault: true);
                _healHealthPercent = ClampHealthPercent(healHealthPercent);
                _attackPriorityEnabled = attackPriorityEnabled;
                _attackPriorityList = ParseAttackPriority(attackPriority);
            }

            if (!antiCounter)
                _counterAttackActive = false;

            if (classChanged && !string.IsNullOrWhiteSpace(newClass))
                _classNeedsEquip = true;

            Log($"Updated -> Master: '{(string.IsNullOrWhiteSpace(newMaster) ? "-" : newMaster)}', Class: '{(string.IsNullOrWhiteSpace(newClass) ? "(keep)" : newClass)}', Combo: {newCombo}");
        }

        public void Start()
        {
            if (_isRunning)
                return;

            _isRunning = true;
            _cts = new CancellationTokenSource();
            Task.Run(() => RunSessionLoopAsync(_cts.Token));
        }

        public async Task StopAsync()
        {
            if (!_isRunning && _tcp == null)
                return;

            _isRunning = false;

            try
            {
                if (_isConnected && _isLoggedIn)
                {
                    EmitStatus("Logging Out", "Disconnecting...");
                    SendRaw("<msg t='sys'><body action='logout' r='-1'></body></msg>");
                    await Task.Delay(250).ConfigureAwait(false);
                    Log("Logged out.");
                }
            }
            catch { }

            try { _cts?.Cancel(); } catch { }
            CloseSocket();
        }

        public void Dispose()
        {
            _isRunning = false;
            try
            {
                if (_isConnected && _isLoggedIn)
                {
                    SendRaw("<msg t='sys'><body action='logout' r='-1'></body></msg>");
                }
            }
            catch { }
            try { _cts?.Cancel(); } catch { }
            CloseSocket();
            try { _cts?.Dispose(); } catch { }
        }

        private async Task RunSessionLoopAsync(CancellationToken ct)
        {
            try
            {
                while (!ct.IsCancellationRequested && _isRunning)
                {
                    ResetSessionState();

                    string user, pass, srvReq;
                    lock (_configLock)
                    {
                        user = _username;
                        pass = _password;
                        srvReq = _requestedServer;
                    }

                    // 1. HTTP Login -> get sToken & server IP/Port
                    EmitStatus("Logging In", $"Authenticating {user}...");
                    Log($"Logging in '{user}' -> {srvReq}...");

                    AuthResult auth = await AuthenticateHttpAsync(user, pass, srvReq, ct).ConfigureAwait(false);
                    if (ct.IsCancellationRequested || !_isRunning)
                        break;

                    if (!auth.Success)
                    {
                        EmitStatus("Login Failed", auth.ErrorMessage);
                        Log($"Login failed: {auth.ErrorMessage}");
                        await SafeDelay(5000, ct).ConfigureAwait(false);
                        continue;
                    }

                    _canonicalUsername = auth.Username;
                    _authToken = auth.Token;
                    _activeServerName = auth.ServerName;

                    // 2. TCP Connect & SmartFox Handshake
                    EmitStatus("Connecting", $"Joining {auth.ServerName}...");
                    bool connected = await ConnectAndLoginSfsAsync(auth, ct).ConfigureAwait(false);
                    if (ct.IsCancellationRequested || !_isRunning)
                        break;

                    if (!connected)
                    {
                        CloseSocket();
                        await SafeDelay(4000, ct).ConfigureAwait(false);
                        continue;
                    }

                    Log($"Connected to {auth.ServerName}.");
                    EmitStatus("Connected", $"Joined {auth.ServerName}");

                    // 3. Main automation loop while socket remains connected
                    await RunConnectedLoopAsync(ct).ConfigureAwait(false);

                    CloseSocket();

                    if (!ct.IsCancellationRequested && _isRunning)
                    {
                        EmitStatus("Reconnect", "Disconnected, reconnecting...");
                        Log("Disconnected. Reconnecting in 4s...");
                        await SafeDelay(4000, ct).ConfigureAwait(false);
                    }
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                Log("Client error: " + ex.Message);
            }
            finally
            {
                CloseSocket();
                _isRunning = false;
                EmitStatus("Offline", "Stopped");
            }
        }

        private void ResetSessionState()
        {
            _isConnected = false;
            _isLoggedIn = false;
            _policyOk = false;
            _inventoryLoaded = false;
            _bankLoaded = false;
            _bankLoadingStarted = false;
            _isAlive = true;
            _pendingJoinMap = null;
            _deathTimeUtc = DateTime.MinValue;
            _sfsUserId = 0;
            _charId = 0;
            _roomId = 1;
            _mapName = "";
            _myCell = "Enter";
            _myPad = "Spawn";
            _cdReduction = 0.0;
            _manaCostMult = 1.0;
            _spamBackoffMs = 0;
            _lastSpamTimeUtc = DateTime.MinValue;
            _lastAnyCastUtc = DateTime.MinValue;

            lock (_configLock)
                _classNeedsEquip = !string.IsNullOrWhiteSpace(_className);

            lock (_stateLock)
            {
                _players.Clear();
                _roomUserIds.Clear();
                _roomUserNames.Clear();
                _monsters.Clear();
                _inventory.Clear();
                _bank.Clear();
                _skills.Clear();
            }
        }

        private async Task<AuthResult> AuthenticateHttpAsync(string username, string password, string requestedServer, CancellationToken ct)
        {
            try
            {
                var payload = new
                {
                    user = username,
                    option = 1,
                    pass = password
                };
                string jsonBody = JsonConvert.SerializeObject(payload);

                string body = null;
                HttpStatusCode lastCode = 0;

                for (int attempt = 0; attempt < 3; attempt++)
                {
                    try
                    {
                        using (var content = new StringContent(jsonBody, Encoding.UTF8, "application/json"))
                        using (var resp = await SharedHttp.PostAsync(LoginApiUrl, content, ct).ConfigureAwait(false))
                        {
                            lastCode = resp.StatusCode;
                            body = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
                            break;
                        }
                    }
                    catch (OperationCanceledException) { throw; }
                    catch (Exception) when (attempt < 2)
                    {
                        await SafeDelay(1500 * (attempt + 1), ct).ConfigureAwait(false);
                    }
                }

                if (string.IsNullOrWhiteSpace(body))
                {
                    return new AuthResult
                    {
                        Success = false,
                        ErrorMessage = $"Empty login response (HTTP {(int)lastCode})"
                    };
                }

                JObject root;
                try
                {
                    root = JObject.Parse(body);
                }
                catch
                {
                    string preview = body.Length > 80 ? body.Substring(0, 80) : body;
                    return new AuthResult
                    {
                        Success = false,
                        ErrorMessage = $"Non-JSON login response (HTTP {(int)lastCode}): {preview}"
                    };
                }

                // Failure response from AQW has bSuccess: 0 and sMsg at root level
                if (root["bSuccess"] != null && root["bSuccess"].ToString() == "0")
                {
                    string err = root["sMsg"]?.ToString();
                    return new AuthResult
                    {
                        Success = false,
                        ErrorMessage = string.IsNullOrWhiteSpace(err) ? "Invalid username or password" : err
                    };
                }

                JObject login = root["login"] as JObject;
                if (login == null)
                {
                    string err = root["sMsg"]?.ToString();
                    return new AuthResult
                    {
                        Success = false,
                        ErrorMessage = string.IsNullOrWhiteSpace(err) ? "Invalid login response" : err
                    };
                }

                if (login["bSuccess"] != null && login["bSuccess"].ToString() == "0")
                {
                    string err = login["sMsg"]?.ToString();
                    return new AuthResult
                    {
                        Success = false,
                        ErrorMessage = string.IsNullOrWhiteSpace(err) ? "Login rejected" : err
                    };
                }

                string token = login["sToken"]?.ToString();
                string unm = login["unm"]?.ToString();
                if (string.IsNullOrWhiteSpace(unm)) unm = username;
                if (string.IsNullOrWhiteSpace(token))
                {
                    return new AuthResult { Success = false, ErrorMessage = "Missing login token" };
                }

                JArray servers = root["servers"] as JArray;
                if (servers == null || servers.Count == 0)
                {
                    return new AuthResult { Success = false, ErrorMessage = "Empty server list" };
                }

                JObject chosen = null;
                if (!string.IsNullOrWhiteSpace(requestedServer) &&
                    !MaidCodexAccountConfig.IsWithMasterServer(requestedServer))
                {
                    chosen = servers.OfType<JObject>().FirstOrDefault(s =>
                        string.Equals(s["sName"]?.ToString(), requestedServer, StringComparison.OrdinalIgnoreCase));
                }

                if (chosen == null)
                {
                    chosen = servers.OfType<JObject>().FirstOrDefault(s =>
                                 string.Equals(s["sName"]?.ToString(), "Yorumi", StringComparison.OrdinalIgnoreCase) &&
                                 s["bOnline"]?.ToString() == "1")
                             ?? servers.OfType<JObject>().FirstOrDefault(s => s["bOnline"]?.ToString() == "1")
                             ?? servers.OfType<JObject>().FirstOrDefault();
                }

                if (chosen == null)
                {
                    return new AuthResult { Success = false, ErrorMessage = "No online server found" };
                }

                if (chosen["bOnline"]?.ToString() == "0")
                {
                    return new AuthResult
                    {
                        Success = false,
                        ErrorMessage = $"Server '{chosen["sName"]}' is offline"
                    };
                }

                string ip = chosen["sIP"]?.ToString();
                int port = int.TryParse(chosen["iPort"]?.ToString(), out int p) ? p : 5588;
                string srvName = chosen["sName"]?.ToString() ?? requestedServer;

                return new AuthResult
                {
                    Success = true,
                    Username = unm,
                    Token = token,
                    ServerName = srvName,
                    ServerIp = ip,
                    ServerPort = port
                };
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                return new AuthResult { Success = false, ErrorMessage = ex.Message };
            }
        }

        private async Task<bool> ConnectAndLoginSfsAsync(AuthResult auth, CancellationToken ct)
        {
            try
            {
                _policyTcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                _loginRespTcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                _loginRespError = null;

                var tcp = new TcpClient { NoDelay = true };
                var connectTask = tcp.ConnectAsync(auth.ServerIp, auth.ServerPort);
                var connectDone = await Task.WhenAny(connectTask, Task.Delay(12000, ct)).ConfigureAwait(false);
                if (connectDone != connectTask || !tcp.Connected)
                {
                    try { tcp.Dispose(); } catch { }
                    Log($"TCP connect failed ({auth.ServerIp}:{auth.ServerPort}).");
                    return false;
                }

                _tcp = tcp;
                _stream = tcp.GetStream();
                _isConnected = true;

                // Start background packet reader loop
                _ = Task.Run(() => ReadSocketLoopAsync(tcp, _stream, ct), ct);

                // Step 1: Flash socket policy handshake (exact aqw-python flow)
                SendRaw("<policy-file-request/>");

                var policyWait = await Task.WhenAny(_policyTcs.Task, Task.Delay(10000, ct)).ConfigureAwait(false);
                if (policyWait != _policyTcs.Task || !_policyOk)
                {
                    Log("Server policy handshake timed out.");
                    return false;
                }

                // Step 2: SmartFoxServer zone_master login using AQW sToken
                string loginXml = $"<msg t='sys'><body action='login' r='0'><login z='zone_master'><nick><![CDATA[SPIDER#0001~{auth.Username}~5.31]]></nick><pword><![CDATA[{auth.Token}]]></pword></login></body></msg>";
                SendRaw(loginXml);

                var loginWait = await Task.WhenAny(_loginRespTcs.Task, Task.Delay(15000, ct)).ConfigureAwait(false);
                if (loginWait != _loginRespTcs.Task || !_isLoggedIn)
                {
                    string err = string.IsNullOrWhiteSpace(_loginRespError) ? "SFS login timed out" : _loginRespError;
                    EmitStatus("Login Failed", err);
                    Log($"Server login failed: {err}");
                    return false;
                }

                return true;
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                Log("Connection error: " + ex.Message);
                return false;
            }
        }

        private async Task ReadSocketLoopAsync(TcpClient tcp, NetworkStream stream, CancellationToken ct)
        {
            byte[] buf = new byte[8192];
            using (var frameBuf = new MemoryStream(8192))
            {
                try
                {
                    while (!ct.IsCancellationRequested && tcp.Connected)
                    {
                        int read = await stream.ReadAsync(buf, 0, buf.Length, ct).ConfigureAwait(false);
                        if (read <= 0)
                            break;

                        int start = 0;
                        for (int i = 0; i < read; i++)
                        {
                            if (buf[i] == 0)
                            {
                                if (i > start)
                                    frameBuf.Write(buf, start, i - start);

                                if (frameBuf.Length > 0)
                                {
                                    string packet = Encoding.UTF8.GetString(frameBuf.GetBuffer(), 0, (int)frameBuf.Length);
                                    frameBuf.SetLength(0);
                                    HandleServerPacket(packet);
                                }
                                start = i + 1;
                            }
                        }

                        if (start < read)
                            frameBuf.Write(buf, start, read - start);
                    }
                }
                catch (OperationCanceledException)
                {
                }
                catch
                {
                }
                finally
                {
                    _isConnected = false;
                    _policyTcs?.TrySetResult(false);
                    _loginRespTcs?.TrySetResult(false);
                }
            }
        }

        private static string DecompressZPacket(string msg)
        {
            if (string.IsNullOrEmpty(msg) || msg[0] != 'Z')
                return msg;

            try
            {
                var sb = new StringBuilder(msg.Length);
                for (int i = 1; i < msg.Length; i++)
                {
                    char c = msg[i];
                    if (!char.IsWhiteSpace(c))
                        sb.Append(c);
                }
                int rem = sb.Length % 4;
                if (rem == 2) sb.Append("==");
                else if (rem == 3) sb.Append("=");

                byte[] raw = Convert.FromBase64String(sb.ToString());
                if (raw.Length == 0)
                    return msg;

                // Standard zlib wrapper: CM=8 (deflate) and (CMF*256 + FLG) % 31 == 0
                if (raw.Length > 2 && (raw[0] & 0x0F) == 8 && (((raw[0] << 8) + raw[1]) % 31) == 0)
                {
                    int offset = ((raw[1] & 0x20) != 0) ? 6 : 2;
                    if (raw.Length > offset)
                    {
                        try
                        {
                            using (var ms = new MemoryStream(raw, offset, raw.Length - offset))
                            using (var ds = new DeflateStream(ms, CompressionMode.Decompress))
                            using (var sr = new StreamReader(ds, Encoding.UTF8))
                            {
                                return sr.ReadToEnd();
                            }
                        }
                        catch { }
                    }
                }

                // Fallback: raw deflate stream
                using (var ms = new MemoryStream(raw))
                using (var ds = new DeflateStream(ms, CompressionMode.Decompress))
                using (var sr = new StreamReader(ds, Encoding.UTF8))
                {
                    return sr.ReadToEnd();
                }
            }
            catch
            {
                return msg;
            }
        }

        private void HandleServerPacket(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
                return;

            raw = raw.Trim();
            if (raw.Length == 0)
                return;

            if (raw[0] == 'Z')
                raw = DecompressZPacket(raw);

            if (string.IsNullOrWhiteSpace(raw))
                return;

            raw = raw.Trim();
            if (raw.Length == 0)
                return;

            try
            {
                char first = raw[0];
                if (first == '<')
                {
                    HandleXmlPacket(raw);
                }
                else if (first == '%')
                {
                    HandleXtPacket(raw);
                }
                else if (first == '{')
                {
                    HandleJsonPacket(raw);
                }
            }
            catch { }
        }

        private void HandleXmlPacket(string xml)
        {
            if (xml.IndexOf("<cross-domain-policy>", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                _policyOk = true;
                _policyTcs?.TrySetResult(true);
                return;
            }

            if (xml.IndexOf("joinOK", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                bool parsedOk = false;
                try
                {
                    var doc = XDocument.Parse(xml);
                    var bodyEl = doc.Descendants("body").FirstOrDefault();
                    if (bodyEl != null && int.TryParse(bodyEl.Attribute("r")?.Value, out int rId) && rId > 0)
                    {
                        _roomId = rId;
                    }
                    lock (_stateLock)
                    {
                        _roomUserIds.Clear();
                        _roomUserNames.Clear();
                        foreach (var u in doc.Descendants("u"))
                        {
                            string idStr = u.Attribute("i")?.Value;
                            string name = u.Element("n")?.Value ?? "";
                            if (int.TryParse(idStr, out int uid))
                            {
                                _roomUserIds.Add(uid);
                                if (!string.IsNullOrWhiteSpace(name))
                                    _roomUserNames[uid] = name;
                                if (name.Equals(_canonicalUsername, StringComparison.OrdinalIgnoreCase) ||
                                    name.Equals(_username, StringComparison.OrdinalIgnoreCase))
                                    _sfsUserId = uid;
                            }
                        }
                    }
                    parsedOk = true;
                }
                catch { }

                if (!parsedOk)
                {
                    try
                    {
                        var rMatch = Regex.Match(xml, @"action=['""]joinOK['""][^>]*r=['""](\d+)['""]", RegexOptions.IgnoreCase);
                        if (rMatch.Success && int.TryParse(rMatch.Groups[1].Value, out int rId) && rId > 0)
                            _roomId = rId;

                        var uMatches = Regex.Matches(xml, @"<u\b[^>]*\bi=['""](\d+)['""][^>]*>.*?<n>(?:<!\[CDATA\[)?([^<\]]+)", RegexOptions.IgnoreCase | RegexOptions.Singleline);
                        lock (_stateLock)
                        {
                            _roomUserIds.Clear();
                            _roomUserNames.Clear();
                            foreach (Match m in uMatches)
                            {
                                if (int.TryParse(m.Groups[1].Value, out int uid))
                                {
                                    string name = m.Groups[2].Value.Trim();
                                    _roomUserIds.Add(uid);
                                    if (!string.IsNullOrWhiteSpace(name))
                                        _roomUserNames[uid] = name;
                                    if (name.Equals(_canonicalUsername, StringComparison.OrdinalIgnoreCase) ||
                                        name.Equals(_username, StringComparison.OrdinalIgnoreCase))
                                        _sfsUserId = uid;
                                }
                            }
                        }
                    }
                    catch { }
                }
                return;
            }

            if (xml.IndexOf("uER", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                try
                {
                    var doc = XDocument.Parse(xml);
                    var u = doc.Descendants("u").FirstOrDefault();
                    if (u != null && int.TryParse(u.Attribute("i")?.Value, out int newId))
                    {
                        string newName = u.Element("n")?.Value ?? "";
                        lock (_stateLock)
                        {
                            if (!_roomUserIds.Contains(newId))
                                _roomUserIds.Add(newId);
                            if (!string.IsNullOrWhiteSpace(newName))
                                _roomUserNames[newId] = newName;
                        }
                        SendRaw($"%xt%zm%retrieveUserData%{_roomId}%{newId}%");
                    }
                }
                catch { }
                return;
            }

            if (xml.IndexOf("userGone", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                try
                {
                    var doc = XDocument.Parse(xml);
                    var usr = doc.Descendants("user").FirstOrDefault();
                    if (usr != null && int.TryParse(usr.Attribute("id")?.Value, out int remId))
                    {
                        lock (_stateLock)
                        {
                            _roomUserIds.Remove(remId);
                            _roomUserNames.Remove(remId);
                        }
                    }
                }
                catch { }
                return;
            }

            if (xml.IndexOf("action='logout'", StringComparison.OrdinalIgnoreCase) >= 0 ||
                xml.IndexOf("action=\"logout\"", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                _isConnected = false;
            }
        }

        private void HandleXtPacket(string raw)
        {
            string[] parts = raw.Split('%');
            if (parts.Length < 4)
                return;

            string cmd = parts[2];
            switch (cmd)
            {
                case "loginResponse":
                {
                    bool ok = parts.Length > 4 && parts[4].Equals("true", StringComparison.OrdinalIgnoreCase);
                    if (ok)
                    {
                        if (parts.Length > 5 && int.TryParse(parts[5], out int uid))
                            _sfsUserId = uid;
                        if (parts.Length > 6 && !string.IsNullOrWhiteSpace(parts[6]))
                            _canonicalUsername = parts[6];
                        _isLoggedIn = true;
                        _loginRespTcs?.TrySetResult(true);

                        // Immediately join initial world room & clear ignore list (exact aqw-python sequence)
                        SendRaw("%xt%zm%firstJoin%1%");
                        SendRaw("%xt%zm%cmd%1%ignoreList%$clearAll%");
                    }
                    else
                    {
                        _loginRespError = parts.Length > 7 ? parts[7] : (parts.Length > 5 ? parts[5] : "Rejected by server");
                        _isLoggedIn = false;
                        _loginRespTcs?.TrySetResult(false);
                    }
                    break;
                }

                case "server":
                {
                    if (parts.Length >= 5)
                    {
                        string text = parts[4];
                        if (text.IndexOf("You joined", StringComparison.OrdinalIgnoreCase) >= 0 && _sfsUserId > 0)
                        {
                            SendRaw($"%xt%zm%retrieveUserDatas%{_roomId}%{_sfsUserId}%");
                        }
                        else if (text.IndexOf("Away From Keyboard", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            SendRaw("%xt%zm%afk%1%false%");
                        }
                        else if (text.IndexOf("invalid session", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            Log("Session invalidated by server.");
                            _isConnected = false;
                        }
                    }
                    break;
                }

                case "uotls":
                {
                    if (parts.Length < 6)
                        break;

                    string uname = parts[4];
                    string kvStr = parts[5];
                    if (string.IsNullOrWhiteSpace(uname) || string.IsNullOrWhiteSpace(kvStr))
                        break;

                    string newCell = null;
                    string newPad = null;
                    int? newState = null;
                    int? newHp = null;
                    int? newMp = null;
                    int? newMpMax = null;
                    double? tx = null;
                    double? ty = null;
                    double? px = null;
                    double? py = null;
                    bool? afk = null;

                    foreach (string kv in kvStr.Split(','))
                    {
                        int idx = kv.IndexOf(':');
                        if (idx <= 0) continue;
                        string k = kv.Substring(0, idx);
                        string v = kv.Substring(idx + 1);
                        if (k == "strFrame") newCell = v;
                        else if (k == "strPad") newPad = v;
                        else if (k == "intState" && LenientIntConverter.TryParse(v, out int st)) newState = st;
                        else if (k == "intHP" && LenientIntConverter.TryParse(v, out int hp)) newHp = hp;
                        else if (k == "intMP" && LenientIntConverter.TryParse(v, out int mp)) newMp = mp;
                        else if (k == "intMPMax" && LenientIntConverter.TryParse(v, out int mpMax)) newMpMax = mpMax;
                        else if (k == "tx" && double.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double xVal)) tx = xVal;
                        else if (k == "ty" && double.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double yVal)) ty = yVal;
                        else if (k == "px" && double.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double pxVal)) px = pxVal;
                        else if (k == "py" && double.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double pyVal)) py = pyVal;
                        else if (k == "afk") afk = v.Equals("true", StringComparison.OrdinalIgnoreCase);
                    }

                    int? resolvedX = tx.HasValue ? (int)Math.Round(tx.Value) : (px.HasValue ? (int)Math.Round(px.Value) : (int?)null);
                    int? resolvedY = ty.HasValue ? (int)Math.Round(ty.Value) : (py.HasValue ? (int)Math.Round(py.Value) : (int?)null);

                    lock (_stateLock)
                    {
                        if (!_players.TryGetValue(uname, out var p))
                        {
                            p = new PlayerEntry { Username = uname };
                            _players[uname] = p;
                        }
                        if (!string.IsNullOrEmpty(newCell)) p.Cell = newCell;
                        if (!string.IsNullOrEmpty(newPad)) p.Pad = newPad;
                        if (newState.HasValue) p.State = newState.Value;
                        if (newHp.HasValue) p.Hp = newHp.Value;
                        if (resolvedX.HasValue && resolvedY.HasValue && (resolvedX.Value != 0 || resolvedY.Value != 0))
                        {
                            p.Tx = resolvedX.Value;
                            p.Ty = resolvedY.Value;
                        }
                    }

                    if (uname.Equals(_canonicalUsername, StringComparison.OrdinalIgnoreCase))
                    {
                        if (!string.IsNullOrEmpty(newCell)) _myCell = newCell;
                        if (!string.IsNullOrEmpty(newPad)) _myPad = newPad;
                        if (newHp.HasValue) _myHp = newHp.Value;
                        if (newMp.HasValue) _myMp = newMp.Value;
                        if (newMpMax.HasValue && newMpMax.Value > 0) _myMpMax = newMpMax.Value;
                        if (newState.HasValue && newState.Value == 0)
                        {
                            _isAlive = false;
                            _deathTimeUtc = DateTime.UtcNow;
                        }
                        else if (newState.HasValue && newState.Value == 1 && !newMp.HasValue && _myMp < _myMpMax)
                        {
                            // Leaving combat restores full mana on server
                            _myMp = _myMpMax;
                        }
                        if (afk == true)
                        {
                            SendRaw("%xt%zm%afk%1%false%");
                        }
                    }

                    string master;
                    bool copyWalk;
                    lock (_configLock)
                    {
                        master = _masterIgn;
                        copyWalk = _copyWalk;
                    }
                    if (!string.IsNullOrWhiteSpace(master) &&
                        uname.Equals(master, StringComparison.OrdinalIgnoreCase) &&
                        _isAlive)
                    {
                        // The follow loop owns cell changes so it can suspend combat first.
                        if (copyWalk &&
                            resolvedX.HasValue && resolvedY.HasValue &&
                            (resolvedX.Value != 0 || resolvedY.Value != 0) &&
                            (string.IsNullOrEmpty(newCell) || newCell.Equals(_myCell, StringComparison.OrdinalIgnoreCase)))
                        {
                            _myX = resolvedX.Value;
                            _myY = resolvedY.Value;
                            SendRaw($"%xt%zm%mv%{_roomId}%{resolvedX.Value}%{resolvedY.Value}%8%");
                        }
                    }
                    break;
                }

                case "exitArea":
                {
                    if (parts.Length >= 6)
                    {
                        string leftUser = parts[5];
                        if (!string.IsNullOrWhiteSpace(leftUser))
                        {
                            lock (_stateLock) _players.Remove(leftUser);
                        }
                    }
                    break;
                }

                case "respawnMon":
                {
                    if (parts.Length >= 5 && int.TryParse(parts[4], out int monMapId))
                    {
                        lock (_stateLock)
                        {
                            if (_monsters.TryGetValue(monMapId, out var m))
                            {
                                m.State = 1;
                                m.Hp = Math.Max(1, m.HpMax);
                            }
                        }
                    }
                    break;
                }

                case "warning":
                {
                    if (parts.Length >= 5)
                    {
                        string warn = parts[4];
                        if (!string.IsNullOrWhiteSpace(warn))
                        {
                            if (warn.IndexOf("too soon", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                warn.IndexOf("spamming", StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                _spamBackoffMs = Math.Min(_spamBackoffMs + 250, 2000);
                                _lastSpamTimeUtc = DateTime.UtcNow;
                            }
                            else
                            {
                                LogWarningThrottled(warn);
                            }
                        }
                    }
                    break;
                }
            }
        }

        private void HandleJsonPacket(string raw)
        {
            JObject root = JObject.Parse(raw);
            JObject o = root["b"]?["o"] as JObject;
            if (o == null)
                return;

            string cmd = o["cmd"]?.ToString();
            if (string.IsNullOrEmpty(cmd))
                return;

            switch (cmd)
            {
                case "moveToArea":
                    HandleMoveToArea(o);
                    break;

                case "uoJoin":
                    HandlePlayerJoin(o);
                    break;

                case "uotls":
                    HandleJsonUotls(o);
                    break;

                case "initUserDatas":
                    HandleInitUserDatas(o);
                    break;

                case "initUserData":
                    HandleStatsUpdate(o);
                    break;

                case "loadInventoryBig":
                    HandleLoadInventoryBig(o);
                    break;

                case "bankToInv":
                    HandleBankToInv(o);
                    break;

                case "equipItem":
                    HandleEquipItem(o);
                    break;

                case "sAct":
                    HandleSkillsPacket(o);
                    break;

                case "seia":
                    HandleItemSkillPacket(o);
                    break;

                case "pi":
                {
                    // Auto-accept party invite (exact aqw-python bot_slave.py behavior)
                    string pid = o["pid"]?.ToString() ?? o["owner"]?.ToString();
                    if (!string.IsNullOrWhiteSpace(pid))
                        SendRaw($"%xt%zm%gp%1%pa%{pid}%");
                    break;
                }

                case "ct":
                    HandleCombatTick(o);
                    break;

                case "mtls":
                    HandleMonsterUpdate(o);
                    break;

                case "stu":
                    HandleStatsUpdate(o);
                    break;
            }
        }

        private static int SafeInt(JToken token, int fallback = 0)
        {
            if (token == null || token.Type == JTokenType.Null || token.Type == JTokenType.Undefined)
                return fallback;
            if (token.Type == JTokenType.Integer)
                return LenientIntConverter.Parse(token.Value<long>().ToString(System.Globalization.CultureInfo.InvariantCulture), fallback);
            if (token.Type == JTokenType.Float)
                return LenientIntConverter.Parse(token.Value<double>().ToString(System.Globalization.CultureInfo.InvariantCulture), fallback);
            return LenientIntConverter.Parse(token.ToString(), fallback);
        }

        private void HandleMoveToArea(JObject o)
        {
            int areaId = SafeInt(o["areaId"], _roomId);
            string mapName = o["strMapName"]?.ToString();
            if (string.IsNullOrWhiteSpace(mapName))
                mapName = o["areaName"]?.ToString() ?? "";

            _roomId = areaId;
            _mapName = mapName;

            var cellMap = new Dictionary<int, string>();
            if (o["monmap"] is JArray monmap)
            {
                foreach (var mm in monmap.OfType<JObject>())
                {
                    int mmid = SafeInt(mm["MonMapID"], -1);
                    if (mmid >= 0)
                        cellMap[mmid] = mm["strFrame"]?.ToString() ?? "Enter";
                }
            }

            var nameMap = new Dictionary<string, string>();
            if (o["mondef"] is JArray mondef)
            {
                foreach (var md in mondef.OfType<JObject>())
                {
                    string mid = md["MonID"]?.ToString();
                    string mnam = md["strMonName"]?.ToString();
                    if (!string.IsNullOrEmpty(mid) && !string.IsNullOrEmpty(mnam))
                        nameMap[mid] = mnam;
                }
            }

            lock (_stateLock)
            {
                _players.Clear();
                _monsters.Clear();

                if (o["uoBranch"] is JArray uoBranch)
                {
                    foreach (var u in uoBranch.OfType<JObject>())
                    {
                        string uname = u["uoName"]?.ToString();
                        if (string.IsNullOrWhiteSpace(uname)) continue;

                        // CRITICAL: In AQW uoBranch, "ID" is the SmartFoxServer user ID (used in gar p:<id>),
                        // whereas "entID" is the database CharID! Never pass entID to gar p:<id>.
                        int sfsId = SafeInt(u["ID"], 0);
                        if (sfsId <= 0)
                        {
                            foreach (var kv in _roomUserNames)
                            {
                                if (kv.Value.Equals(uname, StringComparison.OrdinalIgnoreCase))
                                {
                                    sfsId = kv.Key;
                                    break;
                                }
                            }
                        }

                        var pe = new PlayerEntry
                        {
                            UserId = sfsId,
                            Username = uname,
                            Cell = u["strFrame"]?.ToString() ?? "Enter",
                            Pad = u["strPad"]?.ToString() ?? "Spawn",
                            State = SafeInt(u["intState"], 1),
                            Hp = SafeInt(u["intHP"], 100),
                            HpMax = SafeInt(u["intHPMax"], 100),
                            Tx = SafeInt(u["tx"], SafeInt(u["px"], 0)),
                            Ty = SafeInt(u["ty"], SafeInt(u["py"], 0))
                        };
                        _players[uname] = pe;

                        if (uname.Equals(_canonicalUsername, StringComparison.OrdinalIgnoreCase) ||
                            uname.Equals(_username, StringComparison.OrdinalIgnoreCase))
                        {
                            if (_sfsUserId <= 0 && pe.UserId > 0) _sfsUserId = pe.UserId;
                            _myCell = pe.Cell;
                            _myPad = pe.Pad;
                            _myHp = pe.Hp;
                            _myHpMax = pe.HpMax;
                            _myMp = SafeInt(u["intMP"], _myMp);
                            _myMpMax = SafeInt(u["intMPMax"], _myMpMax);
                            _isAlive = pe.State != 0 && pe.Hp > 0;
                        }
                    }
                }

                if (o["monBranch"] is JArray monBranch)
                {
                    foreach (var m in monBranch.OfType<JObject>())
                    {
                        int mmid = SafeInt(m["MonMapID"], -1);
                        if (mmid < 0)
                            continue;
                        string cell = m["strFrame"]?.ToString();
                        if (string.IsNullOrWhiteSpace(cell) && !cellMap.TryGetValue(mmid, out cell))
                            cell = "Enter";
                        string mid = m["MonID"]?.ToString() ?? "";
                        nameMap.TryGetValue(mid, out string monName);

                        int hpMax = SafeInt(m["intHPMax"], 1);
                        int hp = SafeInt(m["intHP"], hpMax);
                        _monsters[mmid] = new MonsterEntry
                        {
                            MonMapId = mmid,
                            MonId = mid,
                            Name = monName ?? "",
                            Cell = cell,
                            State = SafeInt(m["intState"], 1),
                            Hp = hp,
                            HpMax = hpMax
                        };
                    }
                }
            }

            if (!_inventoryLoaded && _sfsUserId > 0)
            {
                SendRaw($"%xt%zm%retrieveUserDatas%{_roomId}%{_sfsUserId}%");
                SendRaw($"%xt%zm%retrieveInventory%{_roomId}%{_sfsUserId}%");
            }

            Log($"Joined {mapName} ({_myCell}).");
            EmitStatus("Connected", $"In {mapName}");
        }

        private void HandleInitUserDatas(JObject o)
        {
            if (o["a"] is JArray arr)
            {
                foreach (var entry in arr.OfType<JObject>())
                {
                    var data = entry["data"] as JObject;
                    if (data == null) continue;
                    string uname = data["strUsername"]?.ToString() ?? "";
                    if (uname.Equals(_canonicalUsername, StringComparison.OrdinalIgnoreCase))
                    {
                        if (_charId == 0 && int.TryParse(data["CharID"]?.ToString(), out int cid))
                            _charId = cid;
                        string cls = data["strClassName"]?.ToString();
                        if (!string.IsNullOrWhiteSpace(cls))
                            _equippedClass = cls;
                    }
                }
            }

            if (!_inventoryLoaded && _sfsUserId > 0)
            {
                SendRaw($"%xt%zm%retrieveInventory%{_roomId}%{_sfsUserId}%");
            }

            if (!_bankLoadingStarted && _charId > 0 && !string.IsNullOrEmpty(_authToken))
            {
                _bankLoadingStarted = true;
                Task.Run(() => LoadBankHttpAsync(_charId, _authToken, _cts?.Token ?? CancellationToken.None));
            }
        }

        private async Task LoadBankHttpAsync(int charId, string token, CancellationToken ct)
        {
            try
            {
                string randV;
                lock (Rng) randV = "0." + Rng.Next(100000000, 999999999) + Rng.Next(10000000, 99999999);
                string url = $"https://game.aq.com/game/api/char/bank?v={randV}";

                for (int attempt = 0; attempt < 3 && !ct.IsCancellationRequested; attempt++)
                {
                    try
                    {
                        using (var req = new HttpRequestMessage(HttpMethod.Post, url))
                        {
                            req.Headers.TryAddWithoutValidation("ccid", charId.ToString());
                            req.Headers.TryAddWithoutValidation("token", token);
                            req.Headers.TryAddWithoutValidation("artixmode", "launcher");
                            req.Headers.TryAddWithoutValidation("X-Requested-With", "ShockwaveFlash/32.0.0.371");
                            req.Content = new FormUrlEncodedContent(new[]
                            {
                                new KeyValuePair<string, string>("layout[cat]", "all")
                            });

                            using (var resp = await SharedHttp.SendAsync(req, ct).ConfigureAwait(false))
                            {
                                if (!resp.IsSuccessStatusCode)
                                {
                                    await SafeDelay(1200, ct).ConfigureAwait(false);
                                    continue;
                                }

                                string body = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
                                var arr = JArray.Parse(body);
                                lock (_stateLock)
                                {
                                    _bank.Clear();
                                    foreach (var it in arr.OfType<JObject>())
                                    {
                                        var entry = new ItemEntry
                                        {
                                            ItemId = SafeInt(it["ItemID"], 0),
                                            CharItemId = SafeInt(it["CharItemID"], 0),
                                            Name = it["sName"]?.ToString() ?? "",
                                            Slot = it["sES"]?.ToString() ?? ""
                                        };
                                        if (entry.ItemId > 0)
                                            _bank.Add(entry);
                                    }
                                }
                                _bankLoaded = true;
                                return;
                            }
                        }
                    }
                    catch (OperationCanceledException) { return; }
                    catch
                    {
                        await SafeDelay(1500, ct).ConfigureAwait(false);
                    }
                }
            }
            catch { }
        }

        private void HandleJsonUotls(JObject o)
        {
            string unm = o["unm"]?.ToString();
            var data = o["o"] as JObject;
            if (string.IsNullOrWhiteSpace(unm) || data == null) return;

            if (unm.Equals(_canonicalUsername, StringComparison.OrdinalIgnoreCase))
            {
                if (data["intHPMax"] != null && LenientIntConverter.TryParse(data["intHPMax"].ToString(), out int hpMax)) _myHpMax = hpMax;
                if (data["intHP"] != null && LenientIntConverter.TryParse(data["intHP"].ToString(), out int hp)) _myHp = hp;
                if (data["intMP"] != null && LenientIntConverter.TryParse(data["intMP"].ToString(), out int mp)) _myMp = mp;
                if (data["intState"] != null && LenientIntConverter.TryParse(data["intState"].ToString(), out int st))
                {
                    if (st == 0)
                    {
                        _isAlive = false;
                        _deathTimeUtc = DateTime.UtcNow;
                    }
                }
            }
            else
            {
                lock (_stateLock)
                {
                    if (!_players.TryGetValue(unm, out var p))
                    {
                        p = new PlayerEntry { Username = unm };
                        _players[unm] = p;
                    }
                    if (data["ID"] != null)
                    {
                        int uid = SafeInt(data["ID"], 0);
                        if (uid > 0) p.UserId = uid;
                    }
                    if (data["strFrame"] != null) p.Cell = data["strFrame"].ToString();
                    if (data["strPad"] != null) p.Pad = data["strPad"].ToString();
                    if (data["intState"] != null && LenientIntConverter.TryParse(data["intState"].ToString(), out int st)) p.State = st;
                    if (data["intHP"] != null && LenientIntConverter.TryParse(data["intHP"].ToString(), out int hp)) p.Hp = hp;
                }
            }
        }

        private void HandlePlayerJoin(JObject o)
        {
            JObject u = o["uo"] as JObject ?? o;
            string uname = u["uoName"]?.ToString();
            if (string.IsNullOrWhiteSpace(uname)) return;

            lock (_stateLock)
            {
                int sfsId = SafeInt(u["ID"], 0);
                if (sfsId <= 0)
                {
                    foreach (var kv in _roomUserNames)
                    {
                        if (kv.Value.Equals(uname, StringComparison.OrdinalIgnoreCase))
                        {
                            sfsId = kv.Key;
                            break;
                        }
                    }
                }
                _players[uname] = new PlayerEntry
                {
                    UserId = sfsId,
                    Username = uname,
                    Cell = u["strFrame"]?.ToString() ?? "Enter",
                    Pad = u["strPad"]?.ToString() ?? "Spawn",
                    State = SafeInt(u["intState"], 1),
                    Hp = SafeInt(u["intHP"], 100),
                    HpMax = SafeInt(u["intHPMax"], 100)
                };
            }
        }

        private void HandleLoadInventoryBig(JObject o)
        {
            var items = o["items"] as JArray;
            if (items == null) return;

            lock (_stateLock)
            {
                _inventory.Clear();
                foreach (var it in items.OfType<JObject>())
                {
                    var entry = new ItemEntry
                    {
                        ItemId = SafeInt(it["ItemID"], 0),
                        CharItemId = SafeInt(it["CharItemID"], 0),
                        Name = it["sName"]?.ToString() ?? "",
                        Slot = it["sES"]?.ToString() ?? "",
                        Equipped = it["bEquip"]?.ToString() == "1"
                    };
                    if (entry.ItemId > 0)
                        _inventory.Add(entry);

                    if (entry.Equipped && entry.Slot.Equals("ar", StringComparison.OrdinalIgnoreCase))
                        _equippedClass = entry.Name;
                }
            }

            _inventoryLoaded = true;
        }

        private void HandleBankToInv(JObject o)
        {
            int itemId = SafeInt(o["ItemID"], 0);
            if (itemId <= 0) return;

            lock (_stateLock)
            {
                var found = _bank.FirstOrDefault(b => b.ItemId == itemId);
                if (found != null)
                {
                    _bank.Remove(found);
                    if (!_inventory.Any(i => i.ItemId == itemId))
                        _inventory.Add(found);
                }
            }
        }

        private void HandleEquipItem(JObject o)
        {
            int uid = SafeInt(o["uid"], 0);
            if (uid != _sfsUserId) return;

            string slot = o["sES"]?.ToString() ?? "";
            if (slot.Equals("ar", StringComparison.OrdinalIgnoreCase))
            {
                int itemId = SafeInt(o["ItemID"], 0);
                lock (_stateLock)
                {
                    var match = _inventory.FirstOrDefault(i => i.ItemId == itemId);
                    if (match != null)
                    {
                        foreach (var inv in _inventory)
                            if (inv.Slot.Equals("ar", StringComparison.OrdinalIgnoreCase))
                                inv.Equipped = (inv.ItemId == itemId);
                        _equippedClass = match.Name;
                    }
                }
            }
        }

        private void HandleSkillsPacket(JObject o)
        {
            JToken activeTok = o["actions"]?["active"] ?? o["active"];
            var skillObjs = new List<JObject>();
            if (activeTok is JArray arr)
            {
                foreach (var item in arr.OfType<JObject>())
                    skillObjs.Add(item);
            }
            else if (activeTok is JObject objMap)
            {
                foreach (var prop in objMap.Properties())
                {
                    if (prop.Value is JObject jo)
                        skillObjs.Add(jo);
                }
            }

            if (skillObjs.Count == 0)
                return;

            string[] slotRefs = { "aa", "a1", "a2", "a3", "a4", "i1" };
            var parsed = new List<SkillEntry>();
            for (int i = 0; i < skillObjs.Count; i++)
            {
                JObject s = skillObjs[i];
                string r = (s["ref"]?.ToString() ?? "").Trim().ToLowerInvariant();
                if (r != "aa" && r != "a1" && r != "a2" && r != "a3" && r != "a4" && r != "i1")
                {
                    if (i < slotRefs.Length)
                        r = slotRefs[i];
                    else
                        continue;
                }

                int cd = SafeInt(s["cd"], 2000);
                int mp = SafeInt(s["mp"], 0); // keep signed (auto-attack can be negative)
                int maxTgt = Math.Max(1, SafeInt(s["tgtMax"], 1));
                string tgt = (s["tgt"]?.ToString() ?? "h").Trim().ToLowerInvariant();
                if (string.IsNullOrEmpty(tgt)) tgt = "h";

                parsed.Add(new SkillEntry
                {
                    Ref = r,
                    Name = s["nam"]?.ToString() ?? r,
                    CooldownMs = Math.Max(500, cd),
                    ManaCost = mp,
                    TargetType = tgt,
                    MaxTargets = maxTgt,
                    NextReadyUtc = DateTime.UtcNow
                });
            }

            if (parsed.Count > 0)
            {
                lock (_stateLock)
                {
                    _skills.Clear();
                    _skills.AddRange(parsed);
                }
            }
        }

        private void HandleItemSkillPacket(JObject o)
        {
            var s = o["o"] as JObject;
            if (s == null) return;
            int cd = SafeInt(s["cd"], 15000);
            string tgt = (s["tgt"]?.ToString() ?? "h").Trim().ToLowerInvariant();
            if (string.IsNullOrEmpty(tgt)) tgt = "h";
            int maxTgt = Math.Max(1, SafeInt(s["tgtMax"], 1));

            lock (_stateLock)
            {
                _skills.RemoveAll(x => x.Ref == "i1");
                _skills.Add(new SkillEntry
                {
                    Ref = "i1",
                    Name = s["nam"]?.ToString() ?? "i1",
                    CooldownMs = Math.Max(500, cd),
                    ManaCost = 0,
                    TargetType = tgt,
                    MaxTargets = maxTgt,
                    NextReadyUtc = DateTime.UtcNow
                });
            }
        }

        private void HandleCombatTick(JObject o)
        {
            bool antiCounterEnabled;
            lock (_configLock) antiCounterEnabled = _antiCounter;

            if (antiCounterEnabled)
            {
                if (o["anims"] is JArray anims)
                {
                    foreach (var anim in anims.OfType<JObject>())
                    {
                        string msg = anim["msg"]?.ToString();
                        if (!string.IsNullOrEmpty(msg) &&
                            msg.IndexOf("prepares a counter attack", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            int seq = Interlocked.Increment(ref _counterAttackSeq);
                            var token = _cts?.Token ?? CancellationToken.None;
                            Task.Run(async () =>
                            {
                                await SafeDelay(1500, token).ConfigureAwait(false);
                                if (token.IsCancellationRequested || Volatile.Read(ref _counterAttackSeq) != seq)
                                    return;
                                bool stillEnabled;
                                lock (_configLock) stillEnabled = _antiCounter;
                                if (!stillEnabled) return;

                                _counterAttackActive = true;
                                Log("Anti Counter: pausing attack...");
                                await SafeDelay(6000, token).ConfigureAwait(false);
                                if (!token.IsCancellationRequested && Volatile.Read(ref _counterAttackSeq) == seq && _counterAttackActive)
                                {
                                    _counterAttackActive = false;
                                    Log("Anti Counter: resuming attack.");
                                }
                            });
                            break;
                        }
                    }
                }

                if (o["a"] is JArray actions)
                {
                    foreach (var action in actions.OfType<JObject>())
                    {
                        var aura = action["aura"] as JObject;
                        string auraName = aura?["nam"]?.ToString();
                        string cmd = action["cmd"]?.ToString();
                        if (string.Equals(auraName, "Counter Attack", StringComparison.OrdinalIgnoreCase) &&
                            string.Equals(cmd, "aura--", StringComparison.OrdinalIgnoreCase))
                        {
                            Interlocked.Increment(ref _counterAttackSeq);
                            if (_counterAttackActive)
                            {
                                _counterAttackActive = false;
                                Log("Anti Counter: counter faded, resuming.");
                            }
                            break;
                        }
                    }
                }
            }

            if (o["m"] is JObject mObj)
            {
                lock (_stateLock)
                {
                    foreach (var prop in mObj.Properties())
                    {
                        if (!int.TryParse(prop.Name, out int mmid))
                            continue;
                        if (!(prop.Value is JObject mData))
                            continue;

                        if (!_monsters.TryGetValue(mmid, out var mon))
                        {
                            mon = new MonsterEntry { MonMapId = mmid, Cell = _myCell };
                            _monsters[mmid] = mon;
                        }

                        if (mData["intHP"] != null && LenientIntConverter.TryParse(mData["intHP"].ToString(), out int hp))
                        {
                            mon.Hp = hp;
                            if (hp <= 0)
                                mon.State = 0;
                        }
                        if (mData["intState"] != null && LenientIntConverter.TryParse(mData["intState"].ToString(), out int st))
                            mon.State = st;
                    }
                }
            }

            if (o["p"] is JObject pObj)
            {
                foreach (var prop in pObj.Properties())
                {
                    if (!(prop.Value is JObject pData))
                        continue;

                    string uname = prop.Name;
                    int? hp = pData["intHP"] != null && LenientIntConverter.TryParse(pData["intHP"].ToString(), out int h) ? h : (int?)null;
                    int? mp = pData["intMP"] != null && LenientIntConverter.TryParse(pData["intMP"].ToString(), out int m) ? m : (int?)null;
                    int? st = pData["intState"] != null && LenientIntConverter.TryParse(pData["intState"].ToString(), out int s) ? s : (int?)null;

                    lock (_stateLock)
                    {
                        if (_players.TryGetValue(uname, out var pe))
                        {
                            if (hp.HasValue) pe.Hp = hp.Value;
                            if (st.HasValue) pe.State = st.Value;
                        }
                    }

                    if (uname.Equals(_canonicalUsername, StringComparison.OrdinalIgnoreCase))
                    {
                        if (hp.HasValue) _myHp = hp.Value;
                        if (mp.HasValue) _myMp = mp.Value;
                        if ((st.HasValue && st.Value == 0) || (hp.HasValue && hp.Value <= 0))
                        {
                            if (_isAlive)
                            {
                                _isAlive = false;
                                _deathTimeUtc = DateTime.UtcNow;
                            }
                        }
                        else if (hp.HasValue && hp.Value > 0 && st.HasValue && st.Value > 0)
                        {
                            _isAlive = true;
                        }
                    }
                }
            }
        }

        private void HandleMonsterUpdate(JObject o)
        {
            if (!int.TryParse(o["id"]?.ToString(), out int mmid))
                return;
            if (!(o["o"] is JObject mData))
                return;

            lock (_stateLock)
            {
                if (!_monsters.TryGetValue(mmid, out var mon))
                {
                    mon = new MonsterEntry { MonMapId = mmid, Cell = _myCell };
                    _monsters[mmid] = mon;
                }
                if (mData["intHP"] != null && LenientIntConverter.TryParse(mData["intHP"].ToString(), out int hp))
                    mon.Hp = hp;
                if (mData["intState"] != null && LenientIntConverter.TryParse(mData["intState"].ToString(), out int st))
                    mon.State = st;
            }
        }

        private void HandleStatsUpdate(JObject o)
        {
            if (o["sta"] is JObject sta)
            {
                if (sta["$tha"] != null && double.TryParse(sta["$tha"].ToString(),
                    System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out double tha))
                {
                    _cdReduction = Math.Max(0.0, Math.Min(MaxCooldownReduction, tha));
                }
                if (sta["$cmc"] != null && double.TryParse(sta["$cmc"].ToString(),
                    System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out double cmc))
                {
                    _manaCostMult = Math.Max(0.0, cmc);
                }
            }

            if (o["data"] is JObject data)
            {
                string cls = data["strClassName"]?.ToString();
                if (!string.IsNullOrWhiteSpace(cls) &&
                    SafeInt(o["uid"], _sfsUserId) == _sfsUserId)
                {
                    _equippedClass = cls;
                }
            }
        }

        private async Task RunConnectedLoopAsync(CancellationToken ct)
        {
            int lastGotoTick = 0;
            int lastGotoLogTick = 0;
            string lastGotoLogMap = "";
            int lastStatusTick = 0;
            int skillCycleIdx = 0;

            // Wait for initial moveToArea & loadInventoryBig before running goto/combat
            int initWait = 0;
            bool retriedInv = false;
            while (!ct.IsCancellationRequested && _isConnected && (!_inventoryLoaded || _roomId <= 1) && initWait < 10000)
            {
                if (!retriedInv && initWait >= 2500 && _sfsUserId > 0 && _roomId > 0)
                {
                    retriedInv = true;
                    SendRaw($"%xt%zm%retrieveUserDatas%{_roomId}%{_sfsUserId}%");
                    SendRaw($"%xt%zm%retrieveInventory%{_roomId}%{_sfsUserId}%");
                }
                await SafeDelay(150, ct).ConfigureAwait(false);
                initWait += 150;
            }

            while (!ct.IsCancellationRequested && _isRunning && _isConnected)
            {
                try
                {
                    // Bleed off spam backoff slowly after 60 quiet seconds
                    if (_spamBackoffMs > 0 && (DateTime.UtcNow - _lastSpamTimeUtc).TotalSeconds > 60)
                    {
                        _spamBackoffMs = Math.Max(0, _spamBackoffMs - 250);
                        _lastSpamTimeUtc = DateTime.UtcNow;
                    }

                    // 1. Auto Equip Class (once inventory loaded)
                    if (_classNeedsEquip && _inventoryLoaded)
                    {
                        string desiredClass;
                        lock (_configLock) desiredClass = _className;
                        if (!string.IsNullOrWhiteSpace(desiredClass))
                        {
                            await EnsureClassEquippedAsync(desiredClass, ct).ConfigureAwait(false);
                        }
                        _classNeedsEquip = false;
                    }

                    // 2. Auto Respawn if dead
                    if (!_isAlive)
                    {
                        double deadSec = (DateTime.UtcNow - _deathTimeUtc).TotalSeconds;
                        EmitStatus("Respawning", $"Respawning ({Math.Max(0, 10 - (int)deadSec)}s)...");
                        if (deadSec >= 10.5)
                        {
                            SendRaw($"%xt%zm%resPlayerTimed%{_roomId}%{_sfsUserId}%");
                            MoveToCell(_myCell, _myPad);
                            _isAlive = true;
                            _myHp = _myHpMax;
                            _myMp = _myMpMax;
                            await SafeDelay(500, ct).ConfigureAwait(false);
                        }
                        else
                        {
                            await SafeDelay(500, ct).ConfigureAwait(false);
                        }
                        continue;
                    }

                    // 2.5 One-shot Manual Map Join (triggered only when clicking Join)
                    string pendingMap = null;
                    lock (_configLock)
                    {
                        if (!string.IsNullOrWhiteSpace(_pendingJoinMap))
                        {
                            pendingMap = _pendingJoinMap;
                            _pendingJoinMap = null;
                        }
                    }
                    if (!string.IsNullOrWhiteSpace(pendingMap))
                    {
                        EmitStatus("Joining", pendingMap);
                        // Exit combat cleanly before room transfer (exact aqw-python join_map sequence)
                        MoveToCell(_myCell, _myPad);
                        await SafeDelay(600, ct).ConfigureAwait(false);
                        string userForTfer = string.IsNullOrWhiteSpace(_canonicalUsername) ? _username : _canonicalUsername;
                        SendRaw($"%xt%zm%cmd%1%tfer%{userForTfer}%{pendingMap}%");
                        await SafeDelay(1200, ct).ConfigureAwait(false);
                        continue;
                    }

                    // 3. Follow Master Name (map + cell) when Auto Goto is enabled
                    if (_autoGoto)
                    {
                        string masterIgn;
                        lock (_configLock)
                        {
                            masterIgn = _masterIgn;
                        }

                        if (!string.IsNullOrWhiteSpace(masterIgn) &&
                            !masterIgn.Equals(_canonicalUsername, StringComparison.OrdinalIgnoreCase))
                        {
                            PlayerEntry masterEntry = null;
                            lock (_stateLock)
                            {
                                _players.TryGetValue(masterIgn, out masterEntry);
                            }

                            if (masterEntry == null || string.IsNullOrWhiteSpace(masterEntry.Cell))
                            {
                                int now = Environment.TickCount;
                                if (lastGotoTick == 0 || unchecked(now - lastGotoTick) >= 2800)
                                {
                                    lastGotoTick = now;
                                    EmitStatus("Following", $"Going to {masterIgn}...");
                                    if (!string.Equals(lastGotoLogMap, _mapName, StringComparison.OrdinalIgnoreCase) ||
                                        lastGotoLogTick == 0 || unchecked(now - lastGotoLogTick) >= 15000)
                                    {
                                        lastGotoLogMap = _mapName;
                                        lastGotoLogTick = now;
                                        Log($"Following {masterIgn}...");
                                    }
                                    // A same-cell move exits combat on the socket client.
                                    skillCycleIdx = 0;
                                    MoveToCell(_myCell, _myPad);
                                    await SafeDelay(350, ct).ConfigureAwait(false);
                                    ct.ThrowIfCancellationRequested();
                                    lock (_configLock)
                                        if (!_autoGoto || !string.Equals(_masterIgn, masterIgn, StringComparison.OrdinalIgnoreCase)) continue;
                                    lock (_stateLock)
                                        if (_players.TryGetValue(masterIgn, out var arrived) && !string.IsNullOrWhiteSpace(arrived.Cell)) continue;
                                    SendRaw($"%xt%zm%cmd%1%goto%{masterIgn}%");
                                }
                                await SafeDelay(400, ct).ConfigureAwait(false);
                                continue;
                            }

                            if (!string.IsNullOrWhiteSpace(masterEntry.Cell) &&
                                !masterEntry.Cell.Equals(_myCell, StringComparison.OrdinalIgnoreCase))
                            {
                                int now = Environment.TickCount;
                                if (lastGotoTick == 0 || unchecked(now - lastGotoTick) >= 700)
                                {
                                    lastGotoTick = now;
                                    skillCycleIdx = 0;
                                    MoveToCell(masterEntry.Cell, string.IsNullOrEmpty(masterEntry.Pad) ? "Left" : masterEntry.Pad);
                                    await SafeDelay(300, ct).ConfigureAwait(false);
                                    SyncExactPositionToMaster();
                                    continue;
                                }
                            }
                            else
                            {
                                SyncExactPositionToMaster();
                            }
                        }
                    }

                    // 4. Auto Attack (exact same monster detection, attack & buff logic)
                    bool attacking = CanAttackHere() && TryCombatStep(ref skillCycleIdx);

                    // 5. Periodic status update
                    int tickNow = Environment.TickCount;
                    if (lastStatusTick == 0 || unchecked(tickNow - lastStatusTick) >= 1000)
                    {
                        lastStatusTick = tickNow;
                        string state = attacking ? "Attacking" : (_autoGoto ? "Following" : "Connected");
                        EmitStatus(state, _mapName);
                    }

                    await SafeDelay(120, ct).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (Exception ex)
                {
                    Log("Loop error: " + ex.Message);
                    await SafeDelay(800, ct).ConfigureAwait(false);
                }
            }
        }

        private async Task EnsureClassEquippedAsync(string desiredClass, CancellationToken ct)
        {
            if (_equippedClass.Equals(desiredClass, StringComparison.OrdinalIgnoreCase))
            {
                Log($"Class '{_equippedClass}' already equipped.");
                return;
            }

            EmitStatus("Equipping", $"Equipping {desiredClass}...");

            ItemEntry found = FindClassInList(_inventory, desiredClass);
            if (found == null)
            {
                // Wait briefly for HTTP bank load if it is still in flight
                int bankWait = 0;
                while (!ct.IsCancellationRequested && !_bankLoaded && bankWait < 4500)
                {
                    await SafeDelay(200, ct).ConfigureAwait(false);
                    bankWait += 200;
                }

                ItemEntry bankItem = FindClassInList(_bank, desiredClass);
                if (bankItem != null)
                {
                    Log($"Moving '{bankItem.Name}' from bank...");
                    SendRaw($"%xt%zm%bankToInv%{_roomId}%{bankItem.ItemId}%{bankItem.CharItemId}%");
                    await SafeDelay(1000, ct).ConfigureAwait(false);
                    lock (_stateLock)
                    {
                        _bank.Remove(bankItem);
                        if (!_inventory.Any(i => i.ItemId == bankItem.ItemId))
                            _inventory.Add(bankItem);
                    }
                    found = bankItem;
                }
            }

            if (found == null)
            {
                Log($"Class '{desiredClass}' not found in inv/bank.");
                return;
            }

            // Ensure out of combat before equipping
            MoveToCell(_myCell, _myPad);
            await SafeDelay(600, ct).ConfigureAwait(false);

            SendRaw($"%xt%zm%equipItem%{_roomId}%{found.ItemId}%");
            await SafeDelay(1000, ct).ConfigureAwait(false);
            _equippedClass = found.Name;
            Log($"Equipped class: {found.Name}");
        }

        private ItemEntry FindClassInList(List<ItemEntry> list, string desired)
        {
            lock (_stateLock)
            {
                string t = desired.Trim();
                var exactClass = list.FirstOrDefault(i =>
                    i.Slot.Equals("ar", StringComparison.OrdinalIgnoreCase) &&
                    i.Name.Equals(t, StringComparison.OrdinalIgnoreCase));
                if (exactClass != null) return exactClass;

                var exactAny = list.FirstOrDefault(i => i.Name.Equals(t, StringComparison.OrdinalIgnoreCase));
                if (exactAny != null) return exactAny;

                return list.FirstOrDefault(i =>
                    i.Slot.Equals("ar", StringComparison.OrdinalIgnoreCase) &&
                    i.Name.IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0);
            }
        }

        private void MoveToCell(string cell, string pad)
        {
            _lastMoveTick = Environment.TickCount;
            _myCell = cell;
            _myPad = pad;
            _myX = 0;
            _myY = 0;
            SendRaw($"%xt%zm%moveToCell%{_roomId}%{cell}%{pad}%");
        }

        private static int GetPriorityRank(MonsterEntry monster, List<string> priorityList)
        {
            if (priorityList == null || priorityList.Count == 0 || monster == null)
                return int.MaxValue;

            for (int i = 0; i < priorityList.Count; i++)
            {
                string token = priorityList[i];
                if (string.IsNullOrWhiteSpace(token))
                    continue;

                if (token.StartsWith("id.", StringComparison.OrdinalIgnoreCase) ||
                    token.StartsWith("id:", StringComparison.OrdinalIgnoreCase))
                {
                    if (token.Length > 3 &&
                        string.Equals(monster.MonMapId.ToString(), token.Substring(3).Trim(), StringComparison.OrdinalIgnoreCase))
                    {
                        return i;
                    }
                    continue;
                }

                if (!string.IsNullOrEmpty(monster.Name) &&
                    monster.Name.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return i;
                }
            }

            return int.MaxValue;
        }

        private int _lastMoveTick;
        private bool MasterReady()
        {
            if (!_autoGoto) return true;
            string master;
            lock (_configLock) master = _masterIgn;
            if (string.IsNullOrWhiteSpace(master) || master.Equals(_canonicalUsername, StringComparison.OrdinalIgnoreCase))
                return true;
            lock (_stateLock)
                return _players.TryGetValue(master, out var entry) && !string.IsNullOrWhiteSpace(entry.Cell)
                    && entry.Cell.Equals(_myCell, StringComparison.OrdinalIgnoreCase);
        }

        private bool CanAttackHere() => _autoAttack &&
            (_lastMoveTick == 0 || unchecked((uint)(Environment.TickCount - _lastMoveTick)) >= 350) && MasterReady();

        private bool TryCombatStep(ref int skillCycleIdx)
        {
            List<int> aliveMonsters;
            List<int> friendlyIds;
            List<SkillEntry> skills;
            List<string> comboRefs;
            bool waitSkill;
            bool antiCounter;
            bool useHeal;
            List<string> healRefs;
            int healHealthPercent;
            bool attackPriorityEnabled;
            List<string> attackPriorityList;
            string masterIgn;

            lock (_configLock)
            {
                masterIgn = _masterIgn;
                comboRefs = _skillComboRefs != null ? _skillComboRefs.ToList() : new List<string> { "a1", "a2", "a3", "a4" };
                waitSkill = _waitSkill;
                antiCounter = _antiCounter;
                useHeal = _useHeal;
                healRefs = _healSkillRefs != null ? _healSkillRefs.ToList() : new List<string>();
                healHealthPercent = _healHealthPercent;
                attackPriorityEnabled = _attackPriorityEnabled;
                attackPriorityList = _attackPriorityList != null ? _attackPriorityList.ToList() : new List<string>();
            }

            if (antiCounter && _counterAttackActive)
                return false;

            lock (_stateLock)
            {
                var aliveEntries = _monsters.Values
                    .Where(m => m.Cell.Equals(_myCell, StringComparison.OrdinalIgnoreCase) && m.State != 0 && m.Hp > 0);

                if (attackPriorityEnabled && attackPriorityList.Count > 0)
                {
                    aliveMonsters = aliveEntries
                        .OrderBy(m => GetPriorityRank(m, attackPriorityList))
                        .ThenBy(m => m.Hp)
                        .Select(m => m.MonMapId)
                        .ToList();
                }
                else
                {
                    aliveMonsters = aliveEntries
                        .OrderBy(m => m.Hp)
                        .Select(m => m.MonMapId)
                        .ToList();
                }

                // Only activate skills (both attack and buff) when at least one alive monster is in the current cell
                if (aliveMonsters.Count == 0)
                    return false;

                // Build friendlyIds strictly from valid SFS user IDs present in the room:
                // 1) Self, 2) Master, 3) Other alive players in the same cell, 4) Remaining room users
                var validRoomSet = new HashSet<int>(_roomUserIds);
                friendlyIds = new List<int>();
                if (_sfsUserId > 0)
                    friendlyIds.Add(_sfsUserId);

                if (!string.IsNullOrWhiteSpace(masterIgn))
                {
                    int masterUid = 0;
                    foreach (var kv in _roomUserNames)
                    {
                        if (kv.Value.Equals(masterIgn, StringComparison.OrdinalIgnoreCase))
                        {
                            masterUid = kv.Key;
                            break;
                        }
                    }
                    if (masterUid <= 0 && _players.TryGetValue(masterIgn, out var mp) &&
                        mp.UserId > 0 && (validRoomSet.Count == 0 || validRoomSet.Contains(mp.UserId)))
                    {
                        masterUid = mp.UserId;
                    }
                    if (masterUid > 0 && !friendlyIds.Contains(masterUid))
                        friendlyIds.Add(masterUid);
                }

                foreach (var p in _players.Values)
                {
                    int uid = 0;
                    if (!string.IsNullOrWhiteSpace(p.Username))
                    {
                        foreach (var kv in _roomUserNames)
                        {
                            if (kv.Value.Equals(p.Username, StringComparison.OrdinalIgnoreCase))
                            {
                                uid = kv.Key;
                                break;
                            }
                        }
                    }
                    if (uid <= 0 && p.UserId > 0 && (validRoomSet.Count == 0 || validRoomSet.Contains(p.UserId)))
                        uid = p.UserId;

                    if (uid > 0 && !friendlyIds.Contains(uid) &&
                        p.Cell.Equals(_myCell, StringComparison.OrdinalIgnoreCase) &&
                        p.State != 0)
                    {
                        friendlyIds.Add(uid);
                    }
                }

                foreach (int uid in _roomUserIds)
                {
                    if (uid > 0 && !friendlyIds.Contains(uid))
                        friendlyIds.Add(uid);
                }

                if (_skills.Count == 0)
                {
                    _skills.Add(new SkillEntry { Ref = "aa", CooldownMs = 2000, ManaCost = -10, TargetType = "h", MaxTargets = 1 });
                    _skills.Add(new SkillEntry { Ref = "a1", CooldownMs = 3000, ManaCost = 10, TargetType = "h", MaxTargets = 1 });
                    _skills.Add(new SkillEntry { Ref = "a2", CooldownMs = 4000, ManaCost = 15, TargetType = "h", MaxTargets = 1 });
                    _skills.Add(new SkillEntry { Ref = "a3", CooldownMs = 6000, ManaCost = 15, TargetType = "h", MaxTargets = 1 });
                    _skills.Add(new SkillEntry { Ref = "a4", CooldownMs = 8000, ManaCost = 20, TargetType = "h", MaxTargets = 1 });
                }

                skills = _skills.ToList();
            }

            if (comboRefs.Count == 0)
                return false;

            DateTime now = DateTime.UtcNow;
            double cdr = Math.Min(_cdReduction, MaxCooldownReduction);
            double cdMult = 1.0 - cdr;
            double sinceLastCastMs = (now - _lastAnyCastUtc).TotalMilliseconds;
            int activeGapMs = ActiveSkillMinGapMs + _spamBackoffMs;
            int autoGapMs = AutoAttackMinGapMs + _spamBackoffMs;

            // Headless conditional heal/skill override (matches MaidRemake.isHealthUnder)
            if (useHeal && healRefs.Count > 0 && _myHpMax > 0 && _myHp <= (_myHpMax * healHealthPercent / 100))
            {
                if (_healCycleIdx >= healRefs.Count)
                    _healCycleIdx = 0;

                bool anyHealAffordable = false;
                for (int attempt = 0; attempt < healRefs.Count; attempt++)
                {
                    int idx = (_healCycleIdx + attempt) % healRefs.Count;
                    string href = healRefs[idx];
                    SkillEntry hs = skills.FirstOrDefault(s => s.Ref.Equals(href, StringComparison.OrdinalIgnoreCase));
                    if (hs == null)
                        continue;

                    double mpNeeded = hs.ManaCost * _manaCostMult;
                    if (_myMp >= mpNeeded)
                        anyHealAffordable = true;

                    if (now >= hs.NextReadyUtc && _myMp >= mpNeeded)
                    {
                        int requiredGap = hs.Ref == "aa" ? autoGapMs : activeGapMs;
                        if (sinceLastCastMs >= requiredGap)
                        {
                            CastSkill(hs, aliveMonsters, friendlyIds);
                            int minCd = hs.Ref == "aa" ? 700 : 800;
                            hs.NextReadyUtc = now.AddMilliseconds(Math.Max(minCd, hs.CooldownMs * cdMult) + CooldownStartDelayMs);
                            _lastAnyCastUtc = now;
                            _healCycleIdx = (idx + 1) % healRefs.Count;
                        }
                        return true;
                    }
                }

                // Weave auto-attack if mana is too low for all configured heal skills
                if (!anyHealAffordable)
                {
                    SkillEntry aaHeal = skills.FirstOrDefault(s => s.Ref == "aa");
                    if (aaHeal != null && now >= aaHeal.NextReadyUtc && sinceLastCastMs >= autoGapMs)
                    {
                        CastSkill(aaHeal, aliveMonsters, friendlyIds);
                        aaHeal.NextReadyUtc = now.AddMilliseconds(Math.Max(700, aaHeal.CooldownMs * cdMult) + CooldownStartDelayMs);
                        _lastAnyCastUtc = now;
                    }
                }
                return true;
            }

            if (skillCycleIdx >= comboRefs.Count)
                skillCycleIdx = 0;

            SkillEntry chosen = null;
            int nextCycleIdx = skillCycleIdx;

            if (waitSkill)
            {
                // Strict sequential combo (Wait mode, identical to Maid Remake)
                string targetRef = comboRefs[skillCycleIdx];
                SkillEntry cur = skills.FirstOrDefault(s => s.Ref.Equals(targetRef, StringComparison.OrdinalIgnoreCase));
                if (cur == null)
                {
                    skillCycleIdx = (skillCycleIdx + 1) % comboRefs.Count;
                    return true;
                }

                double mpNeeded = cur.ManaCost * _manaCostMult;
                if (now >= cur.NextReadyUtc && _myMp >= mpNeeded)
                {
                    chosen = cur;
                    nextCycleIdx = (skillCycleIdx + 1) % comboRefs.Count;
                }
                else if (_myMp < mpNeeded)
                {
                    SkillEntry aa = skills.FirstOrDefault(s => s.Ref == "aa");
                    if (aa != null && now >= aa.NextReadyUtc && sinceLastCastMs >= autoGapMs)
                    {
                        CastSkill(aa, aliveMonsters, friendlyIds);
                        aa.NextReadyUtc = now.AddMilliseconds(Math.Max(700, aa.CooldownMs * cdMult) + CooldownStartDelayMs);
                        _lastAnyCastUtc = now;
                    }
                    return true;
                }
                else
                {
                    return true;
                }
            }
            else
            {
                // Non-wait combo rotation (default, identical to Maid Remake)
                for (int attempt = 0; attempt < comboRefs.Count; attempt++)
                {
                    int idx = (skillCycleIdx + attempt) % comboRefs.Count;
                    string targetRef = comboRefs[idx];
                    SkillEntry candidate = skills.FirstOrDefault(s => s.Ref.Equals(targetRef, StringComparison.OrdinalIgnoreCase));
                    if (candidate == null)
                        continue;

                    double mpNeeded = candidate.ManaCost * _manaCostMult;
                    if (now >= candidate.NextReadyUtc && _myMp >= mpNeeded)
                    {
                        chosen = candidate;
                        nextCycleIdx = (idx + 1) % comboRefs.Count;
                        break;
                    }
                }
            }

            if (chosen != null)
            {
                int requiredGap = chosen.Ref == "aa" ? autoGapMs : activeGapMs;
                if (sinceLastCastMs >= requiredGap)
                {
                    CastSkill(chosen, aliveMonsters, friendlyIds);
                    int minCd = chosen.Ref == "aa" ? 700 : 800;
                    chosen.NextReadyUtc = now.AddMilliseconds(Math.Max(minCd, chosen.CooldownMs * cdMult) + CooldownStartDelayMs);
                    _lastAnyCastUtc = now;
                    skillCycleIdx = nextCycleIdx;
                }
                return true;
            }

            // All combo skills are currently on CD/low MP: weave auto-attack ("aa")
            SkillEntry autoSkill = skills.FirstOrDefault(s => s.Ref == "aa");
            if (autoSkill != null &&
                now >= autoSkill.NextReadyUtc &&
                sinceLastCastMs >= autoGapMs)
            {
                CastSkill(autoSkill, aliveMonsters, friendlyIds);
                autoSkill.NextReadyUtc = now.AddMilliseconds(Math.Max(700, autoSkill.CooldownMs * cdMult) + CooldownStartDelayMs);
                _lastAnyCastUtc = now;
            }

            return true;
        }

        private void CastSkill(SkillEntry skill, List<int> aliveMonsters, List<int> friendlyIds)
        {
            string targetSpec;
            if (skill.TargetType == "s")
            {
                if (_sfsUserId <= 0) return;
                targetSpec = $"{skill.Ref}>p:{_sfsUserId}";
            }
            else if (skill.TargetType == "f")
            {
                var targets = friendlyIds.Take(Math.Max(1, skill.MaxTargets)).ToList();
                if (targets.Count == 0 && _sfsUserId > 0)
                    targets.Add(_sfsUserId);
                if (targets.Count == 0) return;
                targetSpec = string.Join(",", targets.Select(id => $"{skill.Ref}>p:{id}"));
            }
            else
            {
                var targets = aliveMonsters.Take(Math.Max(1, skill.MaxTargets)).ToList();
                if (targets.Count == 0) return;
                targetSpec = string.Join(",", targets.Select(id => $"{skill.Ref}>m:{id}"));
            }

            if (CanAttackHere()) SendRaw($"%xt%zm%gar%1%0%{targetSpec}%wvz%");
        }

        private void SendRaw(string packet)
        {
            if (string.IsNullOrEmpty(packet))
                return;

            try
            {
                byte[] bytes = Encoding.UTF8.GetBytes(packet + "\0");
                lock (_sendLock)
                {
                    if (_stream != null && _tcp != null && _tcp.Connected)
                    {
                        _stream.Write(bytes, 0, bytes.Length);
                        _stream.Flush();
                    }
                }
            }
            catch
            {
                _isConnected = false;
            }
        }

        private void CloseSocket()
        {
            _isConnected = false;
            _isLoggedIn = false;

            lock (_sendLock)
            {
                try { _stream?.Close(); } catch { }
                try { _stream?.Dispose(); } catch { }
                _stream = null;

                try { _tcp?.Close(); } catch { }
                try { _tcp?.Dispose(); } catch { }
                _tcp = null;
            }
        }

        private void EmitStatus(string state, string detail)
        {
            try
            {
                _onStatus?.Invoke(new MaidCodexIpcStatus
                {
                    Type = "status",
                    State = state,
                    Detail = detail,
                    Server = _activeServerName,
                    Map = _mapName,
                    Cell = _myCell,
                    EquippedClass = _equippedClass,
                    IsLoggedIn = _isLoggedIn,
                    IsWindowVisible = false
                });
            }
            catch { }
        }

        private void Log(string msg)
        {
            try { _onLog?.Invoke(msg); } catch { }
        }

        private void LogWarningThrottled(string warn)
        {
            int now = Environment.TickCount;
            if (warn.Equals(_lastWarnText, StringComparison.OrdinalIgnoreCase) &&
                unchecked(now - _lastWarnTick) < 10000)
                return;
            _lastWarnText = warn;
            _lastWarnTick = now;
            Log("AQW: " + warn);
        }

        private static async Task SafeDelay(int ms, CancellationToken ct)
        {
            try { await Task.Delay(ms, ct).ConfigureAwait(false); } catch (OperationCanceledException) { }
        }
    }
}
