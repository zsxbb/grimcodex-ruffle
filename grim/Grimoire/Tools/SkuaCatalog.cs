using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;

namespace Grimoire.Tools
{
    internal sealed class SkuaEntry
    {
        public string Path { get; set; }
        public string Name { get; set; }
        public string Description { get; set; }
        public string[] Tags { get; set; }
        public string Sha256 { get; set; }
        public override string ToString() => Path.Substring(0, Path.Length - 3);
    }

    // Build once with the catalog, off the UI thread. Keep field boundaries for ranking.
    internal sealed class SkuaSearch
    {
        private sealed class Row
        {
            internal SkuaEntry Item;
            internal string Title, File, Folder, Description, Initials;
            internal string[] Tags, Words, TitleWords;
        }

        private readonly Row[] rows;
        private static readonly Regex Breaks = new Regex(@"(?<=[\p{Ll}\d])(?=\p{Lu})|(?<=\p{Lu})(?=\p{Lu}\p{Ll})|[^\p{L}\d]+");
        private static string Fold(string text)
        {
            if (string.IsNullOrWhiteSpace(text) || text.Equals("null", StringComparison.OrdinalIgnoreCase)) return "";
            var result = new System.Text.StringBuilder(text.Length);
            foreach (char c in text.Normalize(System.Text.NormalizationForm.FormD))
                if (char.IsLetterOrDigit(c)) result.Append(char.ToLowerInvariant(c));
            return result.ToString();
        }

        internal SkuaSearch(SkuaEntry[] items)
        {
            rows = items.Select(item =>
            {
                var file = Path.GetFileNameWithoutExtension(item.Path);
                var title = Fold(item.Name);
                string[] words = Breaks.Split(title.Length == 0 ? file : item.Name)
                    .Select(Fold).Where(x => x.Length > 0).ToArray();
                var tags = (item.Tags ?? Array.Empty<string>()).Select(Fold).Where(x => x.Length > 0).Distinct().ToArray();
                return new Row {
                    Item = item, Title = title, File = Fold(file), Tags = tags, TitleWords = words,
                    Initials = new string(words.Select(x => x[0]).ToArray()),
                    Words = words.Concat(Breaks.Split(file).Select(Fold)).Concat(tags).Distinct().ToArray(),
                    Folder = Fold(item.Path), Description = Fold(item.Description)
                };
            }).ToArray();
        }

        // One missing, extra, replaced or transposed letter.
        private static bool Near(string a, string b)
        {
            if (Math.Abs(a.Length - b.Length) > 1) return false;
            if (a.Length > b.Length) return Near(b, a);
            int i = 0;
            while (i < a.Length && a[i] == b[i]) i++;
            if (i == a.Length) return true;
            if (a.Length != b.Length) return string.CompareOrdinal(a, i, b, i + 1, a.Length - i) == 0;
            if (i + 1 < a.Length && a[i] == b[i + 1] && a[i + 1] == b[i]) i++;
            return string.CompareOrdinal(a, i + 1, b, i + 1, a.Length - i - 1) == 0;
        }

        private static int Score(Row r, string q, bool tagOnly, bool loose)
        {
            if (!tagOnly && (r.Title == q || r.File == q)) return 120;
            if (!tagOnly)
            {
                foreach (var word in r.TitleWords) if (word == q) return 100;
                if (r.Title.StartsWith(q, StringComparison.Ordinal) || r.File.StartsWith(q, StringComparison.Ordinal)) return 90;
                if (q.Length >= 2 && r.Initials == q) return 85;
                if (r.Title.Contains(q) || r.File.Contains(q)) return 80;
            }
            int tag = 0;
            foreach (var t in r.Tags)
            {
                if (t == q) return 75;
                if (t.StartsWith(q, StringComparison.Ordinal)) tag = 65;
                else if (tag == 0 && t.Contains(q)) tag = 40;
            }
            if (tagOnly || tag > 0) return tag;
            if (r.Folder.Contains(q)) return 30;
            if (q.Length >= 3 && r.Description.Contains(q)) return 10;
            if (loose && q.Length >= 5)
                foreach (var word in r.Words) if (Near(q, word)) return 1;
            return 0;
        }

        internal SkuaEntry[] Find(string query, out bool approximate)
        {
            var terms = query.Split(new[] { ' ', '\t', ',', ';' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(x => new { Text = Fold(x), Tag = x.StartsWith("#", StringComparison.Ordinal) })
                .Where(x => x.Text.Length > 0).Distinct().ToArray();
            approximate = false;
            if (terms.Length == 0) return rows.Select(r => r.Item).ToArray();
            string phrase = string.Concat(terms.Select(x => x.Text));
            var hits = new List<KeyValuePair<SkuaEntry, int>>();
            for (int pass = 0; pass < 2; pass++)
            {
                foreach (var row in rows)
                {
                    int total = 0;
                    foreach (var term in terms)
                    {
                        int score = Score(row, term.Text, term.Tag, pass == 1);
                        if (score == 0) { total = 0; break; }
                        total += score;
                    }
                    if (total == 0) continue;
                    if (row.Title == phrase || row.File == phrase) total += 200;
                    else if (row.Title.Contains(phrase) || row.File.Contains(phrase)) total += 50;
                    hits.Add(new KeyValuePair<SkuaEntry, int>(row.Item, total));
                }
                if (hits.Count > 0 || !terms.Any(x => !x.Tag && x.Text.Length >= 5)) break;
                approximate = true;
            }
            return hits.OrderByDescending(x => x.Value).Select(x => x.Key).ToArray();
        }
    }

    internal sealed class SkuaCatalog
    {
        private const string Origin = "https://raw.githubusercontent.com/auqw/Scripts/Skua/";
        private static readonly HttpClient Client = new HttpClient(new HttpClientHandler
        {
            SslProtocols = System.Security.Authentication.SslProtocols.Tls12
        }) { Timeout = TimeSpan.FromSeconds(30), MaxResponseContentBufferSize = 8 * 1024 * 1024 };
        private static readonly Regex Include = new Regex(@"^\s*//cs_include\s+(.+?)\s*$", RegexOptions.IgnoreCase);
        private static readonly string SkuaRoot = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Skua");
        internal readonly string Folder = Path.Combine(SkuaRoot, "Scripts");
        private readonly string bundled = Path.Combine(SkuaRoot, "Bundled");
        private readonly Dictionary<string, SkuaEntry> entries = new Dictionary<string, SkuaEntry>(StringComparer.OrdinalIgnoreCase);
        internal bool Offline { get; private set; }

        private static SkuaEntry[] Parse(string json)
        {
            var items = JsonConvert.DeserializeObject<SkuaEntry[]>(json);
            if (items == null || items.Length == 0) throw new InvalidDataException("Empty Skua catalog.");
            return items;
        }

        internal async Task<SkuaEntry[]> LoadAsync()
        {
            Directory.CreateDirectory(Folder);
            string index = Path.Combine(Folder, "scripts.json");
            SkuaEntry[] items;
            try
            {
                string json = await Client.GetStringAsync(Origin + "scripts.json").ConfigureAwait(false);
                items = Parse(json);
                Save(index, System.Text.Encoding.UTF8.GetBytes(json));
            }
            catch (Exception ex) when (ex is HttpRequestException || ex is TaskCanceledException || ex is JsonException || ex is InvalidDataException)
            {
                Offline = true;
                if (!File.Exists(index) && !File.Exists(Path.Combine(bundled, "scripts.json")))
                    await SkuaRuntime.EnsureAsync().ConfigureAwait(false);
                items = Parse(File.ReadAllText(File.Exists(index) ? index : Path.Combine(bundled, "scripts.json")));
            }
            foreach (var item in items)
            {
                if (item?.Path == null || !item.Path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)
                    || !Regex.IsMatch(item.Sha256 ?? "", @"\A[0-9a-fA-F]{64}\z")) continue;
                item.Path = item.Path.Replace('\\','/');
                if (item.Path.Split('/').Any(s => s == "." || s == ".." || s.Length == 0 ||
                    s.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || s.TrimEnd(' ', '.') != s)) continue;
                entries[item.Path] = item;
            }
            return entries.Values.Where(x => !Path.GetFileName(x.Path).StartsWith("Core", StringComparison.OrdinalIgnoreCase)
                || (!string.IsNullOrWhiteSpace(x.Name) && x.Name != "null")).OrderBy(x => x.Path).ToArray();
        }

        private static void Save(string path, byte[] data)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllBytes(temp, data);
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }

        private static bool Matches(byte[] data, SkuaEntry item)
        {
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(data)).Replace("-", "").Equals(item.Sha256, StringComparison.OrdinalIgnoreCase);
        }

        internal string RunFolder { get; private set; }

        private static string AdaptStartup(string source)
        {
            // Limit the edits to SetOptions. Explicit house visits and other script waits stay intact.
            int start = source.IndexOf("public void SetOptions(", StringComparison.Ordinal);
            int end = start < 0 ? -1 : source.IndexOf("Logger(\"Bot Configured\")", start, StringComparison.Ordinal);
            if (end > start)
            {
                string setup = source.Substring(start, end - start);
                setup = new Regex(@"(?m)^([ \t]*)Bot\.Sleep\(1500\);[ \t]*\r?(?=\n\s*// Reinitialize them)")
                    .Replace(setup, "$1if (!Bot.Player.Loaded || !Bot.Map.Loaded) Bot.Sleep(1500);", 1);
                if (setup.Contains("out bool IncognitoModeOn"))
                {
                    // Let the script go directly to its own destination outside privacy mode.
                    setup = setup.Replace("new[] { \"battleon\", \"oaklore\", \"bludrutbrawl\" }.Any(",
                        "IncognitoModeOn && new[] { \"battleon\", \"oaklore\", \"bludrutbrawl\" }.Any(");
                    // Start fetching bank data before applying preferences, once per run.
                    const string request = "Bot.Bank.Load(false);";
                    const string beforeOptions = "Bot.Options.RejectAllDrops = false;";
                    if (setup.Contains(request) && setup.Contains(beforeOptions))
                        setup = setup.Replace(request, "if (IncognitoModeOn) " + request)
                                     .Replace(beforeOptions, "if (changeTo && !IncognitoModeOn) " + request + "\n            " + beforeOptions);
                }
                source = source.Substring(0, start) + setup + source.Substring(end);
            }

            // Each Items property can marshal the entire bag through the game bridge.
            // Materialize names locally for this tag scan only. Never reuse across quest steps.
            const string filter = "FilterTags(Bot.Player.Username, EndGameTags);";
            const string check = "CheckInventory(kvp.Key, toInv: false)";
            start = source.IndexOf("public void AutoAddTags()", StringComparison.Ordinal);
            end = start < 0 ? -1 : source.IndexOf("if (TagsToAdd.Count", start, StringComparison.Ordinal);
            if (end <= start) return source;
            string tags = source.Substring(start, end - start);
            if (!tags.Contains(filter) || !tags.Contains(check)) return source;
            tags = tags.Replace(filter, filter + @"
        var grimTagItems = new HashSet<string>(StringComparer.Ordinal);
        void CollectTagNames(IEnumerable<Skua.Core.Models.Items.ItemBase> bag, bool bank = false)
        {
            foreach (var item in bag)
                if (item != null && (item.Quantity >= 1 || (!bank && item.Category == Skua.Core.Models.Items.ItemCategory.Class)))
                    grimTagItems.Add(item.Name);
        }
        CollectTagNames(Bot.TempInv.Items);
        CollectTagNames(Bot.Inventory.Items);
        CollectTagNames(Bot.House.Items);
        CollectTagNames(Bot.Bank.Items, true);").Replace(check, "grimTagItems.Contains(kvp.Key)");
            return source.Substring(0, start) + tags + source.Substring(end);
        }

        // Apply GrimCodex defaults only to the executable copy of verified CoreBots.
        private static string AdaptCore(string source, bool story)
        {
            var bank = new Regex(@"(?m)^[ \t]*if\s*\(Bot\.Flash\.GetGameObject\(""ui\.mcPopup\.currentLabel""\)[^\r\n]*\)\s*Bot\.Bank\.Open\(\);");
            source = bank.Replace(source, "");
            source = Regex.Replace(source, @"(?m)^[ \t]*Bot\.Bank\.Load\(\);", "            Bot.Bank.Load(false);");
            source = Regex.Replace(source, @"(?m)^[ \t]*ClaimMail\(\);", "");
            source = Regex.Replace(source, @"(?m)^[ \t]*Bot\.Options\.LagKiller\s*=\s*changeTo;", "");
            source = AdaptStartup(source);
            // Use the runner's bounded loader instead of waiting 20 seconds then consulting
            // offline metadata that cannot establish the character's story progress.
            if (story)
            {
                source = Regex.Replace(source,
                    @"\?\?\s*_TryLoadFromBot\(\)\s*\?\?\s*EnsureLoadFromFile\(questID\)\.Result\?\.FirstOrDefault\(\);",
                    "?? Bot.Quests.EnsureLoad(questID);");
                source = Regex.Replace(source,
                    @"bool complete\s*=\s*QuestData\.Slot\s*<\s*0\s*\|\|\s*Bot\.Flash\.CallGameFunction<int>\(""world\.getQuestValue"",\s*QuestData\.Slot\)\s*>=\s*QuestData\.Value;",
                    "bool complete = Bot.Flash.Call<bool>(\"grimStoryCheck\", QuestID, QuestData.Slot, QuestData.Value);");
                source = source.Replace("complete ? '✔' : '❌'", "complete ? \"DONE\" : \"PENDING\"");
                if (!source.Contains("\"grimStoryCheck\""))
                    throw new InvalidDataException("CoreBots story check changed. Review adapter.");
            }
            return source;
        }

        // Run the dialog against the compiled option objects, including defaults from helpers.
        private static byte[] ConfigureEntry(byte[] bytes)
        {
            string source = System.Text.Encoding.UTF8.GetString(bytes);
            if (!Regex.IsMatch(source, @"(?m)^\s*public\s+(?:static\s+)?(?:[\w.]+<IOption>|IOption\[\])\s+Options\b"))
                return bytes;
            var main = Regex.Match(source, @"(?m)^\s*public\s+(?:static\s+)?void\s+ScriptMain\s*\(\s*IScriptInterface\s+(\w+)\s*\)\s*\{");
            if (!main.Success) throw new InvalidDataException("Unsupported entry point for script options.");
            using (var reader = new StreamReader(typeof(SkuaCatalog).Assembly.GetManifestResourceStream("skua-options.txt")))
                return System.Text.Encoding.UTF8.GetBytes(source.Insert(main.Index + main.Length,
                    "\n" + reader.ReadToEnd().Replace("__BOT__", main.Groups[1].Value) + "\n"));
        }

        internal async Task<string> PrepareAsync(SkuaEntry entry, CancellationToken token)
        {
            bool forge = entry.Path.Equals("Enhancement/UnlockForgeEnhancements.cs", StringComparison.OrdinalIgnoreCase);
            RunFolder = Path.Combine(SkuaRoot, "Runtime",
                forge ? "Forge" : entry.Path.StartsWith("Story/", StringComparison.OrdinalIgnoreCase) ? "Story" : "General", "Scripts");
            var queue = new Queue<SkuaEntry>();
            var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            queue.Enqueue(entry);
            while (queue.Count > 0)
            {
                token.ThrowIfCancellationRequested();
                var item = queue.Dequeue();
                if (!visited.Add(item.Path)) continue;
                string path = Path.Combine(Folder, item.Path);
                if (!File.Exists(path) || !Matches(File.ReadAllBytes(path), item))
                {
                    string original = Path.Combine(bundled, item.Path);
                    byte[] bytes = File.Exists(original) ? File.ReadAllBytes(original) : null;
                    if (bytes == null || !Matches(bytes, item))
                    {
                        string url = Origin + string.Join("/", item.Path.Split('/').Select(Uri.EscapeDataString));
                        using (var response = await Client.GetAsync(url, token).ConfigureAwait(false))
                        {
                            response.EnsureSuccessStatusCode();
                            bytes = await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
                        }
                    }
                    if (!Matches(bytes, item)) throw new InvalidDataException("Script changed. Refresh catalog: " + item.Path);
                    Save(path, bytes);
                }
                byte[] runBytes = File.ReadAllBytes(path);
                if (!Matches(runBytes, item)) throw new InvalidDataException("Script changed: " + item.Path);
                // The runner scans the whole assembly for ScriptMain. Only the selected
                // entry may expose it. Preserve callable helper methods in the run copy.
                if (item == entry)
                {
                    runBytes = ConfigureEntry(runBytes);
                    string main = System.Text.Encoding.UTF8.GetString(runBytes);
                    if (main.Contains(".ScriptMain("))
                        runBytes = System.Text.Encoding.UTF8.GetBytes(main.Replace(".ScriptMain(", ".GrimIncludedMain("));
                }
                else
                {
                    string helper = System.Text.Encoding.UTF8.GetString(runBytes);
                    if (helper.Contains("ScriptMain"))
                        runBytes = System.Text.Encoding.UTF8.GetBytes(Regex.Replace(helper,
                            @"\bScriptMain(?=\s*\()", "GrimIncludedMain"));
                }
                if (item.Path.Equals("CoreBots.cs", StringComparison.OrdinalIgnoreCase))
                    runBytes = System.Text.Encoding.UTF8.GetBytes(AdaptCore(System.Text.Encoding.UTF8.GetString(runBytes),
                        forge || entry.Path.StartsWith("Story/", StringComparison.OrdinalIgnoreCase)));
                string runtime = Path.Combine(RunFolder, item.Path);
                if (!File.Exists(runtime) || !File.ReadAllBytes(runtime).SequenceEqual(runBytes)) Save(runtime, runBytes);
                foreach (string line in File.ReadLines(runtime))
                {
                    var match = Include.Match(line);
                    if (!match.Success) continue;
                    string dep = match.Groups[1].Value.Trim('"',' ',';').Replace('\\','/');
                    if (dep.StartsWith("Scripts/", StringComparison.OrdinalIgnoreCase)) dep = dep.Substring(8);
                    if (!entries.TryGetValue(dep, out var child)) throw new InvalidDataException("Missing dependency: " + dep);
                    queue.Enqueue(child);
                }
            }
            return Path.Combine(RunFolder, entry.Path);
        }
    }
}
