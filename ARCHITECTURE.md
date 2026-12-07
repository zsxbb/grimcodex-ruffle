# Architecture: GrimCodex Ruffle

Technical architecture overview of **GrimCodex Ruffle** — a single-process x64 desktop application combining the **Grimlite Li x CODEX** WinForms client (`grim/`) with an AQW-tuned **Ruffle** engine (`engine/`) via **In-Process C FFI**, with no Adobe Flash ActiveX and no separate child engine process.

---

## 1. High-Level Overview (Single-Process x64 + In-Memory FFI)

```text
+-------------------------------------------------------------------------+
| GrimCodex Ruffle.exe (C# WinForms, .NET Framework 4.7.2, x64)           |
|   Bot, OptionsManager, Maid, CODEX Tools, Proxy/Packets, CodexBank,     |
|   SuperLagKillerOverlay (HUD), Voice Chat, Auto-Updater, Plugins        |
|                                                                         |
|   +-----------------------------------------------------------------+   |
|   | Root.gameContainer -> ruffleHost (Panel, parent HWND)           |   |
|   |   +---------------------------------------------------------+   |   |
|   |   | runtime\grimcodex_engine.dll (Rust x64 cdylib)          |   |   |
|   |   |  - Loaded in-memory via LoadLibraryW                    |   |   |
|   |   |  - Dedicated engine thread (4 MB stack, winit loop)     |   |   |
|   |   |  - WS_CHILD borderless HWND (DX12 default / Vulkan)     |   |   |
|   |   |  - Loads Loader\grimoire.swf (--base exeDir)            |   |   |
|   |   |  - Spoof URL: https://game.aq.com/game/                 |   |   |
|   |   +----------------------------^----------------------------+   |   |
|   +--------------------------------|--------------------------------+   |
|                                    |                                    |
|       In-Process C FFI (P/Invoke, zero Named Pipe overhead)             |
|       - C# -> Rust : GrimCodex-FFI thread (serialized P/Invoke)         |
|       - Rust -> C# : ExtCallCallback -> ExternalCallWorkerLoop          |
|                                    |                                    |
|                 IFlashBridge -> RuffleFlashBridge                       |
+-------------------------------------------------------------------------+
```

### Core Architectural Properties
1. **Single-Process x64 (Zero IPC Process Overhead):** Both the WinForms client and the Rust engine (`runtime\grimcodex_engine.dll`) run inside the same 64-bit process. `ExternalInterface` calls pass directly through in-memory C FFI with significantly lower latency than cross-process Named Pipes.
2. **Threading Model & Win32 Deadlock Prevention:**
   - **Engine Thread (`grimcodex-engine`):** runs the `winit` event loop, `ruffle_core` runtime, and `wgpu` renderer (plus optional *render* and *present* threads when Frame Interpolation is enabled).
   - **FFI Thread (`GrimCodex-FFI`):** a dedicated C# thread that serializes native P/Invoke calls off the `.NET ThreadPool`. When the UI thread issues a synchronous call (`CallFunctionJson`), it waits with `MsgWaitForMultipleObjects` (`QS_SENDMESSAGE`) to prevent cross-thread `WS_CHILD` HWND deadlocks.
   - **ExternalCall Worker (`ExternalCallWorkerLoop`):** high-frequency callbacks (`packetFromServer`, `packetFromClient`, `pext`) are processed off the WinForms UI thread so the top menu bar and window controls stay responsive during long sessions.
3. **CLR-Safe Memory Allocator:** `grimcodex_engine.dll` uses the **Windows System Allocator** (`CountingAlloc` wrapping `std::alloc::System`) to avoid static TLS collisions with .NET CLR and ThreadPool threads.
4. **HiDPI, Focus, & Swapchain-Safe Resize:** Resizes are handled asynchronously via `GrimIpcCommand::Resize` → `sync_embedded_size` (parent physical `GetClientRect` + `SetWindowPos`). Clicking the game surface calls `focus_embedded()`, and stale mouse captures are automatically released (`release_embedded_capture_if_idle`) so host toolbar clicks are never stolen.

---

## 2. C FFI Interface (`grim_ffi.rs` ↔ `RuffleFlashBridge.cs`)

All native entry points are exported from `engine/ruffle/desktop/src/grim_ffi.rs` and consumed by `grim/Grimoire/Tools/FlashBridge/RuffleFlashBridge.cs`:

| C FFI Function | Direction | Purpose |
|---|---|---|
| `grim_engine_start(...)` | C# → Rust | Starts the engine thread, embeds a borderless `WS_CHILD` HWND inside `parent_hwnd`, and registers `on_ready` & `on_ext_call` callbacks. |
| `grim_engine_call(handle, name, args_json, timeout_ms)` | C# → Rust | Synchronously invokes an ActionScript callback and returns a UTF-8 JSON string (freed via `grim_engine_free_string`). |
| `grim_engine_call_fire_and_forget(handle, name, args_json)` | C# → Rust | Invokes an ActionScript callback asynchronously without waiting for a return value. |
| `grim_engine_resize(handle, width, height)` | C# → Rust | Synchronizes the embedded `WS_CHILD` HWND and swapchain dimensions with the host panel. |
| `grim_engine_set_quality(handle, quality)` | C# → Rust | Sets stage rendering quality (`low`, `medium`, `high`, `best`). |
| `grim_engine_set_low_resource(handle, enabled)` | C# → Rust | Toggles **Super Lag Killer** (suspends Flash GPU rendering and triggers thorough memory cleanup when enabled). |
| `grim_engine_set_minimized(handle, minimized)` | C# → Rust | Forwards host WinForms minimize / hide-to-tray state so GPU rendering and frame interpolation fully pause (`~0%` GPU). |
| `grim_engine_free_memory(handle, thorough)` | C# → Rust | Triggers engine memory cleanup (shape eviction, idle GPU texture trim, heap compaction, plus full SWF library GC & working-set trim when `thorough != 0`). |
| `grim_engine_alloc_string(bytes, len)` / `grim_engine_free_string(ptr)` | C# ↔ Rust | Safe Rust-owned string allocation/deallocation for synchronous host return values (e.g., `modifyServers`). |
| `grim_engine_shutdown(handle)` | C# → Rust | Cleanly shuts down the engine event loop and releases the handle. |

> **Note:** Legacy Named Pipe transport remains in `engine/ruffle/desktop/src/grim_ipc.rs` for standalone (`--ipc-pipe`) compatibility, while the main client runs exclusively over in-process FFI.

---

## 3. SWF Asset Pipeline, Memory Management, & Resource Control

### A. SWF Asset Resolution (`navigator.rs`)
Every cacheable static `GET` request (`.swf`, `.png`, `.jpg`, `.mp3`, etc.) follows a strict priority order:
1. **Local SWF Overrides (`Mods/overrides.cfg`):** handled by `frontend-utils/src/backends/navigator/mods.rs` (`resolve_swf_override`) — local modded assets always take precedence.
2. **Disk HTTP Cache (`http_cache.rs`):** stores validated assets under `%LOCALAPPDATA%\ruffle\swf-cache` (**256 MB** cap, auto-pruned to 200 MB, conditional `ETag` / `If-Modified-Since` → `304 Not Modified`, serviced by a single `swf-cache-io` worker thread). Can be disabled by placing a `no-http-cache` file next to the executable.
3. **Network Fetch (`reqwest`):** falls back to the game server on cache miss or stale content change.

### B. RAM Optimization & Memory Cleanup
- **SWF Buffer Deduplication (`ruffle_common::tag_utils::shared_movie_data`):** identical decompressed SWF buffers (e.g., gear/armor/cape files shared by multiple players in a room) are deduplicated via a `Weak<Vec<u8>>` pool with byte-exact verification.
- **Shared Shape Parses (`display_object::graphic::shared_shapes`):** identical `DefineShape` tags share parsed `swf::Shape` structures via `Weak<swf::Shape>`.
- **Unused SWF Library GC (`core/src/library.rs`):** `Library::sweep_movie_libraries` tests ~50% of loaded AS3 movie libraries (at least 64) per GC cycle to reclaim libraries no longer referenced by live game objects.
- **Periodic Shape Eviction & VRAM Pressure (`desktop/src/app.rs`):**
  - Every **60 seconds**, `memory_watch` evicts shape tessellations that have not been drawn recently (10 min default, accelerated to 3 min / 2 min above 256 MB, or 128 MB on integrated GPUs).
  - Above 85% VRAM budget, `memory_pressure` activates, evicting shapes (> 2 min) and trimming idle GPU textures (`aqw_trim_memory`) until usage stays below 65% for 1 minute.
  - When a user-configured **Memory Limit** is active (right-click menu → Memory Limit), `memory_watch` evicts unused shapes (> 30 s), trims idle GPU textures, and runs `HeapCompact` at most every 20 seconds (backing off up to 5 minutes if the active scene requires more memory).
- **Thorough Memory Cleanup (`Clean RAM` / Super Lag Killer / 3-Minute Minimized Trim):**
  - Runs `free_unused_libraries_now()` (two full GC cycles), shape eviction (> 30 s), `aqw_trim_memory()`, `memory_split::compact_heaps(true)` (`HeapCompact` across all Windows heaps + `SetProcessWorkingSetSize(-1, -1)`), and `.NET GC.Collect()` during the 3-minute periodic loop in `Root.cs` (only active while minimized or in Super Lag Killer mode so active gameplay stays stutter-free).
- **Lean Runtime Diagnostics:** 5-second perf logging and 60-second full display-tree/heap scans (`ruffle_aqw_perf`) are disabled by default (`warn`) to prevent `ruffle.log` growth and periodic micro-stutters; re-enable anytime by placing a `perf-log` or `verbose-log` flag file next to the executable.

### C. Graphics & Super Lag Killer
- **DirectX 12 Default + Auto-Fallback:** defaults to DX12 on Windows for lower driver memory overhead, with automatic fallback to Vulkan if a startup driver crash is detected (`grimcodex-dx12-crashed.txt` / `grimcodex-vulkan-crashed.txt`).
- **Super Lag Killer Live HUD (`SuperLagKillerOverlay.cs`):** hides the embedded game surface, suspends Flash GPU rendering (`grim_engine_set_low_resource(1)`), triggers immediate memory cleanup, and displays a lightweight live HUD (player, class, map/cell, HP/MP, target, and searchable inventory/temp items) that automatically pauses while minimized.

---

## 4. Packet Pipeline, Botting, & Client Subsystems (`grim/`)

1. **Packet Pipeline (`RuffleFlashBridge` → `Flash` → `Proxy`):**
   - `BuildExternalCallArgs` uses a direct fast path for single-string arguments (skipping XML serialization/parsing round-trips on virtually all calls).
   - `Proxy.DispatchServerMessage` parses incoming JSON once and passes the parsed `JsonMessage` directly to `Flash.ProcessPacketFromServer` (eliminating duplicate `JObject.Parse` overhead).
   - Handler registries in `Proxy.cs` and player dictionaries in `World.cs` use locking, snapshot iteration, and duplicate-registration guards for thread safety.
   - Leak protection: `Configuration.LastAuraMessages` is capped at 64 entries (thread-safe), and `LogForm`, `PacketTamperer`, and `PacketLogger` automatically trim text past 200,000 characters.
2. **OptionsManager & Botting:**
   - `OptionsManager` starts automatically on launch (waiting cleanly for login) and skips periodic `Player.IsLoggedIn` FFI polling whenever all loop-driven options are disabled.
3. **`/join` Autocomplete (`join_autocomplete.rs` + `CodexBankManager.cs`):**
   - `data/locations_mapnames.csv` is synced weekly from the AQW Wiki via GitHub Actions (`.github/workflows/update-locations.yml`), fetched lightly by the client using `ETag` (`304 Not Modified`), and hot-reloaded in the Rust engine with zero restart.
4. **Auto-Updater & CodexBank (`CodexBankManager.cs` + `AppUpdateDialog.cs`):**
   - Checks `grim/CodexBank/manifest.json` on `main` for app updates (`GrimCodex.Ruffle.exe`) and SHA-256 verified engine updates (`grimcodex-engine.zip` → `runtime\grimcodex_engine.dll`), applying both atomically via `update_apply.bat` without overwriting local configs or bot scripts.

---

## 5. Repository Layout & Build Pipeline

- `engine/ruffle/` — AQW-customized Ruffle fork (`core`, `core/common`, `render/wgpu`, `frontend-utils`, `desktop` → `grimcodex_engine.dll`).
- `grim/` — x64 C# WinForms client (`GrimCodex Ruffle.exe`), `CodexBank/` scripts, and `manifest.json`.
- `data/` — `locations_mapnames.csv` dataset for `/join` autocomplete.
- `Mods/` — Local SWF override configuration (`overrides.cfg`).
- `scripts/` — Data synchronization utilities (`update_locations.py`).
- `build.ps1` & `.github/workflows/release.yml` — Single-source version sync (`VERSION`), x64 PGO Rust + MSBuild C# compilation, unified `dist/` assembly, and automated GitHub Releases (`manifest.json` `app_version` and `engine_dll_sha256` are synced to `main` only after release artifacts are published).
