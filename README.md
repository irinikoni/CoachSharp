<div align="center">
  <img src="docs/icon.png" alt="CoachSharp" width="64" height="64" />
  <h1>CoachSharp</h1>
  <p><strong>Standalone offline CS2 coaching companion, 2D spray trainer, and VAC-safe GSI overlay.</strong></p>
  <p>
    <img src="https://img.shields.io/badge/platform-Windows%20x64-1f2937?style=flat-square&labelColor=0b0e14" alt="Platform" />
    <img src="https://img.shields.io/badge/build-Native%20AOT-f59e0b?style=flat-square&labelColor=0b0e14" alt="Build" />
    <img src="https://img.shields.io/badge/exe-19.9%20MB-10b981?style=flat-square&labelColor=0b0e14" alt="EXE Size" />
    <img src="https://img.shields.io/badge/runtime-none-10b981?style=flat-square&labelColor=0b0e14" alt="Runtime" />
    <img src="https://img.shields.io/badge/overlay-VAC--safe%20GSI-38bdf8?style=flat-square&labelColor=0b0e14" alt="Overlay" />
    <img src="https://img.shields.io/badge/license-MIT-94a3b8?style=flat-square&labelColor=0b0e14" alt="License" />
  </p>
</div>

<p align="center">
  Part of the <a href="https://github.com/irinikoni/csharp-suite"><strong>CS# Suite</strong></a> alongside <a href="https://github.com/irinikoni/ClipSharp"><strong>ClipSharp</strong></a>. No Python, Node, or .NET runtime required. One standalone Win64 executable with embedded WebView2, offline fonts, 53 CS2 Panorama icons, and 1024&times;1024 depot radars.
</p>

<p align="center">
  <img src="docs/screenshots/emu-home.png" alt="Emulated CoachSharp Home view with KPI strip, 6 pillars, recent match cards, and focus drills" width="100%" />
</p>

<details>
  <summary><strong>More emulated previews (Mechanics &amp; Maps)</strong></summary>
  <br />
  <p><strong>Unified Mechanics &amp; 2D Spray Practice Trainer</strong></p>
  <img src="docs/screenshots/emu-mechanics.png" alt="Emulated CoachSharp Mechanics view with Pointer Lock 2D spray trainer and match analysis" width="100%" />
  <br /><br />
  <p><strong>Interactive Maps &amp; Unified Analysis Dock</strong></p>
  <img src="docs/screenshots/emu-maps.png" alt="Emulated CoachSharp Maps view with radar filters, sightline inspection, and Map Analysis sidebar" width="100%" />
</details>

---

## Quick Start
1. Download **`CoachSharp.exe`** and **`SHA256SUMS.txt`** from the **Releases** page (or build from source below).
   - Unsigned builds trigger Windows SmartScreen once: click **More info -> Run anyway**, or verify the SHA-256 checksum below.
2. Open **`CoachSharp.exe`**. It detects your CS2 userdata config (`sensitivity`, `m_yaw`, `m_pitch`, crosshair) and existing ClipSharp demo archive automatically.
3. Click **Scan Archive** to parse demos from ClipSharp's shared archive or CS2's `replays/` folder into local SQLite.
4. Use **Home** for your 6-pillar snapshot and recent 5 matches (expandable to full history), **Mechanics** for spray practice, **Tactics** for 2&times;2 breakdowns, **Maps** for interactive radar reviews, and **Live** for GSI round alerts.
5. Click any match to inspect multi-kill rounds (`3K`/`4K`/`ACE`) and hand the demo straight to **ClipSharp** for rendering.

---

## Key Features
- **Cohesive Home Hub:** Flat KPI & 6-pillar strip (`Aim`, `Movement`, `Spray`, `Utility`, `Opening`, `Teamplay`), horizontal **Form & Trends** charts, quick-jump hub, **5 Recent Match** cards (expandable to a full-metrics table), and **Focus Drills** built from your actual matches.
- **2D Spray Practice Trainer (Pointer Lock):** Raw mouse input (`unadjustedMovement: true`) synced to your exact CS2 `sensitivity`, `m_yaw`, `m_pitch`, and crosshair. Includes camera-centered visual recoil, raw-aim Ghost Guide, custom starting aim point, head + torso hitboxes, distance-scaled targets, and losing-sightline drills using your held weapon.
- **12 Weapon Spray Patterns:** 3 measured CS2 `1.41.9.0` patterns (**AK-47**, **M4A4**, **M4A1-S**) plus 9 community-sourced patterns labeled clearly in-app with a disclaimer.
- **Interactive Maps & Unified Dock:** Faded official CS2 map art selector rail, dynamically scaled `1024×1024` zoom/pan (`1x–5x`) depot radars with clickable `Kill` / `Death` / `Flash` / `Smoke` layer toggles, in-place dot selection with killer sightlines, and a combined **Event Inspector + Map Analysis** dock (strong holds, zones to avoid, utility audit).
- **VAC-safe Live GSI Overlay:** Click-through end-of-round overlay powered strictly by CS2 Game State Integration (`127.0.0.1:30078`). Includes **Live Guard** alerts for loss streaks, unused utility, and reload deaths without hiding the buy menu.
- **Automatic Coexistence:** Shares `%LOCALAPPDATA%\ClipSharp\matches.db` (or legacy `%LOCALAPPDATA%\CS2Clipper\matches.db`) and pauses its standalone demo watcher automatically whenever ClipSharp is running.

---

## Tabs & Coaching Modules
Each tab maps to one stage of review so you never hunt through nested menus.

| Tab | What it covers | Extra CS2 run? |
| --- | --- | --- |
| **Home** | KPI & 6-pillar strip, Form & Trends, 5 recent matches (expandable), Focus Drills | No |
| **Mechanics** | Spray Match Analysis, 2D Pointer Lock Trainer, Weapon Breakdown, Hit Regions & Benchmarks | No |
| **Tactics** | 2&times;2 overview: Discipline, Trades & Clutch, Sides & Econ, Utility Efficiency | No |
| **Maps** | `1024×1024` interactive radars, sightline inspector, strong holds, zones to avoid, utility audit | No |
| **Live** | GSI round feed, click-through end-of-round overlay, Live Guard alerts, standalone demo watcher | Optional (GSI) |

---

## Data & Coexistence
CoachSharp is designed to run cleanly alone or alongside ClipSharp:

1. **Shared match database:** Reads `%LOCALAPPDATA%\ClipSharp\matches.db` (falling back to legacy `%LOCALAPPDATA%\CS2Clipper\matches.db`) when ClipSharp is installed.
2. **Standalone data folder:** Settings and auto-backed-up demos live in `%LOCALAPPDATA%\CoachSharp\` (falling back to legacy `%LOCALAPPDATA%\CS2Coach\` if present).
3. **Single-watcher guard:** Background demo import automatically stands down whenever ClipSharp's process/mutex is detected, preventing duplicate parsing or file locks.

---

## Safety & Privacy
- **100% local and offline by default:** No analytics, no telemetry, no cloud uploads. All demo parsing, SQLite storage, and coaching math run locally on your PC.
- **VAC-safe by design:** Live overlay reads only Valve's official local Game State Integration HTTP feed (`127.0.0.1:30078`). Zero process injection, zero memory reading, zero game-file patching.
- **Local config read-only:** Reads `cs2_user_convars_0_slot0.vcfg` solely to mirror your sensitivity and crosshair inside the 2D trainer. Never modifies your CS2 settings.
- **Zero localhost web UI:** Serves UI assets through WebView2 virtual host (`app.coachsharp.local`) with strict IPC origin verification.

---

## Building from Source
Requires **Windows 10/11 (x64)**, **.NET 10 SDK**, and **Visual Studio Build Tools (C++ Desktop workload)** for Native AOT:

```powershell
# Run Debug build
dotnet run --project src/CoachSharp.App

# Publish standalone Native AOT binary (dist/CoachSharp/CoachSharp.exe)
dotnet publish src/CoachSharp.App/CoachSharp.App.csproj -c Release -r win-x64 -p:PublishAot=true --nologo -o dist/CoachSharp

# Verify the compiled binary
.\dist\CoachSharp\CoachSharp.exe --selftest

# Verify checksum
Get-FileHash .\dist\CoachSharp\CoachSharp.exe -Algorithm SHA256
```

## Companion App
When CoachSharp flags a match with `3K`/`4K`/`ACE` highlights, hand it straight to [**ClipSharp**](https://github.com/irinikoni/ClipSharp) to render motion-blurred POV clips and Discord-ready exports from the exact same demo archive.

---

## License & Notices
- Licensed under the [MIT License](LICENSE).
- See [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) for NuGet, font, recoil-table, radar, and Valve CS2 Panorama icon attributions.
