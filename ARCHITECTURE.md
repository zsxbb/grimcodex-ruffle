# Arsitektur: GrimCodex Ruffle

Dokumen teknis arsitektur **GrimCodex Ruffle** — aplikasi desktop tunggal (x64, single-process) yang menggabungkan client WinForms **Grimlite Li x CODEX** (`grim/`) dengan engine **Ruffle** kustom AQW (`engine/`) melalui **In-Process C FFI**, tanpa Adobe Flash ActiveX dan tanpa proses anak terpisah.

---

## 1. Gambaran Besar (Single-Process x64 + In-Memory FFI)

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
|   |   |  - Load Loader\grimoire.swf (--base exeDir)             |   |   |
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

### Karakteristik Utama Arsitektur
1. **Single-Process x64 (Zero IPC Process Overhead):** UI WinForms dan engine Rust (`runtime\grimcodex_engine.dll`) hidup di dalam satu proses x64 yang sama. Panggilan `ExternalInterface` berjalan langsung di memori via C FFI dengan latensi jauh lebih rendah dibanding Named Pipe antar-proses.
2. **Thread Model & Anti-Deadlock Win32:**
   - **Engine Thread (`grimcodex-engine`):** menjalankan event loop `winit`, runtime `ruffle_core`, dan rendering `wgpu` (plus *render thread* dan *present thread* opsional saat Frame Interpolation aktif).
   - **FFI Thread (`GrimCodex-FFI`):** satu thread khusus di sisi C# untuk men-serialize seluruh panggilan P/Invoke tanpa membebani `ThreadPool`. Ketika UI thread melakukan panggilan sinkron (`CallFunctionJson`), penungguan memakai `MsgWaitForMultipleObjects` (`QS_SENDMESSAGE`) agar tidak deadlock dengan pesan lintas-thread `WS_CHILD`.
   - **ExternalCall Worker (`ExternalCallWorkerLoop`):** event berfrekuensi tinggi (`packetFromServer`, `packetFromClient`, `pext`) diproses di worker thread terpisah agar top bar dan tombol window WinForms tidak pernah freeze.
3. **Allocator Aman di Host .NET CLR:** `grimcodex_engine.dll` memakai **Windows System Allocator** (`CountingAlloc` membungkus `std::alloc::System`) agar tidak bentrok TLS dengan thread CLR/worker .NET.
4. **HiDPI, Focus, & Swapchain-Safe Resize:** Resize diproses asinkron melalui `GrimIpcCommand::Resize` → `sync_embedded_size` (`GetClientRect` parent + `SetWindowPos`), klik pada area game memanggil `focus_embedded()`, dan mouse capture yang nyangkut otomatis dilepas (`release_embedded_capture_if_idle`) agar toolbar WinForms tetap responsif.

---

## 2. Antarmuka C FFI (`grim_ffi.rs` ↔ `RuffleFlashBridge.cs`)

Seluruh kontrak native diekspor oleh `engine/ruffle/desktop/src/grim_ffi.rs` dan dipanggil dari `grim/Grimoire/Tools/FlashBridge/RuffleFlashBridge.cs`:

| Fungsi C FFI | Arah | Fungsi |
|---|---|---|
| `grim_engine_start(...)` | C# → Rust | Memulai thread engine, membuat `WS_CHILD` HWND di dalam `parent_hwnd`, dan mendaftarkan callback `on_ready` & `on_ext_call`. |
| `grim_engine_call(handle, name, args_json, timeout_ms)` | C# → Rust | Memanggil callback ActionScript secara sinkron dan mengembalikan hasil JSON UTF-8 (dibebaskan via `grim_engine_free_string`). |
| `grim_engine_call_fire_and_forget(handle, name, args_json)` | C# → Rust | Memanggil callback ActionScript tanpa menunggu hasil. |
| `grim_engine_resize(handle, width, height)` | C# → Rust | Menyelaraskan ukuran `WS_CHILD` HWND dan swapchain dengan panel host. |
| `grim_engine_set_quality(handle, quality)` | C# → Rust | Mengubah kualitas render stage (`low`, `medium`, `high`, `best`). |
| `grim_engine_set_low_resource(handle, enabled)` | C# → Rust | Mengaktifkan/mematikan **Super Lag Killer** (menjeda Flash GPU render dan langsung memicu pembersihan memori penuh saat aktif). |
| `grim_engine_set_minimized(handle, minimized)` | C# → Rust | Meneruskan status minimize / hide-to-tray WinForms ke engine agar rendering dan frame interpolation berhenti total (`~0%` GPU). |
| `grim_engine_free_memory(handle, thorough)` | C# → Rust | Memicu pembersihan memori engine (evict shape, trim GPU texture, heap compaction, serta full SWF library GC + working-set trim bila `thorough != 0`). |
| `grim_engine_alloc_string(bytes, len)` / `grim_engine_free_string(ptr)` | C# ↔ Rust | Alokasi & dealokasi aman untuk string return sinkron dari callback C# ke Rust (mis. `modifyServers`). |
| `grim_engine_shutdown(handle)` | C# → Rust | Menghentikan event loop engine dengan bersih dan membebaskan handle. |

> **Catatan:** Transport Named Pipe legacy masih dipertahankan di `engine/ruffle/desktop/src/grim_ipc.rs` untuk kompatibilitas mode standalone (`--ipc-pipe`), namun aplikasi utama sepenuhnya menggunakan jalur in-process FFI.

---

## 3. Pipeline Aset SWF, Memori, & Resource Control

### A. Resolusi Aset SWF (`navigator.rs`)
Setiap request `GET` aset statis (`.swf`, `.png`, `.jpg`, `.mp3`, dll.) melewati urutan prioritas:
1. **Local SWF Override (`Mods/overrides.cfg`):** ditangani oleh `frontend-utils/src/backends/navigator/mods.rs` (`resolve_swf_override`) — mod lokal selalu menang.
2. **Disk HTTP Cache (`http_cache.rs`):** menyimpan aset tervalidasi di `%LOCALAPPDATA%\ruffle\swf-cache` (batas **256 MB**, prune otomatis ke 200 MB, revalidasi `ETag` / `If-Modified-Since` → `304 Not Modified`, dikerjakan di 1 background I/O thread `swf-cache-io`). Dapat dimatikan dengan file `no-http-cache` di samping exe.
3. **Network Fetch (`reqwest`):** fallback ke server game apabila cache miss atau stale berubah.

### B. Optimasi RAM & Pembersihan Memori
- **Deduplikasi Buffer SWF (`ruffle_common::tag_utils::shared_movie_data`):** buffer SWF terdekompresi yang identik (mis. gear/armor/cape sama yang dipakai banyak pemain) di-share lewat pool `Weak<Vec<u8>>` dengan verifikasi byte-exact.
- **Deduplikasi Shape Parse (`display_object::graphic::shared_shapes`):** tag `DefineShape` yang identik di-share lewat `Weak<swf::Shape>`.
- **GC Library SWF Tidak Terpakai (`core/src/library.rs`):** `Library::sweep_movie_libraries` menguji ~50% library SWF AS3 (minimal 64) setiap siklus GC untuk membebaskan SWF yang sudah tidak direferensikan objek aktif.
- **Periodic Shape Eviction & VRAM Pressure (`desktop/src/app.rs`):**
  - Setiap **60 detik**, `memory_watch` membuang tessellation shape yang tidak digambar (setelah 10 menit, dipercepat ke 3 menit / 2 menit jika ukuran store melebihi batas 256 MB atau 128 MB pada iGPU).
  - Saat VRAM > 85% budget, engine mengaktifkan `memory_pressure`, memangkas shape (> 2 menit), dan melepas idle GPU textures (`aqw_trim_memory`) hingga VRAM turun di bawah 65% selama 1 menit.
  - Jika user mengaktifkan **Memory Limit** (klik kanan → Memory Limit), `memory_watch` memangkas shape (> 30 detik), idle GPU textures, dan memanggil `HeapCompact` setiap minimal 20 detik (dengan backoff hingga 5 menit).
- **Thorough Memory Cleanup (`Clean RAM` / Super Lag Killer / Minimize 3-Menitan):**
  - Menjalankan `free_unused_libraries_now()` (2 siklus GC penuh), evict shape (> 30 detik), `aqw_trim_memory()`, `memory_split::compact_heaps(true)` (`HeapCompact` semua Windows heap + `SetProcessWorkingSetSize(-1, -1)`), serta `.NET GC.Collect()` pada loop 3 menitan di `Root.cs` (hanya aktif saat window di-minimize atau Super Lag Killer menyala agar gameplay aktif bebas stutter).
- **Lean Diagnostics:** Logging perf 5-detikan dan display-tree/heap scan 60-detikan (`ruffle_aqw_perf`) mati secara default (`warn`) untuk mencegah bloat `ruffle.log` dan micro-stutter; dapat diaktifkan kapan saja dengan menaruh file kosong `perf-log` atau `verbose-log` di samping executable.

### C. Graphics & Super Lag Killer
- **DirectX 12 Default + Auto-Fallback:** di Windows menggunakan DX12 secara default (hemat memori driver), otomatis fallback ke Vulkan jika crash driver terdeteksi saat startup (`grimcodex-dx12-crashed.txt` / `grimcodex-vulkan-crashed.txt`).
- **Super Lag Killer Live HUD (`SuperLagKillerOverlay.cs`):** saat aktif, panel game disembunyikan, Flash GPU render dihentikan (`grim_engine_set_low_resource(1)`), memori dibersihkan, dan overlay HUD ringan menampilkan status player, class, map/cell, HP/MP, target, serta pencarian inventory/temp items (otomatis ikut pause saat window di-minimize).

---

## 4. Pipeline Paket, Bot, & Fitur Client (`grim/`)

1. **Packet Pipeline (`RuffleFlashBridge` → `Flash` → `Proxy`):**
   - `BuildExternalCallArgs` memakai fast-path langsung untuk argumen string tunggal (menghindari round-trip serialisasi/parsing XML pada hampir seluruh panggilan).
   - `Proxy.DispatchServerMessage` mem-parse JSON server satu kali lalu objek `JsonMessage` dipakai ulang oleh `Flash.ProcessPacketFromServer` (menghilangkan double `JObject.Parse`).
   - Registry handler di `Proxy.cs` dan peta pemain di `World.cs` dilindungi lock + snapshot array serta pencegahan duplikasi handler agar aman dari race condition lintas thread.
   - Proteksi anti-leak: `Configuration.LastAuraMessages` dibatasi 64 entri (thread-safe), sementara `LogForm`, `PacketTamperer`, dan `PacketLogger` otomatis memangkas teks di atas 200.000 karakter.
2. **OptionsManager & Botting:**
   - `OptionsManager` aktif sejak startup (menunggu login dengan aman) dan otomatis melewati polling FFI `Player.IsLoggedIn` saat seluruh opsi loop sedang nonaktif.
3. **`/join` Autocomplete (`join_autocomplete.rs` + `CodexBankManager.cs`):**
   - Daftar lokasi `data/locations_mapnames.csv` diperbarui otomatis mingguan lewat GitHub Actions (`.github/workflows/update-locations.yml`), disinkronkan secara ringan oleh client memakai `ETag` (`304 Not Modified`), dan di-hot-reload langsung oleh engine Rust tanpa restart.
4. **Auto-Updater & CodexBank (`CodexBankManager.cs` + `AppUpdateDialog.cs`):**
   - Memeriksa `grim/CodexBank/manifest.json` di branch `main` untuk update aplikasi (`GrimCodex.Ruffle.exe`) dan update engine (`grimcodex-engine.zip` → `runtime\grimcodex_engine.dll`) hanya jika hash `engine_dll_sha256` berubah, lalu menerapkan keduanya atomik lewat `update_apply.bat` tanpa menimpa konfigurasi/skrip lokal pengguna.

---

## 5. Struktur Repositori & Build

- `engine/ruffle/` — Fork Ruffle khusus AQW (`core`, `core/common`, `render/wgpu`, `frontend-utils`, `desktop` → `grimcodex_engine.dll`).
- `grim/` — Client C# WinForms x64 (`GrimCodex Ruffle.exe`), skrip `CodexBank/`, dan `manifest.json`.
- `data/` — Dataset `locations_mapnames.csv` untuk `/join` autocomplete.
- `Mods/` — Konfigurasi override SWF lokal (`overrides.cfg`).
- `scripts/` — Utilitas sinkronisasi data (`update_locations.py`).
- `build.ps1` & `.github/workflows/release.yml` — Sinkronisasi versi tunggal (`VERSION`), kompilasi PGO x64 Rust + MSBuild C#, perakitan folder `dist/`, serta publikasi rilis otomatis (`manifest.json` `app_version` dan `engine_dll_sha256` baru disinkronkan ke `main` setelah artefak rilis selesai terbit).
