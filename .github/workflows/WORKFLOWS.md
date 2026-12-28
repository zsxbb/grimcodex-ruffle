# Panduan Build, Update & GitHub Actions (`release.yml`)

Dokumen internal untuk pemeliharaan, pengembangan lokal, dan rilis otomatis **GrimCodex Ruffle**.

---

## 1. Cara Kerja GitHub Actions (`release.yml`)

Workflow [`.github/workflows/release.yml`](release.yml) berjalan otomatis setiap kali tag berawalan `v*` (misalnya `v1.1.8`) di-push ke GitHub, atau dipicu manual lewat **Actions → workflow_dispatch**:

1. **Sinkronisasi Versi Tunggal:** Membaca nomor versi dari nama tag (`v1.1.8` → `1.1.8`) lalu menjalankan `build.ps1 -Version 1.1.8 -SyncReleaseDate` untuk menyamakan versi di:
   - `VERSION`
   - `grim/Properties/AssemblyInfo.cs`
   - `grim/Grimoire/Tools/CodexBankManager.cs` (`CURRENT_APP_VERSION`)
   - `grim/Grimoire/Program.cs` (`Version` & `ReleaseDate`)
   - `engine/ruffle/desktop/src/grimcodex.rs` (`VERSION`)
   - `engine/ruffle/desktop/Cargo.toml` (`ProductVersion` & `FileVersion`)
   - *(Catatan: `app_version` dan `engine_dll_sha256` di `grim/CodexBank/manifest.json` sengaja baru diperbarui otomatis oleh CI pada langkah akhir **setelah** artefak rilis terbit, agar pengguna tidak mendapat pop-up update prematur selama build CI berlangsung.)*
2. **Kompilasi Optimal (`-Profile dist -UsePgo`):**
   - Mengompilasi engine Rust x64 (`runtime\grimcodex_engine.dll`) menggunakan cache `Swatinem/rust-cache` + profil PGO (`engine/pgo/aqw.profdata.zip`).
   - Mem-publish **Skua Runner** (`skua-runner/CodexSkuaRunner/CodexSkuaRunner.csproj`, self-contained .NET 8 `win-x64`) langsung dari source dan memperbarui daftar hash `vendor/skua/files.json` **sebelum** aplikasi utama di-compile.
   - Mengompilasi aplikasi C# x64 (`grim/Project Grimlite.sln` + `GrimCodex Ruffle.exe.config`) yang ikut menanamkan `vendor/skua/files.json` terbaru dan `grim/Loader/grimoire.swf` (CI memakai file `.swf` hasil commit karena `AdobeAIRSDK\` hanya lokal).
3. **Verifikasi, Pembuatan Release Notes & Publikasi GitHub Release (`-PackageRelease`):**
   - Memverifikasi integritas SHA-256 ZIP Skua (`scripts/skua-runtime.ps1 -VerifyZip`) dan menjalankan compile smoke test `CodexSkuaRunner.exe --compile-only`.
   - Membaca field `changelog` dari `grim/CodexBank/manifest.json` pada tag rilis (atau `release-notes/v<ver>.md` bila ada) untuk menyusun catatan rilis (**Installation & Update** + **What's New** + **Full Changelog** otomatis dari GitHub).
   - Teks `changelog` yang sama juga ditampilkan di **notifikasi update saat startup** dan menu **About → Update App**.
   - Menerbitkan **4 artefak** ke halaman **GitHub Releases**:
     - **`GrimCodex-Ruffle-vX.Y.Z-win64.zip`** — paket 1 folder `GrimCodex Ruffle\` bersih untuk pengguna baru (termasuk `runtime\grimcodex_engine.dll`, `runtime\skua-runner\`, `Skua\Bundled\scripts.json`, `GrimCodex Ruffle.exe.config`, dan `Bots\CodexBank\`, bebas dari file sesi/cache lokal).
     - **`Updater-Only-App.exe`** — dipakai oleh fitur auto-update pengguna lama.
     - **`Updater-Only-Engine.zip`** — dipakai oleh auto-update hanya apabila hash SHA-256 `grimcodex_engine.dll` berubah dibanding versi lokal pengguna.
     - **`Updater-Only-Skua.zip`** — diunduh otomatis oleh `SkuaRuntime` setelah aplikasi restart apabila file `runtime\skua-runner\` belum ada atau hash-nya berbeda dari `vendor/skua/files.json` yang tertanam di `.exe`.
   - *(Halaman download GitHub Pages `docs/app.js` otomatis memfilter dan hanya menampilkan file full ZIP `GrimCodex-Ruffle-vX.Y.Z-win64.zip`.)*
4. **Auto-Sync ke `main`:**
   - Mengambil `changelog` lengkap langsung dari `grim/CodexBank/manifest.json` milik tag (atau `release-notes/v<ver>.md` bila ada) **sebelum** berpindah ke `origin/main`.
   - Melakukan commit otomatis (`[skip ci]`) ke branch `main` untuk memperbarui `VERSION` serta `app_version`, `app_download_url` (ke `Updater-Only-App.exe` pada tag tersebut), `changelog`, `engine_dll_download_url` (ke `Updater-Only-Engine.zip` pada tag tersebut), dan `engine_dll_sha256` di `grim/CodexBank/manifest.json` (field legacy `engine_download_url` & `engine_sha256` dibiarkan kosong).

### Pengaturan Repo GitHub yang Wajib Aktif
Di `Settings → Actions → General`:
- **Actions permissions:** *Allow all actions and reusable workflows*
- **Workflow permissions:** *Read and write permissions*

---

## 2. Skenario Update Sehari-hari

> [!IMPORTANT]
> Selalu jalankan **`git pull --rebase origin main`** sebelum mulai mengedit atau merilis, karena GitHub Actions menambahkan commit otomatis (`chore(release): sync manifest & VERSION ... [skip ci]`) ke `main` setelah setiap rilis tag.

### A. Update Aplikasi C# / UI Saja (`grim/`)
Compile sangat cepat (~6–10 detik) tanpa mengompilasi ulang Rust:
```powershell
git pull --rebase origin main

# Setelah selesai edit file di grim/:
powershell -ExecutionPolicy Bypass -File build.ps1 -SkipEngine

# Atau tanpa menutup GrimCodex Ruffle yang sedang berjalan:
powershell -ExecutionPolicy Bypass -File .\grim\build.ps1 -Configuration Release -Platform x64
Copy-Item -Force "grim\bin\x64\Release\GrimCodex Ruffle.exe" "dist\GrimCodex Ruffle.exe"
Copy-Item -Force "grim\bin\x64\Release\GrimCodex Ruffle.exe.config" "dist\GrimCodex Ruffle.exe.config"

# Uji lokal:
.\dist\"GrimCodex Ruffle.exe"
```

### B. Update Engine Rust (`engine/ruffle/`)
Saat mengubah rendering, IPC, performa, input window, atau menu klik kanan engine:
```powershell
git pull --rebase origin main

# Compile engine Rust saja (tanpa compile ulang C#):
powershell -ExecutionPolicy Bypass -File build.ps1 -SkipApp

# Atau compile penuh keduanya (Rust + C#):
powershell -ExecutionPolicy Bypass -File build.ps1
```

### C. Update Koleksi Skrip `CodexBank` Saja (Tanpa Rilis Aplikasi Baru)
Jika hanya menambah/mengubah skrip `.gbot` di `grim/CodexBank/`:
1. Taruh/perbarui file `.gbot` di `grim/CodexBank/` dan sesuaikan daftar `scripts` di `grim/CodexBank/manifest.json` (biarkan `app_version` tetap).
2. Push langsung ke `main` tanpa membuat tag:
   ```powershell
   git pull --rebase origin main
   git add grim/CodexBank
   git commit -m "chore(bank): update scripts"
   git push origin main
   ```

### D. Update `CodexInterfaceDriver.as` (UI In-Game AS3)
Setiap kali mengedit `grim/Grimoire/Tools/CodexInterface/CodexInterfaceDriver.as`, compile secara lokal memakai **Apache Flex SDK 4.16.1 (`mxmlc.bat`)** + `playerglobal.swc` 32.0 (GitHub Actions tidak menjalankan compiler AS3 — CI langsung memakai Base64 yang tertanam di `CodexInterfacePayload.cs`):

```powershell
$env:JAVA_HOME = "$env:LOCALAPPDATA\Programs\temurin-21"
$flex = (Resolve-Path "AdobeAIRSDK\apache-flex-sdk-4.16.1-bin").Path
$pg   = (Resolve-Path "AdobeAIRSDK\frameworks\libs\player\32.0\playerglobal.swc").Path
$src  = (Resolve-Path "grim\Grimoire\Tools\CodexInterface\CodexInterfaceDriver.as").Path
$out  = "$env:TEMP\grim_codex_interface_driver.swf"

& "$flex\bin\mxmlc.bat" "-load-config=" "-source-path=$(Split-Path $src)" `
  "-external-library-path=$pg" "-library-path=" `
  "-target-player=32.0" "-swf-version=15" "-optimize=true" "-debug=false" `
  "-static-link-runtime-shared-libraries=true" "-output=$out" "$src"
```

Setelah compile sukses (`CWS v15`), tanam byte `.swf` sebagai Base64 (128 karakter per baris) ke `DriverSwfBase64` di `grim/Grimoire/Tools/CodexInterface/CodexInterfacePayload.cs`, perbarui komentar ukuran byte-nya, lalu build aplikasi C# seperti skenario **A**.

> [!NOTE]
> Gunakan **Apache Flex SDK (`mxmlc.bat`)** dibanding compiler eksperimental FFDec: bytecode jauh lebih rapi dan kecil (~`106 KB` vs ~`136 KB`) serta pengecekan error/tipe data jauh lebih ketat. FFDec tetap dipakai hanya untuk decompile/inspeksi SWF.

### E. Update Skua Runner (`skua-runner/`)
Source code runner Skua (`CodexSkuaRunner` + `Skua.Core.*`) dikelola langsung di `skua-runner/` (folder `bin/` & `obj/` di-ignore):
```powershell
git pull --rebase origin main

# Build & publish Skua runner saja ke dist\ + update SHA-256 di vendor\skua\files.json:
powershell -ExecutionPolicy Bypass -File .\scripts\skua-runtime.ps1 -Build -Destination dist

# Jika juga mengubah integrasi GrimCodex atau ingin embed files.json terbaru ke EXE:
powershell -ExecutionPolicy Bypass -File build.ps1 -SkipEngine

# Uji compile script Skua (smoke test seperti di CI):
$probe = "$env:TEMP\Probe.cs"
Set-Content $probe 'using Skua.Core.Interfaces; public class Probe { public void ScriptMain(IScriptInterface bot) {} }'
& ".\dist\runtime\skua-runner\CodexSkuaRunner.exe" --compile-only --entry $probe --scripts-root $env:TEMP --cache-dir "$env:TEMP\skua-cache"
```
*(Saat rilis tag di CI, `build.ps1` otomatis mem-build `CodexSkuaRunner` sebelum `Grimoire.csproj` sehingga hash `vendor/skua/files.json` di `.exe` dan isi `Updater-Only-Skua.zip` selalu sinkron. Pastikan ikut meng-commit `vendor/skua/files.json` bila membangun lokal.)*

- **Build deterministik (hemat bandwidth):** Semua `.csproj` di `skua-runner/` memakai `Deterministic=true` dan `IncludeSourceRevisionInInformationalVersion=false` — selama source `skua-runner/` & `vendor/skua/scripts.json` tidak berubah, SHA-256 tetap sama dan user **tidak** akan mengunduh ulang `Updater-Only-Skua.zip` di rilis berikutnya.
- **Progress & timeout updater:** Auto-updater (`AppUpdateDialog.cs`) menampilkan langkah `(1/2)` / `(2/2)` dan `SkuaRuntime.cs` menampilkan live progress MB/% di baris **Activity** jendela Skua, dengan batas timeout unduhan **30 menit** untuk keduanya.

### F. Update Loader AS3 (`grim/Loader/src/` → `grimoire.swf`)
Source loader (termasuk `SceneSkipper.as`) berada di `grim/Loader/src/grimoire/` dan di-embed langsung ke `GrimCodex Ruffle.exe` (otomatis di-sync ke `Loader\grimoire.swf` saat startup; custom SWF di `ClientConfig.cfg` tidak ditimpa):
```powershell
# Compile grimoire.swf saja (memakai AdobeAIRSDK + JDK 21 lokal):
powershell -ExecutionPolicy Bypass -File .\scripts\build-loader.ps1

# Atau sekalian build C# (build.ps1 otomatis menjalankan build-loader.ps1 bila AdobeAIRSDK tersedia):
powershell -ExecutionPolicy Bypass -File build.ps1 -SkipEngine
```
*(WAJIB ikut meng-commit `grim/Loader/grimoire.swf` bersama perubahan `.as`, karena GitHub Actions tidak memiliki folder lokal `AdobeAIRSDK\`.)*

---

## 3. Prosedur Rilis Versi Baru (`vX.Y.Z`)

> [!CAUTION]
> **JANGAN PERNAH `git push --force` / `--force-with-lease` ke `main` setelah GitHub Actions rilis selesai!**
> Commit otomatis bot (`chore(release): sync manifest & VERSION to vX.Y.Z [skip ci]`) menyimpan `app_version` dan `engine_dll_sha256` milik binary terbaru di `releases/latest`. Jika commit bot tertimpa oleh force-push, `manifest.json` di `main` akan kembali ke hash versi lama dan semua user akan terkena error **`Update failed: Engine SHA-256 verification failed`**.

### Checklist Wajib Sebelum Rilis Tag
- [ ] Sudah `git pull --rebase origin main` (tidak ada commit bot yang tertinggal).
- [ ] Sudah mengisi field `"changelog"` terbaru di `grim/CodexBank/manifest.json` **sebelum** membuat commit & tag (ikuti petunjuk di bawah).
- [ ] **Jangan** mengubah `"app_version"` maupun `"engine_dll_sha256"` di `grim/CodexBank/manifest.json` secara manual sebelum rilis terbit (biarkan CI mengisi otomatis setelah artefak selesai di-upload).

### Format & Petunjuk Penulisan `changelog`
Field `"changelog"` pada `grim/CodexBank/manifest.json` disimpan sebagai **satu string JSON** (gunakan `\n` untuk baris baru) dan dipakai langsung oleh:
- Bagian **What's New** di GitHub Release Notes (`release.yml`),
- Pop-up notifikasi update saat startup & menu **About → Update App**,
- Sinkronisasi otomatis ke `main` oleh bot CI setelah rilis.

> [!NOTE]
> `release.yml` **tidak** membaca `git diff` yang belum di-commit maupun file catatan lokal seperti `changelogs.md`. Sumber tunggal untuk catatan rilis & notifikasi in-app adalah field `"changelog"` di `grim/CodexBank/manifest.json` pada tag yang di-push.

**Cara mengecek sumber perubahan (agar sinkron saat dev manual / lintas tool):**
```powershell
# 1. Perubahan lokal yang belum di-commit
git status --short
git diff --stat

# 2. Perubahan yang sudah di-commit sejak tag rilis terakhir
$lastTag = git describe --tags --abbrev=0
git log "$lastTag..HEAD" --oneline
git diff "$lastTag..HEAD" --stat

# 3. Jika ada file catatan lokal (mis. changelogs.md di root repo), baca isinya juga
#    lalu rangkum semua perubahan yang terasa pengguna ke field "changelog" di manifest.json.
```
*(Setelah rangkuman masuk ke `grim/CodexBank/manifest.json`, putuskan apakah `changelogs.md` akan diarsipkan/dihapus atau tetap disimpan lokal agar tidak membingungkan rilis berikutnya.)*

**Struktur standar:**
```text
GrimCodex Ruffle vX.Y.Z
New:
1. <fitur atau opsi baru yang terlihat pengguna>
Patch:
1. <perbaikan bug, crash, atau stabilitas>
```
*(Hanya sertakan bagian `New:` atau `Patch:` jika memang ada perubahan pada kategori tersebut.)*

**Yang perlu ditulis:**
- **Fitur / opsi baru (`New:`):** nama menu, tombol, atau opsi UI persis seperti di aplikasi, plus perilaku default jika ada.
- **Perbaikan (`Patch:`):** dampak bug/crash yang diperbaiki (mis. kode error, nama item/SWF pemicu bila relevan) dan ringkasan singkat perbaikannya.
- **Perubahan penting lainnya:** peningkatan performa, updater, atau perubahan kompatibilitas yang terasa oleh pengguna.

**Yang tidak perlu ditulis:**
- Refactor internal tanpa dampak pengguna, commit rapikan kode/komentar, atau pembaruan dokumen internal (`WORKFLOWS.md`, dll.).
- Nilai `"app_version"` atau `"engine_dll_sha256"` (dikelola otomatis oleh CI).

**Aturan penulisan JSON:**
- Tulis singkat dalam bahasa Inggris yang natural, jelas, dan ramah untuk end user (1 poin = 1 perubahan; hindari jargon teknis internal seperti nama class, method, JSON converter, nama packet, atau detail implementasi kecuali benar-benar relevan bagi pengguna).
- Gunakan `\n` untuk pindah baris dan hindari tanda kutip ganda `"` mentah di dalam teks (gunakan tanda kutip tunggal `'` atau escape `\"`).

**Contoh (`grim/CodexBank/manifest.json`):**
```json
"changelog": "GrimCodex Ruffle v1.5.3\nNew:\n1. Maid Codex (headless): added 'Use Skills (x,y,z) if health < %' option (default 40%), 'Attack Priority (name,name / id.<MonMapID>)' option, and editable Class dropdown with headless 'Detect' button\n2. UI: improved unchecked checkbox border/fill contrast in CodexThemeEngine for better visibility\nPatch:\n1. Fixed fatal native crash 0xC00000FD (STATUS_STACK_OVERFLOW) on recursive armor/item SWFs (e.g. The Boatman / AQReaperArmor.swf) by adding an AVM2 call stack depth guard (runtime Error #1023) with re-entrancy protection for Error construction\n2. Improved app updater reliability against Engine SHA-256 verification failures (skip LF/CRLF text fallback on binary files, re-fetch manifest & single-stream retry on mismatch, shut down active Maid workers/bot before restart)"
```

### Prosedur Rilis Versi Baru (`vX.Y.Z`)

Ikuti urutan ini setiap kali merilis versi baru (contoh `1.4.2`):

```powershell
# 1. WAJIB: Tarik commit bot manifest/VERSION terbaru dari GitHub agar main tidak diverged
git pull --rebase origin main

# 2. Sinkronkan nomor versi di seluruh file & verifikasi compile C#
powershell -ExecutionPolicy Bypass -File build.ps1 -Version 1.4.2 -SyncReleaseDate -SkipEngine

# 3. WAJIB sebelum tag: Tulis detail patch di field "changelog" pada grim/CodexBank/manifest.json
#    (Biarkan "app_version" & "engine_dll_sha256" tetap — CI akan update otomatis setelah upload selesai.)
#    Format yang dipakai untuk GitHub Release Notes & pop-up notif update in-app:
#    "GrimCodex Ruffle v1.4.2\nNew:\n1. ...\nPatch:\n1. ..."

# 4. Commit dan push branch main terlebih dahulu, baru buat & push tag rilis
git add .
git commit -m "release: GrimCodex Ruffle v1.4.2"
git push origin main
if ($LASTEXITCODE -eq 0) {
    git tag v1.4.2
    git push origin v1.4.2
}
```

> [!TIP]
> Gunakan pengecekan `if ($LASTEXITCODE -eq 0)` (jangan langsung `git push origin main; git push origin vX.Y.Z` tanpa cek) supaya tag tidak terlanjur di-push jika `main` masih tertinggal dari `origin/main`.

### Update `changelog` Saja Setelah Rilis Terbit (Tanpa Trigger Action)
Jika rilis sudah sukses di GitHub Actions dan hanya ingin memperbarui teks `"changelog"` untuk pop-up update in-app:
```powershell
# 1. WAJIB pull dulu agar app_version & engine_dll_sha256 hasil CI tidak tertimpa!
git pull --rebase origin main

# 2. Edit HANYA field "changelog" di grim/CodexBank/manifest.json
# 3. Commit & push normal ke main (JANGAN push tag, JANGAN force-push):
git add grim/CodexBank/manifest.json
git commit -m "docs(manifest): update changelog vX.Y.Z [skip ci]"
git push origin main
```

---

## 4. Troubleshooting & Build Manual

### Jika User Kena `Update failed: Engine SHA-256 verification failed`
Error ini terjadi jika `engine_dll_sha256` di `grim/CodexBank/manifest.json` (`origin/main`) tidak cocok dengan `grimcodex_engine.dll` yang terpasang di `releases/latest/download/Updater-Only-Engine.zip` (misalnya karena commit bot CI tertimpa force-push atau rilis manual).

Cara perbaikan cepat **tanpa perlu rebuild CI**:
```powershell
# 1. Ambil SHA-256 aktual dari grimcodex_engine.dll di releases/latest
$tmpZip = Join-Path $env:TEMP "chk_engine.zip"
$tmpDir = Join-Path $env:TEMP "chk_engine_dir"
Remove-Item -Force -Recurse -ErrorAction SilentlyContinue $tmpZip, $tmpDir
Invoke-WebRequest -Uri "https://github.com/zsxbb/grimcodex-ruffle/releases/latest/download/Updater-Only-Engine.zip" -OutFile $tmpZip -UseBasicParsing
Expand-Archive -Path $tmpZip -DestinationPath $tmpDir -Force
$dll = Get-ChildItem $tmpDir -Filter "grimcodex_engine.dll" -Recurse | Select-Object -First 1
(Get-FileHash -Algorithm SHA256 -Path $dll.FullName).Hash
Remove-Item -Force -Recurse -ErrorAction SilentlyContinue $tmpZip, $tmpDir

# 2. Pastikan "app_version" & "engine_dll_sha256" di grim/CodexBank/manifest.json sesuai dengan releases/latest
# 3. Commit & push normal ke main (tanpa push tag):
git add grim/CodexBank/manifest.json
git commit -m "chore(release): sync manifest SHA-256 [skip ci]"
git push origin main
```

### Jika `origin/main` Tertinggal / Changelog In-App Hanya Menampilkan Nama Versi
Jika `git push origin main` gagal karena commit bot rilis sebelumnya sementara tag sudah terlanjur di-push:
1. Cek `engine_dll_sha256` hasil build CI terbaru di `origin/main:grim/CodexBank/manifest.json`.
2. Gabungkan `origin/main` ke `main` lokal (`git fetch origin`, lalu rebase/merge dengan mempertahankan kode lokal & `changelog` lengkap serta `app_version` + `engine_dll_sha256` dari `origin/main` — **jangan force-push**).
3. Jalankan `git push origin main` (tanpa tag baru). Notifikasi update in-app akan langsung membaca `changelog` lengkap dalam beberapa detik tanpa perlu rebuild CI.

### Memicu Ulang Tag yang Sama
Jika perlu menjalankan ulang rilis pada tag yang sama setelah perbaikan kode:
```powershell
git tag -f v1.1.8
git push origin :refs/tags/v1.1.8
git push origin v1.1.8
```

### Membuat Paket Release `.zip` Secara Lokal di PC
```powershell
powershell -ExecutionPolicy Bypass -File build.ps1 -Profile dist -UsePgo -PackageRelease
```
Hasil paket siap upload akan berada di folder `release-artifacts\` (diabaikan oleh `.gitignore`).

### Prasyarat Lingkungan Lokal (Jika Pindah PC Baru)
1. **Visual Studio 2022 / Build Tools** dengan workload *.NET desktop development* + NuGet (`nuget restore "grim\Project Grimlite.sln"`).
2. **.NET 8.0 SDK** (`8.0.413`, sama seperti di `release.yml`) untuk mem-publish `skua-runner/CodexSkuaRunner` self-contained `win-x64`.
3. **Rust (`rustup`)** sesuai versi pada `engine/RUST_VERSION` (`rustup toolchain install <versi>`).
4. **JDK 21** (Eclipse Temurin 21 di `PATH` / `JAVA_HOME`, atau portable di `%LOCALAPPDATA%\Programs\temurin-21`) untuk kompilasi `playerglobal` pada engine Rust.
5. **Opsional (hanya jika mengedit `CodexInterfaceDriver.as` atau `grim/Loader/src/`):** **Apache Flex SDK 4.16.1** (`lib\mxmlc.jar`) + `playerglobal.swc` 32.0 ditaruh di folder lokal `AdobeAIRSDK\` (sudah diabaikan oleh `.gitignore`, tidak dipakai di GitHub Actions).

---

## 5. Auto-Update Daftar Lokasi `/join` (`update-locations.yml`)

Workflow [`.github/workflows/update-locations.yml`](update-locations.yml) berjalan otomatis setiap **Sabtu pukul 13:00 WIB** (`0 6 * * 6` UTC) dan bisa dipicu manual lewat **Actions → workflow_dispatch**:
- Menjalankan `python3 scripts/update_locations.py` secara **incremental** terhadap `https://aqwwiki.wikidot.com/locations` (hanya mengambil halaman lokasi baru yang belum ada di `data/locations_mapnames.csv`).
- Jika ada map baru, workflow otomatis commit ke `main` (`[skip ci]`).
- Aplikasi client otomatis menyinkronkan `data/locations_mapnames.csv` ke folder lokal `data\locations_mapnames.csv` (menggunakan `ETag` / `304 Not Modified`) dan engine Rust me-reload otomatis tanpa perlu restart.

---

## 6. Deploy & Auto-Sync Website GitHub Pages (`pages.yml`)

Workflow [`.github/workflows/pages.yml`](pages.yml) membangun dan menerbitkan folder `docs/` ke **GitHub Pages** (`https://zsxbb.github.io/grimcodex-ruffle/`).

### Pengaturan Awal di GitHub (Sekali Saja)
Di **Settings → Pages → Build and deployment**:
- **Source:** pilih **GitHub Actions**.

### Kapan Website Ter-Deploy & Tersinkron Otomatis
1. **Push ke `main`** yang mengubah `docs/**`, `grim/CodexBank/manifest.json`, `VERSION`, atau `.github/workflows/pages.yml`.
2. **Otomatis setelah Rilis (`workflow_run`):** langsung berjalan di konteks branch `main` begitu workflow `Build and Release GrimCodex Ruffle` selesai dengan status sukses (sehingga versi baru dan `manifest.json` hasil commit bot ikut terkemas).
3. **Jadwal berkala (`schedule`):** berjalan setiap **6 jam** (`0 */6 * * *`) untuk memperbarui snapshot angka unduhan dan metadata rilis, atau bisa dipicu manual lewat **Actions → Deploy GitHub Pages → Run workflow**.
4. **Sinkronisasi saat build tanpa mengotori git:** workflow menyalin `grim/CodexBank/manifest.json` ke `docs/data/manifest.json` serta mengambil data rilis terbaru ke `docs/data/releases.json` memakai `GITHUB_TOKEN` hanya di dalam artifact Pages (tidak membuat commit baru ke `main`, sehingga `git pull --rebase origin main` tetap bersih).
5. **Pembaruan langsung di browser pengunjung:** `docs/app.js` membaca `grim/CodexBank/manifest.json` langsung dari `raw.githubusercontent.com` dan jumlah unduhan dari `GitHub Releases API` / `Shields.io`, dengan cadangan `docs/data/manifest.json` dan `docs/data/releases.json`.

### Push Perubahan Website & Preview Lokal
```powershell
# Preview lokal di browser (http://localhost:4173/):
python -m http.server 4173 --directory docs

# Push file website & workflow Pages ke main:
git pull --rebase --autostash origin main
if ($LASTEXITCODE -eq 0) {
    git add docs .github/workflows/pages.yml .github/workflows/WORKFLOWS.md
    git commit -m "feat(pages): add GrimCodex Ruffle GitHub Pages site"
    if ($LASTEXITCODE -eq 0) {
        git push origin main
    }
}
```


