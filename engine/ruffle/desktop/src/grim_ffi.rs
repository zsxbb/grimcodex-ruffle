//! In-process C FFI entrypoints for `grimcodex_engine.dll`.
//!
//! Allows the x64 WinForms host (`GrimCodex Ruffle.exe`) to run the Ruffle engine directly inside
//! the same process with zero Named Pipe IPC and zero child `.exe` process.

use crate::app::App;
use crate::cli::Opt;
use crate::custom_event::RuffleEvent;
use crate::grim_ipc::{
    CallReply, ExtCallCallback, GrimIpcBridge, GrimIpcCommand, ReadyCallback,
    external_value_to_json, json_to_external_value,
};
use crate::preferences::GlobalPreferences;
use clap::Parser;
use ruffle_render::quality::StageQuality;
use std::ffi::{CStr, CString, OsString, c_char};
use std::sync::{Arc, Mutex, OnceLock, mpsc};
use std::thread::JoinHandle;
use std::time::Duration;
use winit::event_loop::EventLoopProxy;

static LOG_GUARDS: OnceLock<Mutex<Vec<tracing_appender::non_blocking::WorkerGuard>>> =
    OnceLock::new();

pub struct GrimEngineHandle {
    proxy: EventLoopProxy<RuffleEvent>,
}

// A host handle is an opaque token. Never dereference a host-supplied address.
// Taking a lease and removing the entry at shutdown are serialized, but waits
// and event delivery never hold the registry lock.
type EngineEntry = (Arc<GrimEngineHandle>, JoinHandle<()>);
static ENGINES: std::sync::LazyLock<Mutex<std::collections::HashMap<usize, EngineEntry>>> =
    std::sync::LazyLock::new(|| Mutex::new(std::collections::HashMap::new()));

fn acquire(handle: *mut GrimEngineHandle) -> Option<Arc<GrimEngineHandle>> {
    let engines = ENGINES.lock().ok()?;
    engines.get(&handle.addr()).map(|(engine, _)| engine.clone())
}

unsafe fn cstr_to_str<'a>(ptr: *const c_char) -> Option<&'a str> {
    if ptr.is_null() {
        return None;
    }
    // SAFETY: Caller guarantees `ptr` points to a valid NUL-terminated UTF-8 string for the call.
    unsafe { CStr::from_ptr(ptr) }.to_str().ok()
}

fn parse_args_json(args_json: *const c_char) -> Vec<ruffle_core::external::Value> {
    let Some(raw) = (unsafe { cstr_to_str(args_json) }) else {
        return Vec::new();
    };
    if raw.is_empty() {
        return Vec::new();
    }
    match serde_json::from_str::<serde_json::Value>(raw) {
        Ok(serde_json::Value::Array(arr)) => arr.iter().map(json_to_external_value).collect(),
        _ => Vec::new(),
    }
}

pub(crate) fn init_codex_logging(preferences: &GlobalPreferences) {
    init_in_process_logging(preferences);
}

fn init_in_process_logging(preferences: &GlobalPreferences) {
    let guards = LOG_GUARDS.get_or_init(|| Mutex::new(Vec::new()));
    let logs_path = &preferences.cli.cache_directory.join("log");
    crate::grimcodex::set_log_folder(logs_path.clone());
    let log_path = preferences.log_filename_pattern().create_path(logs_path);
    if let Some(parent) = log_path.parent() {
        let _ = std::fs::create_dir_all(parent);
    }
    let _ = crate::migrate_logs(preferences, logs_path);

    let Ok(file) = std::fs::File::create(&log_path) else {
        return;
    };
    let (non_blocking_file, file_guard) = tracing_appender::non_blocking(file);

    let verbose_log = crate::grimcodex::exe_flag("verbose-log");
    let perf_log = crate::grimcodex::exe_flag("perf-log");
    let default_filter = if verbose_log {
        "warn,ruffle=info,grimcodex_engine=info,ruffle_aqw_perf=info,avm_trace=info"
    } else if perf_log {
        "warn,ruffle_desktop=info,grimcodex_engine=info,ruffle_aqw_perf=info,ruffle_core=warn,ruffle_core::avm2=off,ruffle_core::stub=off,avm_trace=off"
    } else {
        "warn,ruffle_desktop=info,grimcodex_engine=info,ruffle_aqw_perf=warn,ruffle_core=warn,ruffle_core::avm2=off,ruffle_core::stub=off,avm_trace=off"
    };
    let env_filter = tracing_subscriber::EnvFilter::builder()
        .parse_lossy(std::env::var("RUST_LOG").as_deref().unwrap_or(default_filter));

    use tracing_subscriber::layer::SubscriberExt;
    use tracing_subscriber::util::SubscriberInitExt;
    let subscriber = tracing_subscriber::registry()
        .with(env_filter)
        .with(
            tracing_subscriber::fmt::Layer::new()
                .with_writer(non_blocking_file)
                .with_ansi(false),
        );

    if subscriber.try_init().is_ok() {
        if let Ok(mut list) = guards.lock() {
            list.push(file_guard);
        }
        tracing::info!(
            "GrimCodex Ruffle {} (in-process engine, Ruffle {})",
            crate::grimcodex::VERSION,
            crate::RUFFLE_VERSION
        );
    }
}

/// Starts the Ruffle engine on a dedicated 4 MB-stack thread inside the host process and embeds
/// its borderless child window into `parent_hwnd`.
///
/// Returns an opaque handle to pass to the other `grim_engine_*` functions, or null on failure.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn grim_engine_start(
    parent_hwnd: u64,
    swf_path: *const c_char,
    base_url: *const c_char,
    spoof_url: *const c_char,
    width: u32,
    height: u32,
    on_ready: Option<ReadyCallback>,
    on_ext_call: Option<ExtCallCallback>,
    user_data: usize,
) -> *mut GrimEngineHandle {
    let result = std::panic::catch_unwind(std::panic::AssertUnwindSafe(|| {
        let Some(swf) = (unsafe { cstr_to_str(swf_path) }).map(str::to_owned) else {
            return std::ptr::null_mut();
        };
        let base = unsafe { cstr_to_str(base_url) }.map(str::to_owned);
        let spoof = unsafe { cstr_to_str(spoof_url) }.map(str::to_owned);

        let mut raw_args: Vec<OsString> = vec![
            OsString::from("grimcodex_engine"),
            OsString::from("--swf"),
            OsString::from(swf),
            OsString::from("--parent-hwnd"),
            OsString::from(parent_hwnd.to_string()),
            OsString::from("--width"),
            OsString::from(width.max(1).to_string()),
            OsString::from("--height"),
            OsString::from(height.max(1).to_string()),
        ];
        if let Some(b) = base
            && !b.is_empty()
        {
            raw_args.push(OsString::from("--base"));
            raw_args.push(OsString::from(b));
        }
        if let Some(s) = spoof
            && !s.is_empty()
        {
            raw_args.push(OsString::from("--spoof-url"));
            raw_args.push(OsString::from(s));
        }

        // Apply AQW global flags and native crash/panic logging to Logs\crash.log
        // before spawning the engine thread.
        ruffle_core::set_show_all_apis(true);
        crate::grimcodex::install_panic_hook();
        #[cfg(windows)]
        {
            crate::windows::install_crash_handler();
            crate::windows::aqw_tune_process();
        }

        let expanded_args = crate::grimcodex_args_from_vec(raw_args);
        let Ok(opt) = Opt::try_parse_from(expanded_args) else {
            return std::ptr::null_mut();
        };
        let Ok(preferences) = GlobalPreferences::load(opt) else {
            return std::ptr::null_mut();
        };

        init_in_process_logging(&preferences);

        let bridge = GrimIpcBridge::in_process(user_data, on_ready, on_ext_call);
        let (proxy_tx, proxy_rx) = mpsc::sync_channel::<Result<EventLoopProxy<RuffleEvent>, String>>(1);

        let thread_res = std::thread::Builder::new()
            .name("grimcodex-engine".to_string())
            .stack_size(4 * 1024 * 1024)
            .spawn(move || {
                match App::new_in_process(preferences, bridge) {
                    Ok((mut app, event_loop)) => {
                        let proxy = event_loop.create_proxy();
                        let _ = proxy_tx.send(Ok(proxy));
                        if let Err(err) = event_loop.run_app(&mut app) {
                            tracing::error!("In-process Ruffle event loop exited with error: {err}");
                        }
                    }
                    Err(err) => {
                        let msg = format!("{err:#}");
                        tracing::error!("Failed to initialize in-process Ruffle App: {msg}");
                        let _ = proxy_tx.send(Err(msg));
                    }
                }
            });

        let Ok(thread) = thread_res else {
            return std::ptr::null_mut();
        };

        match proxy_rx.recv_timeout(Duration::from_secs(10)) {
            Ok(Ok(proxy)) => {
                use std::sync::atomic::{AtomicUsize, Ordering};
                static NEXT: AtomicUsize = AtomicUsize::new(1);
                let id = NEXT.fetch_add(1, Ordering::Relaxed);
                let mut engines = ENGINES.lock().unwrap_or_else(|err| err.into_inner());
                engines.insert(id, (Arc::new(GrimEngineHandle { proxy }), thread));
                std::ptr::without_provenance_mut(id)
            }
            _ => std::ptr::null_mut(),
        }
    }));

    result.unwrap_or(std::ptr::null_mut())
}

/// Synchronously invokes a Flash ExternalInterface callback on the Ruffle engine thread and
/// returns a newly-allocated UTF-8 JSON string (free via `grim_engine_free_string`), or null on error/timeout.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn grim_engine_call(
    handle: *mut GrimEngineHandle,
    name: *const c_char,
    args_json: *const c_char,
    timeout_ms: u32,
) -> *mut c_char {
    let result = std::panic::catch_unwind(std::panic::AssertUnwindSafe(|| {
        if handle.is_null() {
            return std::ptr::null_mut();
        }
        let Some(handle) = acquire(handle) else {
            return std::ptr::null_mut();
        };
        let Some(name_str) = (unsafe { cstr_to_str(name) }) else {
            return std::ptr::null_mut();
        };
        let args = parse_args_json(args_json);
        let (tx, rx) = mpsc::channel();

        if handle
            .proxy
            .send_event(RuffleEvent::GrimIpc(GrimIpcCommand::Call {
                reply: Some(CallReply::Channel(tx)),
                name: name_str.to_owned(),
                args,
            }))
            .is_err()
        {
            return std::ptr::null_mut();
        }

        let wait = Duration::from_millis(u64::from(timeout_ms.max(100)));
        match rx.recv_timeout(wait) {
            Ok((ok, value)) => {
                let json = if ok {
                    external_value_to_json(&value)
                } else {
                    serde_json::Value::Null
                };
                let serialized = serde_json::to_string(&json).unwrap_or_else(|_| "null".into());
                CString::new(serialized)
                    .map(CString::into_raw)
                    .unwrap_or(std::ptr::null_mut())
            }
            Err(_) => std::ptr::null_mut(),
        }
    }));

    result.unwrap_or(std::ptr::null_mut())
}

/// Fire-and-forget Flash callback invocation (returns immediately without waiting for a result).
#[unsafe(no_mangle)]
pub unsafe extern "C" fn grim_engine_call_fire_and_forget(
    handle: *mut GrimEngineHandle,
    name: *const c_char,
    args_json: *const c_char,
) -> i32 {
    let result = std::panic::catch_unwind(std::panic::AssertUnwindSafe(|| {
        if handle.is_null() {
            return 0;
        }
        let Some(handle) = acquire(handle) else {
            return 0;
        };
        let Some(name_str) = (unsafe { cstr_to_str(name) }) else {
            return 0;
        };
        let args = parse_args_json(args_json);
        i32::from(
            handle
                .proxy
                .send_event(RuffleEvent::GrimIpc(GrimIpcCommand::Call {
                    reply: None,
                    name: name_str.to_owned(),
                    args,
                }))
                .is_ok(),
        )
    }));

    result.unwrap_or(0)
}

/// Requests an asynchronous swapchain + child HWND resize to match the host panel.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn grim_engine_resize(
    handle: *mut GrimEngineHandle,
    width: u32,
    height: u32,
) -> i32 {
    let result = std::panic::catch_unwind(std::panic::AssertUnwindSafe(|| {
        if handle.is_null() || width == 0 || height == 0 {
            return 0;
        }
        let Some(handle) = acquire(handle) else {
            return 0;
        };
        i32::from(
            handle
                .proxy
                .send_event(RuffleEvent::GrimIpc(GrimIpcCommand::Resize { width, height }))
                .is_ok(),
        )
    }));

    result.unwrap_or(0)
}

/// Sets Flash stage rendering quality (`low`, `medium`, `high`, `best`).
#[unsafe(no_mangle)]
pub unsafe extern "C" fn grim_engine_set_quality(
    handle: *mut GrimEngineHandle,
    quality: *const c_char,
) -> i32 {
    let result = std::panic::catch_unwind(std::panic::AssertUnwindSafe(|| {
        if handle.is_null() {
            return 0;
        }
        let Some(handle) = acquire(handle) else {
            return 0;
        };
        let Some(q) = (unsafe { cstr_to_str(quality) }) else {
            return 0;
        };
        let stage_q = match q.to_ascii_lowercase().as_str() {
            "low" => StageQuality::Low,
            "medium" => StageQuality::Medium,
            "high" => StageQuality::High,
            "best" => StageQuality::Best,
            _ => StageQuality::High,
        };
        i32::from(
            handle
                .proxy
                .send_event(RuffleEvent::GrimIpc(GrimIpcCommand::SetQuality {
                    quality: stage_q,
                }))
                .is_ok(),
        )
    }));

    result.unwrap_or(0)
}

/// Enables or disables Low Resource Mode (suspends Flash GPU rendering while keeping bots,
/// scripts, ActionScript timers, and network sockets active).
#[unsafe(no_mangle)]
pub unsafe extern "C" fn grim_engine_set_low_resource(
    handle: *mut GrimEngineHandle,
    enabled: u8,
) -> i32 {
    let result = std::panic::catch_unwind(std::panic::AssertUnwindSafe(|| {
        if handle.is_null() {
            return 0;
        }
        let Some(handle) = acquire(handle) else {
            return 0;
        };
        i32::from(
            handle
                .proxy
                .send_event(RuffleEvent::GrimIpc(GrimIpcCommand::SetLowResource {
                    enabled: enabled != 0,
                }))
                .is_ok(),
        )
    }));

    result.unwrap_or(0)
}

/// Notifies the embedded engine whether the host window is minimized or hidden to tray,
/// pausing rendering cleanly without relying on a zero-sized `WS_CHILD` resize.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn grim_engine_set_minimized(
    handle: *mut GrimEngineHandle,
    minimized: u8,
) -> i32 {
    let result = std::panic::catch_unwind(std::panic::AssertUnwindSafe(|| {
        if handle.is_null() {
            return 0;
        }
        let Some(handle) = acquire(handle) else {
            return 0;
        };
        i32::from(
            handle
                .proxy
                .send_event(RuffleEvent::GrimIpc(GrimIpcCommand::SetMinimized {
                    minimized: minimized != 0,
                }))
                .is_ok(),
        )
    }));

    result.unwrap_or(0)
}

/// Requests the engine to free unused SWF libraries (when `thorough != 0`), unused shape
/// tessellations, idle GPU textures, and compact Windows process heaps.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn grim_engine_free_memory(
    handle: *mut GrimEngineHandle,
    thorough: u8,
) -> i32 {
    let result = std::panic::catch_unwind(std::panic::AssertUnwindSafe(|| {
        if handle.is_null() {
            return 0;
        }
        let Some(handle) = acquire(handle) else {
            return 0;
        };
        i32::from(
            handle
                .proxy
                .send_event(RuffleEvent::GrimIpc(GrimIpcCommand::FreeMemory {
                    thorough: thorough != 0,
                }))
                .is_ok(),
        )
    }));

    result.unwrap_or(0)
}

/// Optional host callback invoked asynchronously when an eligible display-only `EditText` string
/// misses the in-memory override store (`ctx`: 0 = Ui, 1 = ChatLog, 2 = ProperNoun).
pub type TextMissCallback = unsafe extern "C" fn(user_data: usize, text: *const c_char, ctx: u8);

fn parse_text_patterns(val: &serde_json::Value) -> Vec<ruffle_core::aqw_i18n::TextPattern> {
    use ruffle_core::aqw_i18n::TextPattern;

    let Some(arr) = val.as_array() else {
        return Vec::new();
    };
    let mut out = Vec::with_capacity(arr.len());
    for item in arr {
        let Some(kind) = item.get("kind").and_then(|v| v.as_str()) else {
            continue;
        };
        let Some(out_tpl) = item.get("out").and_then(|v| v.as_str()) else {
            continue;
        };
        match kind {
            "prefix" => {
                let Some(m) = item.get("match").and_then(|v| v.as_str()) else {
                    continue;
                };
                let subs = item
                    .get("sub")
                    .and_then(|v| v.as_array())
                    .map(|pairs| {
                        pairs
                            .iter()
                            .filter_map(|p| {
                                let a = p.get(0)?.as_str()?;
                                let b = p.get(1)?.as_str()?;
                                Some((a.to_string(), b.to_string()))
                            })
                            .collect()
                    })
                    .unwrap_or_default();
                let value_map = item
                    .get("map")
                    .and_then(|v| v.as_object())
                    .map(|obj| {
                        obj.iter()
                            .filter_map(|(k, v)| {
                                Some((k.trim().to_ascii_lowercase(), v.as_str()?.to_string()))
                            })
                            .collect()
                    })
                    .unwrap_or_default();
                out.push(TextPattern::Prefix {
                    match_lower: m.to_ascii_lowercase(),
                    out_template: out_tpl.to_string(),
                    subs,
                    value_map,
                });
            }
            "suffix" => {
                let Some(m) = item.get("match").and_then(|v| v.as_str()) else {
                    continue;
                };
                let contains_lower = item
                    .get("contains")
                    .and_then(|v| v.as_str())
                    .map(|s| s.to_ascii_lowercase());
                let trim_capture = item
                    .get("trim")
                    .and_then(|v| v.as_bool())
                    .unwrap_or(false);
                out.push(TextPattern::Suffix {
                    match_lower: m.to_ascii_lowercase(),
                    out_template: out_tpl.to_string(),
                    contains_lower,
                    trim_capture,
                });
            }
            "wrap" => {
                let Some(p) = item.get("prefix").and_then(|v| v.as_str()) else {
                    continue;
                };
                let Some(s) = item.get("suffix").and_then(|v| v.as_str()) else {
                    continue;
                };
                out.push(TextPattern::Wrap {
                    prefix_lower: p.to_ascii_lowercase(),
                    suffix_lower: s.to_ascii_lowercase(),
                    out_template: out_tpl.to_string(),
                });
            }
            "split" => {
                let Some(p) = item.get("prefix").and_then(|v| v.as_str()) else {
                    continue;
                };
                let Some(sep) = item.get("sep").and_then(|v| v.as_str()) else {
                    continue;
                };
                out.push(TextPattern::Split {
                    prefix_lower: p.to_ascii_lowercase(),
                    sep_lower: sep.to_ascii_lowercase(),
                    out_template: out_tpl.to_string(),
                });
            }
            _ => {}
        }
    }
    out
}

/// Enables or disables the generic display-only SWF `EditText` override hook and triggers an
/// immediate stage relayout.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn grim_engine_text_override_set_enabled(
    handle: *mut GrimEngineHandle,
    enabled: u8,
) -> i32 {
    let result = std::panic::catch_unwind(std::panic::AssertUnwindSafe(|| {
        ruffle_core::aqw_i18n::set_enabled(enabled != 0);
        if handle.is_null() {
            return 1;
        }
        let Some(handle) = acquire(handle) else {
            return 0;
        };
        i32::from(
            handle
                .proxy
                .send_event(RuffleEvent::TranslationUpdated)
                .is_ok(),
        )
    }));

    result.unwrap_or(0)
}

/// Loads or merges display-only text override tables (`dict`, `cache`, `patterns`) from UTF-8 JSON
/// into the in-memory store and wakes the stage to relayout affected `EditText` nodes.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn grim_engine_text_override_load(
    handle: *mut GrimEngineHandle,
    payload_json: *const c_char,
    clear_existing: u8,
) -> i32 {
    let result = std::panic::catch_unwind(std::panic::AssertUnwindSafe(|| {
        let Some(raw) = (unsafe { cstr_to_str(payload_json) }) else {
            return 0;
        };
        let Ok(root) = serde_json::from_str::<serde_json::Value>(raw) else {
            return 0;
        };

        let dict = root.get("dict").and_then(|v| v.as_object()).map(|obj| {
            obj.iter()
                .filter_map(|(k, v)| Some((k.clone(), v.as_str()?.to_string())))
                .collect::<Vec<_>>()
        });
        let cache = root.get("cache").and_then(|v| v.as_object()).map(|obj| {
            obj.iter()
                .filter_map(|(k, v)| Some((k.clone(), v.as_str()?.to_string())))
                .collect::<Vec<_>>()
        });
        let patterns = root.get("patterns").map(parse_text_patterns);
        let ignore = root.get("ignore").and_then(|v| v.as_array()).map(|arr| {
            arr.iter()
                .filter_map(|v| v.as_str().map(str::to_string))
                .collect::<Vec<_>>()
        });
        let translate_chat = root.get("translate_chat").and_then(|v| v.as_bool());

        let needs_refresh = ruffle_core::aqw_i18n::load_overrides(
            dict,
            cache,
            patterns,
            ignore,
            translate_chat,
            clear_existing != 0,
        );

        if !needs_refresh || handle.is_null() {
            return 1;
        }
        let Some(handle) = acquire(handle) else {
            return 0;
        };
        i32::from(
            handle
                .proxy
                .send_event(RuffleEvent::TranslationUpdated)
                .is_ok(),
        )
    }));

    result.unwrap_or(0)
}

/// Clears all display-only text override tables, disables the hook, and reverts the stage to
/// original SWF text.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn grim_engine_text_override_clear(handle: *mut GrimEngineHandle) -> i32 {
    let result = std::panic::catch_unwind(std::panic::AssertUnwindSafe(|| {
        ruffle_core::aqw_i18n::clear_overrides();
        if handle.is_null() {
            return 1;
        }
        let Some(handle) = acquire(handle) else {
            return 0;
        };
        i32::from(
            handle
                .proxy
                .send_event(RuffleEvent::TranslationUpdated)
                .is_ok(),
        )
    }));

    result.unwrap_or(0)
}

/// Registers (or clears when `cb` is null) the non-blocking callback invoked when an eligible
/// `FieldContext::Ui` string misses the in-memory text override store.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn grim_engine_text_override_set_miss_callback(
    _handle: *mut GrimEngineHandle,
    cb: Option<TextMissCallback>,
    user_data: usize,
) -> i32 {
    let result = std::panic::catch_unwind(std::panic::AssertUnwindSafe(|| {
        match cb {
            Some(callback) => {
                ruffle_core::aqw_i18n::set_miss_handler(Some(Arc::new(move |text, ctx| {
                    if let Ok(cstr) = CString::new(text) {
                        // SAFETY: Host guarantees `callback` and `user_data` stay pinned until cleared
                        // or shutdown.
                        unsafe { callback(user_data, cstr.as_ptr(), ctx as u8) };
                    }
                })));
            }
            None => {
                ruffle_core::aqw_i18n::set_miss_handler(None);
            }
        }
        1
    }));

    result.unwrap_or(0)
}

/// Cleanly shuts down the engine thread and frees the handle.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn grim_engine_shutdown(handle: *mut GrimEngineHandle) {
    let _ = std::panic::catch_unwind(std::panic::AssertUnwindSafe(|| {
        if handle.is_null() {
            return;
        }
        let entry = ENGINES
            .lock()
            .unwrap_or_else(|err| err.into_inner())
            .remove(&handle.addr());
        let Some((engine, thread)) = entry else { return };
        let _ = engine
            .proxy
            .send_event(RuffleEvent::GrimIpc(GrimIpcCommand::Shutdown));
        let (done_tx, done_rx) = mpsc::channel();
        let _ = std::thread::spawn(move || {
            let _ = thread.join();
            let _ = done_tx.send(());
        });
        let _ = done_rx.recv_timeout(Duration::from_secs(3));
    }));
}

/// Allocates a NUL-terminated UTF-8 CString owned by Rust so C# callbacks can safely return strings.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn grim_engine_alloc_string(bytes: *const u8, len: usize) -> *mut c_char {
    let result = std::panic::catch_unwind(std::panic::AssertUnwindSafe(|| {
        if bytes.is_null() {
            return std::ptr::null_mut();
        }
        // SAFETY: Caller passes valid UTF-8 byte slice of length `len`.
        let slice = unsafe { std::slice::from_raw_parts(bytes, len) };
        let sanitized: Vec<u8> = slice.iter().copied().filter(|&b| b != 0).collect();
        CString::new(sanitized)
            .map(CString::into_raw)
            .unwrap_or(std::ptr::null_mut())
    }));

    result.unwrap_or(std::ptr::null_mut())
}

/// Frees a C string previously returned by `grim_engine_call` or `grim_engine_alloc_string`.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn grim_engine_free_string(ptr: *mut c_char) {
    let _ = std::panic::catch_unwind(std::panic::AssertUnwindSafe(|| {
        if !ptr.is_null() {
            // SAFETY: `ptr` was created via `CString::into_raw`.
            unsafe {
                let _ = CString::from_raw(ptr);
            }
        }
    }));
}

