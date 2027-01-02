using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Grimoire.Game;
using Grimoire.Networking;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Grimoire.Tools
{
    internal sealed class SkuaSession
    {
        private readonly Func<string, Task<bool>> attack;
        private readonly Action<string, bool> option;
        private readonly Action<string> status;
        private readonly BlockingCollection<string> output = new BlockingCollection<string>(512);
        private string failure;
        internal string EndStatus { get; private set; } = "Finished";
        private readonly System.Collections.Generic.Dictionary<int, Tuple<int,int>> storyChecks =
            new System.Collections.Generic.Dictionary<int, Tuple<int,int>>();
        private readonly System.Collections.Generic.HashSet<int> turnedIn =
            new System.Collections.Generic.HashSet<int>();

        private static int? ReadNumber(JToken value)
        {
            return int.TryParse(value?.ToString().Trim().Trim('"'), out int n) ? n : (int?)null;
        }

        private bool StoryComplete(int id, int slot, int target)
        {
            if (id <= 0) throw new QuestStalledException("Invalid story quest ID.");
            // Never use a default 0 >= 0 or a negative slot as evidence of completion.
            if (slot < 0 || target <= 0)
            {
                var tree = ReadGame("getGameObject", "world.questTree");
                var row = (tree as JObject)?[id.ToString()] as JObject;
                if (row == null && tree is JArray rows)
                    row = rows.OfType<JObject>().FirstOrDefault(x => ReadNumber(x["QuestID"]) == id);
                slot = ReadNumber(row?["iSlot"]) ?? -1;
                target = ReadNumber(row?["iValue"]) ?? 0;
            }
            storyChecks[id] = Tuple.Create(slot, target);
            if (slot < 0 || target <= 0)
            {
                Stage("No story progress key #" + id);
                return turnedIn.Contains(id);
            }
            int? current = ReadNumber(ReadGame("callGameFunction", "world.getQuestValue", slot));
            if (!current.HasValue || current < 0)
                throw new QuestStalledException("Story progress unavailable #" + id);
            Stage($"Story #{id}: {current}/{target}");
            return current >= target;
        }

        private async Task VerifyStory(string entry, CancellationToken token)
        {
            // Recheck only the top-level skip conditions. Optional quests in helper
            // scripts are not necessarily required by this story.
            EndStatus = "Script ended - story not verified";
            var gates = System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(entry),
                @"(?m)^\s*if\s*\(\s*Core\.isCompletedBefore\(\s*(\d+)\s*\)\s*\)\s*return\s*;")
                .Cast<System.Text.RegularExpressions.Match>().Select(m => int.Parse(m.Groups[1].Value)).Distinct().ToArray();
            if (gates.Length == 0) return;
            foreach (int id in gates)
            {
                token.ThrowIfCancellationRequested();
                if (!storyChecks.TryGetValue(id, out var key))
                {
                    EndStatus = "Story not verified #" + id;
                    return;
                }
                if (StoryComplete(id, key.Item1, key.Item2)) continue;
                await Task.Delay(350, token);
                if (!StoryComplete(id, key.Item1, key.Item2))
                {
                    EndStatus = "Story pending #" + id;
                    return;
                }
            }
            EndStatus = "Story checkpoints complete";
        }

        private readonly Func<JArray, Task<string[]>> configure;
        private readonly System.Collections.Generic.List<Tuple<string,int>> targets =
            new System.Collections.Generic.List<Tuple<string,int>>();
        private string forgeSource;

        private void RecordTargets(JArray fields, string[] values)
        {
            if (forgeSource == null) return;
            for (int i = 0; i < fields.Count; i++)
            {
                if (!((string)fields[i]["key"]).StartsWith("ForgeQuest", StringComparison.Ordinal)) continue;
                var names = values[i] == "All" ? fields[i]["choices"].Values<string>() : new[] { values[i] };
                foreach (var name in names.Where(n => n != "None" && n != "All"))
                {
                    var match = System.Text.RegularExpressions.Regex.Match(forgeSource,
                        @"public\s+void\s+" + System.Text.RegularExpressions.Regex.Escape(name) +
                        @"\s*\(\s*\)\s*\{\s*if\s*\(\s*Core\.isCompletedBefore\((\d+)\)");
                    targets.Add(Tuple.Create(name, match.Success ? int.Parse(match.Groups[1].Value) : 0));
                }
            }
            if (targets.Count == 0) throw new InvalidDataException("No Forge target selected.");
        }

        private async Task VerifyForge(CancellationToken token)
        {
            EndStatus = "Forge completion unverified";
            if (targets.Count == 0) return;
            foreach (var target in targets)
            {
                token.ThrowIfCancellationRequested();
                int id = target.Item2;
                if (id == 0 || !storyChecks.TryGetValue(id, out var key))
                {
                    EndStatus = target.Item1 + " not verified";
                    return;
                }
                if (StoryComplete(id, key.Item1, key.Item2)) continue;
                await Task.Delay(400, token);
                if (!StoryComplete(id, key.Item1, key.Item2))
                {
                    EndStatus = target.Item1 + " pending #" + id;
                    return;
                }
            }
            EndStatus = "Forge complete (" + targets.Count + "/" + targets.Count + ")";
        }

        internal SkuaSession(Func<string, Task<bool>> attack, Action<string, bool> option, Action<string> status, Func<JArray, Task<string[]>> configure)
        {
            this.attack = attack;
            this.option = option;
            this.status = status;
            this.configure = configure;
        }

        private void OnPacket(object sender, string name, params object[] args)
        {
            if (args == null || args.Length == 0) return;
            string kind = name == "packetFromServer" ? "packet.server" : name == "packetFromClient" ? "packet.client" : null;
            if (kind == null) return;
            try { output.TryAdd(JsonConvert.SerializeObject(new { @event = kind, data = args[0] })); }
            catch (InvalidOperationException) { }
        }

        private void OnLine(object sender, DataReceivedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(e.Data)) return;
            if (e.Data.StartsWith("[Skua Compile Error]") || e.Data.StartsWith("[Skua Runtime Error]") ||
                e.Data.StartsWith("Unhandled exception"))
                System.Threading.Interlocked.CompareExchange(ref failure, e.Data, null);
            if (e.Data.StartsWith("[Skua] Running")) status("Running");
            if (e.Data.StartsWith("[Quest worker]")) status(e.Data);
        }

        private static void Kill(Process process)
        {
            try { if (!process.HasExited) process.Kill(); }
            catch (InvalidOperationException) { }
            catch (System.ComponentModel.Win32Exception) { }
        }

        private static void EnsureSkuaDataDirectories()
        {
            string skuaDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Skua");
            foreach (string dir in new[]
            {
                skuaDir,
                Path.Combine(skuaDir, "Scripts"),
                Path.Combine(skuaDir, "options"),
                Path.Combine(skuaDir, "themes"),
                Path.Combine(skuaDir, "plugins")
            })
            {
                try { Directory.CreateDirectory(dir); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        internal async Task RunAsync(string entry, string scripts, CancellationToken token)
        {
            if (Path.GetFileName(entry).Equals("UnlockForgeEnhancements.cs", StringComparison.OrdinalIgnoreCase))
                forgeSource = File.ReadAllText(entry);
            string runner = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "runtime", "skua-runner", "CodexSkuaRunner.exe");
            if (!File.Exists(runner)) throw new FileNotFoundException("CodexSkuaRunner.exe is missing.");
            string name = "GrimSkua_" + Guid.NewGuid().ToString("N");
            string cache = Path.Combine(scripts, ".cache");
            Directory.CreateDirectory(cache);
            EnsureSkuaDataDirectories();
            using (var pipe = new NamedPipeServerStream(name, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous))
            using (var process = new Process())
            {
                process.StartInfo = new ProcessStartInfo(runner,
                    $"--entry \"{entry}\" --scripts-root \"{scripts}\" --cache-dir \"{cache}\" --pipe {name}")
                {
                    UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = scripts,
                    RedirectStandardOutput = true, RedirectStandardError = true, RedirectStandardInput = true
                };
                var exit = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                process.EnableRaisingEvents = true;
                process.Exited += (s,e) => exit.TrySetResult(true);
                process.OutputDataReceived += (sender, e) =>
                {
                    const string marker = "[GrimOptions]";
                    if (e.Data == null || !e.Data.StartsWith(marker, StringComparison.Ordinal))
                    {
                        OnLine(sender, e);
                        return;
                    }
                    try
                    {
                        var fields = JArray.Parse(e.Data.Substring(marker.Length));
                        var values = configure(fields).GetAwaiter().GetResult();
                        token.ThrowIfCancellationRequested();
                        if (values == null) throw new OperationCanceledException();
                        RecordTargets(fields, values);
                        status(targets.Count == 0 ? "Running" : "Starting " + targets[0].Item1);
                        process.StandardInput.WriteLine(JsonConvert.SerializeObject(values, new JsonSerializerSettings
                            { StringEscapeHandling = StringEscapeHandling.EscapeNonAscii }));
                        process.StandardInput.Flush();
                    }
                    catch (Exception ex)
                    {
                        Interlocked.CompareExchange(ref failure, ex.Message, null);
                        Kill(process);
                    }
                };
                process.ErrorDataReceived += OnLine;
                token.ThrowIfCancellationRequested();
                process.Start();
                try
                {
                    process.BeginOutputReadLine();
                    process.BeginErrorReadLine();
                    using (token.Register(() => Task.Run(() => Kill(process))))
                    using (var connectCts = CancellationTokenSource.CreateLinkedTokenSource(token))
                    {
                        var connect = pipe.WaitForConnectionAsync(connectCts.Token);
                        _ = connect.ContinueWith(
                            t => { var _ = t.Exception; },
                            CancellationToken.None,
                            TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
                            TaskScheduler.Default);
                        var first = await Task.WhenAny(connect, exit.Task, Task.Delay(120000, connectCts.Token));
                        connectCts.Cancel();
                        token.ThrowIfCancellationRequested();
                        if (first == connect)
                        {
                            await connect;
                            await ServeAsync(pipe, token);
                        }
                        else if (first != exit.Task) throw new TimeoutException("Runner connection timed out.");
                        token.ThrowIfCancellationRequested();
                        if (!process.WaitForExit(3000)) throw new IOException("Runner disconnected.");
                        process.WaitForExit();
                        if (unconfirmed.Count != 0 && failure == null && process.ExitCode == 0)
                            throw new InvalidOperationException("Quest not confirmed #" + unconfirmed.Keys.First());
                        if (failure != null || process.ExitCode != 0 || first != connect)
                            throw new InvalidOperationException(failure ?? $"Runner exited ({process.ExitCode}).");
                        if (forgeSource != null) await VerifyForge(token);
                        else if (Path.GetFullPath(entry).StartsWith(Path.Combine(scripts, "Story") + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                            await VerifyStory(entry, token);
                    }
                }
                finally
                {
                    Kill(process);
                    output.Dispose();
                }
            }
        }

        private async Task ServeAsync(NamedPipeServerStream pipe, CancellationToken token)
        {
            var reader = new StreamReader(pipe, Encoding.UTF8, true, 4096, true);
            var writer = new StreamWriter(pipe, new UTF8Encoding(false), 4096, true) { AutoFlush = true };
            var send = Task.Run(async () =>
            {
                try
                {
                    foreach (string line in output.GetConsumingEnumerable(token))
                        await writer.WriteLineAsync(line);
                }
                catch (OperationCanceledException) { }
                catch (ObjectDisposedException) { }
                catch (IOException) { pipe.Dispose(); }
            });
            Flash.FlashCall += OnPacket;
            try
            {
                string line;
                while ((line = await reader.ReadLineAsync()) != null)
                {
                    token.ThrowIfCancellationRequested();
                    var request = JObject.Parse(line);
                    long id = (long)request["id"];
                    string reply;
                    try
                    {
                        object value = await Dispatch((string)request["method"], request["params"] as JObject ?? new JObject(), token);
                        reply = JsonConvert.SerializeObject(new { id, ok = true, result = value });
                    }
                    catch (QuestStalledException) { throw; }
                    catch (Exception ex) when (!(ex is OperationCanceledException))
                    {
                        reply = JsonConvert.SerializeObject(new { id, ok = false, error = ex.Message });
                    }
                    if (id > 0) output.Add(reply, token);
                }
            }
            finally
            {
                Flash.FlashCall -= OnPacket;
                output.CompleteAdding();
                pipe.Dispose();
                try { await send; }
                catch (ObjectDisposedException) { }
                catch (OperationCanceledException) { }
                catch (IOException) { }
            }
        }

        private readonly Stopwatch clock = Stopwatch.StartNew();
        private long profileUntil, roomUntil, monstersUntil, remoteUntil;
        private string monsterCell;
        private int roomSeq, areaId, number, coins, level, gold;
        private string roomMap, username, lastStage;
        private string[] cells;
        private bool member;
        private JArray monsters;

        private void Stage(string text)
        {
            if (lastStage == text) return;
            lastStage = text;
            status(text);
        }

        private void ShowClientModeratorActivity(string clientPacket)
        {
            if (string.IsNullOrWhiteSpace(clientPacket) ||
                !clientPacket.StartsWith("%xt%moderator%", StringComparison.OrdinalIgnoreCase))
                return;
            string[] parts = clientPacket.Trim('%').Split('%');
            if (parts.Length < 4) return;
            string msg = parts[3].Replace('\r', ' ').Replace('\n', ' ').Trim();
            if (!string.IsNullOrWhiteSpace(msg))
                Stage(msg);
        }

        private void InvalidateRoom()
        {
            roomUntil = monstersUntil = remoteUntil = 0;
            monsters = null;
            cells = null;
        }

        private object Snapshot()
        {
            var live = Flash.Call<JObject>("SkuaState", Array.Empty<string>());
            if (!(live?.Value<bool?>("loggedIn") ?? Player.IsLoggedIn))
            {
                InvalidateRoom();
                profileUntil = 0;
                return new { loggedIn = false, mapLoaded = false };
            }
            long now = clock.ElapsedMilliseconds;
            if (now >= profileUntil || string.IsNullOrEmpty(username))
            {
                username = Flash.Call<string>("GetUsername", Array.Empty<string>());
                level = Player.Level;
                member = Flash.Call<bool>("IsMember");
                gold = Player.Gold;
                int.TryParse(Flash.GetGameObject("world.myAvatar.objData.intCoins")?.Trim('"'), out coins);
                profileUntil = now + 1000;
            }
            bool hasTarget = live?.Value<bool?>("hasTarget") ?? Player.HasTarget;
            int targetId = live?.Value<int?>("targetId") ?? 0;
            if (live == null && hasTarget) int.TryParse(Flash.GetGameObject("world.myAvatar.target.objData.MonMapID")?.Trim('"'), out targetId);
            string map = live?.Value<string>("map") ?? Player.Map;
            bool loaded = !World.IsMapLoading;
            int seq = Flash.AreaChangeSeq;
            if (!loaded || seq != roomSeq || map != roomMap) InvalidateRoom();
            if (loaded && now >= roomUntil)
            {
                roomSeq = seq;
                roomMap = map;
                number = World.RoomNumber;
                areaId = World.RoomId;
                cells = World.Cells;
                roomUntil = now + (cells == null || cells.Length == 0 || areaId <= 0 ? 500 : 3000);
            }
            return new {
                loggedIn = true, username, playerId = Player.UserID, level, isMember = member, gold, coins,
                hp = live?.Value<int?>("hp") ?? Player.Health, maxHp = live?.Value<int?>("maxHp") ?? Player.HealthMax, mp = live?.Value<int?>("mp") ?? Player.Mana, maxMp = live?.Value<int?>("maxMp") ?? Player.ManaMax,
                state = live?.Value<int?>("state") ?? (int)Player.CurrentState, hasTarget, targetId, map, fullMap = loaded ? map + "-" + number : map,
                mapLoaded = loaded, areaId = loaded ? areaId : 0, cell = live?.Value<string>("cell") ?? Player.Cell, pad = live?.Value<string>("pad") ?? Player.Pad,
                cells = cells ?? Array.Empty<string>()
            };
        }

        // Ruffle returns either a JSON value or a string containing serialized game data.
        // Going through Flash XML loses boolean values and escapes names containing '&'.
        private static JToken ReadGame(string function, params object[] args)
        {
            string raw = Flash.Bridge?.CallFunctionJson(function, args);
            if (string.IsNullOrWhiteSpace(raw)) return null;
            var data = JToken.Parse(raw);
            if (data.Type == JTokenType.String)
            {
                string value = ((string)data).TrimStart();
                if (value.StartsWith("[") || value.StartsWith("{"))
                {
                    try { return JToken.Parse(value); } catch (JsonException) { }
                }
            }
            return data;
        }

        private JArray MapMonsters(CancellationToken token)
        {
            string map = Player.Map;
            if (World.IsMapLoading) { InvalidateRoom(); return new JArray(); }
            if (roomSeq != Flash.AreaChangeSeq || roomMap != map)
            {
                InvalidateRoom();
                roomSeq = Flash.AreaChangeSeq;
                roomMap = map;
            }
            string current = Player.Cell;
            if (monsters != null && monsterCell == current && clock.ElapsedMilliseconds < monstersUntil) return monsters;
            // Refresh the active cell frequently. Only rescan distant cells periodically.
            bool fullScan = monsters == null || clock.ElapsedMilliseconds >= remoteUntil;
            var result = new JArray();
            if (!fullScan)
                foreach (var row in monsters.OfType<JObject>())
                    if (!string.Equals((string)row["strFrame"], current, StringComparison.OrdinalIgnoreCase)) result.Add(row);
            var scan = new[] { current }.AsEnumerable();
            if (fullScan) scan = scan.Concat(cells ?? World.Cells ?? Array.Empty<string>());
            foreach (var cell in scan.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                token.ThrowIfCancellationRequested();
                if (string.IsNullOrEmpty(cell)) continue;
                var rows = ReadGame("GetMonstersInCell", cell) as JArray;
                if ((rows == null || rows.Count == 0) && cell == current)
                    rows = ReadGame("GetVisibleMonstersInCell") as JArray;
                if (rows == null) continue;
                foreach (var row in rows.OfType<JObject>())
                {
                    if (string.IsNullOrEmpty((string)row["strFrame"])) row["strFrame"] = cell;
                    result.Add(row);
                }
            }
            monsterCell = current;
            if (fullScan) remoteUntil = clock.ElapsedMilliseconds + 2000;
            monstersUntil = clock.ElapsedMilliseconds + 250;
            return monsters = result;
        }

        private sealed class QuestStalledException : Exception
        {
            internal QuestStalledException(string reason) : base(reason) { }
        }

        private string activeTarget;
        private bool customSkills;
        // Passive quest scans from CoreBots must not replace the current action in the UI.
        private readonly System.Collections.Generic.Dictionary<int, bool> pendingQuests =
            new System.Collections.Generic.Dictionary<int, bool>();

        private readonly System.Collections.Generic.Dictionary<int, int> unconfirmed =
            new System.Collections.Generic.Dictionary<int, int>();

        private static bool TryQuestFlag(JToken raw, out bool active)
        {
            // grimoire.swf returns Root.TrueString / FalseString, which include JSON quotes.
            string text = raw?.ToString().Trim();
            if (text != null && text.Length >= 2 && text[0] == '"' && text[text.Length - 1] == '"')
                text = text.Substring(1, text.Length - 2).Trim();
            if (bool.TryParse(text, out active)) return true;
            if (text != "1" && text != "0") return false;
            active = text == "1";
            return true;
        }

        private async Task<bool> QuestState(int id, CancellationToken token)
        {
            bool active;
            for (int attempt = 0; ; attempt++)
            {
                token.ThrowIfCancellationRequested();
                if (TryQuestFlag(ReadGame("IsInProgress", id.ToString()), out active)) break;
                token.ThrowIfCancellationRequested();
                if (TryQuestFlag(ReadGame("callGameFunction", "world.isQuestInProgress", id), out active)) break;
                // Unknown is not inactive. Stop the session before the script's watchers
                // can turn a missing result into repeated accepts or a false completion.
                if (attempt >= 2) throw new QuestStalledException("Quest state unavailable #" + id);
                await Task.Delay(150 * (attempt + 1), token);
            }
            if (pendingQuests.TryGetValue(id, out bool expected) && active == expected)
            {
                if (!active) turnedIn.Add(id);
                pendingQuests.Remove(id);
                unconfirmed.Remove(id);
                Stage((active ? "Quest active #" : "Turned in #") + id);
            }
            return active;
        }

        private static JArray ReadQuests()
        {
            // Prefer raw AQW world.questTree (exact schema expected by Skua Quest model),
            // falling back to Grimoire's GetQuestTree if unavailable.
            var raw = ReadGame("getGameObject", "world.questTree");
            if (raw is JObject rawTree && rawTree.HasValues)
                return new JArray(rawTree.Properties().Select(x => x.Value).OfType<JObject>());
            if (raw is JArray rawRows && rawRows.Count > 0)
                return rawRows;

            var data = ReadGame("GetQuestTree");
            if (data is JArray rows) return rows;
            if (data is JObject tree) return new JArray(tree.Properties().Select(x => x.Value).OfType<JObject>());
            return new JArray();
        }

        private async Task BeforeTravel(CancellationToken token)
        {
            activeTarget = null;
            if (!await attack(null)) throw new InvalidOperationException("Cannot pause auto-attack for travel.");
            await Player.StopBattleForTravel(token);
            token.ThrowIfCancellationRequested();
            monstersUntil = 0;
        }

        private async Task<object> Dispatch(string method, JObject p, CancellationToken token)
        {
            switch (method)
            {
                case "state.snapshot": return Snapshot();
                case "flash.call":
                    string function = (string)p["function"];
                    object[] args = p["args"]?.ToObject<object[]>() ?? new object[0];
                    string arg = args.FirstOrDefault()?.ToString();
                    if (function == "GoTo" || function == "MoveToCell" || function == "JoinMap")
                        await BeforeTravel(token);
                    switch (function)
                    {
                        case "grimStoryCheck":
                            return StoryComplete(Convert.ToInt32(arg), Convert.ToInt32(args[1]), Convert.ToInt32(args[2]));
                        case "isQuestInProgress": return await QuestState(Convert.ToInt32(arg), token);
                        case "questActionReady":
                            return World.IsActionAvailable(Convert.ToBoolean(args[0]) ?
                                LockActions.AcceptQuest : LockActions.TryQuestComplete);
                        case "questAction":
                            int id = Convert.ToInt32(arg);
                            bool accept = Convert.ToBoolean(args[1]);
                            if (id <= 0 || !Player.IsLoggedIn) return false;
                            pendingQuests[id] = accept;
                            Stage((accept ? "Accepting #" : "Turning in #") + id);
                            if (accept) ReadGame("callGameFunction", "world.acceptQuest", id);
                            else ReadGame("callGameFunction", "world.tryQuestComplete", id,
                                Convert.ToInt32(args[2]), Convert.ToBoolean(args[3]));
                            return true;
                        case "questPending":
                            int waiting = Convert.ToInt32(arg);
                            string reason = (Convert.ToBoolean(args[1]) ? "Accept not confirmed #" : "Turn-in not confirmed #") + waiting;
                            pendingQuests[waiting] = Convert.ToBoolean(args[1]);
                            Stage(reason);
                            unconfirmed.TryGetValue(waiting, out int misses);
                            unconfirmed[waiting] = misses + 1;
                            if (misses >= 2) throw new QuestStalledException(reason);
                            return false;
                        case "loadQuests":
                            Stage("Loading quests " + arg);
                            if (!string.IsNullOrEmpty(arg) && !arg.Contains(","))
                                return ReadGame("LoadQuest", arg);
                            return ReadGame("LoadQuests", arg);
                        case "getQuestTree": return ReadQuests();
                        case "getDrops":
                            return World.DropStack?.ToArray();
                        case "pickupSelected":
                            if (World.DropStack == null || World.DropStack.Count == 0) return false;
                            var wantedNames = ((JArray)p["args"][0]).ToObject<string[]>();
                            var wantedIds = ((JArray)p["args"][1]).ToObject<int[]>();
                            foreach (var drop in World.DropStack.ToArray())
                            {
                                token.ThrowIfCancellationRequested();
                                if (wantedIds.Contains(drop.Id) || wantedNames.Contains(drop.Name, StringComparer.OrdinalIgnoreCase))
                                {
                                    if (await World.DropStack.GetDrop(drop.Id)) Stage("Picking up " + drop.Name);
                                }
                            }
                            return true;
                        case "canComplete": return Flash.Call<bool>("CanComplete", arg);
                        case "getGameObjectKey": return ReadGame("getGameObject", arg + "." + args.ElementAtOrDefault(1));
                        case "getMapMonsters": return MapMonsters(token);
                        case "globalCooldownRemaining":
                            var duration = ReadGame("getGameObject", "world.GCD");
                            var stamp = ReadGame("getGameObject", "world.GCDTS");
                            if (!long.TryParse(duration?.ToString(), out long gcd) || !long.TryParse(stamp?.ToString(), out long ts)) return 0;
                            return Math.Max(0L, Math.Min(gcd, ts + gcd - DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()));
                        case "canUseSkill": return Player.SkillAvailable(arg) == 0;
                        case "castSelectedSkill":
                            if (!int.TryParse(arg, out int slot) || slot < 0 || slot > 5) return false;
                            if (!customSkills && !await attack(null)) return false;
                            customSkills = true;
                            token.ThrowIfCancellationRequested();
                            Player.UseSkill(arg);
                            return true;
                        case "useSkill":
                            customSkills = false;
                            return await attack(activeTarget ?? "*");
                        case "getPlayers": return ReadGame("PlayersInMap");
                        default: return ReadGame(function, args);
                    }
                case "flash.isNull":
                    string value = Flash.GetGameObject((string)p["path"]);
                    return string.IsNullOrEmpty(value) || value == "null" || value == "undefined";
                case "flash.setGameObject": Flash.SetGameObject((string)p["path"], p["value"]?.ToObject<object>()); return true;
                case "combat.attack":
                    string target = (string)p["name"] ?? (p["id"] != null ? "id:" + p["id"] : "*");
                    if (string.IsNullOrWhiteSpace(target)) target = "*";
                    if (!customSkills && !await attack(target)) return false;
                    token.ThrowIfCancellationRequested();
                    if (activeTarget != target)
                    {
                        Player.AttackMonster(target);
                        activeTarget = target;
                    }
                    Stage("Attacking " + target);
                    return true;
                case "combat.cancel":
                    customSkills = false;
                    activeTarget = null;
                    await attack(null);
                    Player.CancelAutoAttack();
                    Player.CancelTarget();
                    return true;
                case "map.join":
                    await BeforeTravel(token);
                    InvalidateRoom();
                    Stage("Joining " + (string)p["map"]);
                    Player.JoinMap((string)p["map"], (string)p["cell"] ?? "Enter", (string)p["pad"] ?? "Spawn");
                    return true;
                case "map.jump":
                    await BeforeTravel(token);
                    Stage("Moving to " + (string)p["cell"]);
                    Player.MoveToCell((string)p["cell"], (string)p["pad"] ?? "Spawn");
                    return true;
                case "send.packet":
                    string packet = (string)p["packet"];
                    if (packet != null && (packet.StartsWith("%xt%zm%moveToCell%", StringComparison.OrdinalIgnoreCase) ||
                        (packet.StartsWith("%xt%zm%cmd%", StringComparison.OrdinalIgnoreCase) &&
                         (packet.IndexOf("%goto%", StringComparison.OrdinalIgnoreCase) >= 0 ||
                          packet.IndexOf("%tfer%", StringComparison.OrdinalIgnoreCase) >= 0))))
                        await BeforeTravel(token);
                    await Proxy.Instance.SendToServer(packet);
                    return true;
                case "send.clientPacket":
                    string clientPacket = (string)p["packet"];
                    ShowClientModeratorActivity(clientPacket);
                    await Proxy.Instance.SendToClient(clientPacket);
                    return true;
                case "options.set": option((string)p["key"], (bool)p["value"]); return true;
                case "drops.pickup":
                case "drops.pickupAll":
                case "drops.rejectAll":
                case "drops.rejectExcept":
                    if (World.DropStack == null) return false;
                    var names = p["names"]?.ToObject<string[]>() ?? new string[0];
                    var ids = p["ids"]?.ToObject<int[]>() ?? new int[0];
                    bool any = false;
                    foreach (var item in World.DropStack.ToArray())
                    {
                        token.ThrowIfCancellationRequested();
                        bool match = names.Contains(item.Name, StringComparer.OrdinalIgnoreCase) || ids.Contains(item.Id)
                            || string.Equals(item.Name, (string)p["name"], StringComparison.OrdinalIgnoreCase) || item.Id == (int?)p["id"];
                        if (method == "drops.rejectAll" || (method == "drops.rejectExcept" && !match))
                        {
                            Flash.Call("RejectDrop", item.Name.ToLowerInvariant(), item.Id.ToString());
                            World.DropStack.Remove(item.Id);
                            any = true;
                        }
                        else if (method == "drops.pickupAll" || (method == "drops.pickup" && match))
                            any |= await World.DropStack.GetDrop(item.Id);
                    }
                    return any;
                default: throw new NotSupportedException(method);
            }
        }
    }
}
