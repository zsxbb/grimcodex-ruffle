# Software Requirements Specification (SRS) — GrimCodex Ruffle

**Product:** GrimCodex Ruffle (Grimoire Li x CODEX + AQW-Tuned Ruffle Engine)  
**Baseline Version:** `1.2.1` (Ruffle Base `0.8.0-nightly.2026.11.10`)  
**Target Platform:** Windows 10 / 11 (x64)  
**Related Documents:** [`README.md`](README.md), [`ARCHITECTURE.md`](ARCHITECTURE.md), [`.github/workflows/WORKFLOWS.md`](.github/workflows/WORKFLOWS.md)

---

## 1. Introduction & Scope

### 1.1 Document Purpose
This document defines the functional, external interface, non-functional, security, and build/release requirements for **GrimCodex Ruffle** — a single-process x64 desktop client for AdventureQuest Worlds (AQW) combining the **Grimoire Li x CODEX** WinForms client (`.NET Framework 4.7.2`) with an AQW-tuned **Ruffle** Flash engine (Rust x64, DirectX 12 / Vulkan) via in-process C FFI, with no Adobe Flash Player or ActiveX required.

### 1.2 System Scope
The system consists of six primary components:
1. **Desktop Client (`GrimCodex Ruffle.exe` — `grim/`)**: Main UI shell, session/account management, bot engine, Maid Remake & Maid Codex, CODEX tools, packet/proxy pipeline, utilities, and plugin host.
2. **AQW-Tuned Flash Engine (`runtime/grimcodex_engine.dll` — `engine/ruffle/`)**: In-process Ruffle runtime embedded directly as a `WS_CHILD` window, featuring graphics optimizations, frame interpolation, disk HTTP SWF cache, local SWF mod overrides, `/join` chat autocomplete, animated in-game emojis, and multi-layered memory management.
3. **SWF Loader (`grim/Loader/`)**: `grimoire.swf` (and `Loader4.swf`) serving as the ActionScript bridge between AQW and the host client.
4. **Voice Chat Signaling / Relay Server (`grim/signaling-server/`)**: Node.js WebSocket server relaying VoIP audio frames between players in the same room.
5. **Script & Plugin Ecosystem (`grim/CodexBank/`, `plugins/`, `Mods/`)**: SHA-256 verified bot script repository, C# plugin API (including x86 pure-IL plugin compatibility on x64), and local SWF override system.
6. **Data & Release Infrastructure (`data/`, `scripts/`, `build.ps1`, `.github/workflows/`)**: Weekly AQW Wiki map scraper, PGO + MSBuild build pipeline, and automated GitHub Releases.

### 1.3 User Roles
- **Player / End-User**: Plays AQW using botting/automation, Maid, CODEX utilities, voice chat, chat autocomplete/emojis, UI skins, and in-app auto-updates.
- **Bot Script Author**: Authors, edits, tests, and distributes `.gbot` scripts and Maid configurations via `BotManager` or `CodexBank`.
- **Modder / Plugin Developer**: Builds `IGrimoirePlugin` `.dll` extensions or customizes SWF assets via `Mods/overrides.cfg` and custom emojis via `data/emoji/`.
- **Maintainer / Release Engineer**: Manages version synchronization, local/PGO builds, location dataset updates, and GitHub Actions releases.

### 1.4 Licensing & Attribution Constraints (`CR-LIC`)
- **CR-LIC-01 (Engine License):** The Ruffle-based engine component is licensed under **GNU General Public License v3 (GPL-3.0)** (`engine/LICENSE`) on top of upstream Ruffle (`MIT OR Apache-2.0`, `engine/ruffle/LICENSE.md`).
- **CR-LIC-02 (About Tab Retention & Non-Commercial Notice):** The project is open-source, not for sale, and **must retain 100% of the credits, links, and information in the About tab (`AboutForm`)** when recompiled (GrimCodex Team, Grimlite Li Team, Grimlite Team, Ruffle, and AQLite/RBot/root credits).

---

## 2. Functional Requirements — Desktop Client & Game Shell (`FR-CLI`)

### 2.1 Lifecycle, Windowing & HiDPI
- **FR-CLI-01 (HiDPI Awareness):** The application shall enable `PerMonitorV2` DPI awareness at startup (`Program.cs` & `GrimCodex Ruffle.exe.config`) so both WinForms controls and the embedded Ruffle surface render crisply on high-DPI and multi-monitor displays.
- **FR-CLI-02 (Initial Geometry & Embedded Host):** The main window (`Root`) shall initialize at AQW's `960:550` aspect ratio (clamped to `72% × 74%` of screen work area), paint the dark shell before bootstrapping the engine (`InitFlashMovie`), and host the engine's `WS_CHILD` HWND inside `gameContainer`.
- **FR-CLI-03 (System Tray & Minimize State):** The client shall provide a system tray icon (`nTray`) to hide/restore the main window and open tool forms, forwarding minimized/hidden state to the engine (`grim_engine_set_minimized`) so GPU rendering pauses cleanly (`~0%` GPU).
- **FR-CLI-04 (Launcher Skin Masquerade):** The client shall support toggling window title/icon masquerading as *"Artix Game Launcher"* while hiding the top menu bar (`ToggleLauncherSkin`).
- **FR-CLI-05 (Graceful Shutdown):** On exit, the client shall stop `MaidCodexForm` workers, disconnect `VoiceChatManager`, deactivate `SuperLagKillerOverlay`, call `grim_engine_shutdown`, unhook `KeyboardHook`, persist `MapItemLog.txt`, unload plugins, and stop `Proxy`.

### 2.2 Menu Navigation & Quick Toolbar
- **FR-CLI-06 (Main Menu Bar):** The top menu bar shall organize features into:
  - `Bot` (opens `BotManager`)
  - `Tools` (`Fast travels`, `Loaders/grabbers`, `Hotkeys`, `Plugin manager`, `Cosmetics`, `Bank`, `Eye Dropper`, `Logs`, `Notepad`, `Swf Dev Test`, `Drop Ui`)
  - `Packets` (`Sniffer`, `Spammer`, `Tamperer`)
  - `Options` (`Infinite Range`, `Provoke`, `Enemy Magnet`, `Lag Killer`, `Super Lag Killer`, `Hide Players`, `Skip Cutscenes`, `Walkspeed`)
  - `Maid` (`Maid Remake`, `Maid Codex`) with dynamic active checkmarks
  - `CODEX` (`Voice Chat`, `Skill Moment`, `Loop Taunt`, `Bypass Map`, `Quest Pinner`, `Alchemist`, `UI Skins`) with dynamic active checkmarks
  - `Plugins` (populated dynamically by loaded plugins)
  - `About` (`App Detail`, `Update App`, `Sync Update Script`)
  - `Char Select` (visible when logged out, hidden when logged in)
- **FR-CLI-07 (Quick Toolbar & Auto Attack):** The right toolbar shall provide `Start Bot` toggle, `Auto Attack` toggle with mode selector (`Auto Attack`, `Auto and Pot`), live room `Pads` and `Cells` dropdowns, Reset Battle (`x`) button, and quick `Bank` button.
- **FR-CLI-08 (Smart Auto Attack & Special Class Combos):** `Auto Attack` shall read per-class skill presets (`SS.<CLASS>` in `ClientConfig.cfg` with `SH>`/`SH<`/`SM>`/`SM<` safety conditions and cooldown wait flags), fall back to skills `1–4` (`+5` in `Auto and Pot`), auto-respawn to the previous cell on death, execute built-in combos for **Chrono Shadow**, **Arcana Invoker**, and **ArchMage**, and yield GCD when `CodexSkillForm` or `CodexEnrageForm` is executing a priority skill.

### 2.3 Account Management, Relogin & Buyback
- **FR-CLI-09 (Quick Login / CharSelect):** The client shall load numbered account entries (`0=username,password`) from `CharSelect.cfg` for one-click login via the `Char Select` menu.
- **FR-CLI-10 (Auto-Relogin):** `AutoRelogin` shall handle temporary kicks (up to 65s wait), server resets, re-authentication, server selection, `OptionsManager` state restoration, and stuck-in-`battleon` recovery while temporarily suspending aggressive visual options during login.
- **FR-CLI-11 (Auto-Buyback AC):** `AutoBuyBack` shall support automated AdventureCoins item buyback via authenticated HTTPS interaction with `account.aq.com/inventory.aspx?tab=buyback`.

---

## 3. Functional Requirements — Bot Engine, Options & Maid (`FR-BOT`, `FR-OPT`, `FR-MAID`)

### 3.1 Bot Engine & Bot Manager (`FR-BOT`)
- **FR-BOT-01 (Bot Editor & Runner):** `BotManager` shall provide an 11-tab interface (`Combat`, `Map`, `Item`, `Quest`, `Misc`, `Misc 2`, `Options`, `Client`, `Hunt`, `Bots`, `Info`) for building, editing (raw JSON or form-based), syntax-coloring, drag-and-drop reordering, saving, and running `.gbot` scripts.
- **FR-BOT-02 (Complete Bot Command Set):** `Bot.cs` shall execute **147 command classes** across 6 categories:
  - *Combat (10)*: Attack, CancelTarget, Follow, Kill, KillFor, QuestHunt, Rest, ShortHunt, SkillSet, UseSkill.
  - *Item (13)*: BankSwap, BankTransfer, Buy, BuyBack, BuyFast, Equip, EquipSet, GetDrop, Load, LoadTravel, MapItem, Sell, Whitelist.
  - *Map (6)*: Join, MoveToCell, SetSpawn, Travel, Walk, Yulgar.
  - *Quest (4)*: AcceptQuest, AddQuestList, CompleteQuest, RemoveQuestList.
  - *Misc (29)*: BackgroundPacket, BankList, Beep, Blank, BotDelay, Change, ClearTemp, ClientMessage, Delay, GotoLabel, GotoPlayer, Index, Int, Label, LoadBot, Log, Logout, Packet, PacketDelay, PacketSpammer, Ping, Provoke, Restart, Return, SetFPS, SpecialHandler, Stop, Tauntcycle, ToggleProvoke.
  - *Statements / Conditionals (84)*: Branching on Cell, Equipped, FactionRank, Gold, HasTarget, Health/Mana, Inventory/Bank/Temp, Integer & Variables, MaxStack, Member, ItemPickupable, Level, Map, InCombat/InHouse, Monster/Target HP & Count, Player presence, Quest state, and Player/Target Aura stacks/duration.
- **FR-BOT-03 (Dynamic Variables & Arithmetic):** The bot engine shall support nested variable substitution up to depth 5 (`{PLAYERNAME}`, `[var]`) and arithmetic evaluation (`+-*/%.()`).
- **FR-BOT-04 (Background Tasks & Drop Handling):** While running, the bot shall support background Quest List auto-turn-in (with 5-failure logout safeguard), labeled Background Packet Spammer, boost auto-reapply, HP/MP rest rules, death recovery, and drop filtering (whitelist, AC auto-pickup, reject, notify).
- **FR-BOT-05 (Safety & Special Boss Handlers):** `BotManager` shall include **Anti-Mod** (`accessLevel >= 30` → stop/logout/log), **Anti-Counter** (cancel target on counter warnings), periodic *Save Progress* relogin timer, *Follow-Only* handler, and **15 Special Boss / Auto-Zone presets** (Ultra Dage, Dark Carnax, Astral Empyrean, Queen Iona, Vordred, Ultra Gramiel, Ultra Speaker, etc.).
- **FR-BOT-06 (Client Controls):** The `Client` tab shall support `SetFPS`, client-side spoofing (name, guild, level, alignment, access, gender, map), local `.swf` map loading, hide loading screen, reload map, and set spawnpoint.

### 3.2 Options Manager (`FR-OPT`)
- **FR-OPT-01 (Idle-Skipping Loop):** `OptionsManager` shall start automatically on launch, wait for login, and skip periodic FFI polling whenever all loop-driven options are disabled.
- **FR-OPT-02 (Core Gameplay Options):** Shall support toggling `Infinite Range`, `Provoke Monsters` (including cell-change re-provoke), `Enemy Magnet`, `Lag Killer`, `Hide Players`, `Skip Cutscenes`, `Disable Animations`, and `Walkspeed` (re-applied on cell change).

### 3.3 Maid Remake (`FR-MAID-R`)
- **FR-MAID-01 (Army / Support Automation):** `MaidRemake` shall follow a Master IGN across maps/cells, support `Copy Walk`, skill rotation with delay/cooldown wait, HP%-threshold healing, stop-attack while buffing, target priority lists, Anti-Counter, auto-potions (skill 5), and special animation message triggers.
- **FR-MAID-02 (Party Control & Presets):** Shall support party invite auto-accept, `/p` commands (`.join`, `.acc`, `.turnin`, `.target`, `.start`, `.stop`), **14 Class Presets**, **12 Ultra Boss modes**, Locked Map & Whitelist Map subforms, and JSON profile save/load (`MaidConfig`).

### 3.4 Maid Codex — Multi-Account Headless Support (`FR-MAID-C`)
- **FR-MAID-03 (In-Process Headless Alts):** `MaidCodexForm` shall manage multiple alt accounts in a tabbed UI (`+ Add`, `Remove`, `Start All`, `Stop All`) using pure C# SmartFoxServer clients (`MaidCodexSocketClient`) with `0%` GPU and `~5–10 MB` RAM per alt.
- **FR-MAID-04 (Alt Support Controls):** Each tab shall support explicit server selection or *With Master* auto-follow, class auto-equip (19 class presets), custom skill combos + *Wait Skill*, Master IGN follow, manual `/join` override, and live status logging.
- **FR-MAID-05 (Encrypted Credential Storage):** Alt configurations and credentials shall be stored DPAPI-encrypted in `data/MaidCodex.json` (`MaidCodexStore`).

---

## 4. Functional Requirements — CODEX Features (`FR-CDX`)

### 4.1 CodexBank & Auto-Updater (`FR-CDX-UPD`)
- **FR-CDX-01 (Verified Script Repository):** `CodexBankForm` and `CodexBankManager` shall fetch `manifest.json` from GitHub (cache-busted, TLS 1.2), display script sync status (`Up to Date`, `Update Available`, `Not Downloaded`, `Sync Failed`), and sync 81+ scripts to `Bots/CodexBank/` with **SHA-256** verification (handling LF/CRLF normalization) and atomic `.tmp` writes.
- **FR-CDX-02 (Periodic Update Check & Engine Bootstrap):** The client shall check for updates 4s after launch and every 30 minutes, highlight `About → Update App` when an update is available, and automatically bootstrap `runtime\grimcodex_engine.dll` (`EnsureEngineDllInstalled`) if missing on launch.
- **FR-CDX-03 (Atomic App & Engine Update):** `AppUpdateDialog` shall download `GrimCodex.Ruffle.exe` and — only when missing or SHA-256 differs — `grimcodex-engine.zip` (`runtime\grimcodex_engine.dll`), applying both atomically via `update_apply.bat` without overwriting local configs or scripts, cleaning up legacy standalone engine executables, and restarting the client.
- **FR-CDX-04 (Locations CSV Sync):** The client shall incrementally sync `data/locations_mapnames.csv` using conditional `If-None-Match` (`ETag` / `304 Not Modified`) for zero-restart `/join` autocomplete updates.

### 4.2 Combat Tools (`FR-CDX-CMB`)
- **FR-CDX-05 (Skill Moment):** `CodexSkillForm` shall execute configured skills triggered by:
  - *By Message*: comma-separated keywords matched against `anims[].msg`, `aura.msgOn`, or `%xt%warning%` with occurrence filters (`All`, `Odd`, `Even`) and optional delay.
  - *By HP Monster*: percentage (`%`) or absolute HP multi-thresholds (e.g. `70, 50, 30`) with automatic reset on heal, target change, or area change.
  - JSON profile save/load and `IsCastingPrioritySkill` GCD coordination.
- **FR-CDX-06 (Loop Taunt / Loop Enrage):** `CodexEnrageForm` shall alternate *Scroll of Enrage* (Skill `5`) between `Taunt 1` and `Taunt 2` by monitoring `Focus` auras on non-player targets, casting `5.0s` after partner Focus with a `10.5s` emergency watchdog and cooldown-verified retries.

### 4.3 Voice Chat (`FR-CDX-VOX`)
- **FR-CDX-07 (Integrated VoIP Client):** `CodexForm` and `VoiceChatManager` shall provide real-time voice communication using `NAudio` + **Opus** (`Concentus`, 48 kHz, stereo, 20 ms / 960 samples per channel) over WebSocket relay.
- **FR-CDX-08 (Audio Controls & UI):** Shall provide microphone selection, `Mute`, `Deafen`, `Loopback` test, `Mic Boost` (`0–300%`), `Output Volume` (`0–200%`), live VU meter, and active peers list with speaking indicators.
- **FR-CDX-09 (Room-Scoped Signaling Server):** `grim/signaling-server/server.js` shall relay binary audio frames (`[1-byte len][UTF-8 username][Opus payload]`) strictly to peers in the same `(server, map, cell)`, broadcast `{action:"offline", username}` on room change/disconnect, and maintain a 25s ping/pong heartbeat.

### 4.4 CODEX Utilities & UI Skins (`FR-CDX-UTL`)
- **FR-CDX-10 (Bypass Map):** `BypassMapForm` shall provide client-side storyline/map bypass by overwriting `world.myAvatar.objData.strQuests`..`strQuests7` with equal-length `'Z'` strings.
- **FR-CDX-11 (Quest Pinner):** `QuestPinnerForm` shall manage persistent pinned quests (`PinnedQuests.json`, 23 default ultra/daily/weekly quests) with add/remove/reorder, `Load Selected`, `Accept Selected` (700 ms spacing), and `Auto Turn In Selected` (1.5s polling).
- **FR-CDX-12 (Alchemist):** `AlchemistForm` shall support searching and automated brewing across **133 Alchemy recipes** (post-patch Chemicotron flow: Dragon Runestone `[7132]`, live reagent checks, `alchStart` → 18s → `alchDone` → 2s, auto-pickup drops) by brew count or target potion quantity.
- **FR-CDX-13 (UI Skins & CodexThemeEngine):** `UISkinForm`, `UISkinManager`, `CodexThemeEngine`, and `ThemedTabControl` shall provide **8 theme presets**, 8 customizable palette colors, UI font selection, native Windows DWM dark chrome sync, and zero-timer theme application persisted to `config.cfg`.
- **FR-CDX-14 (Super Lag Killer Live HUD):** When enabled, the client shall hide the embedded game surface, invoke `grim_engine_set_low_resource(1)` to suspend Flash GPU rendering and trigger thorough memory cleanup, and display `SuperLagKillerOverlay` (Username, Class, Map/Cell, HP/MP bars, Target & HP, searchable live Inventory & Temp Inventory, and disable button) which pauses polling while minimized.

---

## 5. Functional Requirements — Grimoire Utilities, Networking & Plugins (`FR-TOOL`, `FR-NET`, `FR-PLG`)

### 5.1 Supporting Utilities (`FR-TOOL`)
- **FR-TOOL-01 (Global Hotkeys):** `Hotkeys` shall manage global keyboard bindings (`WH_KEYBOARD_LL`, saved in `hotkeys.json`) for **24 actions** (toggle Bot, Maid, Auto Attack, OptionsManager, Reset Battle, Cancel Target, Show Bank, Launcher Skin, and tool form visibility).
- **FR-TOOL-02 (Loaders & Grabbers):** `Loaders` shall load Hair Shops, Shops, Quests (single/list/range), Armor Customizer, Force/Ghost accept quests, and grab/search/export XML for ShopItems, QuestIDs, Quests, Inventory, TempItems, BankItems, and Monsters.
- **FR-TOOL-03 (Fast Travels, Bank & Cosmetics):** Shall provide `Travel` (popular locations, private rooms, Awe Enhancements, story unlock packet generator), `BankForm` (bulk AC/Non-AC or category banking excluding equipped items and Treasure Potions), `CosmeticForm` (client-side cosmetic copying/sets), and `DropUi` (live drop Take, Take AC, Reject/Blacklist).
- **FR-TOOL-04 (Logging & Dev Tools):** Shall provide `LogForm` (4 tabs: Debug, Script, Drops, Chat; 200k-char cap), `Notepad`, `EyeDropper`, `DevTest` (SWF/Game function tester & JSON object inspector), and `CommandColorForm`.

### 5.2 Packet Pipeline & Auras (`FR-NET`)
- **FR-NET-01 (Proxy & Packet Dispatch):** `Proxy.cs` and `Flash.cs` shall provide thread-safe JSON, XT, and XML packet handler registries (locking + snapshot iteration + duplicate guards) with single-parse JSON dispatch.
- **FR-NET-02 (Packet Inspection & Manipulation):** Shall provide `PacketLogger`, `PacketTamperer` (bidirectional viewer, substring filter, Send To Server/Client), and `PacketSpammer` (ordered ms-delay spammer with XML save/load).
- **FR-NET-03 (Aura Tracking):** `AuraSystem` shall track player (`SelfAura`) and per-monster (`EnemyAura`) aura stacks and remaining durations in real time.

### 5.3 Plugin Ecosystem (`FR-PLG`)
- **FR-PLG-01 (Plugin API & Loader):** The client shall scan `Plugins\*.dll` on startup and via `PluginManager` to load `[GrimoirePluginEntry]` classes implementing `IGrimoirePlugin` (`Author`, `Description`, `Load()`, `Unload()`), ensuring a single failing DLL never short-circuits loading or unloading other plugins.
- **FR-PLG-02 (x86 Pure-IL Plugin Compatibility on x64):** `GrimoirePlugin` shall resolve legacy `Grimoire` host references and patch `IMAGE_COR20_HEADER.Flags` in memory (`TryStrip32BitRequiredFlag`) so legacy pure-IL x86 plugins run natively in the x64 process.
- **FR-PLG-03 (First-Party Plugins):** The plugin ecosystem supports extensions in `plugins/`, including `CleanHud`, `OutfitLoad`, `SkillModder`, `SwfModder`, and `WalkStyles`.

---

## 6. Functional Requirements — AQW-Tuned Ruffle Engine (`FR-ENG`)

### 6.1 Right-Click Control Center (`FR-ENG-UI`)
- **FR-ENG-01 (Native Control Panel):** Right-clicking the game surface shall open a dark *Control Center* egui Bento panel displaying active graphics backend & version along with:
  - `Smooth Motion` (On/Off) and `Mute Audio` (Muted/Off).
  - `Scale` (render scaling `50%–100%`, default `95%`, 1% `-`/`+` or direct input).
  - `Graphics` (`Auto` / `Vulkan` / `DX12` on Windows).
  - `Pacing` (`V-Sync` / `Free`, shown when Smooth Motion is On) and `FPS Cap` (`Off` / `Scr` / `120` / `60` / custom `45–1000`, shown when Pacing is Free).
  - Live `RAM <N> MB` meter (amber warning at `>= 88%` limit) + `Limit` (`Off` / `1 GB` / `2 GB` / `3 GB` / custom `512–65536 MB`).
  - `Show FPS` toggle (0.5s atomic update without extra redraws) and `Clean RAM` thorough cleanup button.

### 6.2 `/join` Chat Autocomplete (`FR-ENG-AC`)
- **FR-ENG-02 (Real-Time Map Suggestions):** When a focused editable Flash `EditText` starts with `/join ` (at least 1 non-space char, no `-`), the engine shall display up to 4 ranked map suggestions (`map_name` + `slug`, blue `/join ` accent) above the chatbox using an 8-tier ranking algorithm.
- **FR-ENG-03 (Controls & Hot-Reload):** Users shall complete via `Tab`/click, navigate via `ArrowUp`/`ArrowDown`, and dismiss via `Escape`. External `data/locations_mapnames.csv` (with compile-time fallback) shall hot-reload every 5s while typing `/join ` with zero restart.

### 6.3 In-Game Animated Emojis (`FR-ENG-EMOJI`)
- **FR-ENG-04 (Auto-Detect & Hot-Reload):** The engine shall automatically discover `.gif` (animated) and `.png` files in `data/emoji/`, mapping each filename stem to `:code:` (lowercase, 1–32 chars) and hot-reloading new files without restart.
- **FR-ENG-05 (Green `:` Autocomplete & Live Preview):** Typing `:` anywhere in the chatbox (start or mid-sentence, non-colliding with `/join`, timestamps, or URLs) shall open a floating autocomplete popup with a green `:` accent (`#4ADE80`) and live animated `20×20 px` GIF/PNG previews, supporting `Up`/`Down`, `Tab`/click completion (`:code: `), and `Esc` dismissal.
- **FR-ENG-06 (Speech Bubble Animated Rendering):** Sent `:code:` tokens shall remain readable as plain text in chat logs while rendering as animated emojis inside character speech bubbles (replacing pure-emoji flat bubbles with a centered rounded square white comic bubble + pointer tail, synchronized smoothly at full interpolated FPS while walking). Decoding and GPU texture uploads shall be lazy, with animation repaints scheduled only while an animated emoji is visible.

### 6.4 SWF Asset Pipeline, Caching & Mod Overrides (`FR-ENG-NET`)
- **FR-ENG-07 (Resolution Priority):** Cacheable static `GET` requests (`.swf`, `.png`, `.jpg`, `.jpeg`, `.gif`, `.mp3`) shall resolve strictly in order: `file://` → **Local SWF Overrides (`Mods/overrides.cfg`)** → **Disk HTTP Cache** → **Network Fetch (`reqwest`)**.
- **FR-ENG-08 (Hot-Reloading SWF Mod Overrides):** `mods.rs` shall watch `Mods\overrides.cfg` `mtime` for live hot-reload, supporting `enabled`, `log_swfs` (`Mods\loaded_swfs.log`), `/gamefiles/` relative paths, basenames, and direct drop-in files under `Mods\`.
- **FR-ENG-09 (Disk HTTP Cache):** `%LOCALAPPDATA%\ruffle\swf-cache` shall enforce a **256 MB** cap (auto-pruned to 200 MB), 32 MB max entry size, 7-day default TTL (10 min for core `game*`/`loader*` SWFs), conditional `ETag`/`If-Modified-Since` (`304 Not Modified`), atomic writes on a single `swf-cache-io` thread, and opt-out via `no-http-cache`.

### 6.5 Graphics, Frame Interpolation & Memory Management (`FR-ENG-GFX`, `FR-ENG-MEM`)
- **FR-ENG-10 (Graphics Backend & Auto-Fallback):** On Windows, the engine shall default to **DirectX 12** (auto-selecting DX12 for Intel/Qualcomm Adreno GPUs) and automatically fall back to **Vulkan** on initialization failure or startup driver crash within the first 10s (`grimcodex-dx12-crashed.txt` / `grimcodex-vulkan-crashed.txt`).
- **FR-ENG-11 (Smooth Motion & Render Scaling):** The engine shall provide adaptive V-Sync frame interpolation (`24–360 Hz` with smooth recovery out of `once_per_frame` on 60 Hz displays) and `Free` uncapped pacing (`AutoNoVsync` + DX12 capture-safe), automatic iGPU pixel capping (`1440×825`), and one-time performance advisories.
- **FR-ENG-12 (Multi-Threaded Render & Input Optimization):** Shall support dedicated `PresentThread`, `ThreadedBackend` recording thread, `rayon` deferred shape tessellation (12 ms frame wait cap), `layer_cache`, and mouse event coalescing (`DeviceEvents::Never` + `CursorMoved` batching).
- **FR-ENG-13 (Multi-Layer Memory Optimization & OOM Recovery):** Shall implement SWF buffer deduplication (`shared_movie_data`), shared parsed shapes (`shared_shapes`), unused AS3 SWF library GC (`Library::sweep_movie_libraries`), 60s periodic shape eviction, VRAM pressure hysteresis (85% trigger / 65% release), non-fatal GPU `OutOfMemory` recovery, user Memory Limit enforcement, and thorough cleanup (`Clean RAM` / Super Lag Killer / 3-min minimized trim).

---

## 7. External Interface Requirements (`IFR`)

### 7.1 In-Process C FFI (`IFR-FFI`)
Communication between `GrimCodex Ruffle.exe` (`RuffleFlashBridge.cs`) and `runtime\grimcodex_engine.dll` (`grim_ffi.rs`) shall use in-process C FFI symbols:

| C FFI Symbol | Direction | Purpose |
|---|---|---|
| `grim_engine_start` | C# → Rust | Starts the 4 MB-stack engine thread, embeds `WS_CHILD` HWND, registers `on_ready` & `on_ext_call`. |
| `grim_engine_call` | C# → Rust | Synchronous ActionScript `ExternalInterface` invocation returning UTF-8 JSON (min. 100 ms timeout). |
| `grim_engine_call_fire_and_forget` | C# → Rust | Asynchronous non-blocking AS3 callback invocation. |
| `grim_engine_resize` | C# → Rust | Thread-safe `WS_CHILD` HWND and swapchain resize synchronization. |
| `grim_engine_set_quality` | C# → Rust | Sets Flash `StageQuality` (`low`, `medium`, `high`, `best`). |
| `grim_engine_set_low_resource` | C# → Rust | Toggles *Super Lag Killer* mode. |
| `grim_engine_set_minimized` | C# → Rust | Forwards host minimize/tray state to pause GPU rendering. |
| `grim_engine_free_memory` | C# → Rust | Runs light (`0`) or thorough (`1`) engine memory cleanup. |
| `grim_engine_alloc_string` / `grim_engine_free_string` | C# ↔ Rust | Safe Rust-owned UTF-8 string allocation/deallocation across FFI. |
| `grim_engine_text_override_*` | C# ↔ Rust | Generic dormant display-only `EditText` override hook API for UI plugins (`set_enabled`, `load`, `clear`, `set_miss_callback`). |
| `grim_engine_shutdown` | C# → Rust | Cleanly shuts down the engine event loop and frees the handle. |

- **IFR-FFI-02 (Spoof URL & Legacy IPC):** `GrimExternalInterfaceProvider` shall report ID `"Grimoire"` and return `spoof_url` (`https://game.aq.com/game/`) directly for `document/window/top.location.href`. Legacy `--ipc-pipe` Named Pipe transport remains supported for standalone compatibility.

### 7.2 External Services (`IFR-EXT`)
- **AQW Game & Account Servers:** HTTPS/socket connections to `game.aq.com`, `account.aq.com`, and SmartFoxServer game worlds.
- **GitHub (`zsxbb/grimcodex-ruffle`):** `manifest.json`, `CodexBank` scripts, `data/locations_mapnames.csv` (Raw), and release artifacts (GitHub Releases).
- **Voice Chat Signaling Server:** WebSocket (`wss://`) connection to the Node.js relay server.
- **AQW Wiki (`aqwwiki.wikidot.com`):** Weekly scrape source for `scripts/update_locations.py`.

---

## 8. Non-Functional Requirements (`NFR`)

### 8.1 Environment & Compatibility (`NFR-ENV`)
- **NFR-ENV-01 (User Runtime):** Windows 10 / 11 (64-bit), `.NET Framework 4.7.2+`, and a DirectX 12 / Vulkan / OpenGL GPU. No Adobe Flash Player or ActiveX required.
- **NFR-ENV-02 (Portability):** Single-folder portable distribution (`GrimCodex Ruffle\`) with managed DLLs embedded via `Costura.Fody` and Rust engine built with static MSVC CRT (`+crt-static`).

### 8.2 Performance & Resource Efficiency (`NFR-PERF`)
- **NFR-PERF-01 (Low Latency & PGO):** Zero cross-process IPC overhead; official engine releases shall compile with AQW PGO (`engine/pgo/aqw.profdata.zip`) and `dist` profile (`LTO = true`, `codegen-units = 1`).
- **NFR-PERF-02 (Windows 11 EcoQoS Opt-Out):** The engine shall disable Windows 11 `PROCESS_POWER_THROTTLING_EXECUTION_SPEED` to prevent background frame pacing drops.
- **NFR-PERF-03 (UI Leak & GPU Bounds):** `Configuration.LastAuraMessages` capped at 64 entries; `LogForm`, `PacketTamperer`, and `PacketLogger` auto-trim past 200,000 characters; minimized & Super Lag Killer modes shall reduce GPU usage to `~0%`.

### 8.3 Reliability, Threading & Stability (`NFR-REL`)
- **NFR-REL-01 (Deadlock-Free Threading):** Dedicated `GrimCodex-FFI` thread serializes native calls off `.NET ThreadPool`; UI synchronous calls wait with `MsgWaitForMultipleObjects(QS_SENDMESSAGE)`; high-frequency callbacks run on `ExternalCallWorkerLoop` off the UI thread.
- **NFR-REL-02 (CLR-Safe Allocator):** `grimcodex_engine.dll` shall use Windows System Allocator (`std::alloc::System` wrapped in `CountingAlloc`) instead of `mimalloc` to avoid static TLS collisions with the .NET CLR.
- **NFR-REL-03 (Panic & SEH Isolation):** All C FFI exports shall wrap execution in `std::panic::catch_unwind`, and in-process DLL mode shall preserve .NET CLR SEH ownership.

### 8.4 Security & Privacy (`NFR-SEC`)
- **NFR-SEC-01 (Artifact & Script Integrity):** `CodexBank` scripts and `grimcodex_engine.dll` updates shall be verified via **SHA-256** before installation.
- **NFR-SEC-02 (Credential & Log Protection):** `MaidCodex` credentials shall be encrypted with Windows DPAPI; default engine log filtering shall keep `avm_trace=off` so AQW login credentials are never written to `ruffle.log`.
- **NFR-SEC-03 (Cache Exclusions):** Disk HTTP cache shall exclude `login`, `gameversion`, `cf-`, `/api/`, and `Cache-Control: no-store` / `private` responses.

### 8.5 Configuration & Diagnostics (`NFR-CFG`)
- **NFR-CFG-01 (Settings Persistence):** Client settings persist in `ClientConfig.cfg`, `config.cfg`, `PinnedQuests.json`, `hotkeys.json`, and `CharSelect.cfg`; engine settings persist in `%LOCALAPPDATA%\ruffle\`.
- **NFR-CFG-02 (Lean Default Diagnostics):** `ruffle_aqw_perf` defaults to `warn`; verbose diagnostics and safe-mode overrides are opt-in via executable-adjacent flag files (`perf-log`, `verbose-log`, `no-http-cache`, `safe-drawing`, `heap-census`, etc.) or `RUST_LOG`.

---

## 9. Build, Packaging & CI/CD Requirements (`CR-BUILD`)

- **CR-BUILD-01 (Toolchain):** Full builds require Rust matching `engine/RUST_VERSION` (`1.99.0`, `--locked`), Eclipse Temurin JDK 21 (for `playerglobal`), Visual Studio MSBuild, and NuGet.
- **CR-BUILD-02 (Single-Source Version Sync):** `build.ps1 -Version X.Y.Z` shall synchronize version numbers across `VERSION`, `AssemblyInfo.cs`, `CodexBankManager.cs`, `Program.cs`, `grimcodex.rs`, and `desktop/Cargo.toml` while deferring `manifest.json` updates until CI publishes artifacts.
- **CR-BUILD-03 (Automated Releases — `.github/workflows/release.yml`):** Tag pushes (`v*`) or `workflow_dispatch` on `windows-latest` shall build with `-Profile dist -UsePgo -SyncReleaseDate -PackageRelease`, bundle `data\emoji\` into the portable zip, publish 3 artifacts (`GrimCodex-Ruffle-vX.Y.Z-win64.zip`, `GrimCodex.Ruffle.exe`, `grimcodex-engine.zip`), and auto-sync `VERSION` & `manifest.json` back to `main` (`[skip ci]`).
- **CR-BUILD-04 (Weekly Locations Sync — `.github/workflows/update-locations.yml`):** Scheduled every Saturday (`06:00 UTC` / `13:00 WIB`), runs `scripts/update_locations.py` with a `< 500` locations integrity guard and commits new map entries to `main`.

---

## 10. Core Acceptance Criteria

| ID | Area | Verification Criteria |
|---|---|---|
| **AC-01** | Launch & Embedding | Runs on Windows 10/11 x64 without Flash Player; `grimcodex_engine.dll` embeds in-process inside `gameContainer` with responsive keyboard/mouse input and deadlock-free resizing. |
| **AC-02** | Graphics & Stability | Renders via DX12 by default with automatic Vulkan fallback on startup driver crash; minimize and Super Lag Killer drop GPU usage to `~0%`. |
| **AC-03** | Botting & Maid | `.gbot` scripts execute across all command categories with variable substitution and background quests; `MaidRemake` follows Master & `/p` commands; `MaidCodex` runs DPAPI-encrypted headless alts at `0%` GPU. |
| **AC-04** | CODEX Features | `CodexBank` syncs SHA-256 verified scripts; Auto-Update replaces `.exe` & `.dll` without wiping user configs/scripts; `Skill Moment` & `Loop Taunt` coordinate GCD; `Voice Chat` isolates audio per `(server, map, cell)`. |
| **AC-05** | Chat UX & Memory | `/join` autocomplete suggests maps & hot-reloads CSV; `:` autocomplete previews animated emojis & renders centered square comic speech bubbles smoothly while walking; `Clean RAM` & memory watch sustain long sessions. |
| **AC-06** | Plugins & Modding | `PluginManager` & startup loader load all `Plugins\*.dll` without short-circuiting on non-DLL or failing files (supporting legacy pure-IL x86 plugins); `Mods/overrides.cfg` overrides assets live. |
| **AC-07** | Compliance & Release | `About` tab retains 100% of credits/notices intact; `build.ps1` & `release.yml` produce all 3 valid artifacts (including `data\emoji\`) and sync `manifest.json` after release publication. |
