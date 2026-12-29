import http from "node:http";
import fs from "node:fs";
import path from "node:path";
import os from "node:os";
import { spawn } from "node:child_process";
import { fileURLToPath } from "node:url";

const __filename = fileURLToPath(import.meta.url);
const __dirname = path.dirname(__filename);
const WWWROOT = path.resolve(__dirname, "../../src/CoachSharp.App/wwwroot");
const EDGE_PATH = "C:\\Program Files (x86)\\Microsoft\\Edge\\Application\\msedge.exe";

const VIEWPORTS = [
  [1280, 720, "1280x720 (baseline)"],
  [1920, 1080, "1920x1080 (FHD 100%)"],
  [1536, 864, "1536x864 (1080p 125%)"],
  [1280, 720, "1280x720 (1080p 150%)"],
  [1097, 617, "1097x617 (1080p 175%)"],
  [960, 540, "960x540 (1080p 200%)"],
  [853, 480, "853x480 (720p 150%)"],
  [1280, 960, "1280x960 (4:3 100%)"],
  [853, 640, "853x640 (4:3 150%)"],
  [640, 480, "640x480 (4:3 200%)"],
];

const MIME = {
  ".html": "text/html; charset=utf-8",
  ".css": "text/css; charset=utf-8",
  ".js": "application/javascript; charset=utf-8",
  ".mjs": "application/javascript; charset=utf-8",
  ".svg": "image/svg+xml",
  ".webp": "image/webp",
  ".woff2": "font/woff2",
  ".ico": "image/x-icon",
  ".json": "application/json; charset=utf-8",
  ".png": "image/png",
};

function startStaticServer() {
  return new Promise((resolve, reject) => {
    const server = http.createServer((req, res) => {
      const urlPath = (req.url || "/").split("?")[0];
      const rel = urlPath === "/" ? "index.html" : urlPath.replace(/^\/+/, "");
      const fullPath = path.resolve(WWWROOT, rel);
      if (!fullPath.startsWith(WWWROOT)) {
        res.writeHead(403);
        res.end("Forbidden");
        return;
      }
      fs.readFile(fullPath, (err, data) => {
        if (err) {
          res.writeHead(404);
          res.end("Not Found");
          return;
        }
        const ext = path.extname(fullPath).toLowerCase();
        res.writeHead(200, { "Content-Type": MIME[ext] || "application/octet-stream" });
        res.end(data);
      });
    });
    server.on("error", reject);
    server.listen(0, "127.0.0.1", () => {
      const addr = server.address();
      resolve({ server, port: addr.port });
    });
  });
}

function buildMockInitScript() {
  const sampleSpray = [
    { bullet: 1, samples: 12, hits: 10, hit_pct: 83.3, avg_pull_down_deg: 0.1, avg_horiz_deg: 0.0 },
    { bullet: 2, samples: 12, hits: 9, hit_pct: 75.0, avg_pull_down_deg: 1.1, avg_horiz_deg: 0.1 },
    { bullet: 3, samples: 12, hits: 8, hit_pct: 66.7, avg_pull_down_deg: 2.5, avg_horiz_deg: -0.1 },
    { bullet: 4, samples: 12, hits: 6, hit_pct: 50.0, avg_pull_down_deg: 4.2, avg_horiz_deg: 0.2 },
    { bullet: 5, samples: 12, hits: 5, hit_pct: 41.7, avg_pull_down_deg: 5.9, avg_horiz_deg: 0.6 },
  ];
  const trends = [
    {
      match_id: "match_001", map: "de_mirage", played_at_utc: 1766000000, won: true,
      kills: 24, deaths: 15, assists: 5, rating: 1.28, adr: 92.4, kast_pct: 76, hs_pct: 54,
      counter_strafe_pct: 84, accuracy_pct: 24.5, spray_acc_pct: 26.2, ttd_ms: 410, crosshair_err_deg: 5.2,
      opening_wins: 4, opening_losses: 2, util_dmg: 86,
    },
    {
      match_id: "match_002", map: "de_dust2", played_at_utc: 1766086400, won: false,
      kills: 17, deaths: 18, assists: 4, rating: 0.96, adr: 74.1, kast_pct: 67, hs_pct: 47,
      counter_strafe_pct: 79, accuracy_pct: 21.0, spray_acc_pct: 22.8, ttd_ms: 465, crosshair_err_deg: 6.4,
      opening_wins: 2, opening_losses: 3, util_dmg: 54,
    },
  ];
  const mockReport = {
    match_count: 2,
    rounds_played: 44,
    local_score: 1.12,
    adr: 83.2,
    kd: 1.24,
    kast_pct: 71.5,
    hs_pct: 50.5,
    rifle_hs_pct: 52.0,
    counter_strafe_pct: 81.5,
    burst_acc_pct: 29.0,
    spray_acc_pct: 24.5,
    avg_ttd_ms: 438,
    avg_crosshair_err_deg: 5.8,
    avg_crosshair_pitch_deg: -0.4,
    hit_head_pct: 24,
    hit_chest_pct: 42,
    hit_stomach_pct: 21,
    hit_limb_pct: 13,
    clutch_wr: 33,
    util_dmg_per_match: 70,
    unused_util_per_death: 0.85,
    eco_adjusted_rating: 1.15,
    cards: [
      { id: "aim", label: "Aim", score: 82, delta: 3, primary: "52% rifle HS", detail: "5.8° pre-aim" },
      { id: "movement", label: "Movement", score: 84, delta: 2, primary: "82% stopped", detail: "Low crouch commit" },
      { id: "spray", label: "Spray", score: 74, delta: -1, primary: "24.5% B4+", detail: "1.1° pull lag" },
      { id: "utility", label: "Utility", score: 66, delta: 0, primary: "70 dmg/match", detail: "0.85 unused/death" },
      { id: "opening", label: "Opening", score: 71, delta: 4, primary: "55% opening", detail: "6W / 5L" },
      { id: "teamplay", label: "Teamplay", score: 78, delta: 1, primary: "72% KAST", detail: "4 trade kills" },
    ],
    trends,
    weak_spots: [
      {
        title: "Early spray pull-down", severity: "warn", metric: "24.5% B4+", target: "≥ 28%",
        advice: "Start vertical pull on bullets 2-4.",
        drills: [{ name: "Recoil Master (AK)", focus: "Bullets 2-10", url: "https://example.com", console_cmd: "map workshop" }],
      },
      {
        title: "Unused utility on death", severity: "critical", metric: "0.85/death", target: "≤ 0.60",
        advice: "Throw early delay smokes before dry-peeking.",
        drills: [{ name: "Yprac Mirage", focus: "Utility", url: "https://example.com", console_cmd: "map workshop" }],
      },
    ],
    ranges: [
      { band: "<10m Close", kd: 1.4, kills: 14, deaths: 10, damage: 1320 },
      { band: "10-22m Mid", kd: 1.2, kills: 18, deaths: 15, damage: 1750 },
      { band: ">22m Long", kd: 1.1, kills: 9, deaths: 8, damage: 980 },
    ],
    weapons: [
      { weapon: "ak47", kills: 19, shots: 142, accuracy_pct: 25.4, hs_pct: 58, spray_acc_pct: 26.2, counter_strafe_pct: 83, spray_pattern: sampleSpray },
      { weapon: "m4a1_silencer", kills: 12, shots: 98, accuracy_pct: 28.6, hs_pct: 50, spray_acc_pct: 27.1, counter_strafe_pct: 85, spray_pattern: sampleSpray },
      { weapon: "deagle", kills: 5, shots: 31, accuracy_pct: 32.3, hs_pct: 80, spray_acc_pct: 0, counter_strafe_pct: 88, spray_pattern: [] },
    ],
    maps: [
      { map: "de_mirage", map_display: "Mirage", matches: 1, win_pct: 100, rating: 1.28, adr: 92.4, opening_wr: 67, workshop_url: "https://example.com" },
      { map: "de_dust2", map_display: "Dust2", matches: 1, win_pct: 0, rating: 0.96, adr: 74.1, opening_wr: 40, workshop_url: "https://example.com" },
    ],
    heatmap_points: [
      { map: "de_mirage", mid: "match_001", r: 3, k: "k", s: 2, x: 250, y: -1550, ox: -350, oy: -1950, w: "ak47", hs: true, dm: 16, tk: 12400 },
      { map: "de_mirage", mid: "match_001", r: 5, k: "d", s: 3, x: -350, y: -1950, ox: 250, oy: -1550, w: "ak47", hw: "m4a1_silencer", dm: 18, rs: "Dry peeked A Ramp", tip: "Play behind Tetris or use flash.", tk: 24500 },
      { map: "de_mirage", mid: "match_001", r: 6, k: "f", s: 2, x: 120, y: -1620 },
      { map: "de_mirage", mid: "match_001", r: 6, k: "s", s: 2, x: -650, y: -1350 },
      { map: "de_dust2", mid: "match_002", r: 2, k: "k", s: 2, x: 1250, y: 2100, ox: 1500, oy: 1250, w: "ak47", dm: 19, tk: 9200 },
    ],
    side_ct: { side: "CT", rounds: 22, win_pct: 55, kills: 21, deaths: 16, kd: 1.31, adr: 85.0, kast_pct: 73, opening_wr: 58 },
    side_t: { side: "T", rounds: 22, win_pct: 50, kills: 20, deaths: 17, kd: 1.18, adr: 81.4, kast_pct: 70, opening_wr: 52 },
    econ: [
      { band: "Pistol", kills: 6, deaths: 3, kd: 2.0, damage: 520 },
      { band: "Gun vs Gun", kills: 24, deaths: 21, kd: 1.14, damage: 2410 },
      { band: "Anti-Eco", kills: 8, deaths: 3, kd: 2.67, damage: 780 },
    ],
    trade_detail: { trade_kills: 5, avg_trade_ms: 1450, deaths_traded: 8, total_deaths: 29, death_traded_pct: 28 },
    positioning: { avg_mate_dist_m: 10.4, crossfire_deaths: 6, crossfire_pct: 18 },
    clutch_tiers: [
      { tier: "1v1", attempts: 3, wins: 2, saves: 0, win_pct: 67 },
      { tier: "1v2", attempts: 3, wins: 0, saves: 1, win_pct: 0 },
    ],
    discipline: {
      score: 76, greedy_repeeks: 2, greedy_repeeks_per_100k: 4.8, swung_after_kill: 1,
      bad_reload_deaths: 1, bad_reload_pct_of_deaths: 3.0, caught_util_deaths: 1, caught_knife_deaths: 0,
      caught_c4_deaths: 0, caught_pct_of_deaths: 3.0, early_crouch_pct: 32, first_hit_conv_pct: 64,
      b1_hit_lost: 5, man_up_deaths: 6, man_up_pct_of_deaths: 18, post_plant_t_deaths: 3, saves: 1,
      self_flashes: 1, self_blind_deaths: 0, h1_adr: 86.2, h2_adr: 79.8, side_adj_h2_delta: -2.1,
      fatigue: [{ game_num: "Game 1", matches: 2, avg_rating: 1.12, avg_adr: 83.2 }],
    },
    utility: {
      flashes_thrown: 18, enemies_per_flash: 1.1, enemies_flashed: 20, enemy_flash_s: 28.4,
      flash_assists: 3, team_flashes: 2, team_flash_s: 1.8, smokes_thrown: 14, hes_thrown: 9,
      he_damage: 88, molotovs_thrown: 8, fire_damage: 52, unused_util_count: 14, unused_util_value: 3400,
    },
  };

  return `(() => {
    window.__MOCK_ZERO_MATCH = true;
    const listeners = new Set();
    const emptyReport = { match_count: 0, rounds_played: 0, weapons: [], maps: [], trends: [], heatmap_points: [], cards: [], weak_spots: [], ranges: [] };
    const populatedReport = ${JSON.stringify(mockReport)};
    const overlayState = {
      overlay_enabled: true,
      overlay_corner: "right-top",
      gsi_enabled: true,
      gsi_running: true,
      gsi_port: 30078,
      gsi_cfg_installed: true,
      gsi_map: "de_mirage",
      gsi_round_phase: "freezetime",
      gsi_error: null,
      clipper_detected: false,
      clipper_reason: "not running",
      auto_import_active: true,
      auto_import_enabled: true,
      auto_import_count: 0,
      backup_count: 0,
      backup_dir: "C:\\\\Users\\\\Demo\\\\AppData\\\\Local\\\\CoachSharp\\\\demos",
      hotkey_status: "active",
      hotkey_text: "Ctrl+Alt+O",
      freezetime_tip_enabled: true,
      display_info: {
        monitor_width: 1920,
        monitor_height: 1080,
        dpi_scale: 1.5,
        dpi_pct: 150,
        cs2_detected: true,
        viewport_width: 1280,
        viewport_height: 960,
        aspect_label: "4:3",
        resolved_zone: "right-mid-clear",
        effective_scale: 1.0,
        shifted_for_safety: true,
        cs2_video_res: "1280x960 (4:3)",
      },
    };

    function dispatchWebview(payload) {
      const evt = new MessageEvent("message", { data: payload });
      for (const fn of listeners) fn(evt);
    }

    window.__emitWebviewEvent = dispatchWebview;

    window.chrome = {
      webview: {
        addEventListener(type, fn) {
          if (type === "message" && typeof fn === "function") listeners.add(fn);
        },
        removeEventListener(type, fn) {
          if (type === "message") listeners.delete(fn);
        },
        postMessage(msg) {
          const { id, method, args } = msg || {};
          const reply = (data) => queueMicrotask(() => dispatchWebview({ type: "res", id, ok: true, data }));
          if (method === "coach.overview") {
            const report = window.__MOCK_ZERO_MATCH ? emptyReport : populatedReport;
            reply({
              steamid64: "76561198000000001",
              map_filter: "__all__",
              limit: 25,
              range_total: report.match_count,
              first_played_at: report.match_count ? 1766000000 : null,
              last_played_at: report.match_count ? 1766086400 : null,
              players: report.match_count ? [{ steamid64: "76561198000000001", name: "Tester", matches: 2, is_local: true }] : [],
              available_maps: report.match_count ? [{ map: "de_mirage", label: "Mirage", matches: 1 }, { map: "de_dust2", label: "Dust2", matches: 1 }] : [],
              clipper_exe_found: false,
              clipper_github_url: "https://github.com/irinikoni/ClipSharp",
              report,
            });
            return;
          }
          if (method === "coach.match") {
            reply({
              match_id: args?.match_id || "match_001",
              map: "de_mirage",
              map_display: "Mirage",
              played_at_utc: 1766000000,
              won: true,
              kills: 24,
              deaths: 15,
              assists: 5,
              rounds_played: 22,
              rounds_won: 13,
              clipper_exe_found: false,
              clipper_github_url: "https://github.com/irinikoni/ClipSharp",
              demo_found: false,
              report: populatedReport,
            });
            return;
          }
          if (method === "coach.overlay.state") { reply(overlayState); return; }
          if (method === "coach.live.history") {
            reply([{
              round: 4, map: "de_mirage", team: "CT", won: false, kills: 1, headshots: 1, damage: 112,
              died: true, severity: "warn", headline: "1 unused flash ($200)",
              issues: ["1 unused flash ($200)"], tip: "Use pop-flash before swinging ramp."
            }]);
            return;
          }
          if (method === "coach.mouse.config") {
            reply({ found: true, sensitivity: 1.25, m_yaw: 0.022, m_pitch: 0.022, source: "mock.vcfg", ch_size: 2.5, ch_gap: -2, ch_thick: 1, ch_r: 56, ch_g: 189, ch_b: 248, ch_dot: false, ch_outline: true });
            return;
          }
          if (method === "coach.setup.state") {
            reply({
              version: "0", steam_found: true, account: "Tester", csgo_dir: "C:/Steam/steamapps/common/Counter-Strike Global Offensive/game/csgo", csgo_auto: true, gsi_ready: true, gsi_error: null,
              cs2_running: false, demo_count: 14, new_count: 14, clipper_running: false, clipper_installed: false, backup_dir: "C:/Users/Demo/AppData/Local/CoachSharp/demos", backup_bytes: 5e9,
              settings: { overlay_enabled: true, overlay_corner: "right-top", overlay_hotkey: "Ctrl+Alt+O", freezetime_tip_enabled: true, gsi_enabled: true, auto_import_enabled: true, backup_demos_enabled: true, csgo_dir_override: "", launch_on_boot: false },
            });
            return;
          }
          reply({ ok: true });
        },
      },
    };
  })();`;
}

class CdpClient {
  constructor(wsUrl) {
    this.ws = new WebSocket(wsUrl);
    this.nextId = 1;
    this.pending = new Map();
    this.exceptions = [];
    this.consoleErrors = [];
  }

  async connect() {
    await new Promise((resolve, reject) => {
      this.ws.addEventListener("open", resolve, { once: true });
      this.ws.addEventListener("error", reject, { once: true });
    });
    this.ws.addEventListener("message", (evt) => {
      const msg = JSON.parse(evt.data);
      if (msg.id && this.pending.has(msg.id)) {
        const { resolve, reject } = this.pending.get(msg.id);
        this.pending.delete(msg.id);
        if (msg.error) reject(new Error(msg.error.message || "CDP error"));
        else resolve(msg.result);
      } else if (msg.method === "Runtime.exceptionThrown") {
        const txt = msg.params?.exceptionDetails?.exception?.description || msg.params?.exceptionDetails?.text || "Runtime exception";
        this.exceptions.push(txt);
      } else if (msg.method === "Log.entryAdded" && msg.params?.entry?.level === "error") {
        this.consoleErrors.push(msg.params.entry.text || "Log error");
      }
    });
  }

  send(method, params = {}) {
    const id = this.nextId++;
    return new Promise((resolve, reject) => {
      this.pending.set(id, { resolve, reject });
      this.ws.send(JSON.stringify({ id, method, params }));
    });
  }

  async eval(expression) {
    const res = await this.send("Runtime.evaluate", {
      expression,
      awaitPromise: true,
      returnByValue: true,
    });
    if (res.exceptionDetails) {
      throw new Error(res.exceptionDetails.exception?.description || res.exceptionDetails.text || "Eval error");
    }
    return res.result?.value;
  }

  close() {
    try { this.ws.close(); } catch {}
  }
}

async function launchEdge(userDataDir) {
  const proc = spawn(EDGE_PATH, [
    "--headless=new",
    "--disable-gpu",
    "--no-first-run",
    "--no-default-browser-check",
    "--remote-debugging-port=0",
    `--user-data-dir=${userDataDir}`,
    "about:blank",
  ], { stdio: ["ignore", "ignore", "pipe"] });

  const wsBrowserUrl = await new Promise((resolve, reject) => {
    let stderr = "";
    const timer = setTimeout(() => reject(new Error("Timed out waiting for Edge DevTools URL: " + stderr)), 15000);
    proc.stderr.on("data", (chunk) => {
      stderr += chunk.toString();
      const m = /DevTools listening on (ws:\/\/[^\s]+)/.exec(stderr);
      if (m) {
        clearTimeout(timer);
        resolve(m[1]);
      }
    });
    proc.on("exit", (code) => {
      clearTimeout(timer);
      reject(new Error(`Edge exited early with code ${code}: ${stderr}`));
    });
  });

  const port = new URL(wsBrowserUrl).port;
  const targets = await (await fetch(`http://127.0.0.1:${port}/json/list`)).json();
  const pageTarget = targets.find((t) => t.type === "page") || targets[0];
  if (!pageTarget?.webSocketDebuggerUrl) throw new Error("No CDP page target found");
  return { proc, wsPageUrl: pageTarget.webSocketDebuggerUrl };
}

function auditLayoutInPage(label) {
  return `(() => {
    const vw = window.innerWidth;
    const vh = window.innerHeight;
    const scrollW = document.documentElement.scrollWidth;
    const issues = [];
    if (scrollW > vw) {
      issues.push("Horizontal overflow: scrollWidth=" + scrollW + " > innerWidth=" + vw);
    }

    const isVisible = (el) => {
      if (!el || el.classList?.contains("hidden")) return false;
      const st = getComputedStyle(el);
      if (st.display === "none" || st.visibility === "hidden" || parseFloat(st.opacity) === 0) return false;
      if (el.offsetParent === null && st.position !== "fixed" && st.position !== "sticky") return false;
      return true;
    };

    const inScrollableH = (el) => {
      let cur = el.parentElement;
      while (cur && cur !== document.body) {
        const st = getComputedStyle(cur);
        if ((st.overflowX === "auto" || st.overflowX === "scroll") && cur.clientWidth > 0) return true;
        cur = cur.parentElement;
      }
      return false;
    };

    const controls = [...document.querySelectorAll("button, select, input, a")];
    const visibleButtons = [];
    for (const el of controls) {
      if (!isVisible(el)) continue;
      const r = el.getBoundingClientRect();
      if (r.width <= 0 || r.height <= 0) {
        issues.push("Zero-size control: " + (el.id || el.className || el.tagName));
        continue;
      }
      if (!inScrollableH(el)) {
        if (r.left < -1 || r.right > vw + 1) {
          issues.push("Control clipped horizontally (" + Math.round(r.left) + ".." + Math.round(r.right) + " vs " + vw + "): " + (el.id || el.textContent?.trim().slice(0, 24) || el.className));
        }
      }
      if (el.closest(".topbar")) {
        if (r.top < -1 || r.bottom > el.closest(".topbar").getBoundingClientRect().bottom + 1) {
          issues.push("Topbar control clipped vertically: " + (el.id || el.textContent?.trim()));
        }
      }
      // Scrolled out of the page (or under its sticky links): not on screen, so it can't overlap anything
      const page = el.closest("#main-scroll");
      if (page && !el.closest(".jump")) {
        const box = page.getBoundingClientRect();
        const links = [...page.querySelectorAll(".jump")].find((n) => n.offsetParent);
        if (r.top < (links ? links.getBoundingClientRect().bottom : box.top) || r.bottom > box.bottom) continue;
      }
      if (el.tagName === "BUTTON" || el.classList.contains("tab") || el.classList.contains("spray-mode-btn")) {
        visibleButtons.push({ el, r, id: el.id || el.textContent?.trim().slice(0, 24) || el.className });
      }
    }

    for (let i = 0; i < visibleButtons.length; i++) {
      for (let j = i + 1; j < visibleButtons.length; j++) {
        const a = visibleButtons[i], b = visibleButtons[j];
        if (a.el.contains(b.el) || b.el.contains(a.el)) continue;
        const ix = Math.max(0, Math.min(a.r.right, b.r.right) - Math.max(a.r.left, b.r.left));
        const iy = Math.max(0, Math.min(a.r.bottom, b.r.bottom) - Math.max(a.r.top, b.r.top));
        if (ix > 2 && iy > 2) {
          issues.push("Overlapping controls: [" + a.id + "] and [" + b.id + "] (" + Math.round(ix) + "x" + Math.round(iy) + "px)");
        }
      }
    }

    return { label: ${JSON.stringify(label)}, vw, vh, scrollW, issues };
  })()`;
}

async function run() {
  const { server, port } = await startStaticServer();
  const tmpDir = fs.mkdtempSync(path.join(os.tmpdir(), "coachsharp-edge-"));
  let edgeProc = null;
  let cdp = null;

  try {
    const launched = await launchEdge(tmpDir);
    edgeProc = launched.proc;
    cdp = new CdpClient(launched.wsPageUrl);
    await cdp.connect();

    await cdp.send("Page.enable");
    await cdp.send("Runtime.enable");
    await cdp.send("Log.enable");
    await cdp.send("Page.addScriptToEvaluateOnNewDocument", { source: buildMockInitScript() });

    await cdp.send("Page.navigate", { url: `http://127.0.0.1:${port}/index.html` });
    await new Promise((r) => setTimeout(r, 400));

    const failures = [];
    const hasPracticeModes = await cdp.eval(`typeof renderPeekDuelMode === "function"`);
    console.log(`Practice modes script loaded: ${hasPracticeModes}`);
    if (!hasPracticeModes) {
      failures.push("Practice modes script failed to load (renderPeekDuelMode missing)");
    }

    const checkState = async (vpLabel, stepLabel) => {
      await new Promise((r) => setTimeout(r, 60));
      const res = await cdp.eval(auditLayoutInPage(`${vpLabel} :: ${stepLabel}`));
      if (res.issues.length > 0) {
        failures.push(`${res.label}\n  - ${res.issues.join("\n  - ")}`);
      }
    };

    for (const [w, h, vpLabel] of VIEWPORTS) {
      await cdp.send("Emulation.setDeviceMetricsOverride", {
        width: w,
        height: h,
        deviceScaleFactor: 1,
        mobile: false,
      });

      // 1. 0-match state: verify Mechanics unlocked & all 4 submodes + Live buy/death card
      await cdp.eval(`(async () => {
        window.__MOCK_ZERO_MATCH = true;
        await refreshCoach();
        switchTab("mechanics");
      })()`);
      const mechVisibleAtZero = await cdp.eval(`!document.getElementById("view-mechanics").classList.contains("hidden") && document.getElementById("view-mechanics").classList.contains("active") && document.getElementById("coach-empty").classList.contains("hidden")`);
      if (!mechVisibleAtZero) {
        failures.push(`${vpLabel} :: 0-match mechanics unlock failed`);
      }

      await cdp.eval(`switchTab("overview")`);
      if (!(await cdp.eval(`document.querySelectorAll("#setup .step").length === 3 && document.getElementById("setup").offsetParent !== null`))) failures.push(`${vpLabel} :: first-run steps missing`);
      await checkState(vpLabel, "0-match/setup");
      await cdp.eval(`switchTab("mechanics")`);

      const submodes = ["analysis", "practice", "strafe", "duel"];
      for (const sm of submodes) {
        await cdp.eval(`(() => { state.coachSprayMode = ${JSON.stringify(sm)}; renderCoachSpray(); })()`);
        await checkState(vpLabel, `0-match/mechanics/${sm}`);
      }

      await cdp.eval(`(() => {
        switchTab("live");
        window.__emitWebviewEvent({
          type: "evt", name: "gsi.buy",
          buy: {
            round: 4, map: "de_mirage", team: "CT", is_pistol_round: false,
            start_wealth: 4750, current_money: 650, equip_value: 4100,
            target_spend: 4750, reserve_floor: 0, loss_streak: 1, next_loss_bonus: 1900,
            buy_call: "FULL BUY", severity: "warn", action_headline: "Buy defuse kit ($400)",
            checklist: ["M4A1-S + Kevlar+Helmet equipped", "Add defuse kit ($400)"],
            historical_tip: "Spend early delay util on A Ramp."
          }
        });
      })()`);
      await checkState(vpLabel, "0-match/live/gsi.buy");

      // 2. Populated-match state: all 7 tabs + 5 Mechanics submodes + Match Drawer
      await cdp.eval(`(async () => {
        window.__MOCK_ZERO_MATCH = false;
        await refreshCoach();
        switchTab("overview");
      })()`);
      await checkState(vpLabel, "populated/overview");

      await cdp.eval(`switchTab("mechanics")`);
      for (const sm of submodes) {
        await cdp.eval(`(() => { state.coachSprayMode = ${JSON.stringify(sm)}; renderCoachSpray(); })()`);
        await checkState(vpLabel, `populated/mechanics/${sm}`);
      }

      await cdp.eval(`switchTab("matches")`);
      await checkState(vpLabel, "populated/matches");
      for (const sub of ["discipline", "trades", "sides", "utility"]) {
        await cdp.eval(`(() => { state.tacticsSubtab = ${JSON.stringify(sub)}; switchTab("tactics"); })()`);
        await checkState(vpLabel, `populated/tactics/${sub}`);
      }
      for (const pane of ["set-matches", "set-overlay", "set-game", "set-about"]) {
        await cdp.eval(`openSettings(${JSON.stringify(pane)})`);
        await checkState(vpLabel, `populated/settings/${pane}`);
      }

      await cdp.eval(`switchTab("maps")`);
      await checkState(vpLabel, "populated/maps");

      await cdp.eval(`(() => {
        switchTab("live");
        window.__emitWebviewEvent({
          type: "evt", name: "gsi.death",
          death: {
            round: 7, map: "de_mirage", team: "CT", kills: 1, damage: 124,
            money: 1850, loss_streak: 2, next_loss_bonus: 2400, projected_next_cash: 4250,
            next_buy_forecast: "Full Buy next", severity: "warn",
            headline: "1 unused smoke ($300)", issues: ["1 unused smoke ($300)"],
            tip: "Drop A Ramp smoke early."
          }
        });
      })()`);
      await checkState(vpLabel, "populated/live/gsi.death");

      await cdp.eval(`(async () => {
        switchTab("overview");
        openMatchReport("match_001");
        await loadMatchReport();
      })()`);
      await checkState(vpLabel, "populated/match report");
    }

    if (cdp.exceptions.length > 0) {
      failures.push(`Runtime exceptions:\n  - ${cdp.exceptions.join("\n  - ")}`);
    }
    if (cdp.consoleErrors.length > 0) {
      failures.push(`Console errors:\n  - ${cdp.consoleErrors.join("\n  - ")}`);
    }

    if (failures.length > 0) {
      console.error(`VIEWPORT AUDIT FAILED (${failures.length} issue(s)):\n\n${failures.join("\n\n")}`);
      process.exitCode = 1;
    } else {
      console.log(`VIEWPORT_AUDIT_OK (${VIEWPORTS.length} viewports, 0-match + populated, all 7 tabs, all 4 mechanics modes, match report)`);
    }
  } finally {
    cdp?.close();
    try { edgeProc?.kill(); } catch {}
    server.close();
    try { fs.rmSync(tmpDir, { recursive: true, force: true }); } catch {}
  }
}

run().catch((err) => {
  console.error(err);
  process.exit(1);
});
