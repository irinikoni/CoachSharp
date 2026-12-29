<div align="center">
  <img src="docs/icon.png" alt="CoachSharp" width="64" height="64" />
  <h1>CoachSharp</h1>
  <p><strong>Standalone offline CS2 coaching companion, 2D spray trainer, and VAC-safe GSI overlay.</strong></p>
  <p>
    <img src="https://img.shields.io/badge/platform-Windows%20x64-1f2937?style=flat-square&labelColor=0b0e14" alt="Platform" />
    <img src="https://img.shields.io/badge/build-Native%20AOT-f59e0b?style=flat-square&labelColor=0b0e14" alt="Build" />
    <img src="https://img.shields.io/badge/exe-21%20MB-10b981?style=flat-square&labelColor=0b0e14" alt="EXE Size" />
    <img src="https://img.shields.io/badge/runtime-none-10b981?style=flat-square&labelColor=0b0e14" alt="Runtime" />
    <img src="https://img.shields.io/badge/overlay-VAC--safe%20GSI-38bdf8?style=flat-square&labelColor=0b0e14" alt="Overlay" />
    <img src="https://img.shields.io/badge/license-MIT-94a3b8?style=flat-square&labelColor=0b0e14" alt="License" />
  </p>
  <p>
    <img src="https://img.shields.io/badge/game-CS2-f59e0b?style=flat-square&labelColor=0b0e14&logo=counterstrike&logoColor=white" alt="game: CS2" />
    <img src="https://img.shields.io/badge/match%20review-every%20bullet-f59e0b?style=flat-square&labelColor=0b0e14" alt="match review: every bullet" />
    <img src="https://img.shields.io/badge/data-SQLite-38bdf8?style=flat-square&labelColor=0b0e14&logo=sqlite&logoColor=white" alt="data: SQLite" />
    <img src="https://img.shields.io/badge/spray%20patterns-12-38bdf8?style=flat-square&labelColor=0b0e14" alt="spray patterns: 12" />
    <img src="https://img.shields.io/badge/game%20memory-never%20read-10b981?style=flat-square&labelColor=0b0e14" alt="game memory: never read" />
    <img src="https://img.shields.io/badge/telemetry-none-10b981?style=flat-square&labelColor=0b0e14" alt="telemetry: none" />
  </p>
</div>

<p align="center">
  Part of the <a href="https://github.com/irinikoni/csharp-suite"><strong>CS# Suite</strong></a> alongside <a href="https://github.com/irinikoni/ClipSharp"><strong>ClipSharp</strong></a>. No Python, Node, or .NET runtime required. One standalone Win64 executable with embedded WebView2, offline fonts, 53 CS2 Panorama icons, and 1024&times;1024 depot radars.
</p>

<p align="center">
  <img src="docs/screenshots/app-home.png" alt="CoachSharp Home with scores, trends, recent matches and drills" width="100%" />
</p>

<details open>
  <summary><strong>More screenshots (sample data)</strong></summary>
  <br />
  <p><strong>In-game overlay, drawn onto a CS2 screenshot with players blurred</strong></p>
  <img src="docs/screenshots/app-overlay.png" alt="Overlay panels beside the CS2 scoreboard in the buy phase and after a death" width="100%" />
  <br /><br />
  <p><strong>Where your shots landed</strong></p>
  <img src="docs/screenshots/app-match-review.png" alt="Match report showing where shots hit, how they missed and where the player was hit" width="100%" />
  <br /><br />
  <p><strong>Peek Duel</strong></p>
  <img src="docs/screenshots/app-duel.png" alt="Peek Duel practice with rank timings" width="100%" />
  <br /><br />
  <p><strong>Tactics</strong></p>
  <img src="docs/screenshots/app-tactics.png" alt="Tactics overview with discipline, trades, clutches and halves" width="100%" />
  <br /><br />
  <p><strong>Maps</strong></p>
  <img src="docs/screenshots/app-maps.png" alt="Radar with kills, deaths, flashes and smokes" width="100%" />
</details>


---

## Quick Start
1. Download **`CoachSharp.exe`** and **`SHA256SUMS.txt`** from the **Releases** page (or build from source below).
   - Unsigned builds trigger Windows SmartScreen once: click **More info -> Run anyway**, or verify the SHA-256 checksum below.
2. Open **`CoachSharp.exe`**. It detects your CS2 userdata config (`sensitivity`, `m_yaw`, `m_pitch`, crosshair) and existing ClipSharp demo archive automatically.
3. The first start shows what was found. Press **Add my matches** to read the replays on this PC.
4. **Home** shows your numbers, six skills and what to work on next. **Matches** lists every match, **Mechanics** is for spray and duel practice, **Tactics** for habits, **Maps** for where you win and die, and **Live** for the match you're in.
5. Click a match to see where your shots landed, find rounds with 3 or more kills, and send the demo to **ClipSharp** to render.

---

## Key Features
- **Home:** six skills (`Aim`, `Movement`, `Spray`, `Utility`, `Opening`, `Teamplay`), trends, your last 5 matches and drills picked from what you actually do.
- **2D spray trainer:** raw mouse input using your CS2 `sensitivity`, `m_yaw`, `m_pitch` and crosshair, with recoil on screen, a guide crosshair, head and body hitboxes and targets at different distances.
- **12 spray patterns:** AK-47, M4A4 and M4A1-S are measured from CS2 `1.41.9.0`. The other nine are community-made, and the app says so.
- **Maps:** zoomable radars (`1x` to `5x`) with kills, deaths, flashes and smokes. Click a dot to see the sightline, or check your strong and weak spots.
- **In-game overlay:** two see-through panels beside the scoreboard in the buy phase, after you die and when the round ends (one panel on 4:3). Clicks pass through it. It only uses CS2 Game State Integration (`127.0.0.1:30078`), and warns you about loss streaks, unused grenades and reload deaths.
- **Works with ClipSharp:** both share `%LOCALAPPDATA%\ClipSharp\matches.db` (or the older `%LOCALAPPDATA%\CS2Clipper\matches.db`). CoachSharp stops watching for demos while ClipSharp is running.

---

## Tabs & Coaching Modules
What each tab is for.

| Tab | What it covers | Extra CS2 run? |
| --- | --- | --- |
| **Home** | Your numbers, six skills, trends, last 5 matches and what to work on next | No |
| **Matches** | Every match in one sortable list | No |
| **Mechanics** | Your sprays, spray, stopping and duel practice, weapons, hit areas and rank comparison | No |
| **Tactics** | Discipline, trades and clutches, sides and economy, utility | No |
| **Maps** | Radars with each kill and death, strong and weak spots, grenades | No |
| **Match report** | Where your shots landed, how the others missed, and where you got hit, per fight and bullet by bullet | Demos |
| **Live** | The match you're in, round by round, and the in-game overlay | Optional (GSI) |
| **Settings** | New matches, replay copies, overlay, CS2 folder, startup | No |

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

## Linux (WebKitGTK, trial)

`src/CoachSharp.Linux` shows the same pages as the Windows app in the system's WebKitGTK 4.1, with no in-game overlay, tray or hotkey. It has not been run on Linux yet.

```bash
sudo apt install libwebkit2gtk-4.1-0
dotnet publish src/CoachSharp.Linux -c Release -r linux-x64   # on Linux (Native AOT)
./CoachSharp --smoke      # loads the page, then exits
```
