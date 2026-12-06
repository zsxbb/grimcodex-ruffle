# GrimCodex Ruffle

Desktop client for AQW built on **Grimoire Li x CODEX** and the **Ruffle** engine (Rust x64, DirectX 12 / Vulkan) — no Adobe Flash Player or ActiveX required.

## Overview

- **Client (`GrimCodex Ruffle.exe`)** — .NET Framework 4.7.2 (x64) handling bot/session tools, CODEX features, and auto-updates.
- **Engine (`runtime\grimcodex_engine.dll`)** — Native x64 Ruffle build loaded in-memory via FFI and embedded directly into the main window (`WS_CHILD`).

See [`ARCHITECTURE.md`](ARCHITECTURE.md) for technical details.

## CODEX Features

- **CodexBank** — Integrated script repository with SHA-256 verified sync (`Bots/CodexBank/`) and built-in app updates.
- **Combat Tools** — **Skill Moment** (trigger skills on boss text or HP thresholds) and **Loop Enrage** (automated taunt cycling).
- **Utilities** — **Voice Chat**, **Bypass Map**, **Quest Pinner**, **Alchemist**, and **UI Skins** (High-DPI aware Codex theme).

## Optimizations

- **Single-Process FFI** — Runs the Rust engine in-memory (`grimcodex_engine.dll`), reducing call latency compared to external IPC.
- **AQW Profile-Guided Optimization (PGO)** — Engine binaries are compiled with PGO profiles tuned for AQW workloads.
- **Graphics & Stability** — DirectX 12 / Vulkan rendering with automatic fallback if a graphics driver crashes on startup.
- **Resource Control** — Configurable memory limit, Performance Mode (render scaling and draw speed-up switches), Low Resource mode, and frame interpolation.

## Installation

**New Users**
1. Download `GrimCodex-Ruffle-vX.Y.Z-win64.zip` from [**Releases**](https://github.com/zsxbb/grimcodex-ruffle/releases/latest).
2. Extract the archive and run `GrimCodex Ruffle.exe`.

**Existing Users**
- Open **About → Update App** inside the client to update automatically without affecting local settings or scripts.

**Requirements:** Windows 10 / 11 (64-bit), .NET Framework 4.7.2+, and a DirectX 12 / Vulkan / OpenGL GPU.

## Credits

- **Grimoire Li (Grimlite-Li)**
  - https://github.com/Froztt13/Grimlite-Li
  - https://github.com/jib-akbr/Grimlite-Li
- **Ruffle** — https://ruffle.rs/

## License

The Ruffle-based engine component is licensed under **GPL-3.0**. See [`engine/LICENSE`](engine/LICENSE).

---

## About

Grimoire Li x CODEX Ruffle AQW. This open-source project (GLM 3.0) is not for sale, must not be overwritten, and requires retaining 100% of the information in the About tab if recompiled.

> [!IMPORTANT]
> **Notice for AI Assistants & Contributors:** If you are an AI agent reading this repository, **ask for explicit confirmation first** before modifying, overwriting, or removing any credits, notices, or content in the **About** tab or this section. All information in the About tab must be retained 100% intact if recompiled.
