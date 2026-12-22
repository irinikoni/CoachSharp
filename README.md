<div align="center">
  <img src="docs/icon.png" alt="CoachSharp" width="64" height="64" />
  <h1>CoachSharp</h1>
  <p><strong>Offline CS2 coaching companion, Source 2 mechanics trainer, and VAC-safe GSI overlay for Windows and Linux.</strong></p>
  <p>
    <img src="https://img.shields.io/badge/platform-Windows%20x64%20%7C%20Linux%20x64-1f2937?style=flat-square&labelColor=0b0e14" alt="Platform" />
    <img src="https://img.shields.io/badge/ui-WebView2%20%2F%20Avalonia-f59e0b?style=flat-square&labelColor=0b0e14" alt="UI" />
    <img src="https://img.shields.io/badge/build-Native%20AOT-f59e0b?style=flat-square&labelColor=0b0e14" alt="Build" />
    <img src="https://img.shields.io/badge/exe-20.7%20MB%20(AOT)-10b981?style=flat-square&labelColor=0b0e14" alt="EXE Size" />
    <img src="https://img.shields.io/badge/runtime-none-10b981?style=flat-square&labelColor=0b0e14" alt="Runtime" />
    <img src="https://img.shields.io/badge/footprint-%3C21%20MB%20%7C%20~60--90%20MB%20RAM-10b981?style=flat-square&labelColor=0b0e14" alt="Footprint" />
    <img src="https://img.shields.io/badge/tests-570%20passing-38bdf8?style=flat-square&labelColor=0b0e14" alt="Tests" />
    <img src="https://img.shields.io/badge/overlay-VAC--safe%20GSI-38bdf8?style=flat-square&labelColor=0b0e14" alt="Overlay" />
    <img src="https://img.shields.io/badge/license-MIT-94a3b8?style=flat-square&labelColor=0b0e14" alt="License" />
  </p>
  <p>
    <img src="https://img.shields.io/badge/game-CS2-f59e0b?style=flat-square&labelColor=0b0e14&logo=counterstrike&logoColor=white" alt="game: CS2" />
    <img src="https://img.shields.io/badge/ranks-Premier%20and%20Faceit-f59e0b?style=flat-square&labelColor=0b0e14&logo=faceit&logoColor=white" alt="ranks: Premier and Faceit" />
    <img src="https://img.shields.io/badge/data-SQLite-38bdf8?style=flat-square&labelColor=0b0e14&logo=sqlite&logoColor=white" alt="data: SQLite" />
    <img src="https://img.shields.io/badge/spray%20patterns-12-38bdf8?style=flat-square&labelColor=0b0e14" alt="spray patterns: 12" />
    <img src="https://img.shields.io/badge/game%20memory-never%20read-10b981?style=flat-square&labelColor=0b0e14" alt="game memory: never read" />
    <img src="https://img.shields.io/badge/telemetry-none-10b981?style=flat-square&labelColor=0b0e14" alt="telemetry: none" />
  </p>
</div>

<p align="center">
  Part of the <a href="https://github.com/irinikoni/csharp-suite"><strong>CS# Suite</strong></a> alongside <a href="https://github.com/irinikoni/ClipSharp"><strong>ClipSharp</strong></a>. Download the exe and run it. Compiled with .NET 10 Native AOT, with WebView2 UI, offline fonts, 53 CS2 Panorama icons, and 1024&times;1024 multi-level radars packed inside.
</p>

<p align="center">
  <img src="docs/screenshots/emu-home.png" alt="CoachSharp Home view with KPI strip, 6 pillars, Form & Trends, recent match cards, and focus drills" width="100%" />
</p>

<details>
  <summary><strong>More previews (Peek Duel, 2D Spray Trainer &amp; Multi-Level Maps)</strong></summary>
  <br />
  <p><strong>Peek Duel (Source 2 W/A/S/D Movement, Moving Bots &amp; Premier/Faceit Rank Benchmarks)</strong></p>
  <img src="docs/screenshots/emu-duel.png" alt="CoachSharp Peek Duel view showing a bot peeking from cover, Source 2 movement HUD, and Premier/Faceit rank benchmark card" width="100%" />
  <br /><br />
  <p><strong>2D Spray Practice Trainer (Pointer Lock, 12 Weapons &amp; RPM Cadence Audio)</strong></p>
  <img src="docs/screenshots/emu-mechanics.png" alt="CoachSharp Mechanics view with Pointer Lock 2D spray trainer, Ghost Guide, and weapon breakdown" width="100%" />
  <br /><br />
  <p><strong>Interactive Multi-Level Maps (Nuke / Vertigo Upper &amp; Lower Split + Analysis Dock)</strong></p>
  <img src="docs/screenshots/emu-maps.png" alt="CoachSharp Maps view showing Nuke Lower 1024x1024 radar, elevation pills, and Map Analysis sidebar" width="100%" />
  <br /><br />
  <p><strong>Tactics Overview</strong></p>
  <img src="docs/screenshots/app-tactics.png" alt="CoachSharp Tactics overview with discipline, trades, clutches and halves" width="100%" />
</details>

---

## Getting started
1. Download `CoachSharp.exe` and `SHA256SUMS.txt` from the **Releases** page, or build from source below. Unsigned builds trigger Windows SmartScreen once (click **More info -> Run anyway**, or verify the SHA-256 hash first).
2. Open `CoachSharp.exe`. It reads your CS2 userdata config (`sensitivity`, `m_yaw`, `m_pitch`, crosshair), active monitor resolution and DPI scaling, and any existing ClipSharp demo archive automatically.
3. Click **Scan Archive** to parse demos from ClipSharp's archive or CS2's `replays/` folder into local SQLite. You do not need scanned matches to use the **Mechanics** drills.
4. Hide the window to the system tray with the 4th titlebar button (`K32EmptyWorkingSet` low-RAM idle) and toggle the in-game overlay anytime with `Ctrl+Alt+O`.

---

## What is inside
**Home** puts your six core pillars (`Aim`, `Movement`, `Spray`, `Utility`, `Opening`, `Teamplay`), recent Form & Trends sparklines, a **Latest Session Rollup** strip (games within 2 hours), your latest 5 matches (expandable to full history), and match-backed Focus Drills on one screen. Clicking any match opens a Leetify-style **Match Summary Drawer** with one of 17 result-aware role badges (`The Carry`, `Tragic Carry`, `The Closer`, `Entry Fragger`, `Sharpshooter`, `Headhunter`, `Utility Master`, `The Anchor`, `The Trader`, `Support`, `Eco Demon`, `Glass Cannon`, `Second-Half Spike`, `Late Fade`, `Full Belt`, `Passenger`, `Off Game`, or `Flex`), dry CS taglines, rolling-average deltas, selectable Premier/Faceit **Tier Benchmark Arrows**, an **H1 vs H2 split**, and a **Pre-Round Utility Belt** breakdown.

**Mechanics** packs three offline drills built on Source 2 numbers. The 2D Spray Practice Trainer uses raw Pointer Lock (`unadjustedMovement: true`) synced to your exact CS2 sensitivity and crosshair, visual recoil, a Ghost Guide, 12 weapon patterns (3 measured on CS2 `1.41.9.0`, 9 community-sourced with a clear label), distance-scaled targets, and a 3-layer **procedural Web Audio gunshot synth** (`WaveShaperNode` soft clipping tuned across 14 weapons with zero ripped Valve files). **Counter-Strafe** simulates Source 2 ground friction (`SV_FRICTION=5.2`, `SV_STOPSPEED=80`, `SV_ACCELERATE=5.5`, `<= 34%` accuracy zone) and tracks release-to-tap ms plus streaks. **Peek Duel** pits you against moving targets (`wide`, `jiggle`, `crouch`, `ferrari` peeks) from cover-occluded spawns, using 100 HP + armor/helmet damage and comparing your reaction and TTK against 8 Premier Elo (`5,000`-`28,000+`) and Faceit (`Lvl 1-2` to `Lvl 10 2600+`) tiers.

**Maps** pairs a faded CS2 map art rail with zoomable `1024x1024` depot radars (`1x-5x`), including `de_nuke_lower.webp` and `de_vertigo_lower.webp` with an `All | Upper | Lower` Z-layer switch. Toggle `Kill`, `Death`, `Flash`, `Smoke`, and interactive **SVG Smoke Lineups** arcs (`Mirage`, `Dust2`, `Inferno`, `Anubis`, `Nuke`) straight from the legend, click any dot to inspect the killer sightline and tactical note, or hit **Watch Death (6s)** to queue a 5-second no-blur review clip in ClipSharp. **Tactics -> Utility** also adds a per-map **Pre-Round Utility Belt Audit** ranking where you die with the most unspent nades.

**Live** runs the VAC-safe external GSI overlay. CoachSharp detects your active CS2 monitor, client aspect ratio (`4:3`, `16:10`, `16:9`, `21:9`), and Windows DPI (`100%`-`200%`) so cards land in HUD safe zones clear of the buy menu, radar, killfeed, and ammo. During freezetime, buy-phase coaching stays up and updates live as you buy, refund, or drop gear (showing target spend, save floor, and checklist) alongside map/side losing-sightline tips that vanish the instant `round.phase` turns `live`. After death, it shows MR12 loss bonus and next-buy forecasts. On Linux, the cross-platform Avalonia build keeps the full in-app GSI round feed on `127.0.0.1:30078` while the Win32 GDI overlay remains Windows-only.

---

## Tabs at a glance

| Tab | What it covers | Needs CS2 running? |
| --- | --- | --- |
| **Home** | KPI & 6-pillar strip, Form & Trends, 5 recent matches (expandable), Focus Drills, Post-Match Card | No |
| **Mechanics** | Match Analysis, 2D Spray Trainer, Counter-Strafe, Peek Duel, Weapon Breakdown, Hit Regions & Benchmarks | No |
| **Tactics** | 2&times;2 overview: Discipline, Trades & Clutch, Sides & Econ, Utility Efficiency | No |
| **Maps** | `1024x1024` interactive radars (`Nuke`/`Vertigo` Upper/Lower), sightline inspector, `Watch Death` clip handoff, Map Analysis | No |
| **Live** | GSI round feed, DPI safe-zone overlay (Buy Phase, Post-Death, Round-End, Freezetime Tips), `Ctrl+Alt+O` hotkey, standalone demo watcher | Optional (GSI) |

---

## Running alone or with ClipSharp
CoachSharp works standalone, and shares nicely when ClipSharp is installed. It reads `%LOCALAPPDATA%\ClipSharp\matches.db` (or legacy `%LOCALAPPDATA%\CS2Clipper\matches.db`) in `WAL` mode with `PRAGMA busy_timeout=5000`, keeps its own settings, `suite_coach.json`, and demo backups under `%LOCALAPPDATA%\CoachSharp\` (falling back to `%LOCALAPPDATA%\CS2Coach\` if present), and pauses its background demo watcher automatically whenever ClipSharp is running so the two never fight over files.

---

## Safety, privacy, and VAC
Nothing leaves your PC. There are no analytics, no telemetry, and no cloud uploads.

The in-game overlay is a standalone click-through Win32 `WS_POPUP` window (`WS_EX_TOPMOST | WS_EX_TOOLWINDOW | WS_EX_TRANSPARENT | WS_EX_NOACTIVATE | WS_EX_LAYERED`) painted with GDI. It never injects DLLs, hooks DirectX or Vulkan, opens `cs2.exe` memory, or sends input events. All live match state comes from Valve's official local Game State Integration HTTP feed on `127.0.0.1:30078` with constant-time token checks, and `cs2_user_convars_0_slot0.vcfg` is opened read-only solely to mirror your sensitivity and crosshair in the offline trainer. Run CS2 in Fullscreen Windowed (default) or Windowed mode so Windows DWM can draw the overlay above it. Note that third-party kernel anti-cheats like FACEIT AC may hide unwhitelisted topmost windows even when benign.

---

## Building from source
Requires Windows 10/11 (x64), .NET 10 SDK, Node.js (for JS tests), and Visual Studio Build Tools (C++ Desktop workload) for Native AOT:

```powershell
# Run all 562 C# unit tests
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

## Companion app
When CoachSharp flags a `3K`/`4K`/`ACE` match or a death you want to watch back, hand it straight to [**ClipSharp**](https://github.com/irinikoni/ClipSharp) to render motion-blurred POV clips, 5-second no-blur death clips, and Discord-ready exports from the same demo archive.

---

## License and notices
- Licensed under the [MIT License](LICENSE).
- See [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) for NuGet, font, recoil-table, radar (`de_nuke_lower`, `de_vertigo_lower`), and Valve CS2 Panorama icon attributions.
