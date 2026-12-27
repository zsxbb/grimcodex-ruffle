using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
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
                    using (var client = new HttpClient(new HttpClientHandler { SslProtocols = System.Security.Authentication.SslProtocols.Tls12 })
                    {
                        Timeout = TimeSpan.FromMinutes(30)
                    })
                    {
                        client.DefaultRequestHeaders.Add("User-Agent", "GrimCodex-Ruffle-Client");
                        using (var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, timeout.Token).ConfigureAwait(false))
                        {
                            response.EnsureSuccessStatusCode();
                            long? totalBytes = response.Content.Headers.ContentLength;
                            long totalRead = 0;
                            long lastReportMs = -150;
                            var sw = Stopwatch.StartNew();
                            using (var input = await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
                            using (var output = File.Create(zip))
                            {
                                byte[] data = new byte[131072];
                                int count;
                                while ((count = await input.ReadAsync(data, 0, data.Length, timeout.Token).ConfigureAwait(false)) > 0)
                                {
                                    if (output.Length + count > 256L * 1024 * 1024) throw new InvalidDataException("Skua package too large.");
                                    await output.WriteAsync(data, 0, count, timeout.Token).ConfigureAwait(false);
                                    totalRead += count;
                                    long nowMs = sw.ElapsedMilliseconds;
                                    if (nowMs - lastReportMs >= 150)
                                    {
                                        lastReportMs = nowMs;
                                        ReportDownloadProgress(totalRead, totalBytes, nowMs / 1000.0);
                                    }
                                }
                            }
                            ReportDownloadProgress(totalRead, totalBytes, sw.Elapsed.TotalSeconds);
                        }
                    }
                    Install(folder, zip);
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
