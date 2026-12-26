//! Lightweight disk HTTP cache for static AQW assets (`.swf`, `.png`, `.jpg`, `.mp3`, etc.).
//!
//! - Runs strictly AFTER local SWF overrides (`mods::resolve_swf_override`) so modded assets win.
//! - Disabled automatically if `no-http-cache` (or `no-http-cache.txt`) exists next to the exe.
//! - Stores validated entries under `%LOCALAPPDATA%\ruffle\swf-cache` with a 256 MB cap (prunes
//!   oldest entries down to 200 MB as soon as the tracked size exceeds the cap or on periodic
//!   64-write consistency checks) and conditional `ETag` / `If-Modified-Since` revalidation
//!   (`304 Not Modified`).
//! - Uses a single bounded background I/O worker thread for all writes, metadata refreshes, and
//!   pruning so asset bursts never spawn extra OS threads or block the Ruffle event loop.

use reqwest::header::{self, HeaderMap};
use std::fs;
use std::path::{Path, PathBuf};
use std::sync::OnceLock;
use std::sync::atomic::{AtomicUsize, Ordering};
use std::sync::mpsc::{self, SyncSender};
use std::time::{SystemTime, UNIX_EPOCH};
use url::Url;

const MAX_CACHE_BYTES: u64 = 256 * 1024 * 1024;
const PRUNE_TARGET_BYTES: u64 = 200 * 1024 * 1024;
const PRUNE_CHECK_INTERVAL_WRITES: u32 = 64;
const MAX_SINGLE_ENTRY_BYTES: usize = 32 * 1024 * 1024;
const MAX_QUEUED_WRITES: usize = 64;
// Bound payloads retained by the disk worker, including the write in progress.
const MAX_PENDING_BYTES: usize = 32 * 1024 * 1024;
static PENDING_BYTES: AtomicUsize = AtomicUsize::new(0);

struct PendingBody(bytes::Bytes);

impl PendingBody {
    fn reserve(bytes: &bytes::Bytes) -> Option<Self> {
        PENDING_BYTES
            .fetch_update(Ordering::Relaxed, Ordering::Relaxed, |used| {
                (bytes.len() <= MAX_PENDING_BYTES - used).then(|| used + bytes.len())
            })
            .ok()?;
        Some(Self(bytes.clone()))
    }
}

impl Drop for PendingBody {
    fn drop(&mut self) {
        // Also runs on a full/disconnected channel or an I/O error.
        PENDING_BYTES.fetch_sub(self.0.len(), Ordering::Relaxed);
    }
}
const DEFAULT_ASSET_TTL_SECS: u64 = 7 * 24 * 3600;
const CORE_SWF_TTL_SECS: u64 = 10 * 60;
const MIN_TTL_SECS: u64 = 3600;
const MAX_TTL_SECS: u64 = 14 * 24 * 3600;

#[derive(Debug, Clone)]
pub struct CachedMeta {
    pub url: String,
    pub etag: Option<String>,
    pub last_modified: Option<String>,
    pub expires_unix: u64,
}

pub enum CacheLookup {
    /// Entry is still fresh; serve immediately without touching the network.
    Fresh(Vec<u8>),
    /// Entry exists on disk but is stale; revalidate with `ETag` / `Last-Modified`.
    Stale { bytes: Vec<u8>, meta: CachedMeta },
    /// Not in cache.
    Miss,
}

enum CacheJob {
    Store {
        key: String,
        meta: CachedMeta,
        bytes: PendingBody,
    },
    RefreshMeta {
        key: String,
        meta: CachedMeta,
    },
}

fn cache_disabled() -> bool {
    static DISABLED: OnceLock<bool> = OnceLock::new();
    *DISABLED.get_or_init(|| {
        let Ok(exe) = std::env::current_exe() else {
            return false;
        };
        let Some(dir) = exe.parent() else {
            return false;
        };
        let has_flag = |d: &Path| {
            d.join("no-http-cache").exists() || d.join("no-http-cache.txt").exists()
        };
        if has_flag(dir) {
            return true;
        }
        if let Some(parent) = dir.parent()
            && dir
                .file_name()
                .is_some_and(|n| n.eq_ignore_ascii_case("runtime"))
            && has_flag(parent)
        {
            return true;
        }
        false
    })
}

fn cache_dir() -> Option<&'static Path> {
    if cache_disabled() {
        return None;
    }
    static DIR: OnceLock<Option<PathBuf>> = OnceLock::new();
    DIR.get_or_init(|| {
        let base = std::env::var_os("LOCALAPPDATA")
            .map(PathBuf::from)
            .map(|p| p.join("ruffle").join("swf-cache"))
            .unwrap_or_else(|| std::env::temp_dir().join("grimcodex-swf-cache"));
        if fs::create_dir_all(&base).is_err() {
            return None;
        }
        Some(base)
    })
    .as_deref()
}

fn writer_tx() -> Option<&'static SyncSender<CacheJob>> {
    let dir = cache_dir()?;
    static TX: OnceLock<Option<SyncSender<CacheJob>>> = OnceLock::new();
    TX.get_or_init(|| {
        let (tx, rx) = mpsc::sync_channel::<CacheJob>(MAX_QUEUED_WRITES);
        let worker_dir = dir.to_path_buf();
        let spawned = std::thread::Builder::new()
            .name("swf-cache-io".into())
            .spawn(move || {
                let mut tracked_bytes = scan_and_prune_if_oversized(&worker_dir);
                let mut writes_since_check: u32 = 0;

                while let Ok(job) = rx.recv() {
                    match job {
                        CacheJob::Store { key, meta, bytes } => {
                            let (bin_path, meta_path) = entry_paths(&worker_dir, &key);
                            let old_len = fs::metadata(&bin_path).map(|m| m.len()).unwrap_or(0);
                            let new_len = bytes.0.len() as u64;
                            let tmp_bin = worker_dir.join(format!("{key}.bin.tmp"));
                            let tmp_meta = worker_dir.join(format!("{key}.meta.tmp"));

                            if fs::write(&tmp_bin, &bytes.0).is_ok()
                                && fs::write(&tmp_meta, serialize_meta(&meta)).is_ok()
                            {
                                let _ = fs::rename(&tmp_bin, &bin_path);
                                let _ = fs::rename(&tmp_meta, &meta_path);
                                tracked_bytes = tracked_bytes
                                    .saturating_sub(old_len)
                                    .saturating_add(new_len);
                                writes_since_check = writes_since_check.saturating_add(1);
                            } else {
                                let _ = fs::remove_file(&tmp_bin);
                                let _ = fs::remove_file(&tmp_meta);
                            }

                            drop(bytes);
                            if tracked_bytes > MAX_CACHE_BYTES
                                || (writes_since_check >= PRUNE_CHECK_INTERVAL_WRITES
                                    && tracked_bytes > PRUNE_TARGET_BYTES)
                            {
                                tracked_bytes = scan_and_prune_if_oversized(&worker_dir);
                                writes_since_check = 0;
                            } else if writes_since_check >= PRUNE_CHECK_INTERVAL_WRITES {
                                writes_since_check = 0;
                            }
                        }
                        CacheJob::RefreshMeta { key, meta } => {
                            let (_, meta_path) = entry_paths(&worker_dir, &key);
                            let tmp_meta = worker_dir.join(format!("{key}.meta.tmp"));
                            if fs::write(&tmp_meta, serialize_meta(&meta)).is_ok() {
                                let _ = fs::rename(&tmp_meta, &meta_path);
                            } else {
                                let _ = fs::remove_file(&tmp_meta);
                            }
                        }
                    }
                }
            });

        if spawned.is_ok() { Some(tx) } else { None }
    })
    .as_ref()
}

pub fn is_cacheable_url(url: &Url) -> bool {
    if !matches!(url.scheme(), "http" | "https") {
        return false;
    }
    let path_lower = url.path().to_ascii_lowercase();
    if path_lower.contains("gameversion")
        || path_lower.contains("login")
        || path_lower.contains("cf-")
        || path_lower.contains("/api/")
    {
        return false;
    }
    path_lower.ends_with(".swf")
        || path_lower.ends_with(".png")
        || path_lower.ends_with(".jpg")
        || path_lower.ends_with(".jpeg")
        || path_lower.ends_with(".gif")
        || path_lower.ends_with(".mp3")
}

fn is_core_loader_swf(url: &Url) -> bool {
    let file = url
        .path()
        .rsplit('/')
        .next()
        .unwrap_or("")
        .to_ascii_lowercase();
    file.starts_with("game") || file.starts_with("loader")
}

fn now_unix() -> u64 {
    SystemTime::now()
        .duration_since(UNIX_EPOCH)
        .map(|d| d.as_secs())
        .unwrap_or(0)
}

/// 128-bit deterministic hex key from two independent 64-bit hashes (zero external deps).
fn url_key(url: &str) -> String {
    let mut h1: u64 = 0xcbf2_9ce4_8422_2325;
    let mut h2: u64 = 0x8422_2325_cbf2_9ce4;
    for &b in url.as_bytes() {
        h1 ^= u64::from(b);
        h1 = h1.wrapping_mul(0x0000_0100_0000_01b3);
        h2 = h2.wrapping_add(u64::from(b).wrapping_mul(0x9e37_79b9_7f4a_7c15));
        h2 = h2.rotate_left(27).wrapping_mul(0x94d0_49bb_1331_11eb);
    }
    format!("{h1:016x}{h2:016x}")
}

fn entry_paths(dir: &Path, key: &str) -> (PathBuf, PathBuf) {
    (dir.join(format!("{key}.bin")), dir.join(format!("{key}.meta")))
}

fn parse_meta(raw: &str) -> Option<CachedMeta> {
    let mut url = None;
    let mut etag = None;
    let mut last_modified = None;
    let mut expires_unix = 0u64;

    for line in raw.lines() {
        if let Some(v) = line.strip_prefix("url=") {
            url = Some(v.to_string());
        } else if let Some(v) = line.strip_prefix("etag=") {
            if !v.is_empty() {
                etag = Some(v.to_string());
            }
        } else if let Some(v) = line.strip_prefix("last_modified=") {
            if !v.is_empty() {
                last_modified = Some(v.to_string());
            }
        } else if let Some(v) = line.strip_prefix("expires=") {
            expires_unix = v.parse().unwrap_or(0);
        }
    }

    Some(CachedMeta {
        url: url?,
        etag,
        last_modified,
        expires_unix,
    })
}

fn serialize_meta(meta: &CachedMeta) -> String {
    format!(
        "url={}\netag={}\nlast_modified={}\nexpires={}\n",
        meta.url,
        meta.etag.as_deref().unwrap_or(""),
        meta.last_modified.as_deref().unwrap_or(""),
        meta.expires_unix
    )
}

pub fn lookup(url: &Url) -> CacheLookup {
    if !is_cacheable_url(url) {
        return CacheLookup::Miss;
    }
    let Some(dir) = cache_dir() else {
        return CacheLookup::Miss;
    };
    let url_str = url.as_str();
    let key = url_key(url_str);
    let (bin_path, meta_path) = entry_paths(dir, &key);

    let Ok(meta_raw) = fs::read_to_string(&meta_path) else {
        return CacheLookup::Miss;
    };
    let Some(meta) = parse_meta(&meta_raw) else {
        return CacheLookup::Miss;
    };
    if meta.url != url_str {
        return CacheLookup::Miss;
    }
    let Ok(bytes) = fs::read(&bin_path) else {
        return CacheLookup::Miss;
    };
    if bytes.is_empty() {
        return CacheLookup::Miss;
    }

    if now_unix() < meta.expires_unix {
        CacheLookup::Fresh(bytes)
    } else {
        CacheLookup::Stale { bytes, meta }
    }
}

fn compute_ttl(url: &Url, headers: &HeaderMap) -> Option<u64> {
    if let Some(cc) = headers
        .get(header::CACHE_CONTROL)
        .and_then(|v| v.to_str().ok())
    {
        let cc_lower = cc.to_ascii_lowercase();
        if cc_lower.contains("no-store") || cc_lower.contains("private") {
            return None;
        }
        if is_core_loader_swf(url) {
            return Some(CORE_SWF_TTL_SECS);
        }
        for part in cc_lower.split(',') {
            let part = part.trim();
            if let Some(secs_str) = part.strip_prefix("max-age=")
                && let Ok(secs) = secs_str.trim().parse::<u64>()
            {
                return Some(secs.clamp(MIN_TTL_SECS, MAX_TTL_SECS));
            }
        }
    }

    if is_core_loader_swf(url) {
        Some(CORE_SWF_TTL_SECS)
    } else {
        Some(DEFAULT_ASSET_TTL_SECS)
    }
}

pub fn refresh_meta_async(url: &Url, prev: &CachedMeta, headers: &HeaderMap) {
    let Some(tx) = writer_tx() else {
        return;
    };
    let Some(ttl) = compute_ttl(url, headers) else {
        return;
    };
    let mut updated = prev.clone();
    if let Some(etag) = headers.get(header::ETAG).and_then(|v| v.to_str().ok()) {
        updated.etag = Some(etag.to_string());
    }
    if let Some(lm) = headers
        .get(header::LAST_MODIFIED)
        .and_then(|v| v.to_str().ok())
    {
        updated.last_modified = Some(lm.to_string());
    }
    updated.expires_unix = now_unix().saturating_add(ttl);

    let key = url_key(url.as_str());
    let _ = tx.try_send(CacheJob::RefreshMeta { key, meta: updated });
}

pub fn store_async(url: &Url, headers: &HeaderMap, bytes: &bytes::Bytes) {
    if bytes.is_empty() || bytes.len() > MAX_SINGLE_ENTRY_BYTES || !is_cacheable_url(url) {
        return;
    }
    let Some(tx) = writer_tx() else {
        return;
    };
    let Some(ttl) = compute_ttl(url, headers) else {
        return;
    };

    let Some(bytes) = PendingBody::reserve(bytes) else {
        return;
    };
    let meta = CachedMeta {
        url: url.as_str().to_string(),
        etag: headers
            .get(header::ETAG)
            .and_then(|v| v.to_str().ok())
            .map(str::to_owned),
        last_modified: headers
            .get(header::LAST_MODIFIED)
            .and_then(|v| v.to_str().ok())
            .map(str::to_owned),
        expires_unix: now_unix().saturating_add(ttl),
    };

    let key = url_key(&meta.url);
    let _ = tx.try_send(CacheJob::Store { key, meta, bytes });
}

fn scan_and_prune_if_oversized(dir: &Path) -> u64 {
    let Ok(entries) = fs::read_dir(dir) else {
        return 0;
    };
    let mut files: Vec<(PathBuf, u64, SystemTime)> = Vec::new();
    let mut total: u64 = 0;

    for entry in entries.flatten() {
        let path = entry.path();
        if path.extension().and_then(|e| e.to_str()) != Some("bin") {
            continue;
        }
        if let Ok(md) = entry.metadata() {
            let len = md.len();
            let mtime = md.modified().unwrap_or(UNIX_EPOCH);
            total = total.saturating_add(len);
            files.push((path, len, mtime));
        }
    }

    if total <= MAX_CACHE_BYTES {
        return total;
    }

    // Oldest first.
    files.sort_unstable_by_key(|(_, _, mtime)| *mtime);

    for (bin_path, len, _) in files {
        if total <= PRUNE_TARGET_BYTES {
            break;
        }
        let _ = fs::remove_file(&bin_path);
        let meta_path = bin_path.with_extension("meta");
        let _ = fs::remove_file(&meta_path);
        total = total.saturating_sub(len);
    }

    total
}

#[cfg(test)]
mod tests {
    use super::*;
    use bytes::Bytes;

    #[test]
    fn pending_bodies_share_storage_and_release_the_budget_on_send_failure() {
        let data = Bytes::from(vec![7; 1024 * 1024]);
        let queued: Vec<_> = (0..MAX_PENDING_BYTES / data.len())
            .map(|_| PendingBody::reserve(&data).unwrap())
            .collect();
        assert_eq!(queued[0].0.as_ptr(), data.as_ptr());
        assert!(PendingBody::reserve(&data).is_none());
        drop(queued);
        let (tx, rx) = mpsc::sync_channel(0);
        assert!(tx.try_send(PendingBody::reserve(&data).unwrap()).is_err());
        drop(rx);
        assert!(tx.try_send(PendingBody::reserve(&data).unwrap()).is_err());
        assert_eq!(PENDING_BYTES.load(Ordering::Relaxed), 0);
    }
}
