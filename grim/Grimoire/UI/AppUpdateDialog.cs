using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using DarkUI.Forms;
using Grimoire.Tools;

namespace Grimoire.UI
{
    public partial class AppUpdateDialog : GrimDarkForm
    {
        private const string DefaultEngineDllZipUrl = "https://github.com/zsxbb/grimcodex-ruffle/releases/latest/download/Updater-Only-Engine.zip";
        private const int DownloadBufferSize = 131072; // 128 KB
        private const int ParallelChunkCount = 4;
        private const long MinParallelBytes = 2L * 1024 * 1024; // 2 MB
        private const long UiProgressIntervalMs = 100;

        private CodexManifest _manifest;
        private readonly bool _engineOnly;
        private CancellationTokenSource _cts;
        private bool _isUpdating = false;
        public bool EngineBootstrapSucceeded { get; private set; }

        public AppUpdateDialog(CodexManifest manifest) : this(manifest, false)
        {
        }

        private AppUpdateDialog(CodexManifest manifest, bool engineOnly)
        {
            InitializeComponent();
            _manifest = manifest;
            _engineOnly = engineOnly;
            this.TopMost = true;
        }

        /// <summary>
        /// Cleans up legacy out-of-process engine executables and, if <c>runtime\grimcodex_engine.dll</c>
        /// is missing (for example right after an in-place auto-update from &lt;= v1.1.1), downloads
        /// and installs it automatically before starting the game.
        /// </summary>
        public static bool EnsureEngineDllInstalled(IWin32Window owner)
        {
            string runtimeDir = Path.Combine(Application.StartupPath, "runtime");
            TryDeleteFileStatic(Path.Combine(runtimeDir, "grimcodex-engine.exe"));
            TryDeleteFileStatic(Path.Combine(runtimeDir, "ruffle-engine.exe"));

            string existing = Tools.FlashBridge.RuffleFlashBridge.ResolveRuffleEngineLibrary();
            if (!string.IsNullOrEmpty(existing) && File.Exists(existing))
                return true;

            using (var dlg = new AppUpdateDialog(null, engineOnly: true))
            {
                dlg.ShowDialog(owner);
                return dlg.EngineBootstrapSucceeded;
            }
        }

        private void AppUpdateDialog_Load(object sender, EventArgs e) =>
            _ = Grimoire.UI.UiTasks.Observe(AppUpdateDialog_LoadAsync(sender, e), nameof(AppUpdateDialog_Load));

        private async System.Threading.Tasks.Task AppUpdateDialog_LoadAsync(object sender, EventArgs e)
        {
            if (_engineOnly)
            {
                lblTitle.Text = "Upgrading Ruffle Engine (In-Process)...";
                lblStatus.Text = "Checking latest engine package...";
                _cts = new CancellationTokenSource();
                _isUpdating = true;
                await StartEngineBootstrapAsync(_cts.Token);
                return;
            }

            if (_manifest == null || string.IsNullOrEmpty(_manifest.AppDownloadUrl))
            {
                MessageBox.Show("No download URL found for this release.", "Update Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                Close();
                return;
            }

            lblTitle.Text = $"Downloading GrimCodex Ruffle v{_manifest.AppVersion}...";
            _cts = new CancellationTokenSource();
            _isUpdating = true;

            await StartDownloadAsync(_cts.Token);
        }

        private async Task StartEngineBootstrapAsync(CancellationToken cancellationToken)
        {
            string runtimeDir = Path.Combine(Application.StartupPath, "runtime");
            string engineZipTemp = Path.Combine(runtimeDir, "grimcodex-engine.zip.tmp");
            string engineTemp = Path.Combine(runtimeDir, "grimcodex_engine.dll.new");
            string finalEnginePath = Path.Combine(runtimeDir, "grimcodex_engine.dll");

            try
            {
                string downloadUrl = DefaultEngineDllZipUrl;
                string expectedSha = "";
                try
                {
                    CodexManifest manifest = await CodexBankManager.Instance.FetchManifestAsync();
                    if (manifest != null)
                    {
                        if (!string.IsNullOrWhiteSpace(manifest.EngineDllDownloadUrl))
                            downloadUrl = manifest.EngineDllDownloadUrl.Trim();
                        if (!string.IsNullOrWhiteSpace(manifest.EngineDllSha256))
                            expectedSha = manifest.EngineDllSha256.Trim();
                    }
                }
                catch { }

                Directory.CreateDirectory(runtimeDir);

                using (HttpClient client = CreateDownloadHttpClient())
                {
                    await DownloadExtractAndVerifyEngineAsync(
                        client,
                        downloadUrl,
                        expectedSha,
                        engineZipTemp,
                        engineTemp,
                        cancellationToken);
                }

                if (File.Exists(finalEnginePath))
                    File.Delete(finalEnginePath);
                File.Move(engineTemp, finalEnginePath);

                // Clean up obsolete out-of-process executables
                TryDeleteFile(Path.Combine(runtimeDir, "grimcodex-engine.exe"));
                TryDeleteFile(Path.Combine(runtimeDir, "ruffle-engine.exe"));

                progressBar.Value = 100;
                lblStatus.Text = "Engine ready! Starting GrimCodex Ruffle...";
                EngineBootstrapSucceeded = true;
                _isUpdating = false;
                await Task.Delay(400);
                Close();
            }
            catch (OperationCanceledException)
            {
                TryDeleteFile(engineZipTemp);
                TryDeleteFile(engineTemp);
                _isUpdating = false;
                Close();
            }
            catch (Exception ex)
            {
                TryDeleteFile(engineZipTemp);
                TryDeleteFile(engineTemp);
                _isUpdating = false;
                MessageBox.Show($"Failed to download Ruffle engine DLL:\n\n{ex.Message}", "Engine Update Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                Close();
            }
        }

        private static HttpClient CreateDownloadHttpClient()
        {
            try
            {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                if (ServicePointManager.DefaultConnectionLimit < 16)
                    ServicePointManager.DefaultConnectionLimit = 16;
                ServicePointManager.Expect100Continue = false;
            }
            catch { }

            HttpClient client = new HttpClient();
            client.Timeout = TimeSpan.FromMinutes(30);
            client.DefaultRequestHeaders.Add("User-Agent", "GrimCodex-Ruffle-Client");
            return client;
        }

        private void PostProgressUi(string label, long totalRead, long? totalBytes, double elapsedSeconds)
        {
            if (IsDisposed || !IsHandleCreated)
                return;

            double readMb = totalRead / (1024.0 * 1024.0);
            double bytesPerSec = elapsedSeconds > 0.15 ? totalRead / elapsedSeconds : 0.0;
            string speedText = bytesPerSec >= 1024.0 * 1024.0
                ? $" ({bytesPerSec / (1024.0 * 1024.0):F1} MB/s)"
                : bytesPerSec >= 1024.0
                    ? $" ({bytesPerSec / 1024.0:F0} KB/s)"
                    : string.Empty;

            int progressPct = 0;
            string statusText;
            if (totalBytes.HasValue && totalBytes.Value > 0)
            {
                progressPct = (int)Math.Max(0, Math.Min(100, (double)totalRead / totalBytes.Value * 100.0));
                double totalMb = totalBytes.Value / (1024.0 * 1024.0);
                statusText = $"{label}: {readMb:F1} MB / {totalMb:F1} MB ({progressPct}%){speedText}";
            }
            else
            {
                statusText = $"{label}: {readMb:F1} MB{speedText}";
            }

            try
            {
                BeginInvoke(new Action(() =>
                {
                    if (IsDisposed) return;
                    if (totalBytes.HasValue && totalBytes.Value > 0)
                        progressBar.Value = progressPct;
                    lblStatus.Text = statusText;
                }));
            }
            catch { }
        }

        private async Task<bool> TryDownloadParallelRangeAsync(
            HttpClient client,
            string url,
            string destinationPath,
            string label,
            CancellationToken cancellationToken)
        {
            Uri resolvedUri;
            long totalBytes;

            try
            {
                using (HttpRequestMessage headReq = new HttpRequestMessage(HttpMethod.Head, url))
                using (HttpResponseMessage headResp = await client.SendAsync(headReq, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false))
                {
                    if (!headResp.IsSuccessStatusCode)
                        return false;

                    long? contentLen = headResp.Content.Headers.ContentLength;
                    bool acceptsBytes = headResp.Headers.AcceptRanges != null &&
                        headResp.Headers.AcceptRanges.Any(r => string.Equals(r, "bytes", StringComparison.OrdinalIgnoreCase));

                    if (!acceptsBytes || !contentLen.HasValue || contentLen.Value < MinParallelBytes)
                        return false;

                    totalBytes = contentLen.Value;
                    resolvedUri = headResp.RequestMessage?.RequestUri ?? new Uri(url);
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch
            {
                return false;
            }

            try
            {
                // Pre-allocate destination file so parallel workers can write disjoint byte ranges safely.
                using (FileStream preAlloc = new FileStream(destinationPath, FileMode.Create, FileAccess.Write, FileShare.ReadWrite, 4096))
                {
                    preAlloc.SetLength(totalBytes);
                }

                long totalRead = 0;
                long lastUiMs = 0;
                Stopwatch sw = Stopwatch.StartNew();

                long chunkSize = totalBytes / ParallelChunkCount;
                using (CancellationTokenSource linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
                {
                    Task[] workers = new Task[ParallelChunkCount];
                    for (int i = 0; i < ParallelChunkCount; i++)
                    {
                        long start = i * chunkSize;
                        long end = (i == ParallelChunkCount - 1) ? (totalBytes - 1) : ((i + 1) * chunkSize - 1);
                        long expectedLen = end - start + 1;

                        workers[i] = Task.Run(async () =>
                        {
                            using (HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Get, resolvedUri))
                            {
                                req.Headers.Range = new RangeHeaderValue(start, end);
                                using (HttpResponseMessage resp = await client.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, linkedCts.Token).ConfigureAwait(false))
                                {
                                    if (resp.StatusCode != HttpStatusCode.PartialContent)
                                        throw new InvalidOperationException("Server did not return 206 Partial Content.");

                                    using (Stream netStream = await resp.Content.ReadAsStreamAsync().ConfigureAwait(false))
                                    using (FileStream fs = new FileStream(destinationPath, FileMode.Open, FileAccess.Write, FileShare.ReadWrite, DownloadBufferSize, true))
                                    {
                                        fs.Seek(start, SeekOrigin.Begin);
                                        byte[] buffer = new byte[DownloadBufferSize];
                                        long chunkRead = 0;
                                        int bytesRead;

                                        while ((bytesRead = await netStream.ReadAsync(buffer, 0, buffer.Length, linkedCts.Token).ConfigureAwait(false)) > 0)
                                        {
                                            await fs.WriteAsync(buffer, 0, bytesRead, linkedCts.Token).ConfigureAwait(false);
                                            chunkRead += bytesRead;
                                            long currentTotal = Interlocked.Add(ref totalRead, bytesRead);

                                            long nowMs = sw.ElapsedMilliseconds;
                                            long prevMs = Interlocked.Read(ref lastUiMs);
                                            if (nowMs - prevMs >= UiProgressIntervalMs &&
                                                Interlocked.CompareExchange(ref lastUiMs, nowMs, prevMs) == prevMs)
                                            {
                                                PostProgressUi(label, currentTotal, totalBytes, sw.Elapsed.TotalSeconds);
                                            }
                                        }

                                        if (chunkRead != expectedLen)
                                            throw new IOException($"Incomplete range chunk ({chunkRead}/{expectedLen} bytes).");
                                    }
                                }
                            }
                        }, linkedCts.Token);
                    }

                    try
                    {
                        await Task.WhenAll(workers).ConfigureAwait(false);
                    }
                    catch
                    {
                        linkedCts.Cancel();
                        throw;
                    }
                }

                if (Interlocked.Read(ref totalRead) != totalBytes)
                {
                    TryDeleteFileStatic(destinationPath);
                    return false;
                }

                PostProgressUi(label, totalBytes, totalBytes, sw.Elapsed.TotalSeconds);
                return true;
            }
            catch (OperationCanceledException)
            {
                TryDeleteFileStatic(destinationPath);
                throw;
            }
            catch
            {
                TryDeleteFileStatic(destinationPath);
                return false;
            }
        }

        private async Task DownloadFileWithProgressAsync(
            HttpClient client,
            string url,
            string destinationPath,
            string label,
            CancellationToken cancellationToken,
            bool allowParallel = true)
        {
            if (allowParallel &&
                await TryDownloadParallelRangeAsync(client, url, destinationPath, label, cancellationToken).ConfigureAwait(false))
                return;

            using (HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Get, url))
            {
                req.Headers.CacheControl = new CacheControlHeaderValue
                {
                    NoCache = true,
                    NoStore = true
                };
                using (HttpResponseMessage response = await client.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false))
                {
                    response.EnsureSuccessStatusCode();

                    long? totalBytes = response.Content.Headers.ContentLength;
                    Stopwatch sw = Stopwatch.StartNew();
                    long lastUiMs = 0;

                    using (Stream contentStream = await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
                    using (FileStream fileStream = new FileStream(destinationPath, FileMode.Create, FileAccess.Write, FileShare.None, DownloadBufferSize, true))
                    {
                        byte[] buffer = new byte[DownloadBufferSize];
                        long totalRead = 0;
                        int bytesRead;

                        while ((bytesRead = await contentStream.ReadAsync(buffer, 0, buffer.Length, cancellationToken).ConfigureAwait(false)) > 0)
                        {
                            await fileStream.WriteAsync(buffer, 0, bytesRead, cancellationToken).ConfigureAwait(false);
                            totalRead += bytesRead;

                            long nowMs = sw.ElapsedMilliseconds;
                            if (nowMs - lastUiMs >= UiProgressIntervalMs)
                            {
                                lastUiMs = nowMs;
                                PostProgressUi(label, totalRead, totalBytes, sw.Elapsed.TotalSeconds);
                            }
                        }

                        PostProgressUi(label, totalRead, totalBytes, sw.Elapsed.TotalSeconds);
                    }
                }
            }
        }

        private async Task ExtractEngineDllAsync(string zipPath, string dllDestPath, CancellationToken cancellationToken)
        {
            lblStatus.Text = "Extracting Ruffle engine...";
            await Task.Run(() =>
            {
                using (FileStream zipStream = new FileStream(zipPath, FileMode.Open, FileAccess.Read, FileShare.Read, DownloadBufferSize))
                using (ZipArchive archive = new ZipArchive(zipStream, ZipArchiveMode.Read))
                {
                    ZipArchiveEntry entry = archive.Entries.FirstOrDefault(e =>
                        e.Name.Equals("grimcodex_engine.dll", StringComparison.OrdinalIgnoreCase));
                    if (entry == null)
                        throw new InvalidDataException("grimcodex_engine.dll not found inside engine archive.");

                    using (Stream entryStream = entry.Open())
                    using (FileStream outStream = new FileStream(dllDestPath, FileMode.Create, FileAccess.Write, FileShare.None, DownloadBufferSize))
                    {
                        entryStream.CopyTo(outStream, DownloadBufferSize);
                    }
                }
            }, cancellationToken);
        }

        private static string AppendCacheBuster(string url)
        {
            if (string.IsNullOrWhiteSpace(url))
                return url;
            string sep = url.Contains("?") ? "&" : "?";
            return $"{url}{sep}t={DateTimeOffset.UtcNow.ToUnixTimeSeconds()}";
        }

        private static string ShortHash(string hash)
        {
            if (string.IsNullOrEmpty(hash)) return "none";
            return hash.Length <= 8 ? hash : hash.Substring(0, 8);
        }

        private async Task DownloadExtractAndVerifyEngineAsync(
            HttpClient client,
            string downloadUrl,
            string expectedSha,
            string engineZipTemp,
            string targetEnginePath,
            CancellationToken cancellationToken,
            string downloadLabel = "Downloading engine",
            string retryLabel = "Retrying engine")
        {
            progressBar.Value = 0;
            await DownloadFileWithProgressAsync(client, downloadUrl, engineZipTemp, downloadLabel, cancellationToken, allowParallel: true);
            await ExtractEngineDllAsync(engineZipTemp, targetEnginePath, cancellationToken);
            TryDeleteFile(engineZipTemp);

            if (string.IsNullOrWhiteSpace(expectedSha))
                return;

            string actualSha = CodexBankManager.Instance.ComputeSha256(targetEnginePath);
            if (string.Equals(actualSha, expectedSha, StringComparison.OrdinalIgnoreCase))
                return;

            // 1. Re-fetch manifest once in case the cached hash was stale during a fresh release rollout.
            lblStatus.Text = "Re-checking engine hash...";
            try
            {
                CodexManifest fresh = await CodexBankManager.Instance.FetchManifestAsync();
                if (fresh != null)
                {
                    if (!string.IsNullOrWhiteSpace(fresh.EngineDllDownloadUrl))
                        downloadUrl = fresh.EngineDllDownloadUrl.Trim();
                    if (!string.IsNullOrWhiteSpace(fresh.EngineDllSha256))
                    {
                        expectedSha = fresh.EngineDllSha256.Trim();
                        if (string.Equals(actualSha, expectedSha, StringComparison.OrdinalIgnoreCase))
                            return;
                    }
                }
            }
            catch { }

            // 2. Retry once using a clean single-stream download (no parallel range chunks, cache-busted).
            progressBar.Value = 0;
            TryDeleteFile(targetEnginePath);
            string retryUrl = AppendCacheBuster(downloadUrl);
            await DownloadFileWithProgressAsync(client, retryUrl, engineZipTemp, retryLabel, cancellationToken, allowParallel: false);
            await ExtractEngineDllAsync(engineZipTemp, targetEnginePath, cancellationToken);
            TryDeleteFile(engineZipTemp);

            actualSha = CodexBankManager.Instance.ComputeSha256(targetEnginePath);
            if (!string.Equals(actualSha, expectedSha, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException(
                    $"Engine SHA-256 verification failed (expected {ShortHash(expectedSha)}, got {ShortHash(actualSha)}).");
            }
        }

        private async Task StartDownloadAsync(CancellationToken cancellationToken)
        {
            string targetExePath = Path.Combine(Application.StartupPath, Path.GetFileName(Application.ExecutablePath) + ".new");
            string runtimeDir = Path.Combine(Application.StartupPath, "runtime");
            string engineZipTemp = Path.Combine(runtimeDir, "grimcodex-engine.zip.tmp");
            string targetEnginePath = Path.Combine(runtimeDir, "grimcodex_engine.dll.new");
            bool updatedEngine = false;

            try
            {
                using (HttpClient client = CreateDownloadHttpClient())
                {
                    bool needsEngine = CodexBankManager.Instance.NeedsEngineUpdate(_manifest);

                    // 1. Download main GrimCodex Ruffle executable
                    await DownloadFileWithProgressAsync(
                        client,
                        _manifest.AppDownloadUrl,
                        targetExePath,
                        needsEngine ? "Downloading app (1/2)" : "Downloading app (1/1)",
                        cancellationToken);

                    // 2. Download & extract updated Ruffle engine DLL only when missing or SHA-256 changed
                    if (needsEngine)
                    {
                        Directory.CreateDirectory(runtimeDir);
                        await DownloadExtractAndVerifyEngineAsync(
                            client,
                            _manifest.EngineDllDownloadUrl,
                            (_manifest.EngineDllSha256 ?? string.Empty).Trim(),
                            engineZipTemp,
                            targetEnginePath,
                            cancellationToken,
                            downloadLabel: "Downloading engine (2/2)",
                            retryLabel: "Retrying engine (2/2)");

                        updatedEngine = true;
                    }
                }

                // Download completed successfully
                progressBar.Value = 100;
                lblStatus.Text = "Download completed! Restarting application...";
                btnCancel.Enabled = false;

                await Task.Delay(1500);

                // Apply update and restart
                CodexBankManager.ApplyUpdateAndRestart(targetExePath, updatedEngine ? targetEnginePath : null);
            }
            catch (OperationCanceledException)
            {
                lblStatus.Text = "Update cancelled.";
                TryDeleteFile(targetExePath);
                TryDeleteFile(engineZipTemp);
                TryDeleteFile(targetEnginePath);
                Close();
            }
            catch (Exception ex)
            {
                TryDeleteFile(targetExePath);
                TryDeleteFile(engineZipTemp);
                TryDeleteFile(targetEnginePath);
                _isUpdating = false;
                MessageBox.Show($"Update failed: {ex.Message}", "Update Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                Close();
            }
        }

        private void btnCancel_Click(object sender, EventArgs e)
        {
            if (_isUpdating && _cts != null && !_cts.IsCancellationRequested)
            {
                _cts.Cancel();
            }
            else
            {
                Close();
            }
        }

        private void AppUpdateDialog_FormClosing(object sender, FormClosingEventArgs e)
        {
            if (_isUpdating && _cts != null && !_cts.IsCancellationRequested)
            {
                _cts.Cancel();
            }
        }

        private void TryDeleteFile(string path)
        {
            TryDeleteFileStatic(path);
        }

        private static void TryDeleteFileStatic(string path)
        {
            try
            {
                if (File.Exists(path)) File.Delete(path);
            }
            catch { }
        }
    }
}
