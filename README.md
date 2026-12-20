# CoachSharp

**Standalone offline Counter-Strike 2 coaching companion, 2D spray trainer, and VAC-safe GSI round-end overlay.**

Part of the **CS# Suite** alongside **ClipSharp** (forked from `paigedjj/cs2-clipper`).

- **Single executable:** `CoachSharp.exe` (`~19.85 MB`, Native AOT Win64 — no Python, Node, or .NET runtime needed)
- **Offline-first:** Embedded Edge WebView2 UI, bundled fonts, 53 CS2 Panorama weapon icons, official CS2 map screenshots, and `1024×1024` depot radar overviews
- **VAC-safe live overlay:** Uses CS2 Game State Integration (`127.0.0.1:30078`) only — no process injection or memory reading

## Features
- **Home:** Flat KPI & 6-pillar strip, horizontal **Form & Trends** charts, quick-jump hub, **5 Recent Match** cards (expandable to full-metrics table), and **Focus Drills**.
- **Mechanics:** Unified single tab with **Spray** (Match Analysis + **2D Spray Practice Trainer**), **Weapon Breakdown**, and **Hit Regions & Rank Benchmarks**.
  - 12 weapon patterns: 3 measured CS2 1.41.9.0 (`AK-47`, `M4A4`, `M4A1-S`) and 9 community-sourced patterns (labeled in-app with disclaimer).
  - Auto-syncs `sensitivity`, `m_yaw`, `m_pitch`, and `cl_crosshair*` from `cs2_user_convars_0_slot0.vcfg`.
  - Raw Pointer Lock (`unadjustedMovement: true`), camera-centered first-person visual recoil, raw-aim Ghost Guide, custom starting aim point, head + torso hitboxes, distance-scaled targets, and losing-sightline drills using your held weapon (`hw`).
- **Tactics:** **All Tactics** 2×2 overview covering Discipline, Trades & Clutch, Sides & Econ, and Utility.
- **Maps:** Faded official CS2 map art rail, dynamically sized `1024×1024` interactive zoom/pan (`1x–5x`) radar with clickable layer toggles, in-place dot selection with killer sightlines & per-death diagnosis, and a unified **Event Inspector + Map Analysis** side dock.
- **Live:** Real-time GSI round feed, click-through end-of-round overlay, **Live Guard** banner (loss streaks, unused utility, reload deaths), and standalone demo watcher (automatically dormant when ClipSharp is detected).
- **Single-Match Review:** Click any match to review multi-kill highlights (`3K`/`4K`/`ACE`) and open that demo directly in **ClipSharp** (or view on GitHub).

## Quick Start
1. Download `CoachSharp.exe` and `SHA256SUMS.txt` from **Releases**.
2. Unsigned builds trigger Windows SmartScreen once: click **More info → Run anyway** (or verify checksum below).
3. Run `CoachSharp.exe`. Click **Scan Archive** to parse demos from ClipSharp's shared archive or CS2's `replays/` folder.

### Verify Checksum
```powershell
Get-FileHash .\CoachSharp.exe -Algorithm SHA256
# Compare against dist\CoachSharp\SHA256SUMS.txt
```

## Build from Source
Requires .NET 10 SDK (Windows x64) with Native AOT build tools (MSVC C++ workload):
```powershell
dotnet publish src\CoachSharp.App\CoachSharp.App.csproj -c Release -r win-x64 -p:PublishAot=true -o dist\CoachSharp
.\dist\CoachSharp\CoachSharp.exe --selftest
```

## Data & Coexistence
- Shares `%LOCALAPPDATA%\ClipSharp\matches.db` (or legacy `%LOCALAPPDATA%\CS2Clipper\matches.db`) when ClipSharp is installed.
- Standalone settings & demo backup live in `%LOCALAPPDATA%\CoachSharp\` (falling back to legacy `%LOCALAPPDATA%\CS2Coach\` if present).
- See [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) for bundled assets and libraries.

## License
MIT — see [LICENSE](LICENSE).
