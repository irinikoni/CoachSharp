<div align="center">
  <img src="docs/icon.png" alt="CoachSharp" width="64" height="64" />
  <h1>CoachSharp</h1>
  <p><strong>Standalone offline CS2 coaching companion, Source 2 mechanics trainer, and VAC-safe DPI-aware GSI overlay.</strong></p>
  <p>
    <img src="https://img.shields.io/badge/platform-Windows%20x64-1f2937?style=flat-square&labelColor=0b0e14" alt="Platform" />
    <img src="https://img.shields.io/badge/build-Native%20AOT-f59e0b?style=flat-square&labelColor=0b0e14" alt="Build" />
    <img src="https://img.shields.io/badge/exe-20.4%20MB-10b981?style=flat-square&labelColor=0b0e14" alt="EXE Size" />
    <img src="https://img.shields.io/badge/runtime-none-10b981?style=flat-square&labelColor=0b0e14" alt="Runtime" />
    <img src="https://img.shields.io/badge/tests-544%20passing-38bdf8?style=flat-square&labelColor=0b0e14" alt="Tests" />
    <img src="https://img.shields.io/badge/overlay-VAC--safe%20GSI-38bdf8?style=flat-square&labelColor=0b0e14" alt="Overlay" />
    <img src="https://img.shields.io/badge/license-MIT-94a3b8?style=flat-square&labelColor=0b0e14" alt="License" />
  </p>
</div>

<p align="center">
  Part of the <a href="https://github.com/irinikoni/csharp-suite"><strong>CS# Suite</strong></a> alongside <a href="https://github.com/irinikoni/ClipSharp"><strong>ClipSharp</strong></a>. No Python, Node, or .NET runtime required. One standalone Win64 executable with embedded WebView2, offline fonts, 53 CS2 Panorama icons, and 1024&times;1024 multi-level depot radars.
</p>

<p align="center">
  <img src="docs/screenshots/emu-home.png" alt="CoachSharp Home view with KPI strip, 6 pillars, Form & Trends, recent match cards, and focus drills" width="100%" />
</p>

<details>
  <summary><strong>More previews (Entry Scenarios, 2D Spray Trainer &amp; Multi-Level Maps)</strong></summary>
  <br />
  <p><strong>SVG Entry Scenarios (Source 2 W/A/S/D Movement, Occlusion &amp; Premier/Faceit Rank Benchmarks)</strong></p>
  <img src="docs/screenshots/emu-entry.png" alt="CoachSharp Entry Scenarios view showing Mirage A Ramp SVG arena, Source 2 movement HUD, and Premier/Faceit rank benchmark card" width="100%" />
  <br /><br />
  <p><strong>2D Spray Practice Trainer (Pointer Lock, 12 Weapons &amp; RPM Cadence Audio)</strong></p>
  <img src="docs/screenshots/emu-mechanics.png" alt="CoachSharp Mechanics view with Pointer Lock 2D spray trainer, Ghost Guide, and weapon breakdown" width="100%" />
  <br /><br />
  <p><strong>Interactive Multi-Level Maps (Nuke / Vertigo Upper &amp; Lower Split + Analysis Dock)</strong></p>
  <img src="docs/screenshots/emu-maps.png" alt="CoachSharp Maps view showing Nuke Lower 1024x1024 radar, elevation pills, and Map Analysis sidebar" width="100%" />
</details>

---

## Quick Start
1. Download **`CoachSharp.exe`** and **`SHA256SUMS.txt`** from the **Releases** page (or build from source below).
   - Unsigned builds trigger Windows SmartScreen once: click **More info -> Run anyway**, or verify the SHA-256 checksum in `SHA256SUMS.txt`.
2. Open **`CoachSharp.exe`**. It detects your CS2 userdata config (`sensitivity`, `m_yaw`, `m_pitch`, crosshair), display resolution/DPI, and existing ClipSharp demo archive automatically.
3. Click **Scan Archive** to parse demos from ClipSharp's shared archive or CS2's `replays/` folder into local SQLite (or jump straight into **Mechanics** drills even at 0 matches).
4. Use **Home** for your 6-pillar snapshot and recent 5 matches, **Mechanics** for Spray / Counter-Strafe / Peek Duel / Entry Scenarios, **Tactics** for 2&times;2 breakdowns, **Maps** for multi-level radar reviews, and **Live** for the GSI overlay.
5. Minimize to tray via the 4th titlebar button (`K32EmptyWorkingSet` low-RAM idle) and toggle the overlay anytime with **`Ctrl+Alt+O`**.

---

## Key Features
- **Cohesive Home Hub & Post-Match Summary Card:** Flat KPI & 6-pillar strip (`Aim`, `Movement`, `Spray`, `Utility`, `Opening`, `Teamplay`), horizontal **Form & Trends** charts, quick-jump hub, **5 Recent Match** cards (expandable to full history), **Focus Drills**, and an automatic **Post-Match Summary Card** when a new match finishes.
- **5 Built-In Mechanics Modes (Source 2 Physics):**
  - **Match Analysis & 2D Spray Practice Trainer:** Raw Pointer Lock (`unadjustedMovement: true`) synced to your exact CS2 `sensitivity`, `m_yaw`, `m_pitch`, and crosshair, with visual recoil, Ghost Guide, 12 patterns (3 measured CS2 `1.41.9.0` + 9 labeled community-sourced), distance-scaled targets, and offline Web Audio RPM shot-cadence ticks.
  - **Counter-Strafe:** Dedicated velocity-bar drill using Source 2 ground friction (`SV_FRICTION=5.2`, `SV_STOPSPEED=80`, `SV_ACCELERATE=5.5`, `<= 34%` accuracy zone), release-to-tap timing, last-10 sparkline, and streaks.
  - **Peek Duel:** Moving-target gunfight trainer with cover-occluded spawns and `wide`/`jiggle`/`crouch`/`ferrari` bot peeks.
  - **Entry Scenarios:** 5 top-down SVG CS2 entries (`Mirage A Ramp`, `Dust2 Long Doors`, `Inferno Banana B`, `Anubis A Main`, `Nuke Ramp`, 3 CT off-angles each) where enemies stay hidden until line-of-sight clears, with 100 HP + armor/helmet damage and **8 Premier Elo (`5,000`-`28,000+`) / Faceit (`Lvl 1-2` to `Lvl 10 2600+`)** rank comparisons showing who you beat, how fast, and when.
- **Multi-Level Interactive Maps & Sightline Inspector:** Faded CS2 map art rail, `1024x1024` zoom/pan (`1x-5x`) depot radars including **`de_nuke_lower.webp`** and **`de_vertigo_lower.webp`** with **`All | Upper | Lower`** Z-layer filtering, clickable `Kill` / `Death` / `Flash` / `Smoke` legend toggles, **Map Analysis** sidebar, and one-click **`Watch Death (6s)`** handoff to ClipSharp.
- **VAC-Safe DPI-Aware Live GSI Overlay:** Auto-detects the active CS2 monitor, client resolution (`4:3`, `16:10`, `16:9`, `21:9`), and Windows DPI scaling (`100%`-`200%`) to place cards in non-blocking HUD safe zones:
  - **Live Buy-Phase Coaching:** Persists through freezetime, tracking live cash, spend/refunds/drops, target buy, save floor, and equipment checklist.
  - **Post-Death Summary & Freezetime Tips:** Shows MR12 loss bonus and next-buy forecast after death, plus map/side losing-sightline reminders during freezetime (hiding immediately on `live`).
  - **Tray & Global Hotkey:** Hide to tray with low-RAM idle while keeping GSI and overlay active; toggle anytime with `Ctrl+Alt+O`.

---

## Tabs & Coaching Modules

| Tab | What it covers | Extra CS2 run? |
| --- | --- | --- |
| **Home** | KPI & 6-pillar strip, Form & Trends, 5 recent matches (expandable), Focus Drills, Post-Match Card | No |
| **Mechanics** | Match Analysis, 2D Spray Trainer, Counter-Strafe, Peek Duel, 5 SVG Entry Scenarios, Weapon Breakdown, Hit Regions & Benchmarks | No |
| **Tactics** | 2&times;2 overview: Discipline, Trades & Clutch, Sides & Econ, Utility Efficiency | No |
| **Maps** | `1024x1024` interactive radars (`Nuke`/`Vertigo` Upper/Lower), sightline inspector, `Watch Death` clip handoff, Map Analysis | No |
| **Live** | GSI round feed, DPI safe-zone overlay (Buy Phase, Post-Death, Round-End, Freezetime Tips), `Ctrl+Alt+O` hotkey, standalone demo watcher | Optional (GSI) |

---

## Data & Coexistence
CoachSharp runs cleanly alone or alongside ClipSharp:

1. **Shared match database:** Reads `%LOCALAPPDATA%\ClipSharp\matches.db` (falling back to legacy `%LOCALAPPDATA%\CS2Clipper\matches.db`) with `WAL` + `busy_timeout=5000`.
2. **Standalone data folder:** Settings, `suite_coach.json`, and auto-backed-up demos live in `%LOCALAPPDATA%\CoachSharp\` (falling back to legacy `%LOCALAPPDATA%\CS2Coach\` if present).
3. **Single-watcher guard:** Background demo import pauses automatically whenever ClipSharp's process or mutex is detected, preventing duplicate parsing or file locks.

---

## Safety & Privacy (VAC-Safe by Design)
- **100% local and offline by default:** No analytics, no telemetry, no cloud uploads.
- **External click-through GDI window only:** `OverlayWindow` uses a standalone `WS_POPUP` window (`WS_EX_TOPMOST | WS_EX_TOOLWINDOW | WS_EX_TRANSPARENT | WS_EX_NOACTIVATE | WS_EX_LAYERED`) with Win32 GDI painting. Zero DirectX/Vulkan hooks, zero DLL injection, zero `OpenProcess`/`ReadProcessMemory`/`WriteProcessMemory`, and zero `SendInput`.
- **Official Valve GSI feed:** Reads only Valve's official local Game State Integration HTTP POSTs (`127.0.0.1:30078` with constant-time token verification). CS2 convars (`cs2_user_convars_0_slot0.vcfg`) and finished `.dem` files are read strictly read-only.
- **Practical notes:** Use CS2 Fullscreen Windowed (default) or Windowed mode so DWM renders external topmost windows; third-party kernel anti-cheats (e.g., FACEIT AC) may hide unwhitelisted topmost windows even when benign.

---

## Building from Source
Requires **Windows 10/11 (x64)**, **.NET 10 SDK**, **Node.js** (for JS tests), and **Visual Studio Build Tools (C++ Desktop workload)** for Native AOT:

```powershell
# Run all 535 C# unit tests
dotnet test CoachSharp.slnx --nologo -v minimal

# Run JS physics/rank tests and 10-viewport responsive audit
node --test tests/CoachSharp.Js.Tests/source2-sim.test.mjs
node tests/CoachSharp.Js.Tests/viewport-check.mjs

# Run Debug build
dotnet run --project src/CoachSharp.App

# Publish standalone Native AOT binary (dist/CoachSharp/CoachSharp.exe)
dotnet publish src/CoachSharp.App/CoachSharp.App.csproj -c Release -r win-x64 -p:PublishAot=true --nologo -o dist/CoachSharp

# Verify the compiled binary and checksum
.\dist\CoachSharp\CoachSharp.exe --selftest
Get-FileHash .\dist\CoachSharp\CoachSharp.exe -Algorithm SHA256
```

## Companion App
When CoachSharp flags a match with `3K`/`4K`/`ACE` highlights or a death dot you want to watch back, hand it straight to [**ClipSharp**](https://github.com/irinikoni/ClipSharp) to render motion-blurred POV clips, 5s no-blur death clips, and Discord-ready exports from the exact same demo archive.

---

## License & Notices
- Licensed under the [MIT License](LICENSE).
- See [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) for NuGet, font, recoil-table, radar (`de_nuke_lower`, `de_vertigo_lower`), and Valve CS2 Panorama icon attributions.
