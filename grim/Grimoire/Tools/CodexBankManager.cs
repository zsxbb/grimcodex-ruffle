using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using Grimoire.UI;
using Newtonsoft.Json;

namespace Grimoire.Tools
{
    public enum ScriptStatus
    {
        Missing,
        UpdateAvailable,
        UpToDate,
        Failed
    }

    public class CodexScriptItem
    {
        [JsonProperty("name")]
        public string Name { get; set; }

        [JsonProperty("credit")]
        public string Credit { get; set; } = "-";

        [JsonProperty("description")]
        public string Description { get; set; } = "";

        [JsonProperty("download_url")]
        public string DownloadUrl { get; set; }

        [JsonProperty("sha256")]
        public string Sha256 { get; set; }

        [JsonIgnore]
        public ScriptStatus Status { get; set; } = ScriptStatus.Missing;

        [JsonIgnore]
        public string StatusDisplay
        {
            get
            {
                switch (Status)
                {
                    case ScriptStatus.UpToDate:
                        return "Up to Date";
                    case ScriptStatus.UpdateAvailable:
                        return "Update Available";
                    case ScriptStatus.Missing:
                        return "Not Downloaded";
                    case ScriptStatus.Failed:
                        return "Sync Failed";
                    default:
                        return "Unknown";
                }
            }
        }
    }

    public class CodexManifest
    {
        [JsonProperty("app_version")]
        public string AppVersion { get; set; } = "1.0.0";

        [JsonProperty("app_download_url")]
        public string AppDownloadUrl { get; set; } = "https://github.com/zsxbb/grimcodex-ruffle/releases/latest/download/Updater-Only-App.exe";

        [JsonProperty("app_release_url")]
        public string AppReleaseUrl { get; set; } = "https://github.com/zsxbb/grimcodex-ruffle/releases/latest";

        [JsonProperty("engine_download_url")]
        public string EngineDownloadUrl { get; set; } = "";

        [JsonProperty("engine_sha256")]
        public string EngineSha256 { get; set; } = "";

        [JsonProperty("engine_dll_download_url")]
        public string EngineDllDownloadUrl { get; set; } = "https://github.com/zsxbb/grimcodex-ruffle/releases/latest/download/Updater-Only-Engine.zip";

        [JsonProperty("engine_dll_sha256")]
        public string EngineDllSha256 { get; set; } = "";

        [JsonProperty("changelog")]
        public string Changelog { get; set; } = "";

        [JsonProperty("scripts")]
        public List<CodexScriptItem> Scripts { get; set; } = new List<CodexScriptItem>();
    }

    public class EmojiIndexEntry
    {
        [JsonProperty("name")]
        public string Name { get; set; }

        [JsonProperty("sha256")]
        public string Sha256 { get; set; }

        [JsonProperty("size")]
        public long Size { get; set; }
    }

    public class EmojiIndexManifest
    {
        [JsonProperty("files")]
        public List<EmojiIndexEntry> Files { get; set; } = new List<EmojiIndexEntry>();
    }

    public class SyncResult
    {
        public int Total { get; set; }
        public int Updated { get; set; }
        public int Skipped { get; set; }
        public int Failed { get; set; }
        public List<string> Errors { get; } = new List<string>();
    }

    public class CodexBankManager
    {
        public static CodexBankManager Instance { get; } = new CodexBankManager();

        public const string MANIFEST_URL = "https://raw.githubusercontent.com/zsxbb/grimcodex-ruffle/main/grim/CodexBank/manifest.json";
        public const string RAW_BASE_URL = "https://raw.githubusercontent.com/zsxbb/grimcodex-ruffle/main/grim/CodexBank/";
        public const string LOCATIONS_CSV_URL = "https://raw.githubusercontent.com/zsxbb/grimcodex-ruffle/main/data/locations_mapnames.csv";
        public const string EMOJI_INDEX_URL = "https://raw.githubusercontent.com/zsxbb/grimcodex-ruffle/main/data/emoji/index.json";
        public const string EMOJI_RAW_BASE_URL = "https://raw.githubusercontent.com/zsxbb/grimcodex-ruffle/main/data/emoji/";
        public const string CURRENT_APP_VERSION = "1.6.0";

        public string LocalBankDirectory => Path.Combine(Application.StartupPath, "Bots", "CodexBank");

        public string LocalEnginePath => Path.Combine(Application.StartupPath, "runtime", "grimcodex_engine.dll");

        public string LocalLocationsCsvPath => Path.Combine(Application.StartupPath, "data", "locations_mapnames.csv");

        private string LocalLocationsEtagPath => Path.Combine(Application.StartupPath, "data", "locations_mapnames.etag");

        public string LocalEmojiDirectory => Path.Combine(Application.StartupPath, "data", "emoji");

        private string LocalEmojiEtagPath => Path.Combine(Application.StartupPath, "data", "emoji", "index.etag");

        public bool NeedsEngineUpdate(CodexManifest manifest)
        {
            if (manifest == null || string.IsNullOrWhiteSpace(manifest.EngineDllDownloadUrl))
                return false;

            if (!File.Exists(LocalEnginePath))
                return true;

            if (!string.IsNullOrWhiteSpace(manifest.EngineDllSha256))
                return !VerifyHash(LocalEnginePath, manifest.EngineDllSha256.Trim());

            return false;
        }

        public CodexManifest CachedManifest { get; private set; }

        private CodexBankManager()
        {
            try
            {
                // Ensure TLS 1.2 is active for modern GitHub HTTPS connections
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            }
            catch { }
        }

        public void EnsureBankFolderExists()
        {
            try
            {
                if (!Directory.Exists(LocalBankDirectory))
                {
                    Directory.CreateDirectory(LocalBankDirectory);
                }
            }
            catch { }
        }

        public event Action<bool> UpdateAvailabilityChanged;
        public event Action<bool> ScriptUpdateAvailabilityChanged;

        public bool IsScriptUpdateAvailable(CodexManifest manifest)
        {
            if (manifest == null || manifest.Scripts == null || manifest.Scripts.Count == 0)
                return false;

            foreach (var script in manifest.Scripts)
            {
                if (script != null && (script.Status == ScriptStatus.Missing || script.Status == ScriptStatus.UpdateAvailable))
                    return true;
            }
            return false;
        }

        public void NotifyScriptUpdateAvailability()
        {
            try
            {
                ScriptUpdateAvailabilityChanged?.Invoke(IsScriptUpdateAvailable(CachedManifest));
            }
            catch { }
        }

        public async Task<CodexManifest> FetchManifestAsync()
        {
            var client = SharedClient;
            {
                string url = $"{MANIFEST_URL}?t={DateTimeOffset.UtcNow.ToUnixTimeSeconds()}";
                string json = await client.GetStringAsync(url);
                CodexManifest manifest = JsonConvert.DeserializeObject<CodexManifest>(json);

                if (manifest != null)
                {
                    CachedManifest = manifest;
                    RefreshLocalStatus(manifest);
                    try
                    {
                        UpdateAvailabilityChanged?.Invoke(IsAppUpdateAvailable(manifest));
                    }
                    catch { }
                    NotifyScriptUpdateAvailability();
                }

                return manifest;
            }
        }

        /// <summary>
        /// Incrementally syncs data/locations_mapnames.csv from GitHub using ETag conditional GET.
        /// Returns true if the local CSV was created or updated.
        /// </summary>
        public async Task<bool> SyncLocationsCsvAsync()
        {
            string targetPath = LocalLocationsCsvPath;
            string etagPath = LocalLocationsEtagPath;
            string tempPath = targetPath + ".tmp";

            try
            {
                var client = SharedClient;
                using (HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Get, LOCATIONS_CSV_URL))
                {
                    if (File.Exists(targetPath) && File.Exists(etagPath))
                    {
                        string savedEtag = File.ReadAllText(etagPath).Trim();
                        if (!string.IsNullOrEmpty(savedEtag))
                        {
                            request.Headers.TryAddWithoutValidation("If-None-Match", savedEtag);
                        }
                    }

                    using (HttpResponseMessage response = await client.SendAsync(request))
                    {
                        if (response.StatusCode == HttpStatusCode.NotModified)
                        {
                            return false;
                        }

                        if (!response.IsSuccessStatusCode)
                        {
                            return false;
                        }

                        byte[] data = await response.Content.ReadAsByteArrayAsync();
                        if (data == null || data.Length < 1024)
                        {
                            return false;
                        }

                        string text = Encoding.UTF8.GetString(data).TrimStart('\uFEFF');
                        if (!text.StartsWith("map_names", StringComparison.OrdinalIgnoreCase) ||
                            text.IndexOf("/join ", StringComparison.OrdinalIgnoreCase) < 0)
                        {
                            return false;
                        }

                        int lineCount = 0;
                        foreach (char ch in text)
                        {
                            if (ch == '\n') lineCount++;
                        }
                        if (lineCount < 100)
                        {
                            return false;
                        }

                        string dataDir = Path.GetDirectoryName(targetPath);
                        if (!string.IsNullOrEmpty(dataDir) && !Directory.Exists(dataDir))
                        {
                            Directory.CreateDirectory(dataDir);
                        }

                        string newHash = ComputeBytesSha256(data);
                        bool contentChanged = !File.Exists(targetPath) ||
                            !string.Equals(ComputeSha256(targetPath), newHash, StringComparison.OrdinalIgnoreCase);

                        if (contentChanged)
                        {
                            File.WriteAllBytes(tempPath, data);
                            if (File.Exists(targetPath))
                            {
                                File.Delete(targetPath);
                            }
                            File.Move(tempPath, targetPath);
                        }

                        string responseEtag = response.Headers.ETag != null ? response.Headers.ETag.ToString() : null;
                        if (!string.IsNullOrEmpty(responseEtag))
                        {
                            File.WriteAllText(etagPath, responseEtag);
                        }

                        return contentChanged;
                    }
                }
            }
            catch
            {
                try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { }
                return false;
            }
        }

        /// <summary>
        /// Incrementally syncs data/emoji/* from GitHub using ETag conditional GET on index.json.
        /// Downloads only missing or hash-mismatched GIF/PNG assets without deleting user-added emojis.
        /// Returns the number of emoji files newly downloaded or updated.
        /// </summary>
        public async Task<int> SyncEmojisAsync()
        {
            const long maxEmojiBytes = 8L * 1024 * 1024;
            string emojiDir = LocalEmojiDirectory;
            string etagPath = LocalEmojiEtagPath;

            try
            {
                bool hasLocalAssets = Directory.Exists(emojiDir) &&
                    (Directory.GetFiles(emojiDir, "*.gif").Length > 0 ||
                     Directory.GetFiles(emojiDir, "*.png").Length > 0);

                var client = SharedClient;
                using (HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Get, EMOJI_INDEX_URL))
                {
                    if (hasLocalAssets && File.Exists(etagPath))
                    {
                        string savedEtag = File.ReadAllText(etagPath).Trim();
                        if (!string.IsNullOrEmpty(savedEtag))
                        {
                            request.Headers.TryAddWithoutValidation("If-None-Match", savedEtag);
                        }
                    }

                    string indexJson;
                    string responseEtag;
                    using (HttpResponseMessage response = await client.SendAsync(request))
                    {
                        if (response.StatusCode == HttpStatusCode.NotModified)
                            return 0;

                        if (!response.IsSuccessStatusCode)
                            return 0;

                        indexJson = await response.Content.ReadAsStringAsync();
                        responseEtag = response.Headers.ETag != null ? response.Headers.ETag.ToString() : null;
                    }

                    EmojiIndexManifest manifest = JsonConvert.DeserializeObject<EmojiIndexManifest>(indexJson);
                    if (manifest?.Files == null || manifest.Files.Count == 0)
                        return 0;

                    if (!Directory.Exists(emojiDir))
                        Directory.CreateDirectory(emojiDir);

                    int updatedCount = 0;
                    bool allSucceeded = true;

                    foreach (EmojiIndexEntry entry in manifest.Files)
                    {
                        if (entry == null || string.IsNullOrWhiteSpace(entry.Name))
                            continue;

                        string fileName = entry.Name.Trim();
                        if (fileName.Contains("..") || fileName.Contains("/") || fileName.Contains("\\") ||
                            !string.Equals(Path.GetFileName(fileName), fileName, StringComparison.Ordinal))
                            continue;

                        string ext = Path.GetExtension(fileName).ToLowerInvariant();
                        if (ext != ".gif" && ext != ".png")
                            continue;

                        if (entry.Size > maxEmojiBytes)
                            continue;

                        string targetPath = Path.Combine(emojiDir, fileName);
                        string expectedHash = (entry.Sha256 ?? string.Empty).Trim();

                        if (File.Exists(targetPath))
                        {
                            if (!string.IsNullOrEmpty(expectedHash))
                            {
                                if (string.Equals(ComputeSha256(targetPath), expectedHash, StringComparison.OrdinalIgnoreCase))
                                    continue;
                            }
                            else if (entry.Size > 0 && new FileInfo(targetPath).Length == entry.Size)
                            {
                                continue;
                            }
                        }

                        string tempPath = targetPath + ".tmp";
                        try
                        {
                            string fileUrl = EMOJI_RAW_BASE_URL + Uri.EscapeDataString(fileName);
                            using (HttpResponseMessage fileResp = await client.GetAsync(fileUrl))
                            {
                                if (!fileResp.IsSuccessStatusCode)
                                {
                                    allSucceeded = false;
                                    continue;
                                }

                                byte[] bytes = await fileResp.Content.ReadAsByteArrayAsync();
                                if (bytes == null || bytes.Length < 12 || bytes.Length > maxEmojiBytes)
                                {
                                    allSucceeded = false;
                                    continue;
                                }

                                if (!HasValidEmojiHeader(bytes, ext))
                                {
                                    allSucceeded = false;
                                    continue;
                                }

                                if (!string.IsNullOrEmpty(expectedHash) &&
                                    !string.Equals(ComputeBytesSha256(bytes), expectedHash, StringComparison.OrdinalIgnoreCase))
                                {
                                    allSucceeded = false;
                                    continue;
                                }

                                File.WriteAllBytes(tempPath, bytes);
                                if (File.Exists(targetPath))
                                    File.Delete(targetPath);
                                File.Move(tempPath, targetPath);
                                updatedCount++;
                            }
                        }
                        catch
                        {
                            allSucceeded = false;
                            try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { }
                        }
                    }

                    if (allSucceeded && !string.IsNullOrEmpty(responseEtag))
                    {
                        File.WriteAllText(etagPath, responseEtag);
                    }

                    return updatedCount;
                }
            }
            catch
            {
                return 0;
            }
        }

        private static bool HasValidEmojiHeader(byte[] bytes, string ext)
        {
            if (ext == ".gif")
            {
                return bytes.Length >= 6 &&
                    bytes[0] == (byte)'G' && bytes[1] == (byte)'I' && bytes[2] == (byte)'F' &&
                    bytes[3] == (byte)'8' && (bytes[4] == (byte)'7' || bytes[4] == (byte)'9') &&
                    bytes[5] == (byte)'a';
            }
            if (ext == ".png")
            {
                return bytes.Length >= 8 &&
                    bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47 &&
                    bytes[4] == 0x0D && bytes[5] == 0x0A && bytes[6] == 0x1A && bytes[7] == 0x0A;
            }
            return false;
        }

        private string ComputeBytesSha256(byte[] bytes)
        {
            if (bytes == null) return string.Empty;
            try
            {
                using (SHA256 sha = SHA256.Create())
                {
                    byte[] hash = sha.ComputeHash(bytes);
                    StringBuilder sb = new StringBuilder(hash.Length * 2);
                    foreach (byte b in hash)
                    {
                        sb.Append(b.ToString("X2"));
                    }
                    return sb.ToString();
                }
            }
            catch
            {
                return string.Empty;
            }
        }

        public string GetScriptRelativePath(CodexScriptItem script)
        {
            if (script == null || string.IsNullOrEmpty(script.Name)) return "";
            string name = script.Name.Replace('\\', '/').Trim('/', ' ');
            if (name.Contains(".."))
            {
                name = Path.GetFileName(name);
            }
            return name.Replace('/', Path.DirectorySeparatorChar);
        }

        public string GetScriptLocalPath(CodexScriptItem script)
        {
            string rel = GetScriptRelativePath(script);
            return Path.Combine(LocalBankDirectory, rel);
        }

        public void RefreshLocalStatus(CodexManifest manifest)
        {
            if (manifest == null || manifest.Scripts == null) return;

            EnsureBankFolderExists();

            foreach (var script in manifest.Scripts)
            {
                string localPath = GetScriptLocalPath(script);

                if (!File.Exists(localPath))
                {
                    script.Status = ScriptStatus.Missing;
                }
                else
                {
                    if (string.IsNullOrEmpty(script.Sha256))
                    {
                        script.Status = ScriptStatus.UpToDate;
                    }
                    else
                    {
                        if (VerifyHash(localPath, script.Sha256))
                        {
                            script.Status = ScriptStatus.UpToDate;
                        }
                        else
                        {
                            script.Status = ScriptStatus.UpdateAvailable;
                        }
                    }
                }
            }
        }

        public bool IsAppUpdateAvailable(CodexManifest manifest)
        {
            if (manifest == null || string.IsNullOrEmpty(manifest.AppVersion)) return false;

            try
            {
                if (Version.TryParse(manifest.AppVersion, out Version remoteVer) &&
                    Version.TryParse(CURRENT_APP_VERSION, out Version localVer))
                {
                    return remoteVer > localVer;
                }
            }
            catch { }

            return !string.Equals(manifest.AppVersion.Trim(), CURRENT_APP_VERSION.Trim(), StringComparison.OrdinalIgnoreCase);
        }

        public void ShowUpdatePrompt(CodexManifest manifest, IWin32Window owner = null)
        {
            if (manifest == null || !IsAppUpdateAvailable(manifest))
                return;

            string changelogText = !string.IsNullOrEmpty(manifest.Changelog) ? $"\r\n\r\nChangelog:\r\n{manifest.Changelog}" : "";
            string body = $"A new version of GrimCodex Ruffle is available!\r\n\r\nCurrent Version: v{CURRENT_APP_VERSION}\r\nLatest Version: v{manifest.AppVersion}{changelogText}\r\n\r\nWould you like to download and install this update automatically?";
            DialogResult dr = owner != null
                ? MessageBox.Show(owner, body, "Update Available", MessageBoxButtons.YesNo, MessageBoxIcon.Information)
                : MessageBox.Show(body, "Update Available", MessageBoxButtons.YesNo, MessageBoxIcon.Information);

            if (dr == DialogResult.Yes)
            {
                using (AppUpdateDialog dlg = new AppUpdateDialog(manifest))
                {
                    if (owner != null)
                        dlg.ShowDialog(owner);
                    else
                        dlg.ShowDialog();
                }
            }
        }

        private int _checkingAppUpdate;

        public async Task CheckAppUpdatePromptAsync()
        {
            if (System.Threading.Interlocked.CompareExchange(ref _checkingAppUpdate, 1, 0) != 0)
                return;

            try
            {
                CodexManifest manifest = await FetchManifestAsync();
                if (manifest == null)
                {
                    MessageBox.Show("Failed to connect to GitHub to check for updates.", "Update Check", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                if (IsAppUpdateAvailable(manifest))
                {
                    ShowUpdatePrompt(manifest, Root.Instance);
                }
                else
                {
                    MessageBox.Show($"You are using the latest version of GrimCodex Ruffle (v{CURRENT_APP_VERSION}).", "No Updates", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Could not check for updates: {ex.Message}", "Update Check", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                System.Threading.Interlocked.Exchange(ref _checkingAppUpdate, 0);
            }
        }

        public static void ApplyUpdateAndRestart(string newExePath, string newEnginePath = null)
        {
            try
            {
                string currentExePath = Application.ExecutablePath;
                string currentExeDir = Application.StartupPath;
                string exeName = Path.GetFileName(currentExePath);
                string newExeName = Path.GetFileName(newExePath);

                string engineMoveBlock = "";
                if (!string.IsNullOrEmpty(newEnginePath) && File.Exists(newEnginePath))
                {
                    engineMoveBlock =
                        "if not exist \"runtime\" mkdir \"runtime\"\r\n" +
                        ":retry_engine\r\n" +
                        "set /a ecount+=1\r\n" +
                        "if %ecount% gtr 20 goto launch\r\n" +
                        "move /Y \"runtime\\grimcodex_engine.dll.new\" \"runtime\\grimcodex_engine.dll\" >nul 2>&1\r\n" +
                        "if exist \"runtime\\grimcodex_engine.dll.new\" (\r\n" +
                        "    ping 127.0.0.1 -n 2 > nul\r\n" +
                        "    goto retry_engine\r\n" +
                        ")\r\n" +
                        "del /F /Q \"runtime\\grimcodex-engine.exe\" >nul 2>&1\r\n" +
                        "del /F /Q \"runtime\\ruffle-engine.exe\" >nul 2>&1\r\n";
                }

                string batPath = Path.Combine(currentExeDir, "update_apply.bat");
                string batContent =
                    "@echo off\r\n" +
                    "set count=0\r\n" +
                    "set ecount=0\r\n" +
                    ":retry\r\n" +
                    "set /a count+=1\r\n" +
                    "ping 127.0.0.1 -n 2 > nul\r\n" +
                    $"move /Y \"{newExeName}\" \"{exeName}\" >nul 2>&1\r\n" +
                    $"if exist \"{newExeName}\" (\r\n" +
                    "    if %count% lss 20 goto retry\r\n" +
                    ")\r\n" +
                    engineMoveBlock +
                    ":launch\r\n" +
                    $"start \"\" \"{exeName}\"\r\n" +
                    "(goto) 2>nul & del \"%~f0\"\r\n";

                File.WriteAllText(batPath, batContent);

                // Shut down active headless workers / bots cleanly before exiting so no handles linger.
                try { Grimoire.UI.Maid.MaidCodexForm.ShutdownAllWorkers(); } catch { }
                try { Grimoire.UI.BotManager.Instance?.ActiveBotEngine?.Stop(); } catch { }

                ProcessStartInfo psi = new ProcessStartInfo
                {
                    FileName = "cmd.exe",
                    Arguments = $"/c \"{batPath}\"",
                    WorkingDirectory = currentExeDir,
                    CreateNoWindow = true,
                    UseShellExecute = false
                };

                Process.Start(psi);
                Environment.Exit(0);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Failed to restart updater: " + ex.Message, "Update Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        public async Task<SyncResult> SyncAllScriptsAsync(IProgress<(string message, int progress)> progressCallback = null)
        {
            SyncResult result = new SyncResult();

            if (CachedManifest == null)
            {
                await FetchManifestAsync();
            }

            if (CachedManifest == null || CachedManifest.Scripts == null || CachedManifest.Scripts.Count == 0)
            {
                result.Errors.Add("No scripts found in manifest or failed to load manifest.");
                return result;
            }

            EnsureBankFolderExists();

            result.Total = CachedManifest.Scripts.Count;
            int current = 0;

            foreach (var script in CachedManifest.Scripts)
            {
                current++;
                int pct = (int)((double)current / result.Total * 100);

                string safeName = Path.GetFileName(script.Name);
                progressCallback?.Report(($"Syncing {safeName}...", pct));

                bool success = await DownloadScriptAsync(script);
                if (success)
                {
                    result.Updated++;
                    script.Status = ScriptStatus.UpToDate;
                }
                else
                {
                    result.Failed++;
                    script.Status = ScriptStatus.Failed;
                    result.Errors.Add($"Failed to download or verify {safeName}");
                }
            }

            NotifyScriptUpdateAvailability();
            progressCallback?.Report(("Sync completed!", 100));
            return result;
        }

        public async Task<bool> DownloadScriptAsync(CodexScriptItem script)
        {
            if (script == null || string.IsNullOrEmpty(script.Name)) return false;

            EnsureBankFolderExists();

            string targetPath = GetScriptLocalPath(script);
            string tempPath = targetPath + ".tmp";

            string parentDir = Path.GetDirectoryName(targetPath);
            if (!string.IsNullOrEmpty(parentDir) && !Directory.Exists(parentDir))
            {
                Directory.CreateDirectory(parentDir);
            }

            string relUrlPath = GetScriptRelativePath(script).Replace('\\', '/');
            string downloadUrl = !string.IsNullOrEmpty(script.DownloadUrl)
                ? script.DownloadUrl
                : RAW_BASE_URL + Uri.EscapeUriString(relUrlPath);

            try
            {
                var client = SharedClient;
                {
                    byte[] data = await client.GetByteArrayAsync(downloadUrl);

                    // Write to temporary file first
                    File.WriteAllBytes(tempPath, data);

                    // Verify SHA-256 hash if provided
                    if (!string.IsNullOrEmpty(script.Sha256))
                    {
                        if (!VerifyHash(tempPath, script.Sha256))
                        {
                            try { File.Delete(tempPath); } catch { }
                            return false;
                        }
                    }

                    // Move to destination, overwriting safely
                    if (File.Exists(targetPath))
                    {
                        File.Delete(targetPath);
                    }
                    File.Move(tempPath, targetPath);

                    return true;
                }
            }
            catch
            {
                try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { }
                return false;
            }
        }

        public bool VerifyHash(string filePath, string expectedHash)
        {
            if (string.IsNullOrEmpty(expectedHash)) return true;
            if (!File.Exists(filePath)) return false;

            // 1. Direct byte SHA256 match
            string directHash = ComputeSha256(filePath);
            if (string.Equals(directHash, expectedHash, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            // Never run LF/CRLF text normalization on binary files (avoids 30MB+ allocations on DLL/EXE).
            string ext = Path.GetExtension(filePath).ToLowerInvariant();
            if (ext == ".dll" || ext == ".exe" || ext == ".zip" || ext == ".swf" ||
                ext == ".png" || ext == ".gif" || ext == ".jpg" || ext == ".jpeg" || ext == ".ico")
            {
                return false;
            }

            // 2. Resilient check for newline differences (LF vs CRLF) in text scripts/configs
            try
            {
                string text = File.ReadAllText(filePath);
                string lf = text.Replace("\r\n", "\n");
                if (string.Equals(ComputeStringSha256(lf), expectedHash, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }

                string crlf = lf.Replace("\n", "\r\n");
                if (string.Equals(ComputeStringSha256(crlf), expectedHash, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            catch { }

            return false;
        }

        public string ComputeStringSha256(string content)
        {
            if (content == null) return string.Empty;
            try
            {
                byte[] bytes = Encoding.UTF8.GetBytes(content);
                using (SHA256 sha = SHA256.Create())
                {
                    byte[] hash = sha.ComputeHash(bytes);
                    StringBuilder sb = new StringBuilder(hash.Length * 2);
                    foreach (byte b in hash)
                    {
                        sb.Append(b.ToString("X2"));
                    }
                    return sb.ToString();
                }
            }
            catch
            {
                return string.Empty;
            }
        }

        public string ComputeSha256(string filePath)
        {
            if (!File.Exists(filePath)) return string.Empty;

            try
            {
                using (FileStream stream = File.OpenRead(filePath))
                using (SHA256 sha = SHA256.Create())
                {
                    byte[] hash = sha.ComputeHash(stream);
                    StringBuilder sb = new StringBuilder(hash.Length * 2);
                    foreach (byte b in hash)
                    {
                        sb.Append(b.ToString("X2"));
                    }
                    return sb.ToString();
                }
            }
            catch
            {
                return string.Empty;
            }
        }

        private static readonly HttpClient SharedClient = CreateHttpClient();

        private static HttpClient CreateHttpClient()
        {
            HttpClient client = new HttpClient();
            client.Timeout = TimeSpan.FromSeconds(20);
            client.DefaultRequestHeaders.Add("User-Agent", "Grimlite-Codex-Client");
            client.DefaultRequestHeaders.CacheControl = new System.Net.Http.Headers.CacheControlHeaderValue
            {
                NoCache = true,
                NoStore = true,
                MustRevalidate = true
            };
            client.DefaultRequestHeaders.Pragma.Add(new System.Net.Http.Headers.NameValueHeaderValue("no-cache"));
            return client;
        }
    }
}










