using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;

namespace Grimoire.Tools
{
    // The new EXE owns bootstrap so even an updater that only knows the EXE and engine can upgrade.
    internal static class SkuaRuntime
    {
        private sealed class Asset
        {
            public string Path { get; set; }
            public long Size { get; set; }
            public string Sha256 { get; set; }
        }

        private const int DownloadBufferSize = 131072; // 128 KB
        private const int ParallelChunkCount = 4;
        private const long MinParallelBytes = 2L * 1024 * 1024; // 2 MB
        private const long MaxPackageBytes = 256L * 1024 * 1024; // 256 MB
        private const long ProgressIntervalMs = 150;

        private static readonly object Gate = new object();
        private static Task pending;
        private static readonly string Root = AppDomain.CurrentDomain.BaseDirectory;
        private static readonly string Runtime = Path.Combine(Root, "runtime");
        private static readonly string Runner = Path.Combine(Runtime, "skua-runner");
        private static readonly Lazy<Asset[]> Files = new Lazy<Asset[]>(() =>
        {
            using (var reader = new StreamReader(typeof(SkuaRuntime).Assembly.GetManifestResourceStream("skua-files.json")))
                return JsonConvert.DeserializeObject<Asset[]>(reader.ReadToEnd());
        });

        internal static volatile string CurrentProgress;
        internal static event Action<string> ProgressChanged;

        private static void ReportProgress(string text)
        {
            CurrentProgress = text;
            try { ProgressChanged?.Invoke(text); } catch { }
        }

        internal static Task EnsureAsync()
        {
            lock (Gate)
            {
                if (pending == null || pending.IsCompleted)
                    pending = Task.Run(RestoreAsync);
                return pending;
            }
        }

        internal static async Task WarmupAsync()
        {
            try { await EnsureAsync().ConfigureAwait(false); }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex); } // Run retries and reports errors.
        }

        private static bool Matches(string path, Asset file)
        {
            var info = new FileInfo(path);
            if (!info.Exists || info.Length != file.Size) return false;
            using (var stream = info.OpenRead())
            using (var sha = SHA256.Create())
                return string.Equals(BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", ""),
                    file.Sha256, StringComparison.OrdinalIgnoreCase);
        }

        private static bool Ready() => Files.Value.All(f => Matches(Path.Combine(Root, f.Path), f));

        private static async Task RestoreAsync()
        {
            ReportProgress("Checking Skua runtime...");
            try
            {
                if (Ready()) return;
                Directory.CreateDirectory(Runtime);
                string folder = Path.Combine(Runtime, ".skua-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(folder);
                try
                {
                    string zip = Path.Combine(folder, "package.zip");
                    string url = "https://github.com/zsxbb/grimcodex-ruffle/releases/download/" +
                        Program.Version + "/Updater-Only-Skua.zip";
                    ReportProgress("Downloading Skua runtime...");
                    using (var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(30)))
                    using (var client = CreateDownloadHttpClient())
                    {
                        bool usedParallel = await DownloadPackageAsync(client, url, zip, timeout.Token, allowParallel: true).ConfigureAwait(false);
                        try
                        {
                            Install(folder, zip);
                        }
                        catch (InvalidDataException) when (usedParallel)
                        {
                            // Retry once with a clean single-stream cache-busted download if a ranged download produced invalid data.
                            TryDeleteFile(zip);
                            ReportProgress("Retrying Skua runtime download...");
                            string retryUrl = AppendCacheBuster(url);
                            await DownloadPackageAsync(client, retryUrl, zip, timeout.Token, allowParallel: false).ConfigureAwait(false);
                            Install(folder, zip);
                        }
                    }
                }
                finally
                {
                    try { Directory.Delete(folder, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
                }
            }
            finally
            {
                CurrentProgress = null;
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

            var client = new HttpClient
            {
                Timeout = TimeSpan.FromMinutes(30)
            };
            client.DefaultRequestHeaders.Add("User-Agent", "GrimCodex-Ruffle-Client");
            return client;
        }

        private static string AppendCacheBuster(string url)
        {
            if (string.IsNullOrWhiteSpace(url))
                return url;
            string sep = url.Contains("?") ? "&" : "?";
            return $"{url}{sep}t={DateTimeOffset.UtcNow.ToUnixTimeSeconds()}";
        }

        private static void TryDeleteFile(string path)
        {
            try
            {
                if (File.Exists(path)) File.Delete(path);
            }
            catch { }
        }

        private static async Task<bool> TryDownloadParallelRangeAsync(
            HttpClient client,
            string url,
            string destinationPath,
            CancellationToken cancellationToken)
        {
            Uri resolvedUri;
            long totalBytes;

            try
            {
                using (var headReq = new HttpRequestMessage(HttpMethod.Head, url))
                using (var headResp = await client.SendAsync(headReq, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false))
                {
                    if (!headResp.IsSuccessStatusCode)
                        return false;

                    long? contentLen = headResp.Content.Headers.ContentLength;
                    bool acceptsBytes = headResp.Headers.AcceptRanges != null &&
                        headResp.Headers.AcceptRanges.Any(r => string.Equals(r, "bytes", StringComparison.OrdinalIgnoreCase));

                    if (contentLen.HasValue && contentLen.Value > MaxPackageBytes)
                        throw new InvalidDataException("Skua package too large.");

                    if (!acceptsBytes || !contentLen.HasValue || contentLen.Value < MinParallelBytes)
                        return false;

                    totalBytes = contentLen.Value;
                    resolvedUri = headResp.RequestMessage?.RequestUri ?? new Uri(url);
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (InvalidDataException)
            {
                throw;
            }
            catch
            {
                return false;
            }

            try
            {
                using (var preAlloc = new FileStream(destinationPath, FileMode.Create, FileAccess.Write, FileShare.ReadWrite, 4096))
                {
                    preAlloc.SetLength(totalBytes);
                }

                long totalRead = 0;
                long lastReportMs = 0;
                var sw = Stopwatch.StartNew();

                long chunkSize = totalBytes / ParallelChunkCount;
                using (var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
                {
                    Task[] workers = new Task[ParallelChunkCount];
                    for (int i = 0; i < ParallelChunkCount; i++)
                    {
                        long start = i * chunkSize;
                        long end = (i == ParallelChunkCount - 1) ? (totalBytes - 1) : ((i + 1) * chunkSize - 1);
                        long expectedLen = end - start + 1;

                        workers[i] = Task.Run(async () =>
                        {
                            try
                            {
                                using (var req = new HttpRequestMessage(HttpMethod.Get, resolvedUri))
                                {
                                    req.Headers.Range = new RangeHeaderValue(start, end);
                                    using (var resp = await client.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, linkedCts.Token).ConfigureAwait(false))
                                    {
                                        if (resp.StatusCode != HttpStatusCode.PartialContent)
                                            throw new InvalidOperationException("Server did not return 206 Partial Content.");

                                        using (var netStream = await resp.Content.ReadAsStreamAsync().ConfigureAwait(false))
                                        using (var fs = new FileStream(destinationPath, FileMode.Open, FileAccess.Write, FileShare.ReadWrite, DownloadBufferSize, true))
                                        {
                                            fs.Seek(start, SeekOrigin.Begin);
                                            byte[] buffer = new byte[DownloadBufferSize];
                                            long chunkRead = 0;
                                            int bytesRead;

                                            while ((bytesRead = await netStream.ReadAsync(buffer, 0, buffer.Length, linkedCts.Token).ConfigureAwait(false)) > 0)
                                            {
                                                if (chunkRead + bytesRead > expectedLen)
                                                    throw new IOException("Range chunk exceeded expected length.");

                                                await fs.WriteAsync(buffer, 0, bytesRead, linkedCts.Token).ConfigureAwait(false);
                                                chunkRead += bytesRead;
                                                long currentTotal = Interlocked.Add(ref totalRead, bytesRead);

                                                long nowMs = sw.ElapsedMilliseconds;
                                                long prevMs = Interlocked.Read(ref lastReportMs);
                                                if (nowMs - prevMs >= ProgressIntervalMs &&
                                                    Interlocked.CompareExchange(ref lastReportMs, nowMs, prevMs) == prevMs)
                                                {
                                                    ReportDownloadProgress(currentTotal, totalBytes, sw.Elapsed.TotalSeconds);
                                                }
                                            }

                                            if (chunkRead != expectedLen)
                                                throw new IOException($"Incomplete range chunk ({chunkRead}/{expectedLen} bytes).");
                                        }
                                    }
                                }
                            }
                            catch
                            {
                                linkedCts.Cancel();
                                throw;
                            }
                        }, linkedCts.Token);
                    }

                    await Task.WhenAll(workers).ConfigureAwait(false);
                }

                if (Interlocked.Read(ref totalRead) != totalBytes)
                {
                    TryDeleteFile(destinationPath);
                    return false;
                }

                ReportDownloadProgress(totalBytes, totalBytes, sw.Elapsed.TotalSeconds);
                return true;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                TryDeleteFile(destinationPath);
                throw;
            }
            catch
            {
                TryDeleteFile(destinationPath);
                return false;
            }
        }

        private static async Task<bool> DownloadPackageAsync(
            HttpClient client,
            string url,
            string destinationPath,
            CancellationToken cancellationToken,
            bool allowParallel)
        {
            if (allowParallel &&
                await TryDownloadParallelRangeAsync(client, url, destinationPath, cancellationToken).ConfigureAwait(false))
                return true;

            using (var req = new HttpRequestMessage(HttpMethod.Get, url))
            {
                if (!allowParallel)
                {
                    req.Headers.CacheControl = new CacheControlHeaderValue
                    {
                        NoCache = true,
                        NoStore = true
                    };
                }

                using (var response = await client.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false))
                {
                    response.EnsureSuccessStatusCode();
                    long? totalBytes = response.Content.Headers.ContentLength;
                    if (totalBytes.HasValue && totalBytes.Value > MaxPackageBytes)
                        throw new InvalidDataException("Skua package too large.");

                    long totalRead = 0;
                    long lastReportMs = -ProgressIntervalMs;
                    var sw = Stopwatch.StartNew();
                    using (var input = await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
                    using (var output = new FileStream(destinationPath, FileMode.Create, FileAccess.Write, FileShare.None, DownloadBufferSize, true))
                    {
                        byte[] data = new byte[DownloadBufferSize];
                        int count;
                        while ((count = await input.ReadAsync(data, 0, data.Length, cancellationToken).ConfigureAwait(false)) > 0)
                        {
                            if (totalRead + count > MaxPackageBytes) throw new InvalidDataException("Skua package too large.");
                            await output.WriteAsync(data, 0, count, cancellationToken).ConfigureAwait(false);
                            totalRead += count;
                            long nowMs = sw.ElapsedMilliseconds;
                            if (nowMs - lastReportMs >= ProgressIntervalMs)
                            {
                                lastReportMs = nowMs;
                                ReportDownloadProgress(totalRead, totalBytes, sw.Elapsed.TotalSeconds);
                            }
                        }
                    }
                    ReportDownloadProgress(totalRead, totalBytes, sw.Elapsed.TotalSeconds);
                }
            }
            return false;
        }

        private static void ReportDownloadProgress(long totalRead, long? totalBytes, double elapsedSeconds)
        {
            double readMb = totalRead / (1024.0 * 1024.0);
            double bps = elapsedSeconds > 0.25 ? totalRead / elapsedSeconds : 0.0;
            string speed = bps >= 1024.0 * 1024.0
                ? string.Format(CultureInfo.InvariantCulture, " ({0:F1} MB/s)", bps / (1024.0 * 1024.0))
                : bps >= 1024.0
                    ? string.Format(CultureInfo.InvariantCulture, " ({0:F0} KB/s)", bps / 1024.0)
                    : string.Empty;

            if (totalBytes.HasValue && totalBytes.Value > 0)
            {
                int pct = (int)Math.Max(0, Math.Min(100, (double)totalRead / totalBytes.Value * 100.0));
                double totalMb = totalBytes.Value / (1024.0 * 1024.0);
                ReportProgress(string.Format(CultureInfo.InvariantCulture,
                    "Downloading Skua runtime: {0:F1} / {1:F1} MB ({2}%){3}", readMb, totalMb, pct, speed));
            }
            else
            {
                ReportProgress(string.Format(CultureInfo.InvariantCulture,
                    "Downloading Skua runtime: {0:F1} MB{1}", readMb, speed));
            }
        }

        private static void Install(string folder, string zip)
        {
            // Only extract paths from the embedded inventory. Never use a remote filename as a destination.
            int total = Files.Value.Length;
            int done = 0;
            long lastReportMs = -150;
            var sw = Stopwatch.StartNew();
            ReportProgress($"Installing Skua runtime: 0 / {total} files (0%)");
            using (var input = File.OpenRead(zip))
            using (var archive = new ZipArchive(input, ZipArchiveMode.Read))
            {
                if (archive.Entries.Count != total) throw new InvalidDataException("Incomplete Skua archive.");
                foreach (var file in Files.Value)
                {
                    var entry = archive.GetEntry(file.Path);
                    if (entry == null || entry.Length != file.Size) throw new InvalidDataException("Invalid Skua file: " + file.Path);
                    string path = Path.Combine(folder, file.Path);
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    using (var src = entry.Open())
                    using (var dst = File.Create(path))
                    {
                        var buf = new byte[32768];
                        int n;
                        while ((n = src.Read(buf, 0, buf.Length)) > 0)
                        {
                            if (dst.Length + n > file.Size) throw new InvalidDataException("Invalid Skua size.");
                            dst.Write(buf, 0, n);
                        }
                    }
                    if (!Matches(path, file)) throw new InvalidDataException("Skua SHA-256 mismatch: " + file.Path);
                    done++;
                    long nowMs = sw.ElapsedMilliseconds;
                    if (done == total || nowMs - lastReportMs >= 150)
                    {
                        lastReportMs = nowMs;
                        int pct = total > 0 ? (int)Math.Min(100, (double)done / total * 100.0) : 100;
                        ReportProgress($"Installing Skua runtime: {done} / {total} files ({pct}%)");
                    }
                }
            }
            ReportProgress("Finalizing Skua runtime...");
            using (var guard = new FileStream(Path.Combine(Runtime, ".skua.lock"), FileMode.OpenOrCreate,
                FileAccess.ReadWrite, FileShare.None, 4096, FileOptions.DeleteOnClose))
            {
                if (Ready()) return;
                const string index = "Skua/Bundled/scripts.json";
                var catalog = Path.Combine(Root, index);
                Directory.CreateDirectory(Path.GetDirectoryName(catalog));
                var backup = Path.Combine(Runtime, "skua-backup-" + Guid.NewGuid().ToString("N"));
                string staged = Path.Combine(folder, "runtime/skua-runner");
                if (Directory.Exists(Runner)) Directory.Move(Runner, backup);
                try
                {
                    Directory.Move(staged, Runner);
                    if (File.Exists(catalog)) File.Replace(Path.Combine(folder, index), catalog, null);
                    else File.Move(Path.Combine(folder, index), catalog);
                }
                catch
                {
                    if (Directory.Exists(Runner)) Directory.Move(Runner, staged);
                    if (Directory.Exists(backup)) Directory.Move(backup, Runner);
                    throw;
                }
                // Preserve any extra files from manual installs, discard only superseded runtime files.
                if (Directory.Exists(backup))
                {
                    try
                    {
                        foreach (var f in Files.Value.Where(x => x.Path.StartsWith("runtime/")))
                            File.Delete(Path.Combine(backup, Path.GetFileName(f.Path)));
                        Directory.Delete(backup);
                    }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
            }
        }
    }
}
