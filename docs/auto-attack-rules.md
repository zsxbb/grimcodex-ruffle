# Auto Attack Rules Format (`schemaVersion: 1`)

Dokumentasi format aturan eksternal **GrimCodex Ruffle** untuk preset Auto Attack berbasis JSON berversi (`SSR.<CLASS>`), terpisah dari preset legacy `SS.<CLASS>`.

File contoh generik: [`docs/examples/auto-attack-generic-v1.json`](examples/auto-attack-generic-v1.json)

---

## 1. Penyimpanan & Kompatibilitas
- **Impor / Ekspor:** Buka **Auto Attack Config** → tombol **Import Rules** / **Export Rules** / **Export Legacy**.
- Preset yang valid disimpan otomatis ke `AutoAttackRules\<CLASS>.json` dan didaftarkan di `ClientConfig.cfg` sebagai:
  ```text
  SSR.CLASS A|CLASS B=AutoAttackRules\CLASS A_CLASS B.json
  ```
- **Satu tombol Auto:** Jika class yang dipakai memiliki preset `SSR.` yang valid, tombol **Auto Attack** langsung menjalankan mesin aturan tersebut (pembuka → pengulangan → penutup → ulang siklus). Jika tidak ada, aplikasi tetap memakai preset legacy `SS.` tanpa perubahan perilaku.
- **Pemetaan slot:**
  - Format **baru (v1 JSON)** memakai nomor tombol in-game **1–6** (`slot: 1` = `world.actions.active[0]`, `slot: 2` = `active[1]`, ..., `slot: 6` = `active[5]`).
  - Slot `1` diizinkan jika `runtimeOptions.allowSlot1AsSkill = true` **dan** runtime melaporkan slot 1 `exists`, `usable`, `ready`, dan tidak terkunci (`skillLock == false`).
  - Format **legacy (`SS.`)** tetap memakai `GrimIndex 1..5` (tombol 2–6).

---

## 2. Struktur Top-Level JSON

| Field | Tipe | Wajib | Keterangan |
|---|---|---|---|
| `schemaVersion` | integer | Ya | Saat ini hanya `1`. |
| `name` | string | Tidak | Nama preset yang mudah dibaca. |
| `description` | string | Tidak | Catatan penggunaan. |
| `classes` | `string[]` | Tidak | Daftar alias class (mis. `["CLASS A", "CLASS B"]`). Jika kosong, memakai isi textbox Class di UI. |
| `defaultPhase` | string | Tidak | ID fase awal bila tidak ada `initialPhaseRules` / `enterWhen` yang cocok. |
| `runtimeOptions` | object | Tidak | `tickMs` (default `150`), `castConfirmTimeoutMs` (`600`), `maxRetries` (`2`), `retryDelayMs` (`200`), `allowSlot1AsSkill` (`true`), `waitCooldown` (`false`). |
| `initialPhaseRules` | array | Tidak | Aturan prioritas penentuan fase awal dari kondisi aktual saat Auto dinyalakan di tengah pertarungan. |
| `counters` | array | Tidak | Deklarasi penghitung berbasis event (`name`, `scope`, `initial`, `max`, `incrementOnEvent`, `eventSlot`, `eventAura`, `resetOnEvent`). |
| `timers` | array | Tidak | Deklarasi timer berbasis event (`name`, `scope`, `startOnEvent`, `eventSlot`, `eventAura`, `resetOnEvent`). |
| `globalRules` | array | Tidak | Aturan lintas fase (dievaluasi bersama aturan fase aktif berdasarkan `priority` tertinggi). |
| `phases` | array | Tidak | Definisi fase (`id`, `name`, `enterWhen`, `exitWhen`, `nextPhase`, `onEnter`, `onExit`, `rules`). |

---

## 3. Kondisi (`when`, `enterWhen`, `exitWhen`, `repeatWhile`, `repeatUntil`, `cancelWhen`)

### Logika Gabungan
- `{"all": [cond1, cond2, ...]}` — `AND` (logika 3-nilai: `false` menang atas `unknown`).
- `{"any": [cond1, cond2, ...]}` — `OR` (logika 3-nilai: `true` menang atas `unknown`).
- `{"not": cond}` — `NOT` (`NOT(unknown) = unknown`).

### Operator & Satuan
- **Operator:** `>`, `>=`, `<`, `<=`, `=`, `==`, `!=`, `active`, `inactive`, `unknown`, `known`.
- **Satuan (`unit`, opsional):** `raw`, `pct`, `sec`, `ms`.
- **Cakupan (`subject`, opsional):** `self` (default), `target`, `phase`.

### Perbedaan `0`, `inactive`, dan `unknown`
- **`0` (`Known(0)`):** data terbaca dan nilainya benar-benar angka `0` (mis. `self.hp = 0` atau aura aktif dengan `stacks = 0`).
- **`inactive` (`Inactive`):** data tersedia, tetapi status/timer sedang tidak aktif (mis. aura tidak ada di daftar aktif). Perbandingan angka seperti `aura.stacks = 0` bernilai **`false`** untuk `inactive`; gunakan `aura.active = false` atau `op: "inactive"` untuk memeriksa tidak aktif.
- **`unknown` (`Unknown`):** data runtime belum tersedia atau gagal dibaca (mis. data aura hilang). Operator perbandingan biasa menghasilkan **`unknown`**, **hanya** aksi yang bergantung pada kondisi itu yang ditahan, aturan lain yang valid tetap berjalan, dan kondisi dievaluasi ulang otomatis saat data kembali tersedia.

### Field yang Didukung Runtime

| Field | Atribut tambahan | Keterangan |
|---|---|---|
| `self.hp`, `self.hp_max`, `self.hp_pct` | - | HP diri sendiri (angka / persen). |
| `self.mp`, `self.mp_max`, `self.mp_pct` | - | MP diri sendiri (angka / persen). |
| `self.alive`, `self.in_combat` | - | Status hidup / sedang bertarung (`true`/`false`). |
| `target.available`, `target.alive` | - | Ketersediaan & status hidup target. |
| `target.id`, `target.name` | - | ID / nama target aktif. |
| `target.hp`, `target.hp_max`, `target.hp_pct` | - | HP target (angka / persen). |
| `slot.exists`, `slot.usable`, `slot.ready`, `slot.locked` | `slot: 1..6` | Status slot aktif runtime. |
| `slot.cooldown_ms`, `slot.cooldown_sec` | `slot: 1..6` | Sisa cooldown slot (ms / detik). |
| `slot.mp_cost`, `slot.resource_required` | `slot: 1..6` | Biaya MP yang dibutuhkan slot. |
| `aura.active`, `aura.stacks` | `aura`, `subject` | Status aktif & jumlah stack aura. |
| `aura.duration_sec` | `aura`, `subject` | Durasi total aura dalam detik. |
| `aura.remaining_sec`, `aura.remaining_pct` | `aura`, `subject` | Sisa durasi aktual dalam detik / persen (dihitung dari timestamp `ts` dan `dur` runtime). |
| `counter.value` | `name` | Nilai counter saat ini. |
| `timer.elapsed_sec`, `timer.running` | `name` | Durasi berjalan / status timer. |
| `phase.id` | - | ID fase aktif. |
| `lock.active` | - | Apakah ada kunci aksi pasangan yang sedang aktif. |

### Field Valid Secara Format tetapi Belum Didukung Runtime
Validator akan menandai field berikut sebagai `[RUNTIME-UNSUPPORTED]` (warning saat impor):
- `self.resource` (AQW hanya menyediakan MP)
- `target.mp`, `target.mp_pct`, `target.resource`
- `self.haste`
- `event.damage`
- `party.alive_count`

---

## 4. Event yang Didukung
- `auto_started`
- `cast_succeeded` (terkonfirmasi lewat majunya `ts` skill / `GCDTS`)
- `cast_failed` (terjadi saat cast tidak terkonfirmasi dalam `castConfirmTimeoutMs` atau error)
- `target_changed` (otomatis mereset counter & timer scope `target`, sambil mempertahankan status `self`)
- `aura_started` (hanya dipicu bila pembacaan sebelum & sesudah sama-sama tersedia)
- `aura_ended` (tidak dipicu palsu saat data aura sempat `unknown`)
- `phase_entered`, `phase_exited`

---

## 5. Aksi (`action` / `actions`)

| `type` | Field utama | Keterangan |
|---|---|---|
| `cast` | `slot`, `onFail`, `maxRetries`, `retryDelayMs`, `fallbackSlot`, `fallbackPhase`, `lockNext` | Cek ulang kondisi & slot tepat sebelum cast. Tidak maju bila gagal. |
| `sequence` | `steps`, `repeatWhile`, `repeatUntil`, `maxRepeats`, `finishAction`, `advanceOnlyOnConfirm`, `resetOnFinish` | Menjalankan daftar slot berurutan; bisa diulang sampai syarat tercapai (mis. sisa aura `<= 30%`) lalu menjalankan `finishAction` dan mereset siklus. |
| `set_phase` | `phase` | Pindah fase secara eksplisit. |
| `lock_next` | `slot`, `name`, `expireAfterSec`, `cancelWhen`, `onFail`, `maxRetries` | Memaksa slot pasangan berjalan sebelum aturan filler sampai selesai, kedaluwarsa, atau syarat batal terpenuhi. |
| `clear_lock` | `name` (opsional) | Melepas kunci aksi aktif. |
| `counter_add` / `counter_set` / `counter_reset` | `name`, `value` | Mengubah nilai counter. |
| `timer_start` / `timer_reset` | `name` | Memulai atau mereset timer. |
| `wait` | `ms` | Jeda sementara sebelum evaluasi berikutnya. |
| `log` | `message` | Menulis pesan ke Log. |
| `none` | - | No-op / tahan. |

### Kebijakan Kegagalan (`onFail`)
- `retry` (default selama `retries < maxRetries`)
- `skip` (lewati langkah setelah batas retry habis)
- `fallback_slot` (coba cast `fallbackSlot`)
- `fallback_phase` (pindah ke `fallbackPhase`)
- `hold` (tahan tanpa pindah langkah)

---

## 6. Log & Ekspor Legacy
- Saat Auto berjalan, panel status di `AutoAttackConfigForm` dan `LogForm` menampilkan:
  - **Fase aktif**, **Aturan terpilih**, **Kunci aksi aktif**, dan **Alasan ditahan** (contoh: *“Aksi penutup ditahan karena status 'Buff Utama' masih tersisa 34%; ambang yang diminta <= 30%.”*).
- Saat mengekspor ke format lama (`Export Legacy`), aplikasi otomatis menampilkan **daftar syarat/fitur yang akan hilang** (fase, aura, counter, timer, `lockNext`, `repeatWhile`/`repeatUntil`, slot 1, dsb.) dan meminta konfirmasi sebelum menyimpan ke `ClientConfig.cfg`.
