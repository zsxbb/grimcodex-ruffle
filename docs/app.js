(() => {
  "use strict";

  const REPO_OWNER = "zsxbb";
  const REPO_NAME = "grimcodex-ruffle";
  const RAW_MANIFEST_URL = `https://raw.githubusercontent.com/${REPO_OWNER}/${REPO_NAME}/main/grim/CodexBank/manifest.json`;
  const LOCAL_MANIFEST_URL = "./data/manifest.json";
  const LOCAL_RELEASES_URL = "./data/releases.json";
  const GITHUB_RELEASES_API = `https://api.github.com/repos/${REPO_OWNER}/${REPO_NAME}/releases?per_page=30`;
  const SHIELDS_TOTAL_URL = `https://img.shields.io/github/downloads/${REPO_OWNER}/${REPO_NAME}/total.json`;
  const SHIELDS_LATEST_URL = `https://img.shields.io/github/downloads/${REPO_OWNER}/${REPO_NAME}/latest/total.json`;
  const LATEST_RELEASE_URL = `https://github.com/${REPO_OWNER}/${REPO_NAME}/releases/latest`;

  const I18N = {
    en: {
      skip: "Skip to main content",
      "nav.features": "Features",
      "nav.scripts": "Scripts",
      "nav.install": "Install",
      "nav.faq": "FAQ",
      "nav.download": "Download",
      "nav.menu": "Menu",
      "nav.github": "GitHub Page",
      "hero.title": "Grinding without The Boring",
      "hero.subtitle": "Experience AdventureQuest Worlds with full animations, complete suite of farming tools, and thoughtful quality of life features in one app.",
      "hero.ctaDownload": "Download for Windows",
      "hero.ctaGuide": "How to Install",
      "facts.release": "Latest Version",
      "facts.platform": "System",
      "facts.platformVal": "Windows (64-bit)",
      "facts.scripts": "Built-in Scripts",
      "facts.downloads": "Downloads",
      "facts.latestPending": "Checking...",
      "facts.loading": "Checking...",
      "facts.unavailable": "See Releases",
      "plate.kicker": "FREE OPEN-SOURCE CLIENT",
      "plate.spec": "Extract and play right away. No Adobe Flash required.",
      "plates.heading": "Why Players Use GrimCodex Ruffle",
      "plates.sub": "Built to keep AQW smooth on modern Windows PCs while giving you everyday tools in one place.",
      "plates.c1Tag": "#1 SMOOTH PERFORMANCE",
      "plates.c1Title": "The Grimoire Must Live-On.",
      "plates.c1Desc": "We took the iconic Grimoire foundation and elevated it into something extraordinary. All reborn inside a sleek, lag-free Codex UI that continuously evolves with your needs.",
      "plates.c2Tag": "#2 BOSS & TEAM HELPERS",
      "plates.c2Title": "Built for Ultra Bosses",
      "plates.c2Desc": "Trigger skills on boss warnings, take turns taunting automatically, and bring alt characters along cleanly.",
      "plates.c3Tag": "#3 SCRIPTS & MAPS",
      "plates.c3Title": "Ready-to-Use Library",
      "plates.c3Desc": "Includes built-in quest and boss scripts, searchable AQW maps for /join, and animated chat emojis.",
      "plates.c4Tag": "#4 SKUA RUNTIME",
      "plates.c4Title": "Skua Integrated",
      "plates.c4DescPre": "Run C# scripts seamlessly right inside GrimCodex. Powered by ",
      "plates.c4DescPost": " — support them on GitHub.",
      "feat.title": "What You Get Inside",
      "wb.groupInterface": "Codex Interface",
      "wb.groupTools": "Codex Tools",
      "wb.tabSkill": "Skill Moment",
      "wb.tabTaunt": "Loop Taunt",
      "wb.tabVoice": "Voice Chat",
      "wb.tabCodexUi": "In-Game UI",
      "wb.tabBypass": "Bypass Map",
      "wb.tabPinner": "Quest Pinner",
      "wb.tabAlchemist": "Alchemist",
      "wb.tabSkins": "UI Skins",
      "wb.tabLag": "Super Lag Killer",
      "wb.tabMaid": "Maid Codex",
      "wb.tabChat": "Chat & Emojis",
      "wb.tabRuffle": "Ruffle Settings",
      "wb.reset": "Reset",
      "wb.skillTitle": "Skill Moment",
      "wb.skillDesc": "Automatically fires your chosen skill right when a boss shows a warning message or reaches an HP percentage you set.",
      "wb.skillP1": "Never miss a heal, shield, or nuke during Ultra Speaker or Champion Drakath.",
      "wb.skillP2": "Works alongside Auto Attack without messing up your normal combo.",
      "wb.skillSimBoss": "Ultra Boss HP Simulator",
      "wb.skillSliderLabel": "Drag Boss HP down to trigger the defense skill",
      "wb.skillTriggerMsg": "Simulate Boss Warning Text",
      "wb.tauntTitle": "Loop Taunt (Scroll of Enrage)",
      "wb.tauntDesc": "Takes turns taunting the boss with your partner. Picks Taunt 1 or Taunt 2 and watches the boss Focus timer for you.",
      "wb.tauntP1": "Waits for your partner's taunt before casting your next turn.",
      "wb.tauntP2": "Includes a backup safety timer if a taunt gets missed.",
      "wb.tauntRoleLabel": "Your Role",
      "wb.tauntActive": "Current Turn",
      "wb.tauntFocus": "Boss Focus Status",
      "wb.tauntNext": "Advance Next Taunt Turn",
      "wb.tauntStart": "Start Auto Loop",
      "wb.tauntStop": "Stop Auto Loop",
      "wb.voiceTitle": "Room Voice Chat",
      "wb.voiceDesc": "Talk directly with players standing in the same AQW server, map, and room without opening a separate app.",
      "wb.voiceP1": "Automatically switches rooms with you when you /join a new map.",
      "wb.voiceP2": "Includes quick Mute, Deafen, Mic Boost, and live speaking indicators.",
      "wb.voiceMute": "Mute Mic",
      "wb.voiceDeafen": "Deafen",
      "wb.voiceSpeak": "Test Mic",
      "wb.voiceBoost": "Mic Boost",
      "wb.bypassTitle": "Bypass Map",
      "wb.bypassDesc": "Skip storyline gate locks on your client so you can enter restricted maps or join friends right away.",
      "wb.bypassP1": "One switch unlocks blocked saga zones locally in your current session.",
      "wb.bypassP2": "Pair it with /join autocomplete to hop straight into farming rooms.",
      "wb.bypassMapName": "Target Story Zone",
      "wb.bypassGateLabel": "Access Status",
      "wb.bypassBtnEnable": "Enable Map Bypass",
      "wb.bypassBtnDisable": "Disable Map Bypass",
      "wb.bypassBtnEnter": "Try Entering Map",
      "wb.pinnerTitle": "Quest Pinner",
      "wb.pinnerDesc": "Keep your favorite daily and weekly ultra quests pinned in one list so you can accept and turn them in with a single click.",
      "wb.pinnerP1": "Comes preloaded with popular Ultra Daily and Weekly quests.",
      "wb.pinnerP2": "Supports Auto Turn-In while you fight without opening quest menus.",
      "wb.pinnerAccept": "Accept Checked",
      "wb.pinnerTurnIn": "Auto Turn-In",
      "wb.alchTitle": "Alchemist",
      "wb.alchDesc": "Automatically brews tonics, elixirs, and potions from built-in AQW recipes so you do not have to play the alchemy mini-game by hand.",
      "wb.alchP1": "Pick a potion, check the required herbs, and brew until your target stack is full.",
      "wb.alchP2": "Automatically picks up finished potions as they drop.",
      "wb.alchPickLabel": "Choose Alchemy Recipe",
      "wb.alchBrewBtn": "Brew +1 Potion",
      "wb.skinsTitle": "UI Skins",
      "wb.skinsDesc": "Customize how the GrimCodex client looks with built-in color presets, custom panel colors, and sharp text on high-resolution screens.",
      "wb.skinsP1": "Switch presets instantly and your theme saves automatically for next launch.",
      "wb.skinsP2": "Choose your preferred menu font size so buttons and bot steps stay easy to read.",
      "wb.skinsMockText": "Sample client toolbar and button preview",
      "wb.lagTitle": "Super Lag Killer",
      "wb.lagDesc": "Turns off heavy Flash graphics during long farms and shows a clean status HUD with your HP, MP, map room, target, and inventory.",
      "wb.lagP1": "Cuts GPU and RAM usage dramatically while farming overnight or on laptops.",
      "wb.lagP2": "Turn graphics back on anytime with one click.",
      "wb.lagToggleOn": "Turn On Super Lag Killer",
      "wb.lagToggleOff": "Restore Normal Graphics",
      "wb.maidTitle": "Maid Codex",
      "wb.maidDesc": "Run support alt accounts in lightweight tabs inside one window. Each alt logs in without opening a heavy second game screen.",
      "wb.maidP1": "Follows your main account server and room automatically with With Master mode.",
      "wb.maidP2": "Auto-equips popular support classes such as Lord of Order, Legion Revenant, ArchPaladin, and StoneCrusher.",
      "wb.maidStartAll": "Start All Alts",
      "wb.maidStopAll": "Stop All",
      "wb.maidAdd": "+ Add Alt",
      "wb.maidClassLabel": "Alt Class Preset",
      "wb.ruffleTitle": "Ruffle Settings (Built-in)",
      "wb.ruffleDesc": "Right-click anywhere on the game screen to open the built-in Ruffle Settings panel—no extra windows or client restarts needed.",
      "wb.ruffleP1": "Adjust render Scale (%), switch Graphics backend (Auto, Vulkan, DX12, OpenGL), or toggle Smooth Motion and Mute Audio.",
      "wb.ruffleP2": "Monitor live RAM usage, pick a memory limit, click Clean RAM, or toggle Show FPS on screen.",
      "wb.codexTitle": "Codex Interface (In-Game SWF)",
      "wb.codexDesc": "Upgrades AQW's native Flash interface directly inside the game screen with no extra overlay windows. Individual visuals can be toggled anytime under Options → Codex → Interface.",
      "wb.codexP1": "Dual-Panel Bank & Smart Inventory: independent Bank & Inventory columns, rarity/AC/Gold/Legend/Favorite filters, combined search, [Q]/[E] & [A]/[D] category hotkeys, Multi-select bulk transfer, vertical Class filter, real Potion/Tonic/Elixir icons, Auto-Sort, and sequential Multi-Use.",
      "wb.codexP2": "Shop, Merge & Quest Owned Badges: displays compact Owned / Quantity pills right on Shop, Merge Shop, and Quest Reward rows.",
      "wb.codexP3": "Enhanced /who & AREA STATS HUD: /who (U) shows live player HP and active Tonic/Elixir icons with hover tooltips; click Codex Stats for the draggable multi-column AREA STATS overlay (name, class below, HP/MP bars, click-to-target, self-excluded).",
      "wb.codexP4": "Overhead HP Bar ([V]): thin color-tiered HP bars above characters with a centered red X marker when a player is defeated (0 HP).",
      "wb.codexP5": "Boss Combat Ribbons & Focus Crosshair: replaces plain yellow battle text with color-coded tapered ribbons (Hazard, CC, Skill Lock, Effect End) and upgrades Focus into a clean single-ring crosshair.",
      "wb.codexP6": "Dynamic Login Scene & Safe Keyboard Nav: random AQW map + your last equipped outfit on login, plus safe Arrow/Space navigation that blocks accidental walking in menus.",
      "wb.codexTabStats": "Area Stats & HP Bar",
      "wb.codexTabBoss": "Boss Ribbons & Focus",
      "wb.codexTabWho": "/who & Owned",
      "wb.codexTabBank": "Bank & Inventory",
      "sim.title": "Chat Shortcuts & Animated Emojis",
      "sim.sub": "Type /join to search AQW maps instantly, or type : to drop animated emojis right into your character speech bubble.",
      "sim.inputLabel": "Try typing /join or : emoji",
      "sim.send": "Send",
      "cap.grimoireTitle": "Like Grimoire Client",
      "cap.grimoireDesc": "Includes the familiar Bot Editor, Fast Travels, Loaders, Bank helper, Drop UI, Packet tools, and community Plugins.",
      "cap.codexTitle": "New CODEX Tools",
      "cap.codexDesc": "Adds Room Voice Chat, Maid Codex, Alchemist, Skill Moment, Loop Taunt, Quest Pinner, Bypass Map, UI Skins, and Super Lag Killer.",
      "cap.swfTitle": "CODEX In-Game SWF Interface",
      "cap.swfDesc": "Upgrades AQW's native screens with Dual-Panel Bank & smart Inventory, Shop/Quest Owned badges, live /who & Area Stats HUD, Overhead HP Bars, Boss Ribbons, Focus crosshair, and a Dynamic Login Scene.",
      "cap.ruffleTitle": "Ruffle Settings (Built-in)",
      "cap.ruffleDesc": "Right-click the game screen to open it—switch Graphics (Auto, Vulkan, DX12, OpenGL), Scale, Smooth Motion, Mute Audio, Show FPS, or Clean RAM.",
      "bank.title": "Ready-to-Use Scripts (CodexBank)",
      "bank.desc": "These scripts are already included inside the app under CodexBank. Search by boss, quest, or class to see what is inside.",
      "bank.sourceLocal": "Saved list loaded",
      "bank.sourceLive": "Live list from GitHub",
      "bank.refresh": "Refresh List",
      "bank.searchLabel": "Find a script by boss, quest, or author",
      "bank.searchPlaceholder": "e.g. Ultra Dage, Archmage, Darkon",
      "bank.all": "All",
      "bank.loading": "Refreshing script list...",
      "bank.empty": "No scripts match that search or category.",
      "bank.resetFilters": "Show All Again",
      "bank.error": "Could not reach GitHub right now. Showing the saved script list instead.",
      "bank.retry": "Try Again",
      "rel.title": "Download & Latest Changes",
      "rel.checking": "Checking latest release...",
      "rel.primaryLead": "Recommended for first-time players: download the full Windows folder below, extract it, and run GrimCodex Ruffle.exe.",
      "rel.downloadZipBtn": "Download Full Package",
      "rel.totalUsersLabel": "Total Downloads",
      "rel.latestUsersLabel": "Latest Version Downloads",
      "rel.otherFiles": "Other release files (for manual updates)",
      "rel.viewAllAssets": "View all downloads",
      "rel.whatsNew": "What Changed in This Version",
      "install.title": "How to Install & Update",
      "install.newUsers": "First-Time Setup",
      "install.step1": "Download the Full Package (.zip) button on the left.",
      "install.step2": "Right-click the downloaded file and choose Extract All into a normal folder (do not launch it from inside the zip).",
      "install.step3": "Open GrimCodex Ruffle.exe and log in like normal. No Flash Player needed.",
      "install.existingUsers": "Already Installed?",
      "install.existingDesc": "You do not need to re-download the zip every update. Open About then Update App inside the client, and your saved accounts, settings, and scripts will stay safe.",
      "install.reqTitle": "What Your PC Needs",
      "install.reqOsLabel": "Windows:",
      "install.reqOsVal": "Windows (64-bit)",
      "install.reqFlashLabel": "Adobe Flash:",
      "install.reqFlashVal": "Not needed (built right in)",
      "faq.title": "Common Questions",
      "faq.subtitle": "Quick answers for getting started, keeping your settings safe, and fixing common Windows prompts.",
      "faq.q1": "Do I need to install Adobe Flash Player first?",
      "faq.a1": "No. Everything needed to run AQW is already inside the folder you download.",
      "faq.q2": "What should I do if the game lags or the screen turns black?",
      "faq.a2": "If the graphics driver runs into trouble at startup, the app switches to a backup graphics mode automatically on the next launch. You can also right-click the game screen anytime to lower render scale, free RAM, or turn on Super Lag Killer.",
      "faq.q3": "Will updating erase my saved accounts or custom scripts?",
      "faq.a3": "No. Using About then Update App inside the client only updates the app files and leaves your saved accounts, settings, and scripts untouched.",
      "faq.q4": "How can I add my own chat emojis?",
      "faq.a4": "Put any .gif or .png picture inside the data/emoji/ folder. The file name becomes its :emoji: shortcut automatically without restarting the game.",
      "faq.q5": "Why does Windows SmartScreen show a warning?",
      "faq.a5": "This is a free open-source community app without a paid corporate publisher certificate. Always make sure you download directly from the official zsxbb/grimcodex-ruffle GitHub Releases page before clicking More info and Run anyway.",
      "footer.license": "Free & Open-Source (GPL-3.0)",
      "footer.notice": "Grimoire Li x CODEX Ruffle AQW. This open-source project is free and not for sale. Anyone redistributing or rebuilding it must keep the GPL-3.0 license and original credits intact.",
      "footer.creditsTitle": "Credits"
    },
    id: {
      skip: "Loncat ke konten utama",
      "nav.features": "Fitur",
      "nav.scripts": "Skrip",
      "nav.install": "Pasang",
      "nav.faq": "FAQ",
      "nav.download": "Unduh",
      "nav.menu": "Menu",
      "nav.github": "Halaman GitHub",
      "hero.title": "Grinding Tanpa Bosan",
      "hero.subtitle": "Nikmati AdventureQuest Worlds dengan animasi penuh, paket lengkap alat farming, dan fitur quality-of-life yang praktis dalam satu aplikasi.",
      "hero.ctaDownload": "Unduh untuk Windows",
      "hero.ctaGuide": "Cara Pasang",
      "facts.release": "Versi Terbaru",
      "facts.platform": "Sistem",
      "facts.platformVal": "Windows (64-bit)",
      "facts.scripts": "Skrip Bawaan",
      "facts.downloads": "Total Unduhan",
      "facts.latestPending": "Memeriksa...",
      "facts.loading": "Memeriksa...",
      "facts.unavailable": "Lihat di Releases",
      "plate.kicker": "KLIEN GRATIS & OPEN-SOURCE",
      "plate.spec": "Ekstrak lalu langsung main. Tanpa perlu Adobe Flash.",
      "plates.heading": "Kenapa Memakai GrimCodex Ruffle",
      "plates.sub": "Dibuat agar AQW berjalan lancar di Windows modern dengan alat bantu harian dalam satu aplikasi.",
      "plates.c1Tag": "#1 RINGAN & STABIL",
      "plates.c1Title": "Grimoire Harus Terus Hidup.",
      "plates.c1Desc": "Kami mengambil fondasi ikonik Grimoire dan mengangkatnya menjadi sesuatu yang luar biasa. Semua terlahir kembali dalam antarmuka Codex yang rapi, bebas lag, dan terus berkembang sesuai kebutuhan Anda.",
      "plates.c2Tag": "#2 BANTUAN BOSS & TIM",
      "plates.c2Title": "Siap untuk Ultra Boss",
      "plates.c2Desc": "Pemicu skill otomatis saat pesan boss muncul, giliran taunt rapi, dan dukungan akun alt dalam satu aplikasi.",
      "plates.c3Tag": "#3 SKRIP & MAP",
      "plates.c3Title": "Koleksi Siap Pakai",
      "plates.c3Desc": "Tersedia skrip quest dan boss bawaan, pencarian map AQW untuk /join cepat, serta emoji animasi di chat.",
      "plates.c4Tag": "#4 RUNTIME SKUA",
      "plates.c4Title": "Skua Integrated",
      "plates.c4DescPre": "Jalankan skrip C# langsung di dalam GrimCodex. Didukung oleh ",
      "plates.c4DescPost": " — dukung mereka di GitHub.",
      "feat.title": "Fitur Utama di Dalam Aplikasi",
      "wb.groupInterface": "Codex Interface",
      "wb.groupTools": "Codex Tools",
      "wb.tabSkill": "Skill Moment",
      "wb.tabTaunt": "Loop Taunt",
      "wb.tabVoice": "Voice Chat",
      "wb.tabCodexUi": "UI In-Game",
      "wb.tabBypass": "Bypass Map",
      "wb.tabPinner": "Quest Pinner",
      "wb.tabAlchemist": "Alchemist",
      "wb.tabSkins": "UI Skins",
      "wb.tabLag": "Super Lag Killer",
      "wb.tabMaid": "Maid Codex",
      "wb.tabChat": "Chat & Emoji",
      "wb.tabRuffle": "Pengaturan Ruffle",
      "wb.reset": "Atur Ulang",
      "wb.skillTitle": "Skill Moment",
      "wb.skillDesc": "Otomatis mengaktifkan skill pilihan tepat saat boss memunculkan teks peringatan atau saat HP boss menyentuh batas yang Anda atur.",
      "wb.skillP1": "Tidak pernah telat cast heal, shield, atau nuke saat melawan Ultra Speaker maupun Champion Drakath.",
      "wb.skillP2": "Berjalan selaras dengan Auto Attack tanpa mengacaukan kombo biasa.",
      "wb.skillSimBoss": "Simulasi HP Ultra Boss",
      "wb.skillSliderLabel": "Geser HP Boss turun untuk memicu skill pertahanan",
      "wb.skillTriggerMsg": "Simulasikan Pesan Peringatan Boss",
      "wb.tauntTitle": "Loop Taunt (Scroll of Enrage)",
      "wb.tauntDesc": "Mengatur giliran taunt boss bersama rekan tim. Cukup pilih Taunt 1 atau Taunt 2, lalu durasi Focus boss dipantau otomatis.",
      "wb.tauntP1": "Menunggu giliran rekan Anda sebelum memakai giliran Anda.",
      "wb.tauntP2": "Dilengkapi timer cadangan jika ada taunt yang terlewat.",
      "wb.tauntRoleLabel": "Peran Anda",
      "wb.tauntActive": "Giliran Aktif",
      "wb.tauntFocus": "Status Focus Boss",
      "wb.tauntNext": "Lanjut ke Giliran Berikutnya",
      "wb.tauntStart": "Mulai Loop Otomatis",
      "wb.tauntStop": "Hentikan Loop",
      "wb.voiceTitle": "Voice Chat Per Ruangan",
      "wb.voiceDesc": "Ngobrol langsung dengan pemain di server, map, dan ruangan AQW yang sama tanpa membuka aplikasi tambahan.",
      "wb.voiceP1": "Ruangan suara otomatis berpindah saat Anda memakai /join ke map baru.",
      "wb.voiceP2": "Tersedia tombol cepat Mute, Deafen, Mic Boost, dan indikator siapa yang sedang bicara.",
      "wb.voiceMute": "Bisukan Mic",
      "wb.voiceDeafen": "Matikan Suara",
      "wb.voiceSpeak": "Tes Mic",
      "wb.voiceBoost": "Penguat Mic",
      "wb.bypassTitle": "Bypass Map",
      "wb.bypassDesc": "Membuka kunci map cerita di sisi klien agar Anda bisa langsung masuk ke map terlarang atau menyusul teman.",
      "wb.bypassP1": "Satu tombol langsung membuka zona cerita yang terkunci pada sesi Anda saat ini.",
      "wb.bypassP2": "Cocok dipadukan dengan /join otomatis untuk langsung masuk ke ruangan farming.",
      "wb.bypassMapName": "Map Cerita Tujuan",
      "wb.bypassGateLabel": "Status Akses",
      "wb.bypassBtnEnable": "Aktifkan Bypass Map",
      "wb.bypassBtnDisable": "Matikan Bypass Map",
      "wb.bypassBtnEnter": "Coba Masuk Map",
      "wb.pinnerTitle": "Quest Pinner",
      "wb.pinnerDesc": "Simpan quest harian dan mingguan favorit dalam satu daftar agar bisa diambil dan diselesaikan dengan sekali klik.",
      "wb.pinnerP1": "Sudah berisi quest Ultra Daily dan Weekly populer secara bawaan.",
      "wb.pinnerP2": "Mendukung Auto Turn-In sambil bertarung tanpa membuka jendela quest.",
      "wb.pinnerAccept": "Ambil yang Dicentang",
      "wb.pinnerTurnIn": "Auto Turn-In",
      "wb.alchTitle": "Alchemist",
      "wb.alchDesc": "Meracik tonic, elixir, dan potion otomatis dari resep AQW bawaan tanpa harus memainkan mini-game alchemy secara manual.",
      "wb.alchP1": "Pilih potion, cek bahan yang diperlukan, lalu racik hingga jumlah target terpenuhi.",
      "wb.alchP2": "Otomatis mengambil potion yang selesai dibuat.",
      "wb.alchPickLabel": "Pilih Resep Alchemy",
      "wb.alchBrewBtn": "Racik +1 Potion",
      "wb.skinsTitle": "UI Skins",
      "wb.skinsDesc": "Sesuaikan tampilan aplikasi GrimCodex dengan preset warna bawaan, warna panel bebas, serta teks tajam di layar resolusi tinggi.",
      "wb.skinsP1": "Ganti tema kapan saja dan pilihan Anda otomatis tersimpan.",
      "wb.skinsP2": "Pilih ukuran dan jenis huruf agar tombol dan daftar skrip mudah dibaca.",
      "wb.skinsMockText": "Pratinjau warna toolbar dan tombol aplikasi",
      "wb.lagTitle": "Super Lag Killer",
      "wb.lagDesc": "Menjeda grafis Flash berat saat farming lama sambil tetap menampilkan HUD ringan berisi HP, MP, map, target, dan tas Anda.",
      "wb.lagP1": "Menghemat GPU dan RAM secara drastis saat farming semalaman atau di laptop.",
      "wb.lagP2": "Kembalikan tampilan game normal kapan saja dengan satu klik.",
      "wb.lagToggleOn": "Aktifkan Super Lag Killer",
      "wb.lagToggleOff": "Kembalikan Grafis Normal",
      "wb.maidTitle": "Maid Codex",
      "wb.maidDesc": "Jalankan akun alt pendukung dalam tab ringan di satu jendela. Setiap alt masuk tanpa membuka layar game kedua yang berat.",
      "wb.maidP1": "Mengikuti server dan ruangan akun utama secara otomatis lewat mode With Master.",
      "wb.maidP2": "Memakai class support populer secara otomatis seperti Lord of Order, Legion Revenant, ArchPaladin, dan StoneCrusher.",
      "wb.maidStartAll": "Jalankan Semua Alt",
      "wb.maidStopAll": "Hentikan Semua",
      "wb.maidAdd": "+ Tambah Alt",
      "wb.maidClassLabel": "Preset Class Alt",
      "wb.ruffleTitle": "Ruffle Settings (Bawaan)",
      "wb.ruffleDesc": "Klik kanan di mana saja pada layar game untuk membuka menu Ruffle Settings bawaan—tanpa jendela tambahan atau restart klien.",
      "wb.ruffleP1": "Atur Scale (%) tampilan, pilih backend Graphics (Auto, Vulkan, DX12, OpenGL), serta nyalakan Smooth Motion atau Mute Audio.",
      "wb.ruffleP2": "Pantau pemakaian RAM secara langsung, atur batas memori, klik Clean RAM, atau tampilkan Show FPS di layar.",
      "wb.codexTitle": "Codex Interface (UI In-Game)",
      "wb.codexDesc": "Memperbarui antarmuka Flash bawaan AQW langsung di dalam layar game tanpa jendela tambahan. Tampilan fitur bisa diaktifkan/dimatikan kapan saja lewat Options → Codex → Interface.",
      "wb.codexP1": "Bank Dual-Panel & Inventory Pintar: kolom Bank dan Inventory terpisah, filter rarity/AC/Gold/Legend/Favorit, pencarian gabungan, pintasan kategori [Q]/[E] & [A]/[D], Multi-select pindah massal, filter Class vertikal, ikon asli Potion/Tonic/Elixir, Auto-Sort, dan antrean Multi-Use berurutan.",
      "wb.codexP2": "Indikator Owned di Shop, Merge & Quest: menampilkan lencana Owned / jumlah milik Anda langsung di baris Shop, Merge Shop, dan hadiah Quest.",
      "wb.codexP3": "/who Live & HUD AREA STATS: menu /who (U) menampilkan HP live serta ikon Tonic/Elixir aktif dengan tooltip; klik Codex Stats untuk panel AREA STATS multi-kolom (nama, class di bawah nama, bar HP/MP, klik untuk target, tanpa menduplikasi karakter sendiri).",
      "wb.codexP4": "Overhead HP Bar ([V]): bar HP tipis berwarna sesuai sisa darah di atas karakter, plus tanda X merah di tengah saat pemain mati (HP 0).",
      "wb.codexP5": "Pita Notifikasi Boss & Ikon Focus: mengganti teks kuning biasa dengan pita berwarna (Hazard, CC, Skill Lock, Effect End) serta ikon aura Focus model bidikan ring tunggal yang bersih.",
      "wb.codexP6": "Layar Login Dinamis & Navigasi Keyboard Aman: latar login menampilkan map AQW acak dengan outfit terakhir Anda, dan tombol panah/spasi di menu tidak membuat karakter ikut berjalan.",
      "wb.codexTabStats": "Area Stats & HP Bar",
      "wb.codexTabBoss": "Notif Boss & Focus",
      "wb.codexTabWho": "/who & Owned",
      "wb.codexTabBank": "Bank & Inventory",
      "sim.title": "Pintasan Chat & Emoji Animasi",
      "sim.sub": "Ketik /join untuk mencari map AQW seketika, atau ketik : untuk mengirim emoji animasi ke balon chat karakter.",
      "sim.inputLabel": "Coba ketik /join atau : emoji",
      "sim.send": "Kirim",
      "cap.grimoireTitle": "Seperti Klien Grimoire",
      "cap.grimoireDesc": "Tetap lengkap dengan Bot Editor, Fast Travels, Loaders, pengelola Bank, Drop UI, alat paket, dan dukungan Plugin.",
      "cap.codexTitle": "Fitur Baru CODEX",
      "cap.codexDesc": "Menambah Room Voice Chat, Maid Codex, Alchemist, Skill Moment, Loop Taunt, Quest Pinner, Bypass Map, UI Skins, dan Super Lag Killer.",
      "cap.swfTitle": "Antarmuka SWF CODEX In-Game",
      "cap.swfDesc": "Memperbarui layar game dengan Bank Dual-Panel & Inventory pintar, lencana Owned di Shop/Quest, /who & Area Stats HUD, Overhead HP Bar, pita notif Boss, ikon Focus bersih, serta layar login dinamis.",
      "cap.ruffleTitle": "Ruffle Settings (Bawaan)",
      "cap.ruffleDesc": "Klik kanan layar game untuk membukanya—atur Graphics (Auto, Vulkan, DX12, OpenGL), Scale, Smooth Motion, Mute Audio, Show FPS, atau Clean RAM.",
      "bank.title": "Koleksi Skrip Siap Pakai (CodexBank)",
      "bank.desc": "Semua skrip ini sudah tersedia di dalam menu CodexBank aplikasi. Cari berdasarkan boss, quest, atau class untuk melihat daftarnya.",
      "bank.sourceLocal": "Daftar tersimpan dimuat",
      "bank.sourceLive": "Daftar langsung dari GitHub",
      "bank.refresh": "Segarkan Daftar",
      "bank.searchLabel": "Cari skrip berdasarkan nama boss, quest, atau pembuat",
      "bank.searchPlaceholder": "mis. Ultra Dage, Archmage, Darkon",
      "bank.all": "Semua",
      "bank.loading": "Memperbarui daftar skrip...",
      "bank.empty": "Tidak ada skrip yang cocok dengan pencarian atau kategori ini.",
      "bank.resetFilters": "Tampilkan Semua",
      "bank.error": "Tidak dapat menghubungi GitHub saat ini. Menampilkan daftar skrip tersimpan.",
      "bank.retry": "Coba Lagi",
      "rel.title": "Unduh & Catatan Pembaruan",
      "rel.checking": "Memeriksa rilis terbaru...",
      "rel.primaryLead": "Untuk pengguna baru: unduh paket lengkap Windows di bawah ini, ekstrak foldernya, lalu jalankan GrimCodex Ruffle.exe.",
      "rel.downloadZipBtn": "Unduh Paket Lengkap",
      "rel.totalUsersLabel": "Total Unduhan",
      "rel.latestUsersLabel": "Unduhan Versi Terbaru",
      "rel.otherFiles": "Berkas rilis lainnya (untuk pembaruan manual)",
      "rel.viewAllAssets": "Lihat semua berkas",
      "rel.whatsNew": "Yang Baru di Versi Ini",
      "install.title": "Cara Pasang & Perbarui",
      "install.newUsers": "Pemakaian Pertama Kali",
      "install.step1": "Klik tombol Unduh Paket Lengkap (.zip) di sebelah kiri.",
      "install.step2": "Klik kanan berkas hasil unduhan lalu pilih Extract All ke folder biasa (jangan jalankan langsung dari dalam zip).",
      "install.step3": "Buka GrimCodex Ruffle.exe lalu login seperti biasa. Tidak perlu memasang Flash Player.",
      "install.existingUsers": "Sudah Pernah Pasang?",
      "install.existingDesc": "Anda tidak perlu mengunduh ulang file zip setiap ada pembaruan. Cukup buka menu About lalu Update App di dalam aplikasi; akun tersimpan, pengaturan, dan skrip Anda tetap aman.",
      "install.reqTitle": "Kebutuhan PC",
      "install.reqOsLabel": "Windows:",
      "install.reqOsVal": "Windows (64-bit)",
      "install.reqFlashLabel": "Adobe Flash:",
      "install.reqFlashVal": "Tidak dibutuhkan (sudah terpasang di dalam)",
      "faq.title": "Pertanyaan Umum",
      "faq.subtitle": "Jawaban singkat untuk mulai bermain, menjaga keamanan skrip, dan mengatasi peringatan Windows.",
      "faq.q1": "Apakah saya perlu memasang Adobe Flash Player terlebih dahulu?",
      "faq.a1": "Tidak. Semua yang dibutuhkan untuk menjalankan AQW sudah ada di dalam folder yang Anda unduh.",
      "faq.q2": "Bagaimana jika game terasa patah-patah atau layar menjadi hitam?",
      "faq.a2": "Jika driver grafis bermasalah saat aplikasi dibuka, aplikasi otomatis beralih ke mode grafis cadangan pada peluncuran berikutnya. Anda juga bisa klik kanan di layar game kapan saja untuk menurunkan resolusi render, membersihkan RAM, atau mengaktifkan Super Lag Killer.",
      "faq.q3": "Apakah update akan menghapus akun tersimpan atau skrip saya?",
      "faq.a3": "Tidak. Memakai menu About lalu Update App di dalam aplikasi hanya memperbarui berkas program tanpa menyentuh akun tersimpan, pengaturan, maupun skrip lokal Anda.",
      "faq.q4": "Bagaimana cara menambah emoji chat sendiri?",
      "faq.a4": "Taruh gambar .gif atau .png apa saja ke dalam folder data/emoji/. Nama berkas otomatis menjadi pintasan :emoji: tanpa perlu menutup game.",
      "faq.q5": "Kenapa Windows SmartScreen memunculkan peringatan saat pertama dibuka?",
      "faq.a5": "Aplikasi ini adalah proyek komunitas gratis dan open-source tanpa sertifikat penerbit komersial berbayar. Pastikan Anda mengunduh langsung dari halaman resmi GitHub Releases zsxbb/grimcodex-ruffle sebelum memilih More info lalu Run anyway.",
      "footer.license": "Gratis & Open-Source (GPL-3.0)",
      "footer.notice": "Grimoire Li x CODEX Ruffle AQW. Proyek open-source ini gratis dan tidak untuk diperjualbelikan. Siapa pun yang membagikan ulang atau mengompilasi ulang wajib menjaga lisensi GPL-3.0 dan kredit asli.",
      "footer.creditsTitle": "Kredit"
    }
  };

  const SAMPLE_MAPS = [
    { cmd: "/join ultradarkon", slug: "Ultra Darkon" },
    { cmd: "/join ultradage", slug: "Ultra Dage" },
    { cmd: "/join championdrakath", slug: "Champion Drakath" },
    { cmd: "/join ultraengineer", slug: "Ultra Timeinn (Engineer)" },
    { cmd: "/join astralshrine", slug: "Astral Shrine" },
    { cmd: "/join eclipse", slug: "Ascend Eclipse" },
    { cmd: "/join yulgar", slug: "Yulgar's Inn" },
    { cmd: "/join battleon", slug: "Battleon Town" },
    { cmd: "/join icestormarena", slug: "Icestorm Arena" }
  ];

  const SAMPLE_EMOJIS = [
    { code: "kekw", src: "./assets/emoji/kekw.gif", label: "kekw.gif" },
    { code: "laughcat", src: "./assets/emoji/laughcat.gif", label: "laughcat.gif" },
    { code: "clappepe", src: "./assets/emoji/clappepe.gif", label: "clappepe.gif" },
    { code: "yespepe", src: "./assets/emoji/yespepe.gif", label: "yespepe.gif" }
  ];

  const state = {
    lang: "en",
    manifest: null,
    manifestSource: "local",
    releaseInfo: null,
    activeCategory: "All",
    searchQuery: "",
    isLoadingManifest: false,
    manifestError: false,
    showAllScripts: false,
    simSuggestions: [],
    simSelectedIndex: 0,
    wb: {
      skillFired: false,
      tauntRole: 1,
      tauntTurn: 1,
      tauntTimerId: null,
      voiceMuted: false,
      voiceDeafened: false,
      voiceSpeaking: false,
      voiceBoost: 100,
      bypassEnabled: false,
      pinned: [
        { name: "Ultra Speaker Weekly", checked: true },
        { name: "Ultra Dage Weekly", checked: true },
        { name: "Ultra Darkon Weekly", checked: false },
        { name: "Templeshrine Mid Daily", checked: true },
        { name: "Crafted: Scrolls of Enrage", checked: false }
      ],
      alchRecipeIdx: 0,
      alchCount: 0,
      skin: "crimson",
      lagKillerOn: false,
      maidRunning: false,
      maidAlts: [
        { name: "Alt_Support1", cls: "Lord of Order" },
        { name: "Alt_Support2", cls: "ArchPaladin" }
      ],
      ruffle: {
        smooth: false,
        mute: false,
        scale: 100,
        gfx: "DX12",
        ramMb: 441,
        limitMb: 1024,
        showFps: false
      },
      codex: {
        mode: "stats",
        hpStage: 0,
        targetIdx: 0,
        ribbonKind: "hazard",
        ownedOn: true,
        bankFilter: "all",
        bankItems: [
          { id: 1, name: "Necrotic Sword of Doom", loc: "bank", ac: true, potion: false, selected: true },
          { id: 2, name: "Legion Revenant", loc: "bank", ac: true, potion: false, selected: false },
          { id: 3, name: "Fate Tonic (x25)", loc: "inv", ac: false, potion: true, selected: false },
          { id: 4, name: "Potent Battle Elixir (x20)", loc: "inv", ac: false, potion: true, selected: false },
          { id: 5, name: "Empowered Caladbolg", loc: "inv", ac: true, potion: false, selected: false },
          { id: 6, name: "Scroll of Enrage (x99)", loc: "bank", ac: false, potion: true, selected: false }
        ]
      }
    }
  };

  const els = {};

  function cacheElements() {
    els.html = document.documentElement;
    els.langToggle = document.getElementById("lang-toggle");
    els.langLabel = document.getElementById("lang-label");
    els.mobileMenuBtn = document.getElementById("mobile-menu-btn");
    els.mobileDrawer = document.getElementById("mobile-drawer");
    els.heroDownloadCta = document.getElementById("hero-download-cta");
    els.heroVersionTag = document.getElementById("hero-version-tag");
    els.factVersion = document.getElementById("fact-version");
    els.factScripts = document.getElementById("fact-scripts");
    els.factDownloads = document.getElementById("fact-downloads");
    els.bankSourceNote = document.getElementById("bank-source-note");
    els.bankRefreshBtn = document.getElementById("bank-refresh-btn");
    els.bankSearch = document.getElementById("bank-search");
    els.bankCategories = document.getElementById("bank-categories");
    els.bankStateBanner = document.getElementById("bank-state-banner");
    els.bankCountText = document.getElementById("bank-count-text");
    els.bankGrid = document.getElementById("bank-grid");
    els.bankMoreWrap = document.getElementById("bank-more-wrap");
    els.bankMoreBtn = document.getElementById("bank-more-btn");
    els.relTagBadge = document.getElementById("rel-tag-badge");
    els.relPublished = document.getElementById("rel-published");
    els.relDownloadsTotal = document.getElementById("rel-downloads-total");
    els.relPrimaryZip = document.getElementById("rel-primary-zip");
    els.relZipMeta = document.getElementById("rel-zip-meta");
    els.dlStatTotal = document.getElementById("dl-stat-total");
    els.dlStatLatest = document.getElementById("dl-stat-latest");
    els.relChangelogText = document.getElementById("rel-changelog-text");
    els.relAssetsList = document.getElementById("rel-assets-list");
    els.simInput = document.getElementById("sim-chat-input");
    els.simPopup = document.getElementById("sim-popup");
    els.simBubble = document.getElementById("sim-bubble");
    els.simBubbleContent = document.getElementById("sim-bubble-content");
    els.simSendBtn = document.getElementById("sim-send-btn");
    els.simHint = document.getElementById("sim-hint");
  }

  function t(key) {
    return (I18N[state.lang] && I18N[state.lang][key]) || I18N.en[key] || key;
  }

  function applyLanguage(lang) {
    state.lang = lang === "id" ? "id" : "en";
    els.html.setAttribute("lang", state.lang);
    if (els.langLabel) {
      els.langLabel.textContent = state.lang.toUpperCase();
    }

    document.querySelectorAll("[data-i18n]").forEach((node) => {
      const key = node.getAttribute("data-i18n");
      const val = t(key);
      if (val) node.textContent = val;
    });

    if (els.bankSearch) {
      els.bankSearch.setAttribute("placeholder", t("bank.searchPlaceholder"));
    }
    updateSyncStatusText();
    updateSimHint();
    renderWorkbenchContent();
    renderCategories();
    renderBank();
    renderReleaseSection();

    try {
      localStorage.setItem("grimcodex_lang", state.lang);
    } catch (_) {
      /* ignore */
    }
  }

  function updateSimHint() {
    if (!els.simHint) return;
    els.simHint.textContent = state.lang === "id"
      ? "Tips: tekan Tab atau klik saran untuk melengkapi."
      : "Tip: press Tab or click a suggestion to autocomplete.";
  }

  function updateSyncStatusText() {
    if (els.bankSourceNote) {
      els.bankSourceNote.textContent = state.manifestSource === "live"
        ? t("bank.sourceLive")
        : t("bank.sourceLocal");
    }
  }

  function setupMobileDrawer() {
    if (!els.mobileMenuBtn || !els.mobileDrawer) return;

    function closeDrawer(returnFocus = false) {
      els.mobileDrawer.hidden = true;
      els.mobileMenuBtn.setAttribute("aria-expanded", "false");
      if (returnFocus) els.mobileMenuBtn.focus();
    }

    els.mobileMenuBtn.addEventListener("click", () => {
      const isOpen = els.mobileMenuBtn.getAttribute("aria-expanded") === "true";
      if (isOpen) {
        closeDrawer(false);
      } else {
        els.mobileDrawer.hidden = false;
        els.mobileMenuBtn.setAttribute("aria-expanded", "true");
      }
    });

    els.mobileDrawer.querySelectorAll("a").forEach((link) => {
      link.addEventListener("click", () => closeDrawer(false));
    });

    document.addEventListener("keydown", (e) => {
      if (e.key === "Escape" && !els.mobileDrawer.hidden) {
        closeDrawer(true);
      }
    });
  }

  function getScriptCategory(scriptName) {
    if (!scriptName.includes("/")) return "General";
    return scriptName.split("/")[0];
  }

  function getCategories() {
    if (!state.manifest || !Array.isArray(state.manifest.scripts)) return ["All"];
    const set = new Set();
    state.manifest.scripts.forEach((s) => set.add(getScriptCategory(s.name)));
    return ["All", ...Array.from(set).sort((a, b) => a.localeCompare(b))];
  }

  function renderCategories() {
    if (!els.bankCategories) return;
    const categories = getCategories();
    els.bankCategories.innerHTML = "";

    categories.forEach((cat) => {
      const btn = document.createElement("button");
      btn.type = "button";
      btn.className = "cat-btn";
      const isActive = state.activeCategory === cat;
      btn.setAttribute("aria-pressed", String(isActive));
      btn.textContent = cat === "All" ? t("bank.all") : cat;
      btn.addEventListener("click", () => {
        state.activeCategory = cat;
        state.showAllScripts = false;
        renderCategories();
        renderBank();
      });
      els.bankCategories.appendChild(btn);
    });
  }

  function renderBankBanner() {
    if (!els.bankStateBanner) return;

    if (state.isLoadingManifest) {
      els.bankStateBanner.hidden = false;
      els.bankStateBanner.setAttribute("data-kind", "loading");
      els.bankStateBanner.innerHTML = "";
      const msg = document.createElement("span");
      msg.textContent = t("bank.loading");
      els.bankStateBanner.appendChild(msg);
      return;
    }

    if (state.manifestError) {
      els.bankStateBanner.hidden = false;
      els.bankStateBanner.setAttribute("data-kind", "error");
      els.bankStateBanner.innerHTML = "";
      const msg = document.createElement("span");
      msg.textContent = t("bank.error");
      const retryBtn = document.createElement("button");
      retryBtn.type = "button";
      retryBtn.className = "btn-outline";
      retryBtn.textContent = t("bank.retry");
      retryBtn.addEventListener("click", () => loadLiveData(true));
      els.bankStateBanner.append(msg, retryBtn);
      return;
    }

    els.bankStateBanner.hidden = true;
    els.bankStateBanner.innerHTML = "";
  }

  function renderBank() {
    if (!els.bankGrid || !els.bankCountText) return;
    renderBankBanner();

    const scripts = (state.manifest && Array.isArray(state.manifest.scripts))
      ? state.manifest.scripts
      : [];

    const q = state.searchQuery.trim().toLowerCase();
    const filtered = scripts.filter((item) => {
      const cat = getScriptCategory(item.name);
      if (state.activeCategory !== "All" && cat !== state.activeCategory) return false;
      if (!q) return true;
      return (
        item.name.toLowerCase().includes(q) ||
        (item.description || "").toLowerCase().includes(q) ||
        (item.credit || "").toLowerCase().includes(q)
      );
    }).sort((a, b) => a.name.localeCompare(b.name));

    const INITIAL_LIMIT = 9;
    const isFiltering = Boolean(q) || state.activeCategory !== "All";
    const visibleScripts = (isFiltering || state.showAllScripts)
      ? filtered
      : filtered.slice(0, INITIAL_LIMIT);

    els.bankCountText.textContent = state.lang === "id"
      ? `Menampilkan ${visibleScripts.length} dari ${filtered.length} skrip (${scripts.length} total)`
      : `Showing ${visibleScripts.length} of ${filtered.length} scripts (${scripts.length} total)`;

    els.bankGrid.innerHTML = "";

    if (els.bankMoreWrap && els.bankMoreBtn) {
      if (!isFiltering && filtered.length > INITIAL_LIMIT) {
        els.bankMoreWrap.hidden = false;
        els.bankMoreBtn.textContent = state.showAllScripts
          ? (state.lang === "id" ? "Ringkas daftar skrip" : "Show fewer scripts")
          : (state.lang === "id" ? `Tampilkan semua ${filtered.length} skrip` : `Show all ${filtered.length} scripts`);
      } else {
        els.bankMoreWrap.hidden = true;
      }
    }

    if (filtered.length === 0) {
      const emptyBox = document.createElement("div");
      emptyBox.className = "state-banner";
      emptyBox.setAttribute("data-kind", "empty");
      emptyBox.style.gridColumn = "1 / -1";

      const p = document.createElement("span");
      p.textContent = t("bank.empty");
      const resetBtn = document.createElement("button");
      resetBtn.type = "button";
      resetBtn.className = "btn-outline";
      resetBtn.textContent = t("bank.resetFilters");
      resetBtn.addEventListener("click", () => {
        state.activeCategory = "All";
        state.searchQuery = "";
        if (els.bankSearch) els.bankSearch.value = "";
        renderCategories();
        renderBank();
      });

      emptyBox.append(p, resetBtn);
      els.bankGrid.appendChild(emptyBox);
      return;
    }

    const frag = document.createDocumentFragment();
    visibleScripts.forEach((script) => {
      const card = document.createElement("article");
      card.className = "script-card";

      const top = document.createElement("div");
      top.className = "script-top";
      const catSpan = document.createElement("span");
      catSpan.className = "script-category";
      catSpan.textContent = getScriptCategory(script.name);
      const creditSpan = document.createElement("span");
      creditSpan.className = "script-credit";
      creditSpan.textContent = script.credit ? `by ${script.credit}` : "";
      top.append(catSpan, creditSpan);

      const title = document.createElement("h3");
      title.className = "script-name";
      title.textContent = script.name.split("/").pop();

      const desc = document.createElement("p");
      desc.className = "script-desc";
      desc.textContent = script.description || script.name;

      const body = document.createElement("div");
      body.className = "script-body";
      body.append(top, title, desc);

      card.appendChild(body);
      frag.appendChild(card);
    });

    els.bankGrid.appendChild(frag);
  }

  function formatBytes(bytes) {
    if (!bytes || Number.isNaN(bytes)) return "";
    const mb = bytes / (1024 * 1024);
    return `${mb.toFixed(1)} MB`;
  }

  function renderReleaseSection() {
    const rawTag = state.releaseInfo && state.releaseInfo.latest && state.releaseInfo.latest.tag_name;
    const ver = (state.manifest && state.manifest.app_version)
      || (rawTag ? rawTag.replace(/^v/i, "") : "");

    if (ver) {
      if (els.heroVersionTag) {
        els.heroVersionTag.hidden = false;
        els.heroVersionTag.textContent = `v${ver}`;
      }
      if (els.factVersion) els.factVersion.textContent = `v${ver}`;
      if (els.relTagBadge) {
        els.relTagBadge.hidden = false;
        els.relTagBadge.textContent = `v${ver}`;
      }
    } else {
      if (els.heroVersionTag) els.heroVersionTag.hidden = true;
      if (els.relTagBadge) els.relTagBadge.hidden = true;
      if (els.factVersion) els.factVersion.textContent = t("facts.latestPending");
    }

    if (els.heroDownloadCta) els.heroDownloadCta.href = LATEST_RELEASE_URL;
    if (els.relPrimaryZip) els.relPrimaryZip.href = LATEST_RELEASE_URL;

    if (state.manifest && Array.isArray(state.manifest.scripts) && els.factScripts) {
      els.factScripts.textContent = String(state.manifest.scripts.length);
    }

    if (els.relChangelogText && state.manifest) {
      els.relChangelogText.textContent = state.manifest.changelog || "";
    }

    if (state.releaseInfo) {
      const latest = state.releaseInfo.latest;
      const totalDl = state.releaseInfo.totalDownloads || 0;
      const latestDl = state.releaseInfo.latestDownloads || 0;
      const locale = state.lang === "id" ? "id-ID" : "en-US";

      if (els.factDownloads) {
        els.factDownloads.textContent = totalDl > 0
          ? totalDl.toLocaleString(locale)
          : t("facts.unavailable");
      }

      if (els.dlStatTotal) {
        els.dlStatTotal.textContent = totalDl > 0
          ? totalDl.toLocaleString(locale)
          : t("facts.unavailable");
      }

      if (els.dlStatLatest) {
        els.dlStatLatest.textContent = latestDl > 0
          ? latestDl.toLocaleString(locale)
          : t("facts.unavailable");
      }

      if (els.relPublished && latest && latest.published_at) {
        const dt = new Date(latest.published_at).toLocaleDateString(
          locale,
          { year: "numeric", month: "short", day: "numeric" }
        );
        els.relPublished.textContent = state.lang === "id"
          ? `Dirilis ${dt} (${latest.tag_name})`
          : `Released ${dt} (${latest.tag_name})`;
      }

      if (els.relDownloadsTotal && totalDl > 0) {
        const formatted = totalDl.toLocaleString(locale);
        els.relDownloadsTotal.textContent = state.lang === "id"
          ? `Total unduhan: ${formatted}`
          : `Total downloads: ${formatted}`;
      }

      if (latest && Array.isArray(latest.assets) && latest.assets.length > 0 && els.relAssetsList) {
        els.relAssetsList.innerHTML = "";
        latest.assets.forEach((asset) => {
          if (!/^GrimCodex-Ruffle-v[0-9.]+-win64\.zip$/i.test(asset.name)) return;
          const li = document.createElement("li");
          const a = document.createElement("a");
          a.className = "asset-link";
          a.href = asset.browser_download_url;
          a.target = "_blank";
          a.rel = "noopener noreferrer";

          const nameSpan = document.createElement("span");
          nameSpan.className = "mono-val";
          nameSpan.textContent = asset.name;

          const metaSpan = document.createElement("span");
          metaSpan.className = "asset-role";
          const size = formatBytes(asset.size);
          metaSpan.textContent = size;

          a.append(nameSpan, metaSpan);
          li.appendChild(a);
          els.relAssetsList.appendChild(li);

          if (asset.name.endsWith("-win64.zip")) {
            if (els.heroDownloadCta) els.heroDownloadCta.href = asset.browser_download_url;
            if (els.relPrimaryZip) els.relPrimaryZip.href = asset.browser_download_url;
            if (els.relZipMeta && size) els.relZipMeta.textContent = `(v${ver}, ${size})`;
          }
        });
      }
    } else {
      if (els.relPublished) {
        els.relPublished.textContent = ver
          ? (state.lang === "id" ? `Versi v${ver}` : `Version v${ver}`)
          : t("rel.checking");
      }
      if (els.factDownloads) els.factDownloads.textContent = t("facts.unavailable");
      if (els.dlStatTotal) els.dlStatTotal.textContent = t("facts.unavailable");
      if (els.dlStatLatest) els.dlStatLatest.textContent = t("facts.unavailable");
    }
  }

  async function fetchJsonWithTimeout(url, timeoutMs = 5500) {
    const controller = new AbortController();
    const timer = setTimeout(() => controller.abort(), timeoutMs);
    try {
      const resp = await fetch(url, { signal: controller.signal, cache: "no-cache" });
      if (!resp.ok) throw new Error(`HTTP ${resp.status}`);
      return await resp.json();
    } finally {
      clearTimeout(timer);
    }
  }

  function parseShieldsCount(payload) {
    if (!payload) return 0;
    const raw = String(payload.value || payload.message || "").trim().toLowerCase();
    if (!raw) return 0;
    if (raw.endsWith("k")) return Math.round(parseFloat(raw) * 1000) || 0;
    if (raw.endsWith("m")) return Math.round(parseFloat(raw) * 1000000) || 0;
    return parseInt(raw.replace(/[^\d]/g, ""), 10) || 0;
  }

  async function fetchReleaseStats() {
    try {
      const cached = sessionStorage.getItem("grimcodex_rel_cache");
      if (cached) {
        const parsed = JSON.parse(cached);
        if (parsed && (Date.now() - parsed.ts < 300000) && parsed.data) {
          return parsed.data;
        }
      }
    } catch (_) {
      /* ignore */
    }

    let info = null;

    try {
      const releases = await fetchJsonWithTimeout(GITHUB_RELEASES_API, 5000);
      if (Array.isArray(releases) && releases.length > 0) {
        let totalDownloads = 0;
        let latestDownloads = 0;
        releases.forEach((rel, idx) => {
          (rel.assets || []).forEach((a) => {
            const count = Number(a.download_count || 0);
            totalDownloads += count;
            if (idx === 0) latestDownloads += count;
          });
        });
        info = {
          latest: releases[0],
          totalDownloads,
          latestDownloads
        };
      }
    } catch (_) {
      /* fallback to Shields.io or build-time snapshot */
    }

    if (!info) {
      const [totalRes, latestRes, localRes] = await Promise.allSettled([
        fetchJsonWithTimeout(SHIELDS_TOTAL_URL, 5000),
        fetchJsonWithTimeout(SHIELDS_LATEST_URL, 5000),
        fetchJsonWithTimeout(LOCAL_RELEASES_URL, 2500)
      ]);

      const shieldsTotal = totalRes.status === "fulfilled" ? parseShieldsCount(totalRes.value) : 0;
      const shieldsLatest = latestRes.status === "fulfilled" ? parseShieldsCount(latestRes.value) : 0;
      const localData = localRes.status === "fulfilled" ? localRes.value : null;

      if (shieldsTotal > 0 || shieldsLatest > 0 || localData) {
        info = {
          latest: (localData && localData.latest) || null,
          totalDownloads: shieldsTotal || (localData && localData.totalDownloads) || 0,
          latestDownloads: shieldsLatest || (localData && localData.latestDownloads) || 0
        };
      }
    }

    if (info) {
      try {
        sessionStorage.setItem("grimcodex_rel_cache", JSON.stringify({ ts: Date.now(), data: info }));
      } catch (_) {
        /* ignore */
      }
    }
    return info;
  }

  async function loadLiveData(isManual = false) {
    state.isLoadingManifest = true;
    state.manifestError = false;
    updateSyncStatusText();
    if (isManual) renderBankBanner();

    if (!state.manifest) {
      try {
        state.manifest = await fetchJsonWithTimeout(LOCAL_MANIFEST_URL, 3500);
        state.manifestSource = "local";
        renderCategories();
        renderBank();
        renderReleaseSection();
      } catch (_) {
        /* ignore */
      }
    }

    try {
      const liveManifest = await fetchJsonWithTimeout(`${RAW_MANIFEST_URL}?t=${Date.now()}`, 5500);
      if (liveManifest && Array.isArray(liveManifest.scripts)) {
        state.manifest = liveManifest;
        state.manifestSource = "live";
        state.manifestError = false;
      }
    } catch (_) {
      if (isManual) state.manifestError = true;
    } finally {
      state.isLoadingManifest = false;
    }

    const releaseStats = await fetchReleaseStats();
    if (releaseStats) {
      state.releaseInfo = releaseStats;
    }

    updateSyncStatusText();
    renderCategories();
    renderBank();
    renderReleaseSection();
  }

  const ALCHEMY_RECIPES = [
    { name: "Fate Tonic", r1: "Dried Slime", r2: "Trollola Nectar", rune: "Gebo" },
    { name: "Battle Elixir", r1: "Dragon Scale", r2: "Rhison Blood", rune: "Gebo" },
    { name: "Destruction Elixir", r1: "Arashtite Ore", r2: "Dried Slime", rune: "Gebo" },
    { name: "Wise Tonic", r1: "Chaoroot", r2: "Moglin Tears", rune: "Gebo" }
  ];

  function renderWorkbenchContent() {
    const id = state.lang === "id";

    const skillLog = document.getElementById("sim-skill-log");
    const skillHp = document.getElementById("sim-skill-hp");
    const skillHpVal = document.getElementById("sim-skill-hp-val");
    if (skillHp && skillHpVal && skillLog && !skillLog.dataset.custom) {
      skillHpVal.textContent = `${skillHp.value}%`;
      skillLog.textContent = id
        ? "Siap: geser HP boss di bawah setengah atau klik tombol peringatan."
        : "Ready: drag Boss HP below half or click the warning button.";
    }

    const tauntTurn = document.getElementById("sim-taunt-turn");
    const tauntLog = document.getElementById("sim-taunt-log");
    const tauntToggle = document.getElementById("sim-taunt-toggle-btn");
    if (tauntTurn) tauntTurn.textContent = `Taunt ${state.wb.tauntTurn}`;
    if (tauntToggle) {
      tauntToggle.textContent = state.wb.tauntTimerId ? t("wb.tauntStop") : t("wb.tauntStart");
    }
    if (tauntLog && !tauntLog.dataset.custom) {
      tauntLog.textContent = id
        ? `Peran Anda: Taunt ${state.wb.tauntRole}. Giliran aktif: Taunt ${state.wb.tauntTurn}.`
        : `Your role: Taunt ${state.wb.tauntRole}. Active turn: Taunt ${state.wb.tauntTurn}.`;
    }

    const peersEl = document.getElementById("sim-voice-peers");
    const meterEl = document.getElementById("sim-voice-meter");
    if (peersEl) {
      const peers = [
        { name: id ? "Anda" : "You", active: !state.wb.voiceMuted && state.wb.voiceSpeaking },
        { name: "PartyLead", active: !state.wb.voiceDeafened },
        { name: "Taunter2", active: false }
      ];
      peersEl.innerHTML = "";
      peers.forEach((p) => {
        const row = document.createElement("div");
        row.className = "wb-peer-row";
        const n = document.createElement("span");
        n.textContent = p.name;
        const s = document.createElement("span");
        if (p.active) s.className = "wb-peer-speaking";
        s.textContent = p.active
          ? (id ? "Sedang bicara" : "Speaking")
          : (state.wb.voiceDeafened && p.name !== (id ? "Anda" : "You")
            ? (id ? "Dibisukan" : "Deafened")
            : (id ? "Mendengarkan" : "Listening"));
        row.append(n, s);
        peersEl.appendChild(row);
      });
    }
    if (meterEl) {
      const pct = state.wb.voiceMuted
        ? 0
        : (state.wb.voiceSpeaking ? Math.min(100, Math.round(state.wb.voiceBoost * 0.5)) : 14);
      meterEl.style.width = `${pct}%`;
    }

    const bypassStatus = document.getElementById("sim-bypass-status");
    const bypassToggle = document.getElementById("sim-bypass-toggle");
    const bypassLog = document.getElementById("sim-bypass-log");
    if (bypassStatus) {
      bypassStatus.textContent = state.wb.bypassEnabled
        ? (id ? "Terbuka (Bypass Aktif)" : "Unlocked (Bypass Active)")
        : (id ? "Terkunci oleh cerita" : "Locked by story quest");
    }
    if (bypassToggle) {
      bypassToggle.setAttribute("aria-pressed", String(state.wb.bypassEnabled));
      bypassToggle.textContent = state.wb.bypassEnabled
        ? t("wb.bypassBtnDisable")
        : t("wb.bypassBtnEnable");
    }
    if (bypassLog && !bypassLog.dataset.custom) {
      bypassLog.textContent = id
        ? "Klik 'Coba Masuk Map' untuk melihat perbedaannya."
        : "Click 'Try Entering Map' to test access before and after enabling.";
    }

    const pinnerList = document.getElementById("sim-pinner-list");
    const pinnerLog = document.getElementById("sim-pinner-log");
    if (pinnerList) {
      pinnerList.innerHTML = "";
      state.wb.pinned.forEach((q, idx) => {
        const label = document.createElement("label");
        label.className = "wb-check-row";
        const cb = document.createElement("input");
        cb.type = "checkbox";
        cb.checked = q.checked;
        cb.addEventListener("change", () => {
          state.wb.pinned[idx].checked = cb.checked;
        });
        const span = document.createElement("span");
        span.textContent = q.name;
        label.append(cb, span);
        pinnerList.appendChild(label);
      });
    }
    if (pinnerLog && !pinnerLog.dataset.custom) {
      pinnerLog.textContent = id
        ? "Centang quest harian/mingguan lalu klik Ambil atau Auto Turn-In."
        : "Check quests above, then test Accept Checked or Auto Turn-In.";
    }

    const alchReqs = document.getElementById("sim-alch-reqs");
    const alchLog = document.getElementById("sim-alch-log");
    const recipe = ALCHEMY_RECIPES[state.wb.alchRecipeIdx] || ALCHEMY_RECIPES[0];
    if (alchReqs) {
      alchReqs.innerHTML = `
        <div class="wb-kv"><span>${id ? "Bahan 1" : "Reagent 1"}</span><strong>${recipe.r1}</strong></div>
        <div class="wb-kv"><span>${id ? "Bahan 2" : "Reagent 2"}</span><strong>${recipe.r2}</strong></div>
        <div class="wb-kv"><span>${id ? "Rune & Jumlah" : "Rune & Brewed"}</span><strong>${recipe.rune} | ${state.wb.alchCount}x</strong></div>
      `;
    }
    if (alchLog && !alchLog.dataset.custom) {
      alchLog.textContent = id
        ? `Siap meracik ${recipe.name}.`
        : `Ready to brew ${recipe.name}.`;
    }

    const lagBtn = document.getElementById("sim-lag-toggle");
    const lagHud = document.getElementById("sim-lag-hud");
    if (lagBtn) {
      lagBtn.setAttribute("aria-pressed", String(state.wb.lagKillerOn));
      lagBtn.textContent = state.wb.lagKillerOn ? t("wb.lagToggleOff") : t("wb.lagToggleOn");
    }
    if (lagHud) {
      if (state.wb.lagKillerOn) {
        lagHud.innerHTML = `
          <div class="wb-kv"><span>${id ? "Mode Tampilan" : "Display Mode"}</span><strong>${id ? "HUD Ringan Aktif (Grafis dijeda)" : "Light HUD Active (Graphics paused)"}</strong></div>
          <div class="wb-kv"><span>${id ? "Info Terpantau" : "Live Info"}</span><strong>${id ? "HP, MP, Map & Tas tetap tampil" : "HP, MP, Map & Bag stay visible"}</strong></div>
          <div class="wb-kv"><span>${id ? "Status" : "Status"}</span><strong>${id ? "Hemat GPU & RAM aktif" : "Low GPU & RAM mode active"}</strong></div>
        `;
      } else {
        lagHud.innerHTML = `
          <div class="wb-kv"><span>${id ? "Mode Tampilan" : "Display Mode"}</span><strong>${id ? "Grafis Game Penuh Berjalan" : "Full Game Graphics Running"}</strong></div>
          <div class="wb-kv"><span>${id ? "Saran" : "Tip"}</span><strong>${id ? "Aktifkan saat farming lama atau buka banyak akun" : "Turn on during long farms to keep your PC cool"}</strong></div>
        `;
      }
    }

    const maidList = document.getElementById("sim-maid-list");
    if (maidList) {
      maidList.innerHTML = "";
      state.wb.maidAlts.forEach((alt) => {
        const row = document.createElement("div");
        row.className = "wb-peer-row";
        const left = document.createElement("span");
        left.textContent = `${alt.name} (${alt.cls})`;
        const right = document.createElement("span");
        if (state.wb.maidRunning) right.className = "wb-peer-speaking";
        right.textContent = state.wb.maidRunning
          ? (id ? "Mengikuti Master (With Master)" : "Following Master (With Master)")
          : (id ? "Berhenti (Siap)" : "Stopped (Ready)");
        row.append(left, right);
        maidList.appendChild(row);
      });
    }

    const r = state.wb.ruffle;
    const rSmooth = document.getElementById("sim-ruffle-smooth");
    const rSmoothState = document.getElementById("sim-ruffle-smooth-state");
    const rMute = document.getElementById("sim-ruffle-mute");
    const rMuteState = document.getElementById("sim-ruffle-mute-state");
    const rScaleVal = document.getElementById("sim-ruffle-scale-val");
    const rRamLabel = document.getElementById("sim-ruffle-ram-label");
    const rRamFill = document.getElementById("sim-ruffle-ram-fill");
    const rFps = document.getElementById("sim-ruffle-fps");
    const rLog = document.getElementById("sim-ruffle-log");

    if (rSmooth && rSmoothState) {
      rSmooth.setAttribute("aria-pressed", String(r.smooth));
      rSmoothState.textContent = r.smooth ? (id ? "Aktif" : "On") : (id ? "Mati" : "Off");
    }
    if (rMute && rMuteState) {
      rMute.setAttribute("aria-pressed", String(r.mute));
      rMuteState.textContent = r.mute ? (id ? "Aktif" : "On") : (id ? "Mati" : "Off");
    }
    if (rScaleVal) rScaleVal.textContent = `${r.scale} %`;
    document.querySelectorAll(".ruffle-seg-btn").forEach((btn) => {
      btn.setAttribute("aria-pressed", String(btn.getAttribute("data-gfx") === r.gfx));
    });
    if (rRamLabel) rRamLabel.textContent = `RAM ${r.ramMb} MB`;
    if (rRamFill) {
      const denom = r.limitMb > 0 ? r.limitMb : 4096;
      const pct = Math.max(8, Math.min(100, Math.round((r.ramMb / denom) * 100)));
      rRamFill.style.width = `${pct}%`;
    }
    if (rFps) rFps.setAttribute("aria-pressed", String(r.showFps));
    if (rLog && !rLog.dataset.custom) {
      rLog.textContent = id
        ? "Di dalam aplikasi, klik kanan layar game kapan saja untuk membuka menu ini."
        : "Inside the app, right-click anywhere on the game screen to open this menu.";
    }

    renderCodexUiSim(id);
  }

  function renderCodexUiSim(id) {
    const cx = state.wb.codex;
    const stage = document.getElementById("sim-codex-stage");
    const log = document.getElementById("sim-codex-log");
    if (!stage) return;

    document.querySelectorAll(".codex-mode-btn").forEach((btn) => {
      btn.setAttribute("aria-pressed", String(btn.getAttribute("data-cx-mode") === cx.mode));
    });

    stage.innerHTML = "";

    if (cx.mode === "stats") {
      const stages = [
        { pct: 100, color: "#00FF66", hp: 3670, dead: false, labelEn: "Healthy (100%)", labelId: "Penuh (100%)" },
        { pct: 32, color: "#FF6B00", hp: 1175, dead: false, labelEn: "Low HP (32%)", labelId: "HP Rendah (32%)" },
        { pct: 0, color: "#FF1A2A", hp: 0, dead: true, labelEn: "Defeated (0 HP — X)", labelId: "Mati (0 HP — tanda X)" }
      ];
      const cur = stages[cx.hpStage % stages.length];

      const ctrlRow = document.createElement("div");
      ctrlRow.className = "wb-btn-row";
      const cycleBtn = document.createElement("button");
      cycleBtn.type = "button";
      cycleBtn.className = "btn-outline";
      cycleBtn.textContent = id
        ? `Ganti Status HP: ${cur.labelId}`
        : `Cycle Overhead HP: ${cur.labelEn}`;
      cycleBtn.addEventListener("click", () => {
        cx.hpStage = (cx.hpStage + 1) % stages.length;
        if (log) {
          log.dataset.custom = "1";
          const nxt = stages[cx.hpStage];
          log.textContent = nxt.dead
            ? (id ? "Pemain mati (HP 0): bar HP atas otomatis menampilkan tanda X merah di tengah." : "Player defeated (0 HP): overhead HP bar switches to a centered red X marker.")
            : (id ? `Status bar HP atas berubah ke ${nxt.labelId}.` : `Overhead HP bar updated to ${nxt.labelEn}.`);
        }
        renderCodexUiSim(state.lang === "id");
      });
      ctrlRow.appendChild(cycleBtn);
      stage.appendChild(ctrlRow);

      const ohBox = document.createElement("div");
      ohBox.className = "cx-overhead-box";
      const track = document.createElement("div");
      track.className = "cx-oh-track";
      const fill = document.createElement("div");
      fill.className = "cx-oh-fill";
      fill.style.width = `${cur.pct}%`;
      fill.style.backgroundColor = cur.color;
      track.appendChild(fill);
      if (cur.dead) {
        const xSvg = document.createElementNS("http://www.w3.org/2000/svg", "svg");
        xSvg.setAttribute("viewBox", "0 0 16 16");
        xSvg.setAttribute("aria-hidden", "true");
        xSvg.setAttribute("class", "cx-oh-x");
        xSvg.innerHTML = '<path d="M3 3L13 13M3 13L13 3" stroke="#090C12" stroke-width="4.4" stroke-linecap="round"/><path d="M3 3L13 13M3 13L13 3" stroke="#FF2B3A" stroke-width="2.1" stroke-linecap="round"/>';
        track.appendChild(xSvg);
      }
      const ohNm = document.createElement("div");
      ohNm.className = "cx-oh-name";
      ohNm.textContent = "GrimCodex <Lord of Order>";
      ohBox.append(track, ohNm);
      stage.appendChild(ohBox);

      const players = [
        { name: "STAND", cls: "Lord of Order", hp: cur.hp, max: 3670, mp: 100, dead: cur.dead },
        { name: "STRONG", cls: "Arcana Invoker", hp: 2950, max: 2950, mp: 100, dead: false },
        { name: "WITH", cls: "Chrono ShadowHunter", hp: 2760, max: 2760, mp: 85, dead: false },
        { name: "PALESTINE", cls: "Legion Revenant", hp: 2835, max: 2835, mp: 100, dead: false }
      ];
      const panel = document.createElement("div");
      panel.className = "cx-astat-panel";
      const hdr = document.createElement("div");
      hdr.className = "cx-astat-hdr";
      hdr.innerHTML = `<span>AREA STATS (${players.length})</span><span style="color:#A6A6B0;font-size:0.74rem">${id ? "Klik kartu untuk target" : "Click card to target"}</span>`;
      const grid = document.createElement("div");
      grid.className = "cx-astat-grid";
      players.forEach((p, idx) => {
        const card = document.createElement("button");
        card.type = "button";
        card.className = `cx-astat-card${p.dead ? " is-dead" : ""}`;
        card.setAttribute("aria-pressed", String(cx.targetIdx === idx));
        const hpPct = p.max > 0 ? Math.round((p.hp / p.max) * 100) : 0;
        card.innerHTML =
          `<span class="cx-astat-nm">${p.name}</span>` +
          `<span class="cx-astat-cls">${p.cls}</span>` +
          `<span class="cx-bar cx-bar-hp"><span class="cx-bar-fill" style="width:${hpPct}%"></span><span class="cx-bar-val">${p.hp}</span></span>` +
          `<span class="cx-bar cx-bar-mp"><span class="cx-bar-fill" style="width:${p.mp}%"></span><span class="cx-bar-val">${p.mp}</span></span>`;
        card.addEventListener("click", () => {
          cx.targetIdx = idx;
          if (log) {
            log.dataset.custom = "1";
            log.textContent = id
              ? `Target dikunci ke ${p.name} (${p.cls}) — karakter Anda sendiri tidak ditampilkan.`
              : `Targeted ${p.name} (${p.cls}) — your own character is automatically excluded.`;
          }
          renderCodexUiSim(state.lang === "id");
        });
        grid.appendChild(card);
      });
      panel.append(hdr, grid);
      stage.appendChild(panel);
    } else if (cx.mode === "boss") {
      const ribbons = {
        hazard: {
          cls: "kind-hazard",
          label: "Hazard Alert",
          text: "Ultra Speaker: TRUTH — Stand in the Zone!",
          icon: '<svg viewBox="0 0 16 16" width="16" height="16" aria-hidden="true"><path d="M8 1.5L15 13.5H1Z" fill="#D96B08" stroke="#FFD080" stroke-width="1.1"/><path d="M8 5.5V9.3" stroke="#FFF" stroke-width="1.6" stroke-linecap="round"/><circle cx="8" cy="11.6" r="1" fill="#FFF"/></svg>'
        },
        cc: {
          cls: "kind-cc",
          label: "CC Alert",
          text: "Stunned! Cannot use skills for 3s.",
          icon: '<svg viewBox="0 0 16 16" width="16" height="16" aria-hidden="true"><circle cx="8" cy="8" r="6.2" fill="#C93B16" stroke="#FFD2BF" stroke-width="1.1"/><path d="M4.5 11.5L11.5 4.5" stroke="#FFF" stroke-width="1.6" stroke-linecap="round"/></svg>'
        },
        lock: {
          cls: "kind-lock",
          label: "Skill Lock",
          text: "Ultra Dage: Healing is disabled (Noxious Decay)!",
          icon: '<svg viewBox="0 0 16 16" width="16" height="16" aria-hidden="true"><rect x="2" y="2" width="12" height="12" rx="3" fill="#B91C1C" stroke="#FECACA" stroke-width="1.1"/><rect x="5" y="7.5" width="6" height="4.2" rx="1" fill="#FFF"/><path d="M6 7.5V6a2 2 0 0 1 4 0v1.5" fill="none" stroke="#FFF" stroke-width="1.3"/></svg>'
        },
        end: {
          cls: "kind-end",
          label: "Effect End",
          text: "Focus taunt faded — ready for next turn.",
          icon: '<svg viewBox="0 0 16 16" width="16" height="16" aria-hidden="true"><circle cx="8" cy="8" r="6.2" fill="#15803D" stroke="#BBF7D0" stroke-width="1.1"/><path d="M5 8.2L7.2 10.4L11.2 6" fill="none" stroke="#FFF" stroke-width="1.6" stroke-linecap="round" stroke-linejoin="round"/></svg>'
        }
      };

      const btnRow = document.createElement("div");
      btnRow.className = "wb-btn-row";
      Object.keys(ribbons).forEach((k) => {
        const b = document.createElement("button");
        b.type = "button";
        b.className = "wb-chip-btn";
        b.setAttribute("aria-pressed", String(cx.ribbonKind === k));
        b.textContent = ribbons[k].label;
        b.addEventListener("click", () => {
          cx.ribbonKind = k;
          if (log) {
            log.dataset.custom = "1";
            log.textContent = id
              ? `Pita notifikasi "${ribbons[k].label}" menggantikan teks kuning mcUpdates bawaan.`
              : `"${ribbons[k].label}" tapered ribbon replaces plain yellow mcUpdates boss text.`;
          }
          renderCodexUiSim(state.lang === "id");
        });
        btnRow.appendChild(b);
      });
      stage.appendChild(btnRow);

      const curR = ribbons[cx.ribbonKind] || ribbons.hazard;
      const rib = document.createElement("div");
      rib.className = `cx-ribbon ${curR.cls}`;
      rib.innerHTML = `${curR.icon}<span>${curR.text}</span>`;
      stage.appendChild(rib);

      const focusRow = document.createElement("div");
      focusRow.className = "cx-focus-row";
      focusRow.innerHTML =
        `<span class="cx-focus-badge">` +
        `<svg viewBox="0 0 24 24" width="22" height="22" aria-hidden="true"><circle cx="12" cy="12" r="7.5" fill="none" stroke="#F87171" stroke-width="2"/><path d="M12 1.5V6M12 18V22.5M1.5 12H6M18 12H22.5" stroke="#FECACA" stroke-width="2" stroke-linecap="round"/><circle cx="12" cy="12" r="2" fill="#EF4444"/></svg>` +
        `<span>${id ? "Ikon Aura Focus (Bidikan Ring Tunggal)" : "Focus Taunt Aura (Single-Ring Crosshair)"}</span>` +
        `</span>` +
        `<span style="color:#A6A6B0;font-size:0.76rem">Options &rarr; Codex</span>`;
      stage.appendChild(focusRow);
    } else if (cx.mode === "who") {
      const whoList = document.createElement("div");
      whoList.className = "cx-who-list";
      const rows = [
        { name: "Stand", cls: "Lord of Order", lvl: 100, hp: 3670, pots: ["Scroll of Enrage"] },
        { name: "Strong", cls: "Arcana Invoker", lvl: 100, hp: 2950, pots: ["Sage Tonic", "Potent Malevolence"] },
        { name: "With", cls: "Chrono ShadowHunter", lvl: 100, hp: 2760, pots: ["Fate Tonic", "Battle Elixir"] },
        { name: "Palestine", cls: "Legion Revenant", lvl: 100, hp: 2835, pots: ["Sage Tonic", "Potent Honor"] }
      ];
      rows.forEach((r) => {
        const div = document.createElement("div");
        div.className = "cx-who-row";
        const potsHtml = r.pots.map((pt) => `<span class="cx-pot-pill">${pt}</span>`).join("");
        div.innerHTML =
          `<div><strong>${r.name}</strong> <span class="cx-who-meta">${r.cls} &middot; Lv ${r.lvl}</span></div>` +
          `<div class="cx-who-right"><span class="cx-who-hp">${r.hp}</span>${potsHtml}</div>`;
        whoList.appendChild(div);
      });
      stage.appendChild(whoList);

      const toggleRow = document.createElement("div");
      toggleRow.className = "wb-btn-row";
      const ownBtn = document.createElement("button");
      ownBtn.type = "button";
      ownBtn.className = "wb-chip-btn";
      ownBtn.setAttribute("aria-pressed", String(cx.ownedOn));
      ownBtn.textContent = id
        ? `Indikator Owned / Qty: ${cx.ownedOn ? "Aktif" : "Mati"}`
        : `Quantity Items Indicator: ${cx.ownedOn ? "On" : "Off"}`;
      ownBtn.addEventListener("click", () => {
        cx.ownedOn = !cx.ownedOn;
        if (log) {
          log.dataset.custom = "1";
          log.textContent = cx.ownedOn
            ? (id ? "Lencana Owned/Qty tampil di Shop, Merge Shop, dan Quest Reward." : "Owned / Quantity badges shown on Shop, Merge Shop, and Quest Rewards.")
            : (id ? "Lencana Owned/Qty disembunyikan sementara." : "Owned / Quantity badges hidden.");
        }
        renderCodexUiSim(state.lang === "id");
      });
      toggleRow.appendChild(ownBtn);
      stage.appendChild(toggleRow);

      const shopList = document.createElement("div");
      shopList.className = "cx-shop-list";
      [
        { name: "ArchMage's Book (Merge Shop)", badge: "Owned" },
        { name: "Darkon's Receipt (Quest Reward)", badge: "x42" }
      ].forEach((s) => {
        const div = document.createElement("div");
        div.className = "cx-shop-row";
        div.innerHTML = `<span>${s.name}</span>${cx.ownedOn ? `<span class="cx-owned-pill">${s.badge}</span>` : ""}`;
        shopList.appendChild(div);
      });
      stage.appendChild(shopList);
    } else if (cx.mode === "bank") {
      const fRow = document.createElement("div");
      fRow.className = "wb-btn-row";
      [
        { key: "all", label: id ? "Semua" : "All" },
        { key: "ac", label: "AC" },
        { key: "potion", label: id ? "Potion / Tonic" : "Potions" }
      ].forEach((f) => {
        const b = document.createElement("button");
        b.type = "button";
        b.className = "wb-chip-btn";
        b.setAttribute("aria-pressed", String(cx.bankFilter === f.key));
        b.textContent = f.label;
        b.addEventListener("click", () => {
          cx.bankFilter = f.key;
          renderCodexUiSim(state.lang === "id");
        });
        fRow.appendChild(b);
      });
      const moveBtn = document.createElement("button");
      moveBtn.type = "button";
      moveBtn.className = "btn-primary";
      const selCount = cx.bankItems.filter((it) => it.selected).length;
      moveBtn.textContent = id ? `Pindah Pilihan (${selCount})` : `Move Selected (${selCount})`;
      moveBtn.addEventListener("click", () => {
        let moved = 0;
        cx.bankItems.forEach((it) => {
          if (it.selected) {
            it.loc = it.loc === "bank" ? "inv" : "bank";
            it.selected = false;
            moved++;
          }
        });
        if (log) {
          log.dataset.custom = "1";
          log.textContent = moved > 0
            ? (id ? `${moved} item dipindahkan secara massal antara Bank dan Inventory.` : `Bulk-transferred ${moved} item(s) between Bank and Inventory.`)
            : (id ? "Klik item di Bank atau Inventory untuk memilih lebih dari satu." : "Click items in Bank or Inventory first to multi-select them.");
        }
        renderCodexUiSim(state.lang === "id");
      });
      const useBtn = document.createElement("button");
      useBtn.type = "button";
      useBtn.className = "btn-outline";
      useBtn.textContent = id ? "Multi-Use Potion" : "Multi-Use Potions";
      useBtn.addEventListener("click", () => {
        if (log) {
          log.dataset.custom = "1";
          log.textContent = id
            ? "Antrean Multi-Use berjalan berurutan: Fate Tonic -> Potent Battle Elixir (tetap jalan meski tas ditutup)."
            : "Sequential Multi-Use queue running: Fate Tonic -> Potent Battle Elixir (continues even if Inventory closes).";
        }
      });
      fRow.append(moveBtn, useBtn);
      stage.appendChild(fRow);

      const filtered = cx.bankItems.filter((it) => {
        if (cx.bankFilter === "ac") return it.ac;
        if (cx.bankFilter === "potion") return it.potion;
        return true;
      });
      const bGrid = document.createElement("div");
      bGrid.className = "cx-bank-grid";
      ["bank", "inv"].forEach((colKey) => {
        const col = document.createElement("div");
        col.className = "cx-bank-col";
        const items = filtered.filter((it) => it.loc === colKey);
        const head = document.createElement("div");
        head.className = "cx-bank-col-head";
        head.innerHTML = `<span>${colKey === "bank" ? "BANK [Q/E]" : "INVENTORY [A/D]"}</span><span>${items.length}</span>`;
        col.appendChild(head);
        items.forEach((it) => {
          const btn = document.createElement("button");
          btn.type = "button";
          btn.className = "cx-bank-item";
          btn.setAttribute("aria-pressed", String(it.selected));
          btn.innerHTML = `<span>${it.selected ? "&#9745; " : "&#9744; "}${it.name}</span>${it.ac ? '<span class="cx-tag-ac">AC</span>' : ""}`;
          btn.addEventListener("click", () => {
            it.selected = !it.selected;
            renderCodexUiSim(state.lang === "id");
          });
          col.appendChild(btn);
        });
        bGrid.appendChild(col);
      });
      stage.appendChild(bGrid);
    }

    if (log && !log.dataset.custom) {
      log.textContent = id
        ? "Pilih pratinjau di atas untuk mencoba langsung fitur Codex Interface in-game."
        : "Pick any preview above to try Codex Interface's in-game upgrades.";
    }
  }

  function setupWorkbench() {
    const groupBtns = Array.from(document.querySelectorAll(".wb-group-btn[data-wb-group]"));
    const tabs = Array.from(document.querySelectorAll('[role="tab"].wb-tab'));
    const panels = Array.from(document.querySelectorAll('[role="tabpanel"].wb-panel'));
    if (!tabs.length) return;

    const lastTabByGroup = {};

    function activateTab(tab, moveFocus = false) {
      const grp = tab.getAttribute("data-wb-group");
      if (grp) lastTabByGroup[grp] = tab;
      tabs.forEach((item) => {
        const selected = item === tab;
        item.setAttribute("aria-selected", String(selected));
        item.setAttribute("tabindex", selected ? "0" : "-1");
      });
      const targetId = tab.getAttribute("aria-controls");
      panels.forEach((panel) => {
        panel.hidden = panel.id !== targetId;
      });
      if (moveFocus) tab.focus();
    }

    function activateGroup(groupName) {
      groupBtns.forEach((btn) => {
        btn.setAttribute("aria-pressed", String(btn.getAttribute("data-wb-group") === groupName));
      });
      let firstVisible = null;
      tabs.forEach((tab) => {
        const inGroup = tab.getAttribute("data-wb-group") === groupName;
        tab.hidden = !inGroup;
        if (inGroup && !firstVisible) firstVisible = tab;
      });
      const targetTab = (lastTabByGroup[groupName] && !lastTabByGroup[groupName].hidden)
        ? lastTabByGroup[groupName]
        : firstVisible;
      if (targetTab) activateTab(targetTab, false);
    }

    groupBtns.forEach((btn) => {
      btn.addEventListener("click", () => {
        const grp = btn.getAttribute("data-wb-group");
        if (grp) activateGroup(grp);
      });
    });

    tabs.forEach((tab) => {
      tab.addEventListener("click", () => activateTab(tab, false));
      tab.addEventListener("keydown", (e) => {
        const visibleTabs = tabs.filter((t) => !t.hidden);
        const index = visibleTabs.indexOf(tab);
        if (index < 0) return;
        let next = null;
        if (e.key === "ArrowRight") next = (index + 1) % visibleTabs.length;
        else if (e.key === "ArrowLeft") next = (index - 1 + visibleTabs.length) % visibleTabs.length;
        else if (e.key === "Home") next = 0;
        else if (e.key === "End") next = visibleTabs.length - 1;
        if (next !== null) {
          e.preventDefault();
          activateTab(visibleTabs[next], true);
        }
      });
    });

    activateGroup("interface");

    // 1. Skill Moment
    const skillHp = document.getElementById("sim-skill-hp");
    const skillHpVal = document.getElementById("sim-skill-hp-val");
    const skillLog = document.getElementById("sim-skill-log");
    const skillMsgBtn = document.getElementById("sim-skill-msg-btn");
    const skillResetBtn = document.getElementById("sim-skill-reset-btn");
    if (skillHp && skillHpVal && skillLog) {
      skillHp.addEventListener("input", () => {
        const val = Number(skillHp.value);
        skillHpVal.textContent = `${val}%`;
        if (val <= 50 && !state.wb.skillFired) {
          state.wb.skillFired = true;
          skillLog.dataset.custom = "1";
          skillLog.textContent = state.lang === "id"
            ? `Boss HP menyentuh ${val}%: Skill Pertahanan otomatis dijalankan.`
            : `Boss HP reached ${val}%: Defense Skill fired automatically.`;
        }
      });
    }
    if (skillMsgBtn && skillLog) {
      skillMsgBtn.addEventListener("click", () => {
        skillLog.dataset.custom = "1";
        skillLog.textContent = state.lang === "id"
          ? "Pesan peringatan boss terdeteksi: Skill Heal otomatis langsung dipakai."
          : "Boss warning detected: Heal Skill triggered immediately.";
      });
    }
    if (skillResetBtn && skillHp && skillHpVal && skillLog) {
      skillResetBtn.addEventListener("click", () => {
        state.wb.skillFired = false;
        skillHp.value = "100";
        skillHpVal.textContent = "100%";
        delete skillLog.dataset.custom;
        renderWorkbenchContent();
      });
    }

    // 2. Loop Taunt
    const tauntLog = document.getElementById("sim-taunt-log");
    const tauntTimerEl = document.getElementById("sim-taunt-timer");
    const tauntStepBtn = document.getElementById("sim-taunt-step-btn");
    const tauntToggleBtn = document.getElementById("sim-taunt-toggle-btn");
    function advanceTaunt() {
      state.wb.tauntTurn = state.wb.tauntTurn === 1 ? 2 : 1;
      if (tauntTimerEl) tauntTimerEl.textContent = state.lang === "id" ? "Aktif" : "Active";
      if (tauntLog) {
        tauntLog.dataset.custom = "1";
        const isYours = state.wb.tauntTurn === state.wb.tauntRole;
        tauntLog.textContent = state.lang === "id"
          ? (isYours
            ? `Giliran Taunt ${state.wb.tauntTurn} (Anda): Scroll of Enrage aktif dipakai.`
            : `Giliran Taunt ${state.wb.tauntTurn} (Rekan): Menunggu giliran Anda berikutnya.`)
          : (isYours
            ? `Taunt ${state.wb.tauntTurn} turn (You): Scroll of Enrage cast automatically.`
            : `Taunt ${state.wb.tauntTurn} turn (Partner): Waiting for your next turn.`);
      }
      renderWorkbenchContent();
    }
    document.querySelectorAll(".taunt-role-btn").forEach((btn) => {
      btn.addEventListener("click", () => {
        state.wb.tauntRole = Number(btn.getAttribute("data-role") || 1);
        document.querySelectorAll(".taunt-role-btn").forEach((b) => {
          b.setAttribute("aria-pressed", String(b === btn));
        });
        delete tauntLog.dataset.custom;
        renderWorkbenchContent();
      });
    });
    if (tauntStepBtn) tauntStepBtn.addEventListener("click", advanceTaunt);
    if (tauntToggleBtn) {
      tauntToggleBtn.addEventListener("click", () => {
        if (state.wb.tauntTimerId) {
          clearInterval(state.wb.tauntTimerId);
          state.wb.tauntTimerId = null;
        } else {
          state.wb.tauntTimerId = setInterval(advanceTaunt, 2200);
        }
        renderWorkbenchContent();
      });
    }

    // 3. Voice Chat
    const voiceMute = document.getElementById("sim-voice-mute");
    const voiceDeafen = document.getElementById("sim-voice-deafen");
    const voiceTest = document.getElementById("sim-voice-test");
    const voiceBoost = document.getElementById("sim-voice-boost");
    const voiceBoostVal = document.getElementById("sim-voice-boost-val");
    if (voiceMute) {
      voiceMute.addEventListener("click", () => {
        state.wb.voiceMuted = !state.wb.voiceMuted;
        voiceMute.setAttribute("aria-pressed", String(state.wb.voiceMuted));
        renderWorkbenchContent();
      });
    }
    if (voiceDeafen) {
      voiceDeafen.addEventListener("click", () => {
        state.wb.voiceDeafened = !state.wb.voiceDeafened;
        voiceDeafen.setAttribute("aria-pressed", String(state.wb.voiceDeafened));
        renderWorkbenchContent();
      });
    }
    if (voiceTest) {
      voiceTest.addEventListener("click", () => {
        state.wb.voiceSpeaking = !state.wb.voiceSpeaking;
        renderWorkbenchContent();
      });
    }
    if (voiceBoost && voiceBoostVal) {
      voiceBoost.addEventListener("input", () => {
        state.wb.voiceBoost = Number(voiceBoost.value);
        voiceBoostVal.textContent = `${state.wb.voiceBoost}%`;
        renderWorkbenchContent();
      });
    }

    // 4. Bypass Map
    const bypassToggle = document.getElementById("sim-bypass-toggle");
    const bypassEnter = document.getElementById("sim-bypass-enter");
    const bypassLog = document.getElementById("sim-bypass-log");
    if (bypassToggle && bypassLog) {
      bypassToggle.addEventListener("click", () => {
        state.wb.bypassEnabled = !state.wb.bypassEnabled;
        delete bypassLog.dataset.custom;
        renderWorkbenchContent();
      });
    }
    if (bypassEnter && bypassLog) {
      bypassEnter.addEventListener("click", () => {
        bypassLog.dataset.custom = "1";
        bypassLog.textContent = state.wb.bypassEnabled
          ? (state.lang === "id"
            ? "Berhasil masuk /join ultradarkon tanpa menyelesaikan quest prasyarat."
            : "Entered /join ultradarkon cleanly without finishing prerequisite story quests.")
          : (state.lang === "id"
            ? "Ditolak game: selesaikan storyline dulu atau aktifkan Bypass Map."
            : "Blocked by game gate: complete story quests first or enable Map Bypass.");
      });
    }

    // 5. Quest Pinner
    const pinnerAccept = document.getElementById("sim-pinner-accept");
    const pinnerTurnIn = document.getElementById("sim-pinner-turnin");
    const pinnerLog = document.getElementById("sim-pinner-log");
    if (pinnerAccept && pinnerLog) {
      pinnerAccept.addEventListener("click", () => {
        const count = state.wb.pinned.filter((q) => q.checked).length;
        pinnerLog.dataset.custom = "1";
        pinnerLog.textContent = count > 0
          ? (state.lang === "id" ? `${count} quest tercentang berhasil diambil otomatis.` : `Accepted ${count} checked quests automatically.`)
          : (state.lang === "id" ? "Centang minimal 1 quest terlebih dahulu." : "Select at least 1 quest first.");
      });
    }
    if (pinnerTurnIn && pinnerLog) {
      pinnerTurnIn.addEventListener("click", () => {
        const count = state.wb.pinned.filter((q) => q.checked).length;
        pinnerLog.dataset.custom = "1";
        pinnerLog.textContent = count > 0
          ? (state.lang === "id" ? `Auto Turn-In aktif untuk ${count} quest tercentang.` : `Auto Turn-In active for ${count} selected quests.`)
          : (state.lang === "id" ? "Centang minimal 1 quest terlebih dahulu." : "Select at least 1 quest first.");
      });
    }

    // 6. Alchemist
    const alchSelect = document.getElementById("sim-alch-recipe");
    const alchBrew = document.getElementById("sim-alch-brew");
    const alchReset = document.getElementById("sim-alch-reset");
    const alchLog = document.getElementById("sim-alch-log");
    if (alchSelect) {
      alchSelect.addEventListener("change", () => {
        state.wb.alchRecipeIdx = Number(alchSelect.value || 0);
        state.wb.alchCount = 0;
        if (alchLog) delete alchLog.dataset.custom;
        renderWorkbenchContent();
      });
    }
    if (alchBrew && alchLog) {
      alchBrew.addEventListener("click", () => {
        state.wb.alchCount += 1;
        const recipe = ALCHEMY_RECIPES[state.wb.alchRecipeIdx] || ALCHEMY_RECIPES[0];
        alchLog.dataset.custom = "1";
        alchLog.textContent = state.lang === "id"
          ? `Berhasil meracik ${recipe.name} (${state.wb.alchCount}x) dan otomatis masuk ke tas.`
          : `Brewed ${recipe.name} (${state.wb.alchCount}x) and picked up into inventory.`;
        renderWorkbenchContent();
      });
    }
    if (alchReset && alchLog) {
      alchReset.addEventListener("click", () => {
        state.wb.alchCount = 0;
        delete alchLog.dataset.custom;
        renderWorkbenchContent();
      });
    }

    // 7. UI Skins
    const skinPreview = document.getElementById("sim-skin-preview");
    const skinNameEl = document.getElementById("sim-skin-name");
    document.querySelectorAll(".skin-preset-btn").forEach((btn) => {
      btn.addEventListener("click", () => {
        const skin = btn.getAttribute("data-skin") || "crimson";
        state.wb.skin = skin;
        document.querySelectorAll(".skin-preset-btn").forEach((b) => {
          b.setAttribute("aria-pressed", String(b === btn));
        });
        if (skinPreview) skinPreview.setAttribute("data-skin", skin);
        if (skinNameEl) skinNameEl.textContent = btn.textContent;
      });
    });

    // 8. Super Lag Killer
    const lagToggle = document.getElementById("sim-lag-toggle");
    if (lagToggle) {
      lagToggle.addEventListener("click", () => {
        state.wb.lagKillerOn = !state.wb.lagKillerOn;
        renderWorkbenchContent();
      });
    }

    // 9. Maid Codex
    const maidStart = document.getElementById("sim-maid-start");
    const maidStop = document.getElementById("sim-maid-stop");
    const maidAdd = document.getElementById("sim-maid-add");
    const maidClass = document.getElementById("sim-maid-class");
    if (maidStart) {
      maidStart.addEventListener("click", () => {
        state.wb.maidRunning = true;
        renderWorkbenchContent();
      });
    }
    if (maidStop) {
      maidStop.addEventListener("click", () => {
        state.wb.maidRunning = false;
        renderWorkbenchContent();
      });
    }
    if (maidAdd && maidClass) {
      maidAdd.addEventListener("click", () => {
        if (state.wb.maidAlts.length >= 4) return;
        const idx = state.wb.maidAlts.length + 1;
        state.wb.maidAlts.push({ name: `Alt_Support${idx}`, cls: maidClass.value });
        renderWorkbenchContent();
      });
    }
    if (maidClass) {
      maidClass.addEventListener("change", () => {
        if (state.wb.maidAlts.length > 0) {
          state.wb.maidAlts[0].cls = maidClass.value;
          renderWorkbenchContent();
        }
      });
    }

    // 10. Ruffle Settings
    const rLog = document.getElementById("sim-ruffle-log");
    const rSmooth = document.getElementById("sim-ruffle-smooth");
    const rMute = document.getElementById("sim-ruffle-mute");
    const rScaleDown = document.getElementById("sim-ruffle-scale-down");
    const rScaleUp = document.getElementById("sim-ruffle-scale-up");
    const rLimit = document.getElementById("sim-ruffle-limit");
    const rFps = document.getElementById("sim-ruffle-fps");
    const rClean = document.getElementById("sim-ruffle-clean");
    const rMenu = document.getElementById("sim-ruffle-menu");

    function setRuffleStatus(enText, idText) {
      if (!rLog) return;
      rLog.dataset.custom = "1";
      rLog.textContent = state.lang === "id" ? idText : enText;
    }

    if (rSmooth) {
      rSmooth.addEventListener("click", () => {
        state.wb.ruffle.smooth = !state.wb.ruffle.smooth;
        setRuffleStatus(
          `Smooth Motion turned ${state.wb.ruffle.smooth ? "On" : "Off"}.`,
          `Smooth Motion ${state.wb.ruffle.smooth ? "diaktifkan" : "dimatikan"}.`
        );
        renderWorkbenchContent();
      });
    }
    if (rMute) {
      rMute.addEventListener("click", () => {
        state.wb.ruffle.mute = !state.wb.ruffle.mute;
        setRuffleStatus(
          `Game audio ${state.wb.ruffle.mute ? "muted" : "unmuted"}.`,
          `Suara game ${state.wb.ruffle.mute ? "dibisukan" : "dinyalakan kembali"}.`
        );
        renderWorkbenchContent();
      });
    }
    if (rScaleDown) {
      rScaleDown.addEventListener("click", () => {
        state.wb.ruffle.scale = Math.max(50, state.wb.ruffle.scale - 10);
        setRuffleStatus(
          `Render scale set to ${state.wb.ruffle.scale}%.`,
          `Skala render diatur ke ${state.wb.ruffle.scale}%.`
        );
        renderWorkbenchContent();
      });
    }
    if (rScaleUp) {
      rScaleUp.addEventListener("click", () => {
        state.wb.ruffle.scale = Math.min(150, state.wb.ruffle.scale + 10);
        setRuffleStatus(
          `Render scale set to ${state.wb.ruffle.scale}%.`,
          `Skala render diatur ke ${state.wb.ruffle.scale}%.`
        );
        renderWorkbenchContent();
      });
    }
    document.querySelectorAll(".ruffle-seg-btn").forEach((btn) => {
      btn.addEventListener("click", () => {
        const gfx = btn.getAttribute("data-gfx") || "DX12";
        state.wb.ruffle.gfx = gfx;
        setRuffleStatus(
          `Graphics backend switched to ${gfx}.`,
          `Backend grafis diganti ke ${gfx}.`
        );
        renderWorkbenchContent();
      });
    });
    if (rLimit) {
      rLimit.addEventListener("change", () => {
        state.wb.ruffle.limitMb = Number(rLimit.value || 0);
        const label = rLimit.options[rLimit.selectedIndex]?.text || "Limit";
        setRuffleStatus(
          `RAM ${label} selected.`,
          `Batas RAM diatur ke ${label}.`
        );
        renderWorkbenchContent();
      });
    }
    if (rFps) {
      rFps.addEventListener("click", () => {
        state.wb.ruffle.showFps = !state.wb.ruffle.showFps;
        setRuffleStatus(
          `FPS counter ${state.wb.ruffle.showFps ? "shown (60 FPS)" : "hidden"}.`,
          `Penghitung FPS ${state.wb.ruffle.showFps ? "ditampilkan (60 FPS)" : "disembunyikan"}.`
        );
        renderWorkbenchContent();
      });
    }
    if (rClean) {
      rClean.addEventListener("click", () => {
        const before = state.wb.ruffle.ramMb;
        state.wb.ruffle.ramMb = before > 220 ? 184 : 441;
        setRuffleStatus(
          before > 220
            ? `Clean RAM freed ${before - state.wb.ruffle.ramMb} MB (${state.wb.ruffle.ramMb} MB active).`
            : "Demo RAM usage reset to 441 MB.",
          before > 220
            ? `Clean RAM membebaskan ${before - state.wb.ruffle.ramMb} MB (tersisa ${state.wb.ruffle.ramMb} MB).`
            : "Simulasi pemakaian RAM direset ke 441 MB."
        );
        renderWorkbenchContent();
      });
    }
    if (rMenu) {
      rMenu.addEventListener("contextmenu", (e) => {
        e.preventDefault();
        setRuffleStatus(
          "Right-click detected—just like opening Ruffle Settings inside GrimCodex.",
          "Klik kanan terdeteksi—persis seperti membuka Ruffle Settings di dalam GrimCodex."
        );
      });
    }

    document.querySelectorAll(".codex-mode-btn").forEach((btn) => {
      btn.addEventListener("click", () => {
        state.wb.codex.mode = btn.getAttribute("data-cx-mode") || "stats";
        const log = document.getElementById("sim-codex-log");
        if (log) delete log.dataset.custom;
        renderCodexUiSim(state.lang === "id");
      });
    });

    renderWorkbenchContent();
  }

  function setupChatSimulator() {
    if (!els.simInput || !els.simPopup) return;

    function getMatches(text) {
      const lower = text.toLowerCase();
      if (lower.startsWith("/join ")) {
        const query = lower.slice(6).trim();
        if (!query || query.includes("-")) return [];
        return SAMPLE_MAPS.filter(
          (m) => m.cmd.slice(6).includes(query) || m.slug.toLowerCase().includes(query)
        ).slice(0, 4).map((m) => ({ type: "join", ...m }));
      }

      const colonIdx = text.lastIndexOf(":");
      if (colonIdx !== -1) {
        const prevChar = colonIdx > 0 ? text[colonIdx - 1] : " ";
        const after = text.slice(colonIdx + 1);
        if ((colonIdx === 0 || prevChar === " ") && !after.includes(" ")) {
          const query = after.toLowerCase();
          return SAMPLE_EMOJIS.filter((em) => em.code.startsWith(query))
            .slice(0, 4)
            .map((em) => ({ type: "emoji", ...em }));
        }
      }
      return [];
    }

    function renderSimPopup() {
      const items = state.simSuggestions;
      if (!items.length) {
        els.simPopup.hidden = true;
        els.simPopup.innerHTML = "";
        return;
      }
      if (state.simSelectedIndex >= items.length) state.simSelectedIndex = 0;

      els.simPopup.hidden = false;
      els.simPopup.innerHTML = "";

      items.forEach((item, idx) => {
        const btn = document.createElement("button");
        btn.type = "button";
        btn.className = "sim-option";
        btn.setAttribute("role", "option");
        btn.setAttribute("aria-selected", String(idx === state.simSelectedIndex));

        const left = document.createElement("span");
        left.className = "sim-opt-main";

        if (item.type === "emoji") {
          const img = document.createElement("img");
          img.src = item.src;
          img.alt = "";
          img.width = 20;
          img.height = 20;
          img.loading = "lazy";
          left.appendChild(img);

          const codeSpan = document.createElement("span");
          codeSpan.className = "sim-opt-prefix emoji-accent";
          codeSpan.textContent = `:${item.code}:`;
          left.appendChild(codeSpan);
        } else {
          const cmdSpan = document.createElement("span");
          cmdSpan.className = "sim-opt-prefix join-accent";
          cmdSpan.textContent = item.cmd;
          left.appendChild(cmdSpan);
        }

        const right = document.createElement("span");
        right.className = "sim-opt-meta";
        right.textContent = item.type === "emoji" ? item.label : item.slug;

        btn.append(left, right);
        btn.addEventListener("click", () => applySimSuggestion(idx));
        els.simPopup.appendChild(btn);
      });
    }

    function applySimSuggestion(index) {
      const item = state.simSuggestions[index];
      if (!item) return;
      if (item.type === "join") {
        els.simInput.value = item.cmd;
      } else {
        const val = els.simInput.value;
        const colonIdx = val.lastIndexOf(":");
        els.simInput.value = `${val.slice(0, colonIdx)}:${item.code}: `;
      }
      state.simSuggestions = [];
      renderSimPopup();
      els.simInput.focus();
    }

    function renderBubble() {
      const raw = els.simInput.value.trim();
      if (!raw) return;
      els.simBubble.hidden = false;
      els.simBubbleContent.innerHTML = "";

      const parts = raw.split(/(:[a-z0-9_]+:)/gi);
      parts.forEach((part) => {
        const m = /^:([a-z0-9_]+):$/i.exec(part);
        if (m) {
          const found = SAMPLE_EMOJIS.find((e) => e.code === m[1].toLowerCase());
          if (found) {
            const img = document.createElement("img");
            img.src = found.src;
            img.alt = `:${found.code}:`;
            img.width = 24;
            img.height = 24;
            img.className = "sim-bubble-emoji";
            els.simBubbleContent.appendChild(img);
            return;
          }
        }
        els.simBubbleContent.appendChild(document.createTextNode(part));
      });
    }

    els.simInput.addEventListener("input", () => {
      state.simSuggestions = getMatches(els.simInput.value);
      state.simSelectedIndex = 0;
      renderSimPopup();
    });

    els.simInput.addEventListener("keydown", (e) => {
      if (!state.simSuggestions.length) {
        if (e.key === "Enter") {
          e.preventDefault();
          renderBubble();
        }
        return;
      }

      if (e.key === "ArrowDown") {
        e.preventDefault();
        state.simSelectedIndex = (state.simSelectedIndex + 1) % state.simSuggestions.length;
        renderSimPopup();
      } else if (e.key === "ArrowUp") {
        e.preventDefault();
        state.simSelectedIndex = (state.simSelectedIndex - 1 + state.simSuggestions.length) % state.simSuggestions.length;
        renderSimPopup();
      } else if (e.key === "Tab") {
        e.preventDefault();
        applySimSuggestion(state.simSelectedIndex);
      } else if (e.key === "Escape") {
        e.preventDefault();
        state.simSuggestions = [];
        renderSimPopup();
      } else if (e.key === "Enter") {
        e.preventDefault();
        applySimSuggestion(state.simSelectedIndex);
        renderBubble();
      }
    });

    document.querySelectorAll(".sim-preset-btn").forEach((btn) => {
      btn.addEventListener("click", () => {
        const preset = btn.getAttribute("data-preset") || "";
        els.simInput.value = preset;
        state.simSuggestions = getMatches(preset);
        state.simSelectedIndex = 0;
        renderSimPopup();
        els.simInput.focus();
      });
    });

    if (els.simSendBtn) {
      els.simSendBtn.addEventListener("click", renderBubble);
    }

    state.simSuggestions = getMatches(els.simInput.value);
    renderSimPopup();
  }

  function init() {
    cacheElements();

    let savedLang = "en";
    try {
      const storedLang = localStorage.getItem("grimcodex_lang");
      if (storedLang === "id" || storedLang === "en") {
        savedLang = storedLang;
      } else if ((navigator.language || "").toLowerCase().startsWith("id")) {
        savedLang = "id";
      }
    } catch (_) {
      /* ignore */
    }

    applyLanguage(savedLang);

    if (els.langToggle) {
      els.langToggle.addEventListener("click", () => {
        applyLanguage(state.lang === "en" ? "id" : "en");
      });
    }

    if (els.bankSearch) {
      els.bankSearch.addEventListener("input", (e) => {
        state.searchQuery = e.target.value;
        renderBank();
      });
    }

    if (els.bankRefreshBtn) {
      els.bankRefreshBtn.addEventListener("click", () => loadLiveData(true));
    }

    if (els.bankMoreBtn) {
      els.bankMoreBtn.addEventListener("click", () => {
        state.showAllScripts = !state.showAllScripts;
        renderBank();
      });
    }

    setupMobileDrawer();
    setupWorkbench();
    setupChatSimulator();
    loadLiveData(false);
  }

  if (document.readyState === "loading") {
    document.addEventListener("DOMContentLoaded", init);
  } else {
    init();
  }
})();
