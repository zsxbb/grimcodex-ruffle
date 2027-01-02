using Grimoire.Botting.Commands.Misc;
using Grimoire.Game;
using Grimoire.Game.Data;
using Grimoire.Networking;
using Grimoire.Tools;
using Grimoire.UI;
using System;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Grimoire.Botting
{
    public class Bot : IBotEngine
    {
        public bool IsVar(string value)
        {
            return Regex.IsMatch(value, @"\[([^\)]*)\]");
        }

        public string GetVar(string value)
        {
            return Regex.Replace(value, @"[\[\]']+", "");
        }

        public string ResolveVars(string value)
        {
            if (string.IsNullOrEmpty(value))
                return string.Empty;

            string result = value.Contains("{PLAYERNAME}") ? value.Replace("{PLAYERNAME}", Player.Username) : value;
            int safe = 0;
            // Match and replace all Tempvariable ex : "[var1]*[var2]"
            // value = value.
            while (safe++ < 5) //5 Depths variable support
            {
                string previous = result; //saves to check if its same for twice

                result = Regex.Replace(result, @"\[(.*?)\]", match =>
                {
                    string key = match.Groups[1].Value;

                    if (Configuration.Tempvariable.TryGetValue(key, out var var1))
                        return var1;

                    if (Configuration.Tempvalues.TryGetValue(key, out var var2))
                        return var2.ToString();

                    LogForm.Instance.AppendDebug($"[Var Error] Key for {match.Value} not found/Undefined");
                    return match.Value;
                });

                if (previous == result)
                    break;
            }

            // Try to evaluate if the whole string is math operation (only support -,+,*,/)
            string evaluated = TryEvaluateExpression(result);

            //LogForm.Instance.AppendDebug($"Raw : {value}\r\nresult : {result}\r\nEvaluated/Final : {evaluated}");
            return evaluated;
        }

        private string TryEvaluateExpression(string input)
        {
            try
            {
                // kalau input hanya angka atau ekspresi matematis
                if (Regex.IsMatch(input, @"^[0-9+\-*\/%.()\s]+$"))
                {
                    using (var dt = new DataTable())
                        return dt.Compute(input, "").ToString();
                }
            }
            catch { }
            return input;
        }

        public static Bot Instance = new Bot();

        private int _index;

        private Configuration _config;

        private volatile bool _isRunning;

        private readonly object _sessionGate = new object();
        private CancellationTokenSource _ctsQuestList;
        private Task _botLoop;

        private volatile bool _onCompletingQuest = false;

        private volatile CancellationTokenSource _ctsBot;

        private Stopwatch _questDelayCounter;

        private Stopwatch _boostDelayCounter;

        private readonly Dictionary<string, CancellationTokenSource> _backgroundJobs =
            new Dictionary<string, CancellationTokenSource>();
        private BotData.State _beforeQuest;

        private string lastCommand = null;

        public int Index
        {
            get
            {
                return _index;
            }
            set
            {
                _index = (value < Configuration.Commands.Count) ? value : 0;
            }
        }

        public Configuration Configuration
        {
            get
            {
                return _config;
            }
            set
            {
                if (value != _config)
                {
                    _config = value;
                    this.ConfigurationChanged?.Invoke(_config);
                }
            }
        }

        public static Dictionary<int, Configuration> Configurations = new Dictionary<int, Configuration>();

        public static Dictionary<int, int> OldIndex = new Dictionary<int, int>();

        public int CurrentConfiguration { get; set; } = 0;

        public bool IsRunning
        {
            get
            {
                return _isRunning;
            }
            set
            {
                _isRunning = value;
                this.IsRunningChanged?.Invoke(_isRunning);
            }
        }

        public event Action<bool> IsRunningChanged;

        public event Action<int> IndexChanged;

        public event Action<Configuration> ConfigurationChanged;

        // Drain transitions in order without holding a monitor across user callbacks or FFI.
        private readonly Queue<Action> _transitions = new Queue<Action>();
        private bool _draining;
        private int _generation;

        private void Transition(Action action)
        {
            lock (_transitions)
            {
                _transitions.Enqueue(action);
                if (_draining) return;
                _draining = true;
            }
            Exception firstError = null;
            while (true)
            {
                lock (_transitions)
                {
                    if (_transitions.Count == 0)
                    {
                        _draining = false;
                        break;
                    }
                    action = _transitions.Dequeue();
                }
                try { action(); }
                catch (Exception ex)
                {
                    if (firstError == null) firstError = ex;
                    else UiTasks.Report(ex, nameof(Transition));
                }
            }
            if (firstError != null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(firstError).Throw();
        }

        public void Start(Configuration config) => Transition(() => StartCore(config));

        private void StartCore(Configuration config)
        {
            var session = new CancellationTokenSource();
            lock (_sessionGate)
            {
                if (_ctsBot != null) { session.Dispose(); return; }
                Interlocked.Increment(ref _generation);
                _ctsBot = session;
            }
            try
            {
                IsRunning = true;
                Configuration = config;
                Index = 0;
                BotData.BotState = BotData.State.Others;
                _questDelayCounter = new Stopwatch();
                _boostDelayCounter = new Stopwatch();
                World.ItemDropped += OnItemDropped;
                //Player.Quests.QuestsLoaded += OnQuestsLoaded; commented to change with initQuestList
                Player.Quests.QuestCompleted += OnQuestCompleted;
                _questDelayCounter.Start();
                new SessionView(this, session).LoadAllQuests(); //Handles to load all quest within commandlist
                this.LoadBankItems();
                this.initQuestList(); //Quest Configuration related
                CheckBoosts();
                _boostDelayCounter.Start();
                OptionsManager.Start();
                BotData.BotMap = null;
                BotData.BotCell = null;
                BotData.BotPad = null;
                BotData.BotSkill = null;
                BotData.BotState = BotData.State.Others;
                BotData.SkillSet.Clear();
                for (int i = 0; i < Configuration.Skills.Count; i++)
                {
                    if (Configuration.Skills[i].Type == Skill.SkillType.Label)
                    {
                        BotData.SkillSet.Add(Configuration.Skills[i].Text.ToUpper(), i);
                    }
                }
                Configuration.Instance.keepLagKiller = false;
                lock (_sessionGate)
                {
                    if (_ctsBot == session)
                        _botLoop = Task.Run(() => RunSession(session));
                }
            }
            catch
            {
                StopSession(session);
                throw;
            }
        }

        public void Stop() => Transition(() => StopCore(_ctsBot));

        private void StopSession(CancellationTokenSource session) => Transition(() => StopCore(session));

        private async Task ExitIfStillStopped(int generation)
        {
            if (Player.CurrentState != Player.State.InCombat) return;
            await Task.Delay(100).ConfigureAwait(false);
            Transition(() =>
            {
                if (_ctsBot == null && generation == _generation) Player.refreshCell();
            });
        }

        private void StopCore(CancellationTokenSource session)
        {
            Task loop;
            lock (_sessionGate)
            {
                if (session == null || _ctsBot != session) return;
                _ctsBot = null;
                loop = _botLoop;
                _botLoop = null;
                StopQuestList();
                StopBackGroundSpammer();
            }
            try { session.Cancel(false); }
            catch (AggregateException ex) { Debug.WriteLine(ex); }
            _ = (loop ?? Task.CompletedTask).ContinueWith(t => session.Dispose(), TaskScheduler.Default);
            World.ItemDropped -= OnItemDropped;
            //Player.Quests.QuestsLoaded -= OnQuestsLoaded;
            Player.Quests.QuestCompleted -= OnQuestCompleted;
            _questDelayCounter?.Stop();
            _boostDelayCounter?.Stop();
            _isRunning = false;
            _onCompletingQuest = false;
            paused = false;
            BotData.BotState = BotData.State.Others;
            _ = UiTasks.Observe(ExitIfStillStopped(_generation), nameof(ExitIfStillStopped));
            _ = UiTasks.Observe(this.StopCommandsAsync(), nameof(BotUtilities.StopCommandsAsync));
            TauntCycle.Reset();
            try { OptionsManager.SetLagKiller(Configuration.Instance.keepLagKiller || OptionsManager.LagKiller); }
            finally { IsRunningChanged?.Invoke(false); }
        }
        private volatile bool _paused;
        public bool paused
        {
            get => _paused;
            set => _paused = value;
        }
        // Commands can outlive cancellation. Give each run a view that cannot be
        // redirected to another run by replacing the owner's cancellation source.
        internal sealed class SessionView : IBotEngine
        {
            private readonly Bot _owner;
            private readonly CancellationTokenSource _session;
            internal readonly Dictionary<int, Configuration> History = new Dictionary<int, Configuration>();
            internal readonly Dictionary<int, int> Positions = new Dictionary<int, int>();

            internal SessionView(Bot owner, CancellationTokenSource session)
            {
                _owner = owner;
                _session = session;
                Token = session.Token;
            }

            internal CancellationToken Token { get; }
            private bool Active => _owner._ctsBot == _session && !_session.IsCancellationRequested;
            private void Check()
            {
                if (!Active) throw new OperationCanceledException("Bot session ended.");
            }

            public bool IsRunning
            {
                get => Active && _owner.IsRunning;
                set { lock (_owner._sessionGate) { Check(); _owner.IsRunning = value; } }
            }
            public int Index
            {
                get { lock (_owner._sessionGate) { Check(); return _owner.Index; } }
                set { lock (_owner._sessionGate) { Check(); _owner.Index = value; } }
            }
            public int CurrentConfiguration { get; set; }
            public bool paused
            {
                get => Active && _owner.paused;
                set { lock (_owner._sessionGate) { if (Active) _owner.paused = value; } }
            }
            public Configuration Configuration
            {
                get { lock (_owner._sessionGate) { Check(); return _owner.Configuration; } }
                set { lock (_owner._sessionGate) { Check(); _owner.Configuration = value; } }
            }
            public bool IsVar(string value) => _owner.IsVar(value);
            public string GetVar(string value) => _owner.GetVar(value);
            public string ResolveVars(string value) { Check(); return _owner.ResolveVars(value); }
            public void StartQuestList() => _owner.StartQuestList(_session);
            public void StopQuestList() { lock (_owner._sessionGate) { if (Active) _owner.StopQuestList(); } }
            public void Stop() => _owner.StopSession(_session);
            public void Start(Configuration config) =>
                _owner.Transition(() => { if (Active) _owner.StartCore(config); });

            public event Action<bool> IsRunningChanged
            {
                add { Check(); _owner.IsRunningChanged += value; }
                remove { _owner.IsRunningChanged -= value; }
            }
            public event Action<int> IndexChanged
            {
                add { Check(); _owner.IndexChanged += value; }
                remove { _owner.IndexChanged -= value; }
            }
            public event Action<Configuration> ConfigurationChanged
            {
                add { Check(); _owner.ConfigurationChanged += value; }
                remove { _owner.ConfigurationChanged -= value; }
            }
        }

        private async Task RunSession(CancellationTokenSource session)
        {
            try { await Activate(session).ConfigureAwait(false); }
            catch (OperationCanceledException) when (session.IsCancellationRequested) { }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
                StopSession(session);
            }
        }

        private async Task Activate(CancellationTokenSource session)
        {
            if (_ctsBot != session) return;
            var view = new SessionView(this, session);
            if (Configuration.Quests.Count > 0)
                StartQuestList(session);

            while (!session.IsCancellationRequested)
            {
                if (Player.IsLoggedIn && !Player.IsAlive)
                {
                    //Death handling system
                    OptionsManager.Stop(); //Ensure to stop provoke until respawned
                    World.SetSpawnPoint();
                    await view.WaitUntil(() => Player.IsAlive, () => view.IsRunning && Player.IsLoggedIn, timeout: 10);
                    await Task.Delay(1000, session.Token);
                    view.Index = view.Configuration.RestartUponDeath ? 0 : view.Index - 1;
                    OptionsManager.Start();
                }

                if (!Player.IsLoggedIn)
                {
                    //Relogin system
                    LogForm.Instance.AppendDebug($"[{DateTime.Now:HH:mm:ss}] Disconnected. Last cmd: [{Index}]{lastCommand}");
                    lock (_sessionGate)
                    {
                        if (_ctsBot != session) return;
                        StopQuestList();
                        StopBackGroundSpammer();
                    }
                    World.LoadedShops.Clear();

                    if (Configuration.AutoRelogin)
                    {
                        bool infiniteRange = OptionsManager.InfiniteRange;
                        bool provoke = OptionsManager.ProvokeMonsters;
                        bool lagKiller = OptionsManager.LagKiller;
                        bool skipCutscene = OptionsManager.SkipCutscenes;
                        bool playerAnim = OptionsManager.DisableAnimations;
                        bool enemyMagnet = OptionsManager.EnemyMagnet;
                        bool reloginOnAFK = OptionsManager.AFK;

                        OptionsManager.Stop();
                        await AutoRelogin.Login(Configuration.Server, Configuration.RelogDelay, session, Configuration.RelogRetryUponFailure);
                        session.Token.ThrowIfCancellationRequested();
                        view.Index = 0;
                        view.LoadAllQuests();
                        view.LoadBankItems();
                        if (Configuration.Quests.Count > 0)
                            StartQuestList(session);
                        LogForm.Instance.AppendDebug($"[{DateTime.Now:HH:mm:ss}] Relogin success.");

                        OptionsManager.InfiniteRange = infiniteRange;
                        OptionsManager.ProvokeMonsters = provoke;
                        OptionsManager.LagKiller = lagKiller;
                        OptionsManager.SkipCutscenes = skipCutscene;
                        OptionsManager.DisableAnimations = playerAnim;
                        OptionsManager.EnemyMagnet = enemyMagnet;
                        OptionsManager.AFK = reloginOnAFK;
                        OptionsManager.Start();
                    }
                    else
                    {
                        StopSession(session);
                        return;
                    }
                }

                if (session.IsCancellationRequested)
                    return;

                if (Configuration.RestIfHp)
                    await RestIfNeeded(view, true);

                if (Configuration.RestIfMp)
                    await RestIfNeeded(view, false);

                if (session.IsCancellationRequested)
                    return;

                IndexChanged?.Invoke(Index);
                IBotCommand cmd = view.Configuration.Commands[view.Index];
                if (cmd is CmdBackgroundPacket)
                {
                    ToggleSpammer((CmdBackgroundPacket)cmd, session);
                }
                else
                {
                    lastCommand = cmd.ToString();
                    while (paused) //Might be useful for handler uses in the future
                        await Task.Delay(100, session.Token);
                    session.Token.ThrowIfCancellationRequested();
                    await cmd.Execute(view);
                }

                if (session.IsCancellationRequested)
                    return;

                if (Configuration.BotDelay > 0 &&
                    (!Configuration.SkipDelayIndexIf || Configuration.SkipDelayIndexIf && cmd.RequiresDelay()))
                    await Task.Delay(_config.BotDelay, session.Token);

                if (session.IsCancellationRequested)
                    return;

                if (Configuration.Boosts.Count > 0)
                    CheckBoosts();

                if (!session.IsCancellationRequested)
                    view.Index++;
            }
        }

        public void StartQuestList() => StartQuestList(_ctsBot);

        private void StartQuestList(CancellationTokenSource session)
        {
            lock (_sessionGate)
            {
                if (session == null || _ctsBot != session) return;
                StopQuestList();
                cacheQuestList();
                var quests = _questListCache.Values.ToArray();
                if (quests.Length == 0) return;
                var source = new CancellationTokenSource();
                _ctsQuestList = source;
                _ = Task.Run(async () =>
                {
                    try { await RunQuestList(quests, source.Token).ConfigureAwait(false); }
                    catch (Exception ex) { Debug.WriteLine(ex); }
                    finally
                    {
                        lock (_sessionGate)
                        {
                            if (_ctsQuestList == source) _ctsQuestList = null;
                            source.Dispose();
                        }
                    }
                });
            }
        }

        private async Task RunQuestList(Quest[] quests, CancellationToken token)
        {
            int questDelay = BotManager.QuestDelayMs;
            var qFailures = new Dictionary<int, int>();
            var pendingCheck = new HashSet<int>();

            LogForm.ExistingInstance?.devDebug($"QuestList Started (interval={questDelay}ms)");
            try
            {
                while (!token.IsCancellationRequested)
                {
                    await Task.Delay(questDelay, token);
                    if (token.IsCancellationRequested)
                        break;
                    if (!Player.IsLoggedIn)
                        continue;

                    foreach (var q in quests)
                    {
                        if (token.IsCancellationRequested || !Player.IsLoggedIn)
                            break;

                        try
                        {
                            if (!Player.Quests.CanComplete(q.Id))
                            {
                                pendingCheck.Remove(q.Id);
                                qFailures[q.Id] = 0;
                                continue;
                            }

                            if (pendingCheck.Contains(q.Id))
                            {
                                int f = qFailures.TryGetValue(q.Id, out int curF) ? curF : 0;
                                if (q.SafeRelogin && f >= 5)
                                {
                                    Player.Logout();
                                    LogForm.ExistingInstance?.AppendDebug($"[{DateTime.Now:HH:mm:ss}] Failed to complete quest [{q.Id}] {f} times.");
                                    break;
                                }
                                f++;
                                qFailures[q.Id] = f;
                                Console.WriteLine($"qFailures[{q.Id}] : {f}");
                            }

                            lock (_sessionGate)
                            {
                                if (token.IsCancellationRequested) return;
                                _beforeQuest = BotData.BotState;
                                BotData.BotState = BotData.State.Quest;
                                _onCompletingQuest = true;
                            }
                            try
                            {
                                CompleteQuestListEntry(q);
                                pendingCheck.Add(q.Id);
                                LogForm.ExistingInstance?.AppendDebug($"[Quest List] Auto turned in quest {q.Id}");
                                await Task.Delay(500, token);
                            }
                            finally
                            {
                                lock (_sessionGate)
                                {
                                    if (!token.IsCancellationRequested)
                                    {
                                        BotData.BotState = _beforeQuest;
                                        _onCompletingQuest = false;
                                    }
                                }
                            }
                        }
                        catch (TaskCanceledException)
                        {
                            throw;
                        }
                        catch (ObjectDisposedException)
                        {
                            throw;
                        }
                        catch (Exception ex)
                        {
                            LogForm.ExistingInstance?.AppendDebug($"[Quest List] Error completing quest {q.Id}: {ex.Message}");
                        }
                    }
                }
            }
            catch (TaskCanceledException)
            {
            }
            catch (ObjectDisposedException)
            {
            }
        }

        private static void CompleteQuestListEntry(Quest q)
        {
            if (q == null) return;

            if (string.IsNullOrEmpty(q.ItemId))
            {
                Player.Quests.Complete(q.Id);
                return;
            }

            string targetItemId = q.ItemId;
            if (targetItemId.Equals("-1", StringComparison.Ordinal))
            {
                try
                {
                    var fullQ = Player.Quests.Quest(q.Id);
                    if (fullQ?.selectRewards != null && fullQ.selectRewards.Count > 0)
                    {
                        var inv = Player.Inventory.Cache;
                        var bank = Player.Bank.Cache;
                        foreach (var item in fullQ.selectRewards)
                        {
                            if (!Player.Inventory.ContainsItem(item, inv) &&
                                !Player.Bank.ContainsItem(item, bank))
                            {
                                targetItemId = item.Id.ToString();
                                break;
                            }
                        }
                    }
                }
                catch { }
            }

            // Use FireAndForget string overload matching QuestPinnerForm (qty=1, no getMax() burst/crash)
            Flash.Call("Complete", q.Id.ToString(), "1", targetItemId);
        }

        public void StopQuestList()
        {
            lock (_sessionGate)
            {
                if (_onCompletingQuest && BotData.BotState == BotData.State.Quest)
                    BotData.BotState = _beforeQuest;
                _onCompletingQuest = false;
                var source = _ctsQuestList;
                _ctsQuestList = null;
                source?.Cancel();
            }
        }

        public void StopBackGroundSpammer()
        {
            lock (_sessionGate)
            {
                var jobs = _backgroundJobs.Values.ToArray();
                _backgroundJobs.Clear();
                foreach (var source in jobs) source.Cancel();
            }
        }

        private void ToggleSpammer(CmdBackgroundPacket command, CancellationTokenSource session)
        {
            var label = command.Label ?? string.Empty;
            lock (_sessionGate)
            {
                if (_ctsBot != session) return;
                if (_backgroundJobs.TryGetValue(label, out var old))
                {
                    if (command.ActionW == CmdBackgroundPacket.Action.ADD) return;
                    _backgroundJobs.Remove(label);
                    old.Cancel();
                }
                if (command.ActionW != CmdBackgroundPacket.Action.ADD || command.Packet == null) return;
                var source = new CancellationTokenSource();
                _backgroundJobs.Add(label, source);
                _ = RunBackgroundJob(command, label, source);
            }
        }

        private async Task RunBackgroundJob(CmdBackgroundPacket command, string label, CancellationTokenSource source)
        {
            var token = source.Token;
            try
            {
                await Task.Yield();
                while (!token.IsCancellationRequested && command.Packet != null)
                {
                    bool busy = _onCompletingQuest;
                    if (!busy) await Proxy.Instance.SendToServer(command.Packet).ConfigureAwait(false);
                    await Task.Delay(busy ? 100 : Math.Max(1, command.Delay), token).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { }
            catch (Exception ex) { Debug.WriteLine(ex); }
            finally
            {
                lock (_sessionGate)
                {
                    if (_backgroundJobs.TryGetValue(label, out var current) && current == source)
                        _backgroundJobs.Remove(label);
                    source.Dispose();
                }
            }
        }

        private async Task RestIfNeeded(SessionView view, bool health)
        {
            var config = view.Configuration;
            double ratio = health ? Player.Health / (double)Player.HealthMax : Player.Mana / (double)Player.ManaMax;
            if (!(ratio <= (health ? config.RestHp : config.RestMp) / 100.0)) return;
            var previous = BotData.BotState;
            bool provoke = config.ProvokeMonsters;
            lock (_sessionGate)
            {
                if (!view.IsRunning) return;
                BotData.BotState = BotData.State.Rest;
                config.ProvokeMonsters = false;
            }
            try
            {
                if (config.ExitCombatBeforeRest)
                {
                    Player.refreshCell();
                    await Task.Delay(2000, view.Token);
                }
                if (!view.IsRunning) return;
                Player.Rest();
                await view.WaitUntil(() => health ? Player.Health >= Player.HealthMax : Player.Mana >= Player.ManaMax);
            }
            finally
            {
                lock (_sessionGate)
                {
                    if (view.IsRunning) BotData.BotState = previous;
                    if (provoke && (view.IsRunning || !ReferenceEquals(config, Configuration) || _ctsBot == null))
                        config.ProvokeMonsters = true;
                }
            }
        }

        private void CheckBoosts()
        {
            if (_boostDelayCounter.ElapsedMilliseconds >= 10000)
            {
                foreach (InventoryItem boost in Configuration.Boosts)
                {
                    if (!Player.HasActiveBoost(boost.Name))
                    {
                        Player.UseBoost(boost.Id);
                    }
                }
                _boostDelayCounter.Restart();
            }
        }

        private void OnItemDropped(InventoryItem drop) =>
            _ = Grimoire.UI.UiTasks.Observe(OnItemDroppedAsync(drop), nameof(OnItemDropped));

        private async System.Threading.Tasks.Task OnItemDroppedAsync(InventoryItem drop)
        {
            if (drop == null) return;
            NotifyDrop(drop);

            bool inWhiteList = Configuration.Drops != null && Configuration.Drops.Any((string d) =>
                d.EqualsIgnoreCase(drop.Name) || (int.TryParse(d, out int id) && id == drop.Id));
            bool shouldPickup = Configuration.EnablePickupAll
                || (Configuration.EnablePickup && inWhiteList)
                || (Configuration.EnablePickupAcTagged && drop.IsAcItem);

            if (shouldPickup)
            {
                try
                {
                    await World.DropStack.GetDrop(drop.Id);
                }
                catch (Exception ex)
                {
                    LogForm.Instance.devDebug($"[Bot Drop Pickup Error] {ex.Message}");
                }
            }
        }

        private static int _beeping;
        private void NotifyDrop(InventoryItem drop)
        {
            if (Configuration.NotifyUponDrop.Count > 0 && Configuration.NotifyUponDrop.Any((string d) => d.EqualsIgnoreCase(drop.Name)))
            {
                if (System.Threading.Interlocked.Exchange(ref _beeping, 1) != 0) return;
                _ = Task.Run(() =>
                {
                    try { for (int i = 0; i < 10; i++) Console.Beep(); }
                    catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex); }
                    finally { System.Threading.Interlocked.Exchange(ref _beeping, 0); }
                });
            }
        }

        /*private void OnQuestsLoaded(List<Quest> quests)
        {
            //triggers when Loading the quest for the first time
            List<Quest> qs = quests.Where((Quest q) => Configuration.Quests.Any((Quest qq) => qq.Id == q.Id)).ToList();
            int count = qs.Count;
            if (qs.Count <= 0)
            {
                return;
            }
            Task.Run(async () =>
            {
                for (int i = 0; i < count; i++)
                {
                    paused = true;
                    if (!qs[i].IsInProgress)
                    {
                        LogForm.Instance.devDebug($"Accepting Quest : {qs[i]} [{i + 1}/{qs.Count}]");
                        qs[i].Accept();
                        await Task.Delay(1000);
                    }
                    else 
                        LogForm.Instance.devDebug($"Quest [{i}/{qs.Count}]: {qs[i]} Alr accepted");
                }
                paused = false;
            });
        }*/
        private void cacheQuestList()
        {
            var next = new Dictionary<int, Quest>();
            foreach (var q in Configuration.Quests) next[q.Id] = q;
            _questListCache = next;
        }
        private void initQuestList()
        {
            //triggers when Loading the quest for the first time
            cacheQuestList();

            var session = _ctsBot;
            var quests = _questListCache.Values.ToArray();
            if (session == null || quests.Length == 0) return;
            paused = true;
            Task.Run(async () =>
            {
                try
                {
                    int total = quests.Length;
                    int i = 0;
                    await Task.Delay(100);
                    foreach (var q in quests)
                    {
                        await BotUtilities.WaitUntil(() => _ctsBot != session || Player.Quests.HasQuest(q.Id), interval: 500);
                        if (_ctsBot != session) return;
                        i++;
                        if (total >= 4)
                        {
                            LogForm.Instance.devDebug($"Accepting Quest (Ghost) : {q} [{i}/{total}]");
                            await Task.Delay(600);
                            if (_ctsBot != session) return;
                            q.GhostAccept();
                        }
                        else if (!q.IsInProgress)
                        {
                            LogForm.Instance.devDebug($"Accepting Quest : {q} [{i}/{total}]");
                            await Task.Delay(1000);
                            if (_ctsBot != session) return;
                            q.Accept();
                        }
                        else LogForm.Instance.devDebug($"Quest [{i}/{total}]: {q} Alr accepted");
                    }
                }
                finally { if (_ctsBot == session) paused = false; }
            });
        }
        private volatile Dictionary<int, Quest> _questListCache = new Dictionary<int, Quest>();
        private void OnQuestCompleted(CompletedQuest quest)
        {
            var session = _ctsBot;
            if (session == null || !_questListCache.TryGetValue(quest.Id, out var q))
                return;

            Task.Run(async () =>
            {
                await Task.Delay(600);
                if (_ctsBot == session) q.GhostAccept();
                // Configuration.Quests.FirstOrDefault((Quest q) => q.Id == quest.Id)?.GhostAccept();
            });
        }
    }
}