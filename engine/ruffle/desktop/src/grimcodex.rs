//! AQW build (GrimCodex): things the release player does on its own, without a launcher:
//! the window title, remembering that the Vulkan driver crashed on this PC (so the next start
//! uses DirectX 12), the "running on the built-in graphics" tip and the new-version notice.

use std::path::{Path, PathBuf};
use std::sync::atomic::{AtomicBool, AtomicU32, Ordering};
use std::sync::{Arc, Mutex, OnceLock};
use std::time::{Duration, Instant};
use winit::window::Window;

pub const VERSION: &str = "1.6.0";

// --- Window title -------------------------------------------------------------------------

static TITLE_NOTES: Mutex<Vec<String>> = Mutex::new(Vec::new());

pub fn window_title() -> String {
    let notes = TITLE_NOTES.lock().unwrap_or_else(|e| e.into_inner());
    if notes.is_empty() {
        "GrimCodex Ruffle".to_string()
    } else {
        format!("GrimCodex Ruffle – {}", notes.join(" · "))
    }
}

pub fn add_title_note(note: impl Into<String>) {
    TITLE_NOTES
        .lock()
        .unwrap_or_else(|e| e.into_inner())
        .push(note.into());
}

/// GrimCodex's own files (markers) live next to Ruffle's settings: %LOCALAPPDATA%\ruffle.
/// Always the default directory, as `grimcodex_args` needs it before the options are parsed.
fn config_dir() -> Option<PathBuf> {
    dirs::config_local_dir().map(|dir| dir.join("ruffle"))
}

/// A file named `name` next to GrimCodex's program exists (`verbose-log`, `no-update-check`).
pub fn exe_flag(name: &str) -> bool {
    // Also `name.txt`: Windows hides extensions, so a "new text document" renamed to `name`
    // is really `name.txt`.
    let found = |dir: &Path| dir.join(name).exists() || dir.join(format!("{name}.txt")).exists();
    let Ok(exe) = std::env::current_exe() else {
        return false;
    };
    let Some(dir) = exe.parent() else {
        return false;
    };
    if found(dir) {
        return true;
    }
    // In GrimCodex.app the program is Contents/MacOS/GrimCodex, where nobody would put a file:
    // also look next to the app itself.
    #[cfg(target_os = "macos")]
    if let Some(outside) = dir
        .parent()
        .and_then(Path::parent)
        .filter(|bundle| bundle.extension().and_then(|ext| ext.to_str()) == Some("app"))
        .and_then(Path::parent)
    {
        return found(outside);
    }
    false
}

// --- Vulkan driver crashes ----------------------------------------------------------------
//
// Some graphics drivers crash inside their Vulkan driver while GrimCodex starts (e.g. Intel's
// igvk64.dll on 6th-10th gen laptop graphics), which used to make GrimCodex vanish without a
// word. `windows::install_crash_handler` catches that crash; if it happened in a driver
// while Vulkan was starting, it saves which file crashed, and from then on GrimCodex starts on
// DirectX 12 on this PC. Vulkan is tried again after a graphics driver update (the crashed
// file's path or date changes: drivers live in a new folder per version).

const VULKAN_CRASH_MARKER: &str = "grimcodex-vulkan-crashed.txt";

/// How long after the first frame a crash still counts as "while Vulkan was starting".
const VULKAN_STARTUP_WINDOW: Duration = Duration::from_secs(10);

static VULKAN_STARTING: AtomicBool = AtomicBool::new(false);
/// The same while DirectX 12 is starting (see `save_dx12_crash`).
static DX12_STARTING: AtomicBool = AtomicBool::new(false);
/// The same while OpenGL is starting (see `save_gl_crash`).
static GL_STARTING: AtomicBool = AtomicBool::new(false);
static FIRST_PRESENT: OnceLock<Instant> = OnceLock::new();

/// Called before the graphics API is started (again when another one is tried after it).
pub fn graphics_startup_begin(vulkan_wanted: bool, dx12_wanted: bool, gl_wanted: bool) {
    VULKAN_STARTING.store(vulkan_wanted, Ordering::SeqCst);
    DX12_STARTING.store(dx12_wanted, Ordering::SeqCst);
    GL_STARTING.store(gl_wanted, Ordering::SeqCst);
}

/// Called after every presented frame.
pub fn frame_presented() {
    if (VULKAN_STARTING.load(Ordering::Relaxed)
        || DX12_STARTING.load(Ordering::Relaxed)
        || GL_STARTING.load(Ordering::Relaxed))
        && FIRST_PRESENT.get_or_init(Instant::now).elapsed() > VULKAN_STARTUP_WINDOW
    {
        VULKAN_STARTING.store(false, Ordering::Relaxed);
        DX12_STARTING.store(false, Ordering::Relaxed);
        GL_STARTING.store(false, Ordering::Relaxed);
    }
}

#[cfg(windows)]
pub fn vulkan_starting() -> bool {
    VULKAN_STARTING.load(Ordering::SeqCst)
}

#[cfg(windows)]
pub fn dx12_starting() -> bool {
    DX12_STARTING.load(Ordering::SeqCst)
}

#[cfg(windows)]
pub fn gl_starting() -> bool {
    GL_STARTING.load(Ordering::SeqCst)
}

/// When the driver file was last changed (installed), as seconds since 1970.
fn modified_secs(file: &Path) -> Option<u64> {
    let modified = std::fs::metadata(file).ok()?.modified().ok()?;
    Some(modified.duration_since(std::time::UNIX_EPOCH).ok()?.as_secs())
}

/// Remembers that the Vulkan driver crashed in `module` (full path of the crashed file).
/// Only Windows has the crash handler that calls this (see `windows::install_crash_handler`).
#[cfg(windows)]
pub fn save_vulkan_crash(module: &Path) {
    // A chosen "Vulkan" would bring the crash straight back on the restart.
    if saved_graphics() == Some(Graphics::Vulkan) {
        save_graphics(None);
    }
    write_crash_marker(VULKAN_CRASH_MARKER, module);
}

/// The record of a graphics API that crashed while starting: the crashed file and when it
/// was installed.
#[cfg(windows)]
fn write_crash_marker(marker: &str, module: &Path) {
    if let Some(dir) = config_dir() {
        let _ = std::fs::create_dir_all(&dir);
        let _ = std::fs::write(
            dir.join(marker),
            format!(
                "{VERSION}\n{}\n{}\n",
                module.display(),
                modified_secs(module).unwrap_or(0)
            ),
        );
    }
}

// --- DirectX 12 crashes ---------------------------------------------------------------------
//
// DirectX 12 is the default on Windows since 2.0 (it runs as fast or faster than Vulkan and
// its drivers hold far less memory). The same safety net as for Vulkan, the other way round:
// a crash in the graphics driver or in Direct3D's own files while DirectX 12 is starting is
// remembered, and from then on GrimCodex starts on Vulkan on this PC, until the crashed file
// changes (a driver or Windows update).

const DX12_CRASH_MARKER: &str = "grimcodex-dx12-crashed.txt";

/// Remembers that DirectX 12 crashed in `module` (full path of the crashed file) while
/// GrimCodex was starting. Only Windows has the crash handler that calls this.
#[cfg(windows)]
pub fn save_dx12_crash(module: &Path) {
    // A chosen "DirectX 12" would bring the crash straight back on the restart.
    if saved_graphics() == Some(Graphics::Dx12) {
        save_graphics(None);
    }
    write_crash_marker(DX12_CRASH_MARKER, module);
}

/// The file DirectX 12 crashed in on this PC while starting, if that still applies (see
/// `vulkan_crashed_before`).
pub fn dx12_crashed_before() -> Option<PathBuf> {
    crash_marker(DX12_CRASH_MARKER)
}

// --- OpenGL crashes -------------------------------------------------------------------------

const GL_CRASH_MARKER: &str = "grimcodex-gl-crashed.txt";

/// Remembers that OpenGL crashed in `module` while GrimCodex was starting.
#[cfg(windows)]
pub fn save_gl_crash(module: &Path) {
    if saved_graphics() == Some(Graphics::Gl) {
        save_graphics(None);
    }
    write_crash_marker(GL_CRASH_MARKER, module);
}

/// The file OpenGL crashed in on this PC while starting, if that still applies.
pub fn gl_crashed_before() -> Option<PathBuf> {
    crash_marker(GL_CRASH_MARKER)
}

/// Returns the next healthy graphics backend to try after `failed` crashed during startup.
#[cfg(windows)]
pub fn next_fallback_after_crash(failed: Graphics) -> Option<Graphics> {
    let candidates = match failed {
        Graphics::Vulkan => [Graphics::Dx12, Graphics::Gl],
        Graphics::Dx12 => [Graphics::Vulkan, Graphics::Gl],
        Graphics::Gl => [Graphics::Dx12, Graphics::Vulkan],
    };
    candidates.into_iter().find(|&g| match g {
        Graphics::Dx12 => dx12_crashed_before().is_none(),
        Graphics::Vulkan => vulkan_crashed_before().is_none(),
        Graphics::Gl => gl_crashed_before().is_none(),
    })
}

/// The graphics API the player picked in the title-bar menu (`windows::add_graphics_menu`),
/// saved in this file as "vulkan", "dx12", or "gl"; no file means automatic. On macOS the file
/// holds "metal" (the only backend the AQW build offers there).
const GRAPHICS_CHOICE_FILE: &str = "grimcodex-graphics.txt";

#[derive(Clone, Copy, PartialEq, Eq, Debug)]
pub enum Graphics {
    #[cfg(not(target_os = "macos"))]
    Vulkan,
    #[cfg(not(target_os = "macos"))]
    Dx12,
    #[cfg(not(target_os = "macos"))]
    Gl,
    #[cfg(target_os = "macos")]
    Metal,
}

impl Graphics {
    pub fn arg(self) -> &'static str {
        match self {
            #[cfg(not(target_os = "macos"))]
            Graphics::Vulkan => "vulkan",
            #[cfg(not(target_os = "macos"))]
            Graphics::Dx12 => "dx12",
            #[cfg(not(target_os = "macos"))]
            Graphics::Gl => "gl",
            #[cfg(target_os = "macos")]
            Graphics::Metal => "metal",
        }
    }

    pub fn name(self) -> &'static str {
        match self {
            #[cfg(not(target_os = "macos"))]
            Graphics::Vulkan => "Vulkan",
            #[cfg(not(target_os = "macos"))]
            Graphics::Dx12 => "DirectX 12",
            #[cfg(not(target_os = "macos"))]
            Graphics::Gl => "OpenGL",
            #[cfg(target_os = "macos")]
            Graphics::Metal => "Metal",
        }
    }
}

/// Whether GrimCodex runs with its own AQW settings (no movie given on the command line), where
/// its graphics choice applies (see `main::grimcodex_args`).
static PLAYS_AQW: AtomicBool = AtomicBool::new(false);

pub fn set_plays_aqw() {
    PLAYS_AQW.store(true, Ordering::Relaxed);
}

pub fn plays_aqw() -> bool {
    PLAYS_AQW.load(Ordering::Relaxed)
}

pub fn saved_graphics() -> Option<Graphics> {
    let text = std::fs::read_to_string(config_dir()?.join(GRAPHICS_CHOICE_FILE)).ok()?;
    match text.trim() {
        #[cfg(not(target_os = "macos"))]
        "vulkan" => Some(Graphics::Vulkan),
        #[cfg(not(target_os = "macos"))]
        "dx12" => Some(Graphics::Dx12),
        #[cfg(not(target_os = "macos"))]
        "gl" => Some(Graphics::Gl),
        #[cfg(target_os = "macos")]
        "metal" => Some(Graphics::Metal),
        _ => None,
    }
}

/// Only Windows and Linux have a graphics choice in the title-bar menu; macOS always uses Metal.
#[cfg(any(windows, target_os = "linux"))]
pub fn save_graphics(choice: Option<Graphics>) {
    let Some(dir) = config_dir() else {
        return;
    };
    let path = dir.join(GRAPHICS_CHOICE_FILE);
    match choice {
        Some(graphics) => {
            let _ = std::fs::create_dir_all(&dir);
            let _ = std::fs::write(path, format!("{}\n", graphics.arg()));
        }
        None => {
            let _ = std::fs::remove_file(path);
        }
    }
}

/// Frame interpolation (on by default; see `ruffle_core::frame_interpolation`):
/// `NO_INTERPOLATION_FILE` exists only while the user explicitly turned Smooth Motion off.
const NO_INTERPOLATION_FILE: &str = "grimcodex-no-interpolation.txt";

pub fn saved_interpolation() -> bool {
    !config_dir().is_some_and(|dir| dir.join(NO_INTERPOLATION_FILE).exists())
}

pub fn save_interpolation(on: bool) {
    let Some(dir) = config_dir() else {
        return;
    };
    let off_path = dir.join(NO_INTERPOLATION_FILE);
    if on {
        let _ = std::fs::remove_file(off_path);
    } else {
        let _ = std::fs::create_dir_all(&dir);
        let _ = std::fs::write(off_path, "off\n");
    }
}

/// A choice in GrimCodex's settings, in the game's right-click menu.
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Setting {
    Interpolation(bool),
    /// A graphics API picked in a menu: asked about first (see `gui::prompt`).
    Graphics(Option<Graphics>),
    /// The same, confirmed: saved, and GrimCodex starts again after closing normally.
    RestartWithGraphics(Option<Graphics>),
    /// GrimCodex starts again after closing normally, with everything as it is saved (asked
    /// for after frame interpolation was turned on: see `render_thread_needs_restart`).
    Restart,
    ShowFps(bool),
    Mute(bool),
    /// Whether a new version is asked about at start (see `spawn_update_check`).
    UpdateReminders(bool),
    /// Uncapped frame pacing picked in a menu (see `uncapped`): set as picked. (It was asked
    /// about first; the user: no other game asks, and the menu's hint says what it is for.)
    Uncapped(bool),
    FpsLimit(FpsLimit),
    /// Performance mode (see `Performance`).
    Performance(Performance),
    /// Render scale percentage in 3% steps from 70% to 100% (default 97%).
    RenderScale(u8),
    /// The memory limit in MB, 0 for none (see `memory_limit_mb`).
    MemoryLimit(u32),
    /// Everything that can be freed is freed now (see `app::free_memory`).
    FreeMemory,
}

/// Something GrimCodex tells the player in the game window (see `gui::prompt`). These were
/// message boxes from background threads, which could open behind the game.
pub enum Notice {
    UpdateAvailable { latest: String, current: String },
    /// Running on `chosen` (built-in graphics) although the PC has `dedicated`.
    BuiltInGraphics { chosen: String, dedicated: String },
    /// Slow on the built-in graphics `chip` at AQW's Quality `quality` (High or Medium).
    QualityLow { chip: String, quality: &'static str },
    /// Still slow on the built-in graphics `chip` at Quality Low: Performance mode at
    /// `level` is offered (see `performance_offer_tick`).
    PerformanceMode { chip: String, level: Performance },
    /// Vulkan isn't available, so `name` is used; `slower` unless that's DirectX 12.
    VulkanUnavailable { name: &'static str, slower: bool },
}

/// Opens Windows' per-program graphics settings (the built-in graphics notice's button).
pub fn open_graphics_settings() {
    #[cfg(windows)]
    let _ = std::process::Command::new("explorer.exe")
        .arg("ms-settings:display-advancedgraphics")
        .spawn();
}

/// Set when GrimCodex should start again once it has closed (see `Setting::RestartWithGraphics`).
static START_AGAIN: AtomicBool = AtomicBool::new(false);

pub fn start_again_after_exit() {
    START_AGAIN.store(true, Ordering::Relaxed);
}

pub fn should_start_again() -> bool {
    START_AGAIN.load(Ordering::Relaxed)
}

/// Set once `start_again_now` has started the new GrimCodex.
static STARTED_AGAIN: AtomicBool = AtomicBool::new(false);

/// Whether the new GrimCodex was started already (a crash while closing starts it if not, see
/// `windows::crash_filter`).
#[cfg(windows)]
pub fn started_again() -> bool {
    STARTED_AGAIN.load(Ordering::Relaxed)
}

/// Names the GrimCodex process this one was started again from (see `start_again_now`).
const RESTARTED_FROM: &str = "GRIMCODEX_RESTARTED_FROM";

/// Starts GrimCodex again (after `should_start_again`) as soon as this process has let go of the
/// player and the graphics device (the end of `App::exiting`), not at the very end: a switch
/// from DirectX 12 crashed in D3D12Core.dll in what's left of the shutdown, before the restart.
/// The new process waits for this one to end before it starts (see `wait_for_restarted_from`).
pub fn start_again_now() {
    let Ok(exe) = std::env::current_exe() else {
        return;
    };
    let mut command = std::process::Command::new(exe);
    command
        .args(std::env::args_os().skip(1))
        .env(RESTARTED_FROM, std::process::id().to_string());
    for var in SET_HERE.get().into_iter().flatten() {
        command.env_remove(var);
    }
    let started = command.spawn();
    STARTED_AGAIN.store(started.is_ok(), Ordering::Relaxed);
}

/// Whether this process was started by `start_again_now`.
static WAS_STARTED_AGAIN: AtomicBool = AtomicBool::new(false);

/// `RUFFLE_TEST_RESTART=1` (testing): closes GrimCodex and starts it again, once, at the first
/// perf window (5 s after the movie starts), the way picking another graphics API does; the
/// saved choice stays as it is.
pub fn test_restart_tick(
    events: &winit::event_loop::EventLoopProxy<crate::custom_event::RuffleEvent>,
) {
    static DONE: AtomicBool = AtomicBool::new(false);
    if std::env::var_os("RUFFLE_TEST_RESTART").is_none()
        || WAS_STARTED_AGAIN.load(Ordering::Relaxed)
        || DONE.swap(true, Ordering::Relaxed)
    {
        return;
    }
    let _ = events.send_event(crate::custom_event::RuffleEvent::GrimCodexSetting(
        Setting::RestartWithGraphics(saved_graphics()),
    ));
}

/// `RUFFLE_TEST_MOUSE=x,y` (testing): puts the mouse at that place of the movie (in the
/// movie's own pixels) at every perf window, without the real pointer being there, so a test
/// run has something under the mouse whatever is in front of its window. A real pointer
/// moving over the window still takes over until the next perf window.
pub fn test_mouse_tick(player: &mut ruffle_core::Player) {
    static AT: OnceLock<Option<(f64, f64)>> = OnceLock::new();
    let at = AT.get_or_init(|| {
        let value = std::env::var("RUFFLE_TEST_MOUSE").ok()?;
        let (x, y) = value.split_once(',')?;
        Some((x.trim().parse().ok()?, y.trim().parse().ok()?))
    });
    if let Some((x, y)) = *at {
        player.set_mouse_in_stage(true);
        player.handle_event(ruffle_core::PlayerEvent::MouseMove { x, y });
    }
}

/// In a process started by `start_again_now`: waits (up to 10 s) for the previous one to end,
/// so its last log lines are written and its graphics device is gone before this one creates
/// its own. Called first thing in `main`.
pub fn wait_for_restarted_from() {
    let Some(pid) = std::env::var(RESTARTED_FROM)
        .ok()
        .and_then(|pid| pid.parse::<u32>().ok())
    else {
        return;
    };
    WAS_STARTED_AGAIN.store(true, Ordering::Relaxed);
    // SAFETY: called at the start of `main`, before any other thread exists. Removed so that a
    // later start from this process doesn't wait for a process id that may have been reused.
    unsafe { std::env::remove_var(RESTARTED_FROM) };
    let timeout = Duration::from_secs(10);
    #[cfg(windows)]
    crate::windows::wait_for_process(pid, timeout);
    #[cfg(not(windows))]
    {
        let started = Instant::now();
        let proc = std::path::PathBuf::from(format!("/proc/{pid}"));
        while proc.exists() && started.elapsed() < timeout {
            std::thread::sleep(Duration::from_millis(50));
        }
    }
}

/// The settings as they are now, for the menu.
#[derive(Clone, Copy, Debug)]
pub struct MenuSettings {
    pub interpolation: bool,
    pub graphics: Option<Graphics>,
    /// Whether the graphics choice applies (Windows and Linux, playing AQW).
    pub graphics_choice: bool,
    pub show_fps: bool,
    pub muted: bool,
    pub update_reminders: bool,
    pub uncapped: bool,
    pub fps_limit: FpsLimit,
    pub performance: Performance,
    pub render_scale_percent: u8,
    pub memory_limit_mb: u32,
}

impl MenuSettings {
    pub fn now() -> Self {
        Self {
            interpolation: ruffle_core::frame_interpolation::enabled(),
            graphics: saved_graphics(),
            graphics_choice: (cfg!(windows) || cfg!(target_os = "linux")) && plays_aqw(),
            show_fps: show_fps(),
            muted: muted(),
            update_reminders: update_reminders(),
            uncapped: uncapped(),
            fps_limit: fps_limit(),
            performance: performance(),
            render_scale_percent: render_scale_percent(),
            memory_limit_mb: memory_limit_mb(),
        }
    }
}

// --- Memory limit -------------------------------------------------------------------------
//
// GrimCodex keeps things it may need again: the shapes of rooms and players seen in the last
// minutes, spare textures, and memory its allocator holds for the next request. On a PC with
// little RAM a player may want less of that than GrimCodex would keep by itself. With a limit
// set (the menu's "Memory limit"), `app::memory_watch` frees all of it whenever the process's
// committed memory is over the limit. It is a target, not a cap: what is on screen and the
// game's own data stay, and what was freed is made again when it is needed, which can show as
// a short stutter. Off by default.

/// Holds the limit in MB while one is set; no file means none.
const MEMORY_LIMIT_FILE: &str = "grimcodex-memory-limit.txt";

static MEMORY_LIMIT_MB: AtomicU32 = AtomicU32::new(0);

/// Reads the saved limit. (`RUFFLE_TEST_MEMORY_LIMIT_MB=<n>`, testing: instead of it.)
pub fn load_memory_limit() {
    let saved = std::env::var("RUFFLE_TEST_MEMORY_LIMIT_MB").ok().or_else(|| {
        config_dir().and_then(|dir| std::fs::read_to_string(dir.join(MEMORY_LIMIT_FILE)).ok())
    });
    let mb = saved
        .and_then(|text| text.trim().parse::<u32>().ok())
        .unwrap_or(0);
    MEMORY_LIMIT_MB.store(mb, Ordering::Relaxed);
}

/// The memory limit in MB; 0 when there is none.
pub fn memory_limit_mb() -> u32 {
    MEMORY_LIMIT_MB.load(Ordering::Relaxed)
}

pub fn set_memory_limit_mb(mb: u32) {
    MEMORY_LIMIT_MB.store(mb, Ordering::Relaxed);
    let Some(dir) = config_dir() else {
        return;
    };
    let path = dir.join(MEMORY_LIMIT_FILE);
    if mb == 0 {
        let _ = std::fs::remove_file(path);
    } else {
        let _ = std::fs::create_dir_all(&dir);
        let _ = std::fs::write(path, mb.to_string());
    }
}

/// The process's memory in MB: its working set (the RAM it holds right now; Task Manager's
/// "Memory" column is this without the pages shared with other processes) and its committed
/// memory (everything the system has promised it, which on Windows includes the backing of
/// its graphics memory: 2,500 MB against a working set of 1,100 in a town on DirectX 12).
///
/// The memory limit counted the committed memory at first (freeing moves it by 250-900 MB
/// and the working set by about 100, measured 2026-11-15). The user's decision of
/// 2026-11-16: it counts what Task Manager shows (`task_manager_mb`), so that the limit, the
/// menu's "Now:" line and the number people look at are the same one, with presets of 1, 2
/// and 3 GB. What brings that figure down in a long session is the freeing of unused movie
/// libraries (core's `Library::sweep_movie_libraries`), not this limit's own freeing.
pub fn process_memory_mb() -> (u64, u64) {
    #[cfg(windows)]
    {
        #[repr(C)]
        #[derive(Default)]
        struct CountersEx {
            cb: u32,
            page_fault_count: u32,
            peak_working_set_size: usize,
            working_set_size: usize,
            quota_peak_paged_pool_usage: usize,
            quota_paged_pool_usage: usize,
            quota_peak_non_paged_pool_usage: usize,
            quota_non_paged_pool_usage: usize,
            pagefile_usage: usize,
            peak_pagefile_usage: usize,
            private_usage: usize,
        }
        #[link(name = "kernel32")]
        unsafe extern "system" {
            fn K32GetProcessMemoryInfo(
                process: *mut std::ffi::c_void,
                counters: *mut std::ffi::c_void,
                cb: u32,
            ) -> i32;
            fn GetCurrentProcess() -> *mut std::ffi::c_void;
        }
        let mut counters = CountersEx {
            cb: size_of::<CountersEx>() as u32,
            ..Default::default()
        };
        let ok = unsafe {
            K32GetProcessMemoryInfo(GetCurrentProcess(), (&raw mut counters).cast(), counters.cb) != 0
        };
        if ok {
            let ws = (counters.working_set_size as u64) >> 20;
            let commit = (counters.private_usage.max(counters.pagefile_usage) as u64) >> 20;
            return (ws, commit);
        }
    }
    (0, 0)
}

/// The figure Task Manager's "Memory" column shows for the process, in MB: on Windows its
/// private working set (the RAM it holds that no other process shares), from the system; where
/// that cannot be read (Windows before 10 22H2, other systems) the whole working set, which
/// is a little more.
pub fn task_manager_mb() -> u64 {
    #[cfg(windows)]
    {
        // `PROCESS_MEMORY_COUNTERS_EX2` (psapi.h): the last two fields are what EX2 adds.
        #[repr(C)]
        #[derive(Default)]
        struct Counters {
            cb: u32,
            page_fault_count: u32,
            peak_working_set_size: usize,
            working_set_size: usize,
            quota_peak_paged_pool_usage: usize,
            quota_paged_pool_usage: usize,
            quota_peak_non_paged_pool_usage: usize,
            quota_non_paged_pool_usage: usize,
            pagefile_usage: usize,
            peak_pagefile_usage: usize,
            private_usage: usize,
            private_working_set_size: usize,
            shared_commit_usage: u64,
        }
        #[link(name = "kernel32")]
        unsafe extern "system" {
            fn K32GetProcessMemoryInfo(
                process: *mut std::ffi::c_void,
                counters: *mut std::ffi::c_void,
                cb: u32,
            ) -> i32;
            fn GetCurrentProcess() -> *mut std::ffi::c_void;
        }
        let mut counters = Counters {
            cb: size_of::<Counters>() as u32,
            ..Default::default()
        };
        // SAFETY: `counters` is a valid, writable structure of the size given; the handle is
        // the pseudo-handle of this process.
        let read = unsafe {
            K32GetProcessMemoryInfo(GetCurrentProcess(), (&raw mut counters).cast(), counters.cb) != 0
        };
        if read && counters.private_working_set_size > 0 {
            return (counters.private_working_set_size as u64) >> 20;
        }
    }
    process_memory_mb().0
}

/// What the memory limit is compared with right now, in MB, for the menu (which is drawn up
/// to a thousand times a second: read once a second at the most).
pub fn memory_now_mb() -> u64 {
    static LAST: std::sync::Mutex<Option<(std::time::Instant, u64)>> = std::sync::Mutex::new(None);
    let mut last = LAST.lock().unwrap_or_else(|e| e.into_inner());
    match *last {
        Some((at, mb)) if at.elapsed() < std::time::Duration::from_secs(1) => mb,
        _ => {
            let mb = task_manager_mb();
            *last = Some((std::time::Instant::now(), mb));
            mb
        }
    }
}

// --- Performance mode ---------------------------------------------------------------------
//
// A weak graphics chip (a laptop's built-in one) spends its time filling pixels: the game is
// drawn with hundreds of blended layers over each other. In Performance mode the game is
// drawn at a share of the window's width and height and that picture is stretched over the
// window (the movie's picture is a texture drawn onto the window anyway, see `gui::movie`):
// at 70 % of each side the chip fills half the pixels, which was worth about 40 % more
// pictures a second on built-in graphics. The picture gets softer, the game's own text
// included; GrimCodex's menu and FPS counter stay sharp. Off by default: a graphics card that
// is not the limit gains nothing from it.

pub const SCALE_MIN_PERCENT: u8 = 50;
pub const SCALE_MAX_PERCENT: u8 = 100;
pub const DEFAULT_SCALE_PERCENT: u8 = 95;

/// Clamps a custom render scale percentage into `50..=100`.
pub fn clamp_scale_percent(percent: u8) -> u8 {
    percent.clamp(SCALE_MIN_PERCENT, SCALE_MAX_PERCENT)
}

/// How much of the window's resolution the game is drawn at.
#[derive(Clone, Copy, Debug, Default, PartialEq, Eq)]
pub enum Performance {
    #[default]
    Off,
    Balanced,
    Fast,
}

impl Performance {
    /// The percentage associated with a legacy Performance preset.
    pub fn percent(self) -> u8 {
        match self {
            Performance::Off => 100,
            Performance::Balanced => 85,
            Performance::Fast => 70,
        }
    }

    fn from_percent(percent: u8) -> Self {
        match percent {
            95..=100 => Performance::Off,
            80..=94 => Performance::Balanced,
            _ => Performance::Fast,
        }
    }
}

/// Holds the saved render scale percentage ("50".."100", or legacy "balanced"/"fast");
/// no file means `DEFAULT_SCALE_PERCENT` (95%).
const PERFORMANCE_FILE: &str = "grimcodex-performance.txt";

static RENDER_SCALE_PERCENT: std::sync::atomic::AtomicU8 =
    std::sync::atomic::AtomicU8::new(DEFAULT_SCALE_PERCENT);

/// True once the user explicitly saved a render scale in `grimcodex-performance.txt` (or set it
/// via the menu / test env var), in which case we honor their exact percentage without auto-capping.
static RENDER_SCALE_EXPLICIT: AtomicBool = AtomicBool::new(false);

fn parse_saved_scale_percent(text: &str) -> u8 {
    match text.trim().to_ascii_lowercase().as_str() {
        "off" => 100,
        "balanced" => 85,
        "fast" => 70,
        other => other
            .trim_end_matches('%')
            .parse::<u8>()
            .map(clamp_scale_percent)
            .unwrap_or(DEFAULT_SCALE_PERCENT),
    }
}

/// Reads the saved render scale. (`RUFFLE_TEST_PERFORMANCE=balanced|fast|50..100`, testing.)
pub fn load_performance() {
    let saved = std::env::var("RUFFLE_TEST_PERFORMANCE").ok().or_else(|| {
        config_dir().and_then(|dir| std::fs::read_to_string(dir.join(PERFORMANCE_FILE)).ok())
    });
    RENDER_SCALE_EXPLICIT.store(saved.is_some(), Ordering::Relaxed);
    let pct = saved
        .as_deref()
        .map_or(DEFAULT_SCALE_PERCENT, parse_saved_scale_percent);
    RENDER_SCALE_PERCENT.store(pct, Ordering::Relaxed);
}

pub fn performance() -> Performance {
    Performance::from_percent(render_scale_percent())
}

pub fn set_performance(level: Performance) {
    set_render_scale_percent(level.percent());
}

pub fn render_scale_percent() -> u8 {
    clamp_scale_percent(RENDER_SCALE_PERCENT.load(Ordering::Relaxed))
}

pub fn set_render_scale_percent(percent: u8) {
    let pct = clamp_scale_percent(percent);
    RENDER_SCALE_EXPLICIT.store(true, Ordering::Relaxed);
    RENDER_SCALE_PERCENT.store(pct, Ordering::Relaxed);
    let Some(dir) = config_dir() else {
        return;
    };
    let path = dir.join(PERFORMANCE_FILE);
    let _ = std::fs::create_dir_all(&dir);
    let _ = std::fs::write(path, format!("{pct}\n"));
}

/// True when the active wgpu adapter is an integrated GPU (Intel UHD/Iris, AMD Vega/Radeon iGPU).
pub fn is_integrated_gpu() -> bool {
    BUILT_IN_GRAPHICS.get().is_some()
}

/// The share of the window's width and height the game is drawn at (default 0.95).
pub fn render_scale() -> f64 {
    f64::from(render_scale_percent()) / 100.0
}

/// Effective render scale for a movie viewport of `width x height` physical pixels.
/// On integrated GPUs with no explicit user override, automatically caps internal fill area
/// to ~1.5x AQW's native 960x550 stage (~1.19M px) so HiDPI / maximized displays do not
/// saturate iGPU fill rate and shared memory bandwidth.
pub fn effective_render_scale(width: u32, height: u32) -> f64 {
    let base = render_scale();
    if !is_integrated_gpu()
        || RENDER_SCALE_EXPLICIT.load(Ordering::Relaxed)
        || width == 0
        || height == 0
    {
        return base;
    }
    const IGPU_MAX_PIXELS: f64 = 1440.0 * 825.0; // 1,188,000 px (1.5x 960x550)
    let w = f64::from(width);
    let h = f64::from(height);
    let base_pixels = (w * base) * (h * base);
    if base_pixels > IGPU_MAX_PIXELS {
        (IGPU_MAX_PIXELS / (w * h)).sqrt().clamp(0.5, base)
    } else {
        base
    }
}

/// A length of the window in the pixels the game is drawn at using an explicit `scale`.
pub fn drawn_len_for(len: u32, scale: f64) -> u32 {
    if (scale - 1.0).abs() < f64::EPSILON || len == 0 {
        len
    } else {
        ((f64::from(len) * scale).round() as u32).max(1)
    }
}

/// A length of the window in the pixels the game is drawn at: the same without Performance
/// mode; never 0 for a length that is not.
pub fn drawn_len(len: u32) -> u32 {
    drawn_len_for(len, render_scale())
}

/// The FPS counter (GrimCodex's settings; off by default): this file exists while it's on.
const SHOW_FPS_FILE: &str = "grimcodex-show-fps.txt";

static SHOW_FPS: AtomicBool = AtomicBool::new(false);

/// Frames shown per second, for the counter (see `app::MainWindow::count_fps`), as f32 bits.
pub static SHOWN_FPS: std::sync::atomic::AtomicU32 = std::sync::atomic::AtomicU32::new(0);

pub fn load_show_fps() {
    let on = config_dir().is_some_and(|dir| dir.join(SHOW_FPS_FILE).exists());
    SHOW_FPS.store(on, Ordering::Relaxed);
}

pub fn show_fps() -> bool {
    SHOW_FPS.load(Ordering::Relaxed)
}

/// The counter is on for this run only: nothing is saved (see `RUFFLE_TEST_SHOW_FPS`).
pub fn show_fps_for_test() {
    SHOW_FPS.store(true, Ordering::Relaxed);
}

pub fn set_show_fps(on: bool) {
    SHOW_FPS.store(on, Ordering::Relaxed);
    let Some(dir) = config_dir() else {
        return;
    };
    let path = dir.join(SHOW_FPS_FILE);
    if on {
        let _ = std::fs::create_dir_all(&dir);
        let _ = std::fs::write(path, "on
");
    } else {
        let _ = std::fs::remove_file(path);
    }
}

const MUTED_FILE: &str = "grimcodex-muted.txt";
static MUTED: AtomicBool = AtomicBool::new(false);

pub fn load_muted() {
    let on = config_dir().is_some_and(|dir| dir.join(MUTED_FILE).exists());
    MUTED.store(on, Ordering::Relaxed);
}

pub fn muted() -> bool {
    MUTED.load(Ordering::Relaxed)
}

pub fn set_muted(on: bool) {
    MUTED.store(on, Ordering::Relaxed);
    let Some(dir) = config_dir() else {
        return;
    };
    let path = dir.join(MUTED_FILE);
    if on {
        let _ = std::fs::create_dir_all(&dir);
        let _ = std::fs::write(path, "on\n");
    } else {
        let _ = std::fs::remove_file(path);
    }
}

static ACTIVE_BACKEND: OnceLock<&'static str> = OnceLock::new();

pub fn set_active_backend_label(label: &'static str) {
    let _ = ACTIVE_BACKEND.set(label);
}

pub fn active_backend_label() -> &'static str {
    ACTIVE_BACKEND.get().copied().unwrap_or("GPU")
}

/// Frame pacing (GrimCodex's settings). Normally pictures are sent in step with the monitor's
/// refreshes (v-sync): a new one on every refresh, or every second, third, ..., and the last
/// one again in between. "Uncapped" sends each new picture once, as soon as it is ready,
/// without waiting for a refresh: for monitors with a variable refresh rate (G-Sync,
/// FreeSync), which show every picture for as long as it took, at any rate. On a monitor
/// with a fixed rate that tears. Only with frame interpolation: without it there is one
/// picture per game frame either way. This file exists while it's on.
const UNCAPPED_FILE: &str = "grimcodex-uncapped.txt";

/// The most pictures a second while uncapped, if one was picked (the file holds `screen` or
/// a number).
const FPS_LIMIT_FILE: &str = "grimcodex-fps-limit.txt";

static UNCAPPED: AtomicBool = AtomicBool::new(false);

/// 0: no limit; 1: the screen's rate; else that many pictures a second.
static FPS_LIMIT: AtomicU32 = AtomicU32::new(0);

/// See `FPS_LIMIT_FILE`. `Screen`: a little under the monitor's refresh rate, where a
/// variable-refresh monitor still follows (at its top rate and above it stops, and tears).
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum FpsLimit {
    Off,
    Screen,
    Fixed(u32),
}

impl FpsLimit {
    fn parse(text: &str) -> Self {
        match text.trim() {
            "screen" => FpsLimit::Screen,
            number => number
                .parse::<u32>()
                .ok()
                .filter(|fps| (30..=1000).contains(fps))
                .map_or(FpsLimit::Off, FpsLimit::Fixed),
        }
    }

    fn bits(self) -> u32 {
        match self {
            FpsLimit::Off => 0,
            FpsLimit::Screen => 1,
            FpsLimit::Fixed(fps) => fps,
        }
    }
}

/// Reads the saved pacing. `RUFFLE_TEST_UNCAPPED=1` and `RUFFLE_TEST_FPS_LIMIT=screen|N`
/// set it for one run (testing).
pub fn load_pacing() {
    let dir = config_dir();
    let test = std::env::var_os("RUFFLE_TEST_UNCAPPED").is_some();
    let on = test || dir.as_ref().is_some_and(|dir| dir.join(UNCAPPED_FILE).exists());
    UNCAPPED.store(on, Ordering::Relaxed);
    let limit = std::env::var("RUFFLE_TEST_FPS_LIMIT")
        .ok()
        .or_else(|| dir.and_then(|dir| std::fs::read_to_string(dir.join(FPS_LIMIT_FILE)).ok()))
        .map_or(FpsLimit::Off, |text| FpsLimit::parse(&text));
    FPS_LIMIT.store(limit.bits(), Ordering::Relaxed);
    if on {
        tracing::info!("Frame pacing: uncapped (FPS limit: {limit:?})");
    }
}

/// Whether "uncapped" is picked in the settings.
pub fn uncapped() -> bool {
    UNCAPPED.load(Ordering::Relaxed)
}

/// Whether pictures are sent uncapped right now: picked, and frame interpolation is on.
pub fn uncapped_now() -> bool {
    uncapped() && ruffle_core::frame_interpolation::enabled()
}

pub fn set_uncapped(on: bool) {
    UNCAPPED.store(on, Ordering::Relaxed);
    let Some(dir) = config_dir() else {
        return;
    };
    let path = dir.join(UNCAPPED_FILE);
    if on {
        let _ = std::fs::create_dir_all(&dir);
        let _ = std::fs::write(path, "on\n");
    } else {
        let _ = std::fs::remove_file(path);
    }
}

pub fn fps_limit() -> FpsLimit {
    match FPS_LIMIT.load(Ordering::Relaxed) {
        0 => FpsLimit::Off,
        1 => FpsLimit::Screen,
        fps => FpsLimit::Fixed(fps),
    }
}

pub fn set_fps_limit(limit: FpsLimit) {
    FPS_LIMIT.store(limit.bits(), Ordering::Relaxed);
    let Some(dir) = config_dir() else {
        return;
    };
    let path = dir.join(FPS_LIMIT_FILE);
    match limit {
        FpsLimit::Off => {
            let _ = std::fs::remove_file(path);
        }
        FpsLimit::Screen => {
            let _ = std::fs::create_dir_all(&dir);
            let _ = std::fs::write(path, "screen\n");
        }
        FpsLimit::Fixed(fps) => {
            let _ = std::fs::create_dir_all(&dir);
            let _ = std::fs::write(path, format!("{fps}\n"));
        }
    }
}

/// Where the log is written (set at start).
static LOG_FOLDER: std::sync::OnceLock<PathBuf> = std::sync::OnceLock::new();

pub fn set_log_folder(path: PathBuf) {
    let _ = LOG_FOLDER.set(path);
}

/// Where the log is written, once set.
pub fn log_folder() -> Option<&'static PathBuf> {
    LOG_FOLDER.get()
}

/// Unified single-file crash log path (`<exe_dir>\Logs\crash.log`), shared with C# CrashWatchdog.
pub fn unified_crash_log_path() -> PathBuf {
    if let Ok(exe) = std::env::current_exe()
        && let Some(dir) = exe.parent()
    {
        return dir.join("Logs").join("crash.log");
    }
    if let Some(dir) = log_folder() {
        return dir.join("crash.log");
    }
    PathBuf::from("Logs").join("crash.log")
}

/// Appends a crash/panic entry to `<exe_dir>\Logs\crash.log`, creating `Logs\` and capping at 512 KB.
pub fn append_crash_log(entry: &str) -> PathBuf {
    use std::io::{Read as _, Seek as _, SeekFrom, Write as _};
    use std::sync::Mutex;

    const MAX_LOG_BYTES: u64 = 512 * 1024;
    static CRASH_LOG_LOCK: OnceLock<Mutex<()>> = OnceLock::new();

    let path = unified_crash_log_path();
    let _guard = CRASH_LOG_LOCK.get_or_init(|| Mutex::new(())).lock();

    if let Some(parent) = path.parent() {
        let _ = std::fs::create_dir_all(parent);
    }

    if let Ok(meta) = std::fs::metadata(&path)
        && meta.len() >= MAX_LOG_BYTES
        && let Ok(mut f) = std::fs::OpenOptions::new().read(true).open(&path)
    {
        let keep = (MAX_LOG_BYTES / 2) as usize;
        if f.seek(SeekFrom::End(-(keep as i64))).is_ok() {
            let mut buf = vec![0u8; keep];
            let n = f.read(&mut buf).unwrap_or(0);
            let start = buf[..n].iter().position(|&b| b == b'\n').map_or(0, |i| i + 1);
            if let Ok(mut out) = std::fs::File::create(&path) {
                let header = format!(
                    "[Trimmed older entries to stay within {} KB]\r\n",
                    MAX_LOG_BYTES / 1024
                );
                let _ = out.write_all(header.as_bytes());
                let _ = out.write_all(&buf[start..n]);
                let _ = out.sync_all();
            }
        }
    }

    if let Ok(mut file) = std::fs::OpenOptions::new()
        .create(true)
        .append(true)
        .open(&path)
    {
        let normalized = entry.replace("\r\n", "\n").replace('\n', "\r\n");
        let _ = file.write_all(normalized.as_bytes());
        if !normalized.ends_with("\r\n") {
            let _ = file.write_all(b"\r\n");
        }
        let _ = file.sync_all();
    }

    path
}

/// Installs a global Rust panic hook once so any thread panic writes to `<exe_dir>\Logs\crash.log`.
pub fn install_panic_hook() {
    static INSTALLED: std::sync::Once = std::sync::Once::new();
    INSTALLED.call_once(|| {
        let prev = std::panic::take_hook();
        std::panic::set_hook(Box::new(move |info| {
            let thread_name = std::thread::current()
                .name()
                .unwrap_or("unnamed")
                .to_string();
            let bt = std::backtrace::Backtrace::force_capture();
            let report = format!(
                "[RUST PANIC] GrimCodex Ruffle {VERSION} | thread={thread_name} | phase={}\n{info}\nBacktrace:\n{bt}\n------------------------------------------------------------------------\n",
                exit_phase()
            );
            let _ = append_crash_log(&report);
            tracing::error!("rust panic on thread {thread_name}: {info}\n{bt}");
            prev(info);
        }));
    });
}

/// How far a normal exit has got (see `exit_phase`): the crash record says where a crash
/// during shutdown happened.
static EXIT_PHASE: std::sync::atomic::AtomicU8 = std::sync::atomic::AtomicU8::new(0);
const EXIT_PHASES: [&str; 7] = [
    "running",
    "closing: dropping the player and renderer",
    "closing: player and renderer dropped",
    "closing: done",
    "closing: event loop ended",
    "closing: window and app dropped",
    "closing: log closed",
];

pub fn set_exit_phase(phase: u8) {
    EXIT_PHASE.store(phase, Ordering::Relaxed);
}

/// What the program was doing, for the crash record: "running", or the last closing step
/// reached.
pub fn exit_phase() -> &'static str {
    EXIT_PHASES[(EXIT_PHASE.load(Ordering::Relaxed) as usize).min(EXIT_PHASES.len() - 1)]
}

/// Whether a normal exit is under way.
pub fn exiting() -> bool {
    EXIT_PHASE.load(Ordering::Relaxed) != 0
}

/// The file the Vulkan driver crashed in on this PC, if that still applies: the same driver
/// file (a driver update installs to a new folder, or at least replaces the file). A stale
/// record is deleted. Not retried for a new GrimCodex version: the crashes seen so far (Intel
/// UHD 620, also with the newest driver and in stock Ruffle) are driver bugs GrimCodex can't fix.
pub fn vulkan_crashed_before() -> Option<PathBuf> {
    crash_marker(VULKAN_CRASH_MARKER)
}

/// The crashed file a crash record names, if the record still applies; a stale record is
/// deleted.
fn crash_marker(marker: &str) -> Option<PathBuf> {
    let marker = config_dir()?.join(marker);
    let text = std::fs::read_to_string(&marker).ok()?;
    let mut lines = text.lines();
    let _version = lines.next()?;
    let module = PathBuf::from(lines.next()?);
    let modified = lines.next().and_then(|secs| secs.parse::<u64>().ok());
    if modified.is_some() && modified_secs(&module) == modified {
        Some(module)
    } else {
        let _ = std::fs::remove_file(&marker);
        None
    }
}

// --- Intel graphics -----------------------------------------------------------------------

/// The name of the graphics chip GrimCodex will draw with (the one Windows lists first for
/// high performance, or for low power with `--power low`), if it is Intel's. Intel's Vulkan
/// driver crashed in different ways on several of its chips (UHD 620 when creating the
/// device, Iris Xe with "out of memory" and a lost device while the first room loaded), while
/// its DirectX 12 driver ran fine, and since GrimCodex 1.1 DirectX 12 runs about as well as
/// Vulkan, so Intel graphics default to DirectX 12 (see `grimcodex_args`). Asks DXGI only; no
/// Vulkan or DirectX device is created.
///
/// Also Qualcomm graphics (Snapdragon laptops on Windows on ARM): a player's Adreno showed only
/// a black window with Vulkan and works with DirectX 12 (2026-10, IdeaPad 5 2-in-1).
pub fn intel_graphics(low_power: bool) -> Option<String> {
    let (vendor, name) = preferred_adapter(low_power)?;
    // Intel; Qualcomm reports its PCI id 0x5143 or "QCOM" (0x4D4F4351).
    matches!(vendor, 0x8086 | 0x5143 | 0x4D4F_4351).then_some(name)
}

/// The PCI vendor id and name of the graphics chip Windows lists first for high performance
/// (or low power), skipping software adapters.
#[cfg(windows)]
fn preferred_adapter(low_power: bool) -> Option<(u32, String)> {
    use windows::Win32::Graphics::Dxgi::{
        CreateDXGIFactory1, DXGI_ADAPTER_FLAG_SOFTWARE, DXGI_GPU_PREFERENCE_HIGH_PERFORMANCE,
        DXGI_GPU_PREFERENCE_MINIMUM_POWER, IDXGIAdapter1, IDXGIFactory6,
    };
    let preference = if low_power {
        DXGI_GPU_PREFERENCE_MINIMUM_POWER
    } else {
        DXGI_GPU_PREFERENCE_HIGH_PERFORMANCE
    };
    // SAFETY: plain DXGI queries; every returned interface is reference counted.
    unsafe {
        let factory: IDXGIFactory6 = CreateDXGIFactory1().ok()?;
        for index in 0.. {
            let adapter: IDXGIAdapter1 = factory.EnumAdapterByGpuPreference(index, preference).ok()?;
            let desc = adapter.GetDesc1().ok()?;
            if desc.Flags & DXGI_ADAPTER_FLAG_SOFTWARE.0 as u32 != 0 {
                continue;
            }
            let name = String::from_utf16_lossy(&desc.Description)
                .trim_end_matches('\0')
                .to_string();
            return Some((desc.VendorId, name));
        }
        None
    }
}

#[cfg(not(windows))]
fn preferred_adapter(_low_power: bool) -> Option<(u32, String)> {
    None
}

// --- Drawing speed-up switches -----------------------------------------------------------
//
// On a Snapdragon laptop (Adreno X1-45, DirectX 12) parts of maps went missing (Yulgar's carpet
// and curtains, stars in the void maps) and lines of quest text flickered away, while the same
// maps drew fine on other graphics. GrimCodex's own drawing speed-ups are the likely cause, so
// each can be turned off with a file next to the exe, to find out which (not yet confirmed on
// Adreno, so nothing is turned off automatically).

/// The speed-ups' switches (environment variables read when they're first used).
const SAFE_DRAWING: [&str; 5] = [
    "RUFFLE_NO_SHARED_SHAPES",
    "RUFFLE_NO_ATLAS",
    "RUFFLE_NO_CACHE_BATCH",
    "RUFFLE_NO_PASS_MERGE",
    "RUFFLE_SLOW_MULTIPLY",
];

/// The speed-ups of 2.0.0 (file, variable, the file that turns it off): ON when AQW is played,
/// unless their `no-...` file or `safe-drawing` is next to the exe. The code that reads each
/// variable still has it off unless it is set, so a movie on the command line and the tests
/// run without them unless they ask.
const DEFAULT_ON: [(&str, &str, &str); 11] = [
    // The per-frame walks skip the branches with nothing to do: frame construction and frame
    // scripts, and `enter_frame`.
    ("lean-scripts", "RUFFLE_LEAN_SCRIPTS", "no-lean-scripts"),
    ("lean-frames", "RUFFLE_LEAN_FRAMES", "no-lean-frames"),
    // A recorded walk draws the branches that haven't changed from the last recording.
    ("lean-render", "RUFFLE_LEAN_RENDER", "no-lean-render"),
    // Overlay and hard light layers read straight from their atlas pages.
    ("page-blends", "RUFFLE_PAGE_BLENDS", "no-page-blends"),
    // New shapes are uploaded through an encoder of their own, without the wait for the last
    // picture's submit.
    ("shape-uploads", "RUFFLE_SHAPE_UPLOADS", "no-shape-uploads"),
    // Finished shapes are uploaded within a few milliseconds per frame, the rest in the next
    // frames (see core's `deferred_shapes`): prevents room-entry hitches in crowded rooms.
    ("shape-budget", "RUFFLE_SHAPE_BUDGET", "no-shape-budget"),
    // The mouse pick skips plain branches the pointer is outside of.
    ("pick-bounds", "RUFFLE_PICK_BOUNDS", "no-pick-bounds"),
    // Not a speed-up: small snapshots the game takes of its own art (the darkened skill and
    // aura icons while they cool down) get a copy at the window's scale and are shown from
    // it (see core's `bitmap_data::Sharp`). About 4 small draws a second in a fight.
    ("sharp-snapshots", "RUFFLE_SHARP_SNAPSHOTS", "no-sharp-snapshots"),
    // Not a speed-up either: clips of the players' gear that the game puts on the stage
    // between two frames run their first frame scripts before the next picture, not in the
    // next frame (see core's `frame_lifecycle::early_scripts`). Without it colour-custom
    // armour, hair, capes and helms show in the colours they were drawn in for a moment.
    ("early-scripts", "RUFFLE_EARLY_SCRIPTS", "no-early-scripts"),
    // Not a speed-up: with DirectX 12 and uncapped pacing the window's frame is drawn over the
    // buffer's last picture instead of clearing it to black first (see the window's
    // `set_vsync`). A player's screen captures at 700-2,500 frames a second showed
    // half-drawn pictures, black with part of the game's: a capture that copies a buffer late
    // reads it while the next frame is drawn into it. On only by default while
    // `CAPTURE_SAFE_BY_DEFAULT` is.
    ("capture-safe", CAPTURE_SAFE, "no-capture-safe"),
    // Not a speed-up either: on a screen bigger than 1080p, a cached or filtered object too big
    // for Flash's limits there, but not on a 1080p screen, is drawn smaller and stretched back
    // instead of losing its filters (see core's `cache_reduction`): /sevencircleswar keeps its
    // colours on a 4K screen. Up to 1080p nothing changes.
    ("cache-reduction", "RUFFLE_CACHE_REDUCTION", "no-cache-reduction"),
];

const CAPTURE_SAFE: &str = "RUFFLE_CAPTURE_SAFE";

/// Whether `capture-safe` is on when AQW is played (`false`: only with its file next to the exe).
const CAPTURE_SAFE_BY_DEFAULT: bool = true;

/// Pictures recorded on a render thread: ON with frame interpolation (as saved when GrimCodex
/// starts), which is where it pays: without interpolation the game's own 30 pictures a second
/// leave it nothing to gain. A `render-thread` file turns it on without interpolation, a
/// `no-render-thread` file (or `safe-drawing`) off.
const RENDER_THREAD: &str = "RUFFLE_RENDER_THREAD";

/// Switches that are only on with their file next to the exe.
const BY_FILE: [(&str, &str); 12] = [
    // A room-entry picture is not held for its new cached objects' shapes (see core's
    // `deferred_shapes::entry_hold`): they are drawn blank until done, as from 2026-10-28.
    ("no-entry-hold", "RUFFLE_NO_ENTRY_HOLD"),
    ("no-shared-shapes", "RUFFLE_NO_SHARED_SHAPES"),
    ("no-pass-merge", "RUFFLE_NO_PASS_MERGE"),
    ("slow-multiply", "RUFFLE_SLOW_MULTIPLY"),
    // (No `lean-pools` file: replacing Vulkan's command pools lost the graphics device on
    // 2026-11-14. `RUFFLE_LEAN_POOLS` is still read by the renderer, for experiments only.)
    // Flash-style edge smoothing (from the days it was a prototype; it is what AQW is drawn
    // with now, see `main`).
    ("flash-aa", "RUFFLE_FLASH_AA"),
    // The lean walks' check: everything is still walked, and what the lean walks would have
    // skipped wrongly is reported in the log ("LEAN VERIFY", and the "lean walks" line).
    ("lean-verify", "RUFFLE_LEAN_VERIFY"),
    // Lean render's check: the unchanged branches are walked as well and compared.
    ("lean-render-verify", "RUFFLE_LEAN_RENDER_VERIFY"),
    // The cached objects' check: once per frame, a cached object drawn from its kept picture
    // has its contents walked again (drawing nothing) and compared with what the picture was
    // drawn from; a picture that stays out of date is reported ("CACHE VERIFY", and the
    // "cache verify" line). See core's `self_check`.
    ("cache-verify", "RUFFLE_CACHE_VERIFY"),
    // Frame interpolation's check: every replayed in-between picture is walked as well and
    // compared ("REPLAY VERIFY", and the "replay verify" line).
    ("replay-verify", "RUFFLE_REPLAY_VERIFY"),
    ("render-thread", RENDER_THREAD),
    // The pick's check: every skipped branch is picked in full as well, and a difference is
    // reported in the log ("PICK MISMATCH", "PICK NOTE OUT OF DATE"); and its cost and counts
    // in the log.
    ("pick-verify", "RUFFLE_PICK_VERIFY"),
    ("pick-stats", "RUFFLE_PICK_STATS"),
];

/// The variables to set for the files next to the exe (`flag`) and the saved frame
/// interpolation setting: see `apply_drawing_switches`.
fn drawing_variables(flag: impl Fn(&str) -> bool, interpolation: bool) -> Vec<&'static str> {
    let mut vars = Vec::new();
    let safe = flag("safe-drawing");
    if safe {
        vars.extend(SAFE_DRAWING);
    }
    for (file, var, off) in DEFAULT_ON {
        // Its own file brings one back under `safe-drawing` (to find the one at fault).
        let by_default = !safe && (CAPTURE_SAFE_BY_DEFAULT || var != CAPTURE_SAFE);
        if !flag(off) && (flag(file) || by_default) {
            vars.push(var);
        }
    }
    // (Only where it has been tried: on Windows, with Vulkan and DirectX 12.)
    if interpolation && !safe && cfg!(windows) {
        vars.push(RENDER_THREAD);
    }
    for (file, var) in BY_FILE {
        if flag(file) && !vars.contains(&var) {
            vars.push(var);
        }
    }
    // The render thread counts on new shapes having their own uploads: never without them.
    if flag("no-render-thread") || !vars.contains(&"RUFFLE_SHAPE_UPLOADS") {
        vars.retain(|var| *var != RENDER_THREAD);
    }
    vars
}

/// Whether the render thread would be on after a restart with frame interpolation on, while
/// it is off now: then turning interpolation on only pays in full after that restart.
pub fn render_thread_needs_restart() -> bool {
    plays_aqw()
        && !ruffle_render_wgpu::render_thread::enabled()
        && drawing_variables(exe_flag, true).contains(&RENDER_THREAD)
}

/// Called in `main` before any other thread exists, when AQW is played. The speed-ups of
/// 2.0.0 (`DEFAULT_ON`) are turned on; a `safe-drawing` file next to the exe turns all the
/// speed-ups off (Ruffle's plain ways of drawing); `no-lean-scripts`, `no-lean-frames`,
/// `no-lean-render`, `no-page-blends`, `no-shape-uploads`, `no-pick-bounds`,
/// `no-shared-shapes`, `no-pass-merge` and `slow-multiply` turn single ones off (`no-atlas`,
/// `no-glow-batch` and `no-cache-steps` are checked while running).
pub fn apply_drawing_switches() {
    let mut set_here = Vec::new();
    for var in drawing_variables(exe_flag, saved_interpolation()) {
        // A value given from outside stays (`RUFFLE_LEAN_RENDER=every`, for tests).
        if std::env::var_os(var).is_none() {
            // SAFETY: called in `main`, before any other thread exists.
            unsafe { std::env::set_var(var, "1") };
            set_here.push(var);
        }
    }
    let _ = SET_HERE.set(set_here);
}

/// The variables `apply_drawing_switches` set in this process. A GrimCodex started again from
/// this one (see `start_again_now`) must not inherit them: it decides them again from its
/// own files and settings (frame interpolation may just have been turned on).
static SET_HERE: OnceLock<Vec<&'static str>> = OnceLock::new();

/// Whether shapes not drawn for a while have their GPU geometry freed (see
/// `app::memory_watch`). A `no-shape-eviction` file next to the exe turns it off.
/// How much shape geometry (MB) is kept before unused shapes are freed sooner than after
/// 10 minutes (see `app::memory_watch`): 256 MB, 128 MB on built-in graphics, whose memory
/// is the system's RAM. `RUFFLE_SHAPE_STORE_MB` sets it (0: always 10 minutes, as it was).
pub fn shape_store_mb() -> u64 {
    static OVERRIDE: std::sync::OnceLock<Option<u64>> = std::sync::OnceLock::new();
    if let Some(mb) = OVERRIDE.get_or_init(|| {
        std::env::var("RUFFLE_SHAPE_STORE_MB")
            .ok()
            .and_then(|mb| mb.trim().parse().ok())
    }) {
        return *mb;
    }
    // (Known once the graphics chip is: this is asked a minute into the session at the
    // earliest.)
    if BUILT_IN_GRAPHICS.get().is_some() {
        128
    } else {
        256
    }
}

pub fn shape_eviction_enabled() -> bool {
    static ENABLED: std::sync::OnceLock<bool> = std::sync::OnceLock::new();
    *ENABLED.get_or_init(|| {
        let enabled = !exe_flag("no-shape-eviction");
        if !enabled {
            tracing::info!(target: "ruffle_aqw_perf", "Shape eviction switched off");
        }
        enabled
    })
}

/// How long a frame waits for the shapes it draws for the first time before it's drawn
/// without those still being tessellated (see `deferred_shapes` in ruffle_core): one very
/// detailed armor shape took 60-85 ms, freezing the frame a room was entered in. A
/// `wait-for-shapes` file next to the exe waits for all of them (as before, for A/B);
/// `RUFFLE_SHAPE_WAIT_MS` sets another wait (testing).
pub fn shape_wait() -> Option<std::time::Duration> {
    if exe_flag("wait-for-shapes") {
        tracing::info!(target: "ruffle_aqw_perf", "Waiting for every new shape (wait-for-shapes)");
        return None;
    }
    let ms = std::env::var("RUFFLE_SHAPE_WAIT_MS")
        .ok()
        .and_then(|ms| ms.parse().ok())
        .unwrap_or(12);
    Some(std::time::Duration::from_millis(ms))
}

/// The speed-ups that are switched off, for the log (for a movie on the command line that is
/// all of `DEFAULT_ON` the run did not ask for).
pub fn drawing_switches_off() -> Vec<&'static str> {
    let old = SAFE_DRAWING
        .into_iter()
        .filter(|var| std::env::var_os(var).is_some());
    let new = DEFAULT_ON
        .into_iter()
        .filter(|(_, var, _)| std::env::var_os(var).is_none())
        .map(|(_, _, off)| off);
    old.chain(new).collect()
}

// --- Graphics memory ------------------------------------------------------------------------

/// The graphics chip GrimCodex draws with (PCI vendor and device id, from wgpu), to find it in
/// DXGI for `video_memory`.
static ADAPTER_IDS: std::sync::OnceLock<(u32, u32)> = std::sync::OnceLock::new();

#[cfg(not(windows))]
static VIDEO_ADAPTER: std::sync::OnceLock<wgpu::Adapter> = std::sync::OnceLock::new();

pub fn set_adapter_ids(vendor: u32, device: u32) {
    let _ = ADAPTER_IDS.set((vendor, device));
}

#[cfg(not(windows))]
pub fn set_video_memory_adapter(adapter: wgpu::Adapter) {
    let _ = VIDEO_ADAPTER.set(adapter);
}

#[cfg(windows)]
thread_local! {
    /// The chip `video_memory` asks (every few seconds), found once. Let go of at shutdown
    /// (`release_video_memory_adapter`): this thread's storage is freed last of all, when
    /// the graphics driver is already gone.
    static VIDEO_MEMORY_ADAPTER: std::cell::RefCell<
        Option<windows::Win32::Graphics::Dxgi::IDXGIAdapter3>,
    > = const { std::cell::RefCell::new(None) };
}

/// Lets go of the DXGI adapter `video_memory` holds, while closing.
pub fn release_video_memory_adapter() {
    #[cfg(windows)]
    VIDEO_MEMORY_ADAPTER.with(|cell| drop(cell.borrow_mut().take()));
}

/// How much of the graphics chip's own memory Windows lets this process use, and how much it
/// uses (bytes), whichever graphics API draws. Windows counts every GPU memory block GrimCodex
/// holds, used or not; past the budget it moves memory to system RAM, which is very slow.
#[cfg(windows)]
pub fn video_memory() -> Option<(u64, u64)> {
    use windows::Win32::Graphics::Dxgi::{
        CreateDXGIFactory1, DXGI_MEMORY_SEGMENT_GROUP_LOCAL, DXGI_QUERY_VIDEO_MEMORY_INFO,
        IDXGIAdapter1, IDXGIAdapter3, IDXGIFactory1,
    };
    use windows::core::Interface as _;
    if exiting() {
        return None;
    }
    let find = || -> Option<IDXGIAdapter3> {
        let (vendor, device) = *ADAPTER_IDS.get()?;
        // SAFETY: plain DXGI queries; every returned interface is reference counted.
        unsafe {
            let factory: IDXGIFactory1 = CreateDXGIFactory1().ok()?;
            for index in 0.. {
                let adapter: IDXGIAdapter1 = factory.EnumAdapters1(index).ok()?;
                let desc = adapter.GetDesc1().ok()?;
                if desc.VendorId == vendor && desc.DeviceId == device {
                    return adapter.cast().ok();
                }
            }
            None
        }
    };
    VIDEO_MEMORY_ADAPTER.with(|cell| {
        let mut cell = cell.borrow_mut();
        if cell.is_none() {
            *cell = find();
        }
        let adapter = cell.as_ref()?;
        let mut info = DXGI_QUERY_VIDEO_MEMORY_INFO::default();
        // SAFETY: a plain query on a live adapter.
        unsafe { adapter.QueryVideoMemoryInfo(0, DXGI_MEMORY_SEGMENT_GROUP_LOCAL, &mut info) }
            .ok()?;
        Some((info.Budget, info.CurrentUsage))
    })
}

#[cfg(not(windows))]
pub fn video_memory() -> Option<(u64, u64)> {
    VIDEO_ADAPTER
        .get()
        .and_then(ruffle_render_wgpu::backend::adapter_memory)
}

/// A smaller graphics memory budget to test the memory watch with on a big card: a file
/// `test-vram-mb.txt` next to the exe with a number of MB.
pub fn test_video_budget() -> Option<u64> {
    static BUDGET: std::sync::OnceLock<Option<u64>> = std::sync::OnceLock::new();
    *BUDGET.get_or_init(|| {
        let exe = std::env::current_exe().ok()?;
        let text = std::fs::read_to_string(exe.parent()?.join("test-vram-mb.txt")).ok()?;
        text.trim().parse::<u64>().ok()?.checked_mul(1 << 20)
    })
}

// --- "Quality Low" tip on built-in graphics -----------------------------------------------
//
// Built-in graphics run AQW several times faster on Quality Low (no edge smoothing): an Intel
// UHD 620 went from ~8 to a locked 30 FPS in a crowded room, and Iris Xe also drew white boxes
// at Medium/High. Many players never open AQW's Options. So when the game runs on built-in
// graphics at Medium/High and stays well below its frame rate for 15 seconds, GrimCodex tells the
// player once (per PC) how to switch. It never changes the setting itself: AQW keeps its own
// copy of it and re-applies that on login and in its Options, so only AQW's Options can change
// it cleanly.

/// The built-in graphics chip GrimCodex draws with, if it is one.
static BUILT_IN_GRAPHICS: std::sync::OnceLock<String> = std::sync::OnceLock::new();

static LOW_TIP_DONE: std::sync::atomic::AtomicBool = std::sync::atomic::AtomicBool::new(false);
static SLOW_WINDOWS: std::sync::atomic::AtomicU32 = std::sync::atomic::AtomicU32::new(0);
/// Perf windows seen (the test switch waits a while, so there's time to log in first).
static WINDOWS_SEEN: std::sync::atomic::AtomicU32 = std::sync::atomic::AtomicU32::new(0);

const LOW_TIP_MARKER: &str = "grimcodex-low-quality-tip-shown";

/// Called on the main thread after each 5-second perf window, with that window's drawn FPS.
/// `RUFFLE_TEST_LOW_PROMPT=1` shows the tip on any graphics, ~30 s after starting (testing).
pub fn low_quality_tick(
    player: &mut ruffle_core::Player,
    drawn_fps: f64,
    events: &winit::event_loop::EventLoopProxy<crate::custom_event::RuffleEvent>,
) {
    use ruffle_render::quality::StageQuality;
    use std::sync::atomic::Ordering;
    if LOW_TIP_DONE.load(Ordering::Relaxed) {
        return;
    }
    let windows_seen = WINDOWS_SEEN.fetch_add(1, Ordering::Relaxed) + 1;
    let test = std::env::var_os("RUFFLE_TEST_LOW_PROMPT").is_some();
    if test && windows_seen < 6 {
        return;
    }
    let Some(chip) = BUILT_IN_GRAPHICS
        .get()
        .cloned()
        .or_else(|| test.then(|| "test".to_string()))
    else {
        return;
    };
    let quality = player.quality();
    // Below 1 FPS drawn: minimized or hidden, not slow.
    let slow = drawn_fps >= 1.0 && drawn_fps < 0.8 * player.frame_rate();
    if quality == StageQuality::Low || !(slow || test) {
        SLOW_WINDOWS.store(0, Ordering::Relaxed);
        return;
    }
    if SLOW_WINDOWS.fetch_add(1, Ordering::Relaxed) + 1 < 3 && !test {
        return;
    }
    LOW_TIP_DONE.store(true, Ordering::Relaxed);
    // (The test switch shows it every time: it doesn't use the marker.)
    if !test {
        let Some(dir) = config_dir() else { return };
        let marker = dir.join(LOW_TIP_MARKER);
        if marker.exists() {
            return;
        }
        let _ = std::fs::create_dir_all(&dir);
        let _ = std::fs::write(&marker, &chip);
    }
    let quality_name = match quality {
        StageQuality::Medium => "Medium",
        _ => "High",
    };
    tracing::info!(
        "Suggesting Quality Low: {drawn_fps:.1} FPS drawn on {chip} at {quality_name}"
    );
    let _ = events.send_event(crate::custom_event::RuffleEvent::GrimCodexNotice(
        Notice::QualityLow {
            chip,
            quality: quality_name,
        },
    ));
}

// --- Performance mode offer ---------------------------------------------------------------
//
// The Quality tip above is worth the most on built-in graphics. Where the game is at Quality
// Low already and still stays well below its frame rate for 15 seconds, Performance mode is
// offered, once per PC, with a button that turns it on: Fast when the game runs below 60 % of
// its frame rate, Balanced otherwise. The right-click menu has it either way.

static PERFORMANCE_OFFER_DONE: std::sync::atomic::AtomicBool =
    std::sync::atomic::AtomicBool::new(false);
static PERFORMANCE_SLOW_WINDOWS: std::sync::atomic::AtomicU32 =
    std::sync::atomic::AtomicU32::new(0);
static PERFORMANCE_WINDOWS_SEEN: std::sync::atomic::AtomicU32 =
    std::sync::atomic::AtomicU32::new(0);

const PERFORMANCE_OFFER_MARKER: &str = "grimcodex-performance-offered";

/// Called on the main thread after each 5-second perf window, with that window's drawn FPS.
/// `RUFFLE_TEST_PERFORMANCE_OFFER=1` makes the offer on any graphics, ~30 s after starting
/// (testing).
pub fn performance_offer_tick(
    player: &mut ruffle_core::Player,
    drawn_fps: f64,
    events: &winit::event_loop::EventLoopProxy<crate::custom_event::RuffleEvent>,
) {
    use ruffle_render::quality::StageQuality;
    use std::sync::atomic::Ordering;
    if PERFORMANCE_OFFER_DONE.load(Ordering::Relaxed)
        || render_scale_percent() < DEFAULT_SCALE_PERCENT
    {
        return;
    }
    let windows_seen = PERFORMANCE_WINDOWS_SEEN.fetch_add(1, Ordering::Relaxed) + 1;
    let test = std::env::var_os("RUFFLE_TEST_PERFORMANCE_OFFER").is_some();
    if test && windows_seen < 6 {
        return;
    }
    let Some(chip) = BUILT_IN_GRAPHICS
        .get()
        .cloned()
        .or_else(|| test.then(|| "test".to_string()))
    else {
        return;
    };
    let rate = player.frame_rate();
    // Below 1 FPS drawn: minimized or hidden, not slow.
    let slow = drawn_fps >= 1.0 && drawn_fps < 0.8 * rate;
    if !(test || (slow && player.quality() == StageQuality::Low)) {
        PERFORMANCE_SLOW_WINDOWS.store(0, Ordering::Relaxed);
        return;
    }
    if PERFORMANCE_SLOW_WINDOWS.fetch_add(1, Ordering::Relaxed) + 1 < 3 && !test {
        return;
    }
    PERFORMANCE_OFFER_DONE.store(true, Ordering::Relaxed);
    // (The test switch offers it every time: it doesn't use the marker.)
    if !test {
        let Some(dir) = config_dir() else { return };
        let marker = dir.join(PERFORMANCE_OFFER_MARKER);
        if marker.exists() {
            return;
        }
        let _ = std::fs::create_dir_all(&dir);
        let _ = std::fs::write(&marker, &chip);
    }
    let level = if drawn_fps < 0.6 * rate {
        Performance::Fast
    } else {
        Performance::Balanced
    };
    tracing::info!(
        "Offering Performance mode ({level:?}): {drawn_fps:.1} FPS drawn on {chip} at Quality Low"
    );
    let _ = events.send_event(crate::custom_event::RuffleEvent::GrimCodexNotice(
        Notice::PerformanceMode { chip, level },
    ));
}

// --- Built-in graphics tip ----------------------------------------------------------------

/// GrimCodex asks for the fast graphics card, but on laptops the graphics driver's or Windows'
/// per-program setting can still put it on the built-in graphics, which is many times slower.
/// If that happened and the PC has a dedicated card, says so (once) and how to switch.
pub fn check_gpu_choice(
    window: Arc<Window>,
    events: winit::event_loop::EventLoopProxy<crate::custom_event::RuffleEvent>,
    chosen: &wgpu::AdapterInfo,
    power: wgpu::PowerPreference,
) {
    if chosen.device_type == wgpu::DeviceType::IntegratedGpu {
        let _ = BUILT_IN_GRAPHICS.set(chosen.name.clone());
    }
    // The tip below is about Windows' per-program graphics setting, which macOS doesn't have.
    // (The Quality tip for built-in graphics still applies on macOS; it uses the chip above.)
    if cfg!(target_os = "macos") {
        return;
    }
    // `RUFFLE_TEST_GPU_TIP=1` shows the tip whenever the PC has a dedicated card (testing).
    let test = std::env::var_os("RUFFLE_TEST_GPU_TIP").is_some();
    if !test
        && (chosen.device_type != wgpu::DeviceType::IntegratedGpu
            || power != wgpu::PowerPreference::HighPerformance)
    {
        return;
    }
    let chosen_name = chosen.name.clone();
    let _ = std::thread::Builder::new()
        .name("gpu check".to_string())
        .spawn(move || {
            // DirectX lists every graphics card; Vulkan can hide one a per-program setting
            // turned off for GrimCodex.
            let backends = if cfg!(windows) {
                wgpu::Backends::DX12
            } else {
                wgpu::Backends::VULKAN
            };
            let instance = wgpu::Instance::new(wgpu::InstanceDescriptor {
                backends,
                ..wgpu::InstanceDescriptor::new_without_display_handle()
            });
            let Some(dedicated) = futures::executor::block_on(instance.enumerate_adapters(backends))
                .into_iter()
                .map(|adapter| adapter.get_info())
                .find(|info| info.device_type == wgpu::DeviceType::DiscreteGpu)
            else {
                return;
            };
            tracing::warn!(
                "Running on the built-in graphics ({chosen_name}) although this PC has {}",
                dedicated.name
            );
            add_title_note("built-in graphics, slower");
            window.set_title(&window_title());

            // (The test switch shows it every time: it doesn't use the marker.)
            if !test {
                let Some(dir) = config_dir() else { return };
                let marker = dir.join("grimcodex-gpu-tip-shown");
                if marker.exists() {
                    return;
                }
                let _ = std::fs::create_dir_all(&dir);
                let _ = std::fs::write(&marker, &dedicated.name);
            }
            let _ = events.send_event(crate::custom_event::RuffleEvent::GrimCodexNotice(
                Notice::BuiltInGraphics {
                    chosen: chosen_name,
                    dedicated: dedicated.name,
                },
            ));
        });
}

// --- New version notice -------------------------------------------------------------------

pub fn spawn_update_check(
    _window: Arc<Window>,
    _events: winit::event_loop::EventLoopProxy<crate::custom_event::RuffleEvent>,
) {
    // External GitHub update check disabled for GrimCodex Ruffle.
}

pub fn open_releases_page() {}

const UPDATE_SKIPPED_FILE: &str = "grimcodex-update-notified";

pub fn skip_update(version: &str) {
    let Some(dir) = config_dir() else {
        return;
    };
    let _ = std::fs::create_dir_all(&dir);
    let _ = std::fs::write(dir.join(UPDATE_SKIPPED_FILE), version);
}

const NO_UPDATE_REMINDERS_FILE: &str = "grimcodex-no-update-reminders";

pub fn update_reminders() -> bool {
    false
}

pub fn set_update_reminders(on: bool) {
    let Some(dir) = config_dir() else {
        return;
    };
    let path = dir.join(NO_UPDATE_REMINDERS_FILE);
    if on {
        let _ = std::fs::remove_file(path);
    } else {
        let _ = std::fs::create_dir_all(&dir);
        let _ = std::fs::write(path, "off\n");
    }
}

/// "v1.0.2" / "1.0.2" -> (1, 0, 2); missing parts are 0.
#[cfg_attr(not(test), allow(dead_code))]
fn parse_version(text: &str) -> Option<(u32, u32, u32)> {
    let mut parts = text.trim().trim_start_matches('v').split('.');
    let mut next = || -> Option<u32> { parts.next().map_or(Some(0), |p| p.parse().ok()) };
    Some((next()?, next()?, next()?))
}

#[cfg(test)]
mod tests {
    use super::parse_version;

    #[test]
    fn performance_mode_is_read_back_as_it_was_saved() {
        use super::{DEFAULT_SCALE_PERCENT, Performance, parse_saved_scale_percent};
        assert_eq!(parse_saved_scale_percent("fast\n"), 70);
        assert_eq!(parse_saved_scale_percent("balanced"), 85);
        assert_eq!(parse_saved_scale_percent("off"), 100);
        assert_eq!(parse_saved_scale_percent("82%"), 82);
        // Anything else falls back to the default scale percentage.
        assert_eq!(parse_saved_scale_percent(""), DEFAULT_SCALE_PERCENT);
        assert_eq!(parse_saved_scale_percent("fastest"), DEFAULT_SCALE_PERCENT);
        for level in [Performance::Off, Performance::Balanced, Performance::Fast] {
            assert_eq!(Performance::from_percent(level.percent()), level);
        }
        assert_eq!(Performance::Off.percent(), 100);
        assert!(Performance::Balanced.percent() < Performance::Off.percent());
        assert!(Performance::Fast.percent() < Performance::Balanced.percent());
    }

    #[test]
    fn versions() {
        assert_eq!(parse_version("v1.0.2"), Some((1, 0, 2)));
        assert_eq!(parse_version("1.1"), Some((1, 1, 0)));
        assert_eq!(parse_version("v2"), Some((2, 0, 0)));
        assert_eq!(parse_version("v1.0-beta"), None);
        assert!(parse_version("v1.0.10") > parse_version("1.0.9"));
    }

    const NEW: [&str; 11] = [
        "RUFFLE_LEAN_SCRIPTS",
        "RUFFLE_LEAN_FRAMES",
        "RUFFLE_LEAN_RENDER",
        "RUFFLE_PAGE_BLENDS",
        "RUFFLE_SHAPE_UPLOADS",
        "RUFFLE_SHAPE_BUDGET",
        "RUFFLE_PICK_BOUNDS",
        "RUFFLE_SHARP_SNAPSHOTS",
        "RUFFLE_EARLY_SCRIPTS",
        "RUFFLE_CAPTURE_SAFE",
        "RUFFLE_CACHE_REDUCTION",
    ];

    const THREAD: &str = super::RENDER_THREAD;

    /// `NEW` as shipped (`capture-safe` may be off by default).
    fn on_by_default() -> Vec<&'static str> {
        NEW.into_iter()
            .filter(|var| super::CAPTURE_SAFE_BY_DEFAULT || *var != super::CAPTURE_SAFE)
            .collect()
    }

    /// Without frame interpolation.
    fn variables(files: &[&str]) -> Vec<&'static str> {
        super::drawing_variables(|name| files.contains(&name), false)
    }

    fn interpolating(files: &[&str]) -> Vec<&'static str> {
        super::drawing_variables(|name| files.contains(&name), true)
    }

    #[test]
    fn speed_ups_are_on_without_any_file() {
        assert_eq!(variables(&[]), on_by_default());
    }

    #[test]
    fn a_no_file_turns_one_speed_up_off() {
        let vars = variables(&["no-lean-render"]);
        assert!(!vars.contains(&"RUFFLE_LEAN_RENDER"));
        assert_eq!(vars.len(), on_by_default().len() - 1);
        // Also against the file that used to turn it on (the dev install has those).
        let vars = variables(&["lean-render", "no-lean-render"]);
        assert!(!vars.contains(&"RUFFLE_LEAN_RENDER"));
    }

    #[test]
    fn capture_safe_follows_its_files() {
        assert_eq!(
            variables(&[]).contains(&super::CAPTURE_SAFE),
            super::CAPTURE_SAFE_BY_DEFAULT
        );
        assert!(variables(&["capture-safe"]).contains(&super::CAPTURE_SAFE));
        assert!(!variables(&["no-capture-safe"]).contains(&super::CAPTURE_SAFE));
        assert!(!variables(&["capture-safe", "no-capture-safe"]).contains(&super::CAPTURE_SAFE));
    }

    #[test]
    fn cache_reduction_follows_its_files() {
        const VAR: &str = "RUFFLE_CACHE_REDUCTION";
        assert!(variables(&[]).contains(&VAR));
        assert!(!variables(&["no-cache-reduction"]).contains(&VAR));
        assert!(!variables(&["safe-drawing"]).contains(&VAR));
        assert!(variables(&["safe-drawing", "cache-reduction"]).contains(&VAR));
    }

    #[test]
    fn safe_drawing_turns_them_all_off() {
        assert_eq!(variables(&["safe-drawing"]), super::SAFE_DRAWING);
        // One can be brought back, to find the one at fault.
        let vars = variables(&["safe-drawing", "page-blends"]);
        assert!(vars.contains(&"RUFFLE_PAGE_BLENDS"));
        assert_eq!(vars.len(), super::SAFE_DRAWING.len() + 1);
    }

    #[test]
    fn the_render_thread_follows_frame_interpolation() {
        assert!(!variables(&[]).contains(&THREAD));
        // (Only on Windows so far.)
        assert_eq!(interpolating(&[]).contains(&THREAD), cfg!(windows));
        assert_eq!(
            interpolating(&[]).len(),
            on_by_default().len() + usize::from(cfg!(windows))
        );
        // Its files: on without interpolation, off with it.
        assert!(variables(&["render-thread"]).contains(&THREAD));
        assert!(!interpolating(&["no-render-thread"]).contains(&THREAD));
        assert!(!interpolating(&["render-thread", "no-render-thread"]).contains(&THREAD));
        assert!(!interpolating(&["safe-drawing"]).contains(&THREAD));
        // Listed once with both the setting and the file.
        let vars = interpolating(&["render-thread"]);
        assert_eq!(vars.iter().filter(|var| **var == THREAD).count(), 1);
    }

    #[test]
    fn the_render_thread_is_never_on_without_the_shape_uploads() {
        for files in [
            &["render-thread", "no-shape-uploads"][..],
            &["render-thread", "safe-drawing"][..],
            &["no-shape-uploads"][..],
        ] {
            for vars in [variables(files), interpolating(files)] {
                assert!(!vars.contains(&THREAD), "{files:?}");
                assert!(!vars.contains(&"RUFFLE_SHAPE_UPLOADS"), "{files:?}");
            }
        }
    }

    #[test]
    fn the_dev_install_keeps_what_it_has() {
        let vars = variables(&[
            "flash-aa",
            "page-blends",
            "pick-bounds",
            "pick-stats",
            "lean-scripts",
            "lean-frames",
            "lean-render",
            "shape-uploads",
            "render-thread",
            // (No longer a switch file: it lost the graphics device on 2026-11-14.)
            "lean-pools",
        ]);
        for var in on_by_default().into_iter().chain([
            "RUFFLE_FLASH_AA",
            "RUFFLE_PICK_STATS",
            "RUFFLE_RENDER_THREAD",
        ]) {
            assert_eq!(vars.iter().filter(|v| **v == var).count(), 1, "{var}");
        }
        assert!(!vars.contains(&"RUFFLE_LEAN_POOLS"));
        assert_eq!(vars.len(), on_by_default().len() + 3);
    }
}

#[cfg(all(test, windows))]
mod intel_tests {
    /// Prints what the Intel check sees on this PC (run with `--nocapture`).
    #[test]
    fn intel_graphics_on_this_pc() {
        for low_power in [false, true] {
            let start = std::time::Instant::now();
            let result = super::intel_graphics(low_power);
            println!(
                "low_power={low_power}: {result:?} ({:.1} ms)",
                start.elapsed().as_secs_f64() * 1000.0
            );
        }
    }
}
