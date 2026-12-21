/* Standalone bootstrap, 5-tab navigation, single-match drawer & live GSI feed for CoachSharp.exe */

const $ = (id) => document.getElementById(id);
const state = {
  activeTab: "overview",
  mechSubtab: "spray",
  tacticsSubtab: "all",
  coachData: null,
  coachSubtab: "weapons",
  coachActiveMetric: null,
  coachTrendsExpanded: false,
  homeMatchesExpanded: false,
  overlayState: null,
  coachSprayWeapon: null,
  coachHeatMap: null,
  coachHeatSide: "all",
  coachHeatLevel: "all",
  coachSort: { tab: "", col: "", dir: "desc" },
  matchSort: { col: "", dir: "desc" },
  weaponSort: { col: "kills", dir: "desc" },
  benchTierIdx: (() => {
    try { const v = parseInt(localStorage.getItem("coachBenchTier") || "2", 10); return v >= 0 && v <= 3 ? v : 2; } catch { return 2; }
  })(),
  liveRounds: [],
  liveStatus: null,
  seenMatchIds: null,
  seenMatchPlayer: "",
  seenMaxPlayedAt: 0,
  postMatchBusy: false,
};

function esc(s) {
  return String(s ?? "")
    .replace(/&/g, "&amp;")
    .replace(/</g, "&lt;")
    .replace(/>/g, "&gt;")
    .replace(/"/g, "&quot;")
    .replace(/'/g, "&#39;");
}

function fmtShortMatchDate(ts) {
  if (!ts) return "";
  try {
    return new Date(ts * 1000).toLocaleDateString(undefined, { month: "short", day: "numeric" });
  } catch { return ""; }
}

let _toastTimer = null;
function toast(msg, ms = 3000, kind = "") {
  const el = $("toast");
  if (!el) return;
  el.textContent = msg;
  el.className = `toast${kind ? ` ${kind}` : ""}`;
  if (_toastTimer) clearTimeout(_toastTimer);
  _toastTimer = setTimeout(() => el.classList.add("hidden"), ms);
}

function applyWindowState(maximized) {
  const isMax = Boolean(maximized);
  document.body.classList.toggle("is-maximized", isMax);
  const btn = $("btn-win-max");
  if (btn) {
    btn.querySelector(".icon-max")?.classList.toggle("hidden", isMax);
    btn.querySelector(".icon-restore")?.classList.toggle("hidden", !isMax);
    btn.title = isMax ? "Restore" : "Maximize";
  }
}

const _pendingIpc = new Map();
let _nextIpcId = 1;

window.chrome?.webview?.addEventListener("message", (evt) => {
  const msg = evt.data;
  if (!msg) return;
  if (msg.event_type === "window_state") {
    applyWindowState(msg.maximized);
    return;
  }
  if (msg.type === "evt" && msg.name === "demo.imported") {
    toast(`Auto-imported ${msg.file || "demo"}`, 3500, "ok");
    onLedgerUpdated();
    refreshOverlayState();
    return;
  }
  if (msg.type === "evt" && msg.name === "suite.ledger_updated") {
    onLedgerUpdated();
    return;
  }
  if (msg.type === "evt" && msg.name === "suite.open_match" && msg.match_id) {
    switchTab("overview");
    openMatchDrawer(msg.match_id);
    return;
  }
  if (msg.type === "evt" && msg.name === "scan.progress") {
    const btn = $("btn-scan-archive");
    if (btn && btn.disabled) btn.textContent = `Scanning ${msg.done}/${msg.total}…`;
    return;
  }
  if (msg.type === "evt" && msg.name === "gsi.buy" && msg.buy) {
    state.liveStatus = { kind: "buy", data: msg.buy };
    renderLiveStatusCard();
    return;
  }
  if (msg.type === "evt" && msg.name === "gsi.death" && msg.death) {
    state.liveStatus = { kind: "death", data: msg.death };
    renderLiveStatusCard();
    return;
  }
  if (msg.type === "evt" && msg.name === "gsi.round" && msg.round) {
    if (state.liveStatus && (msg.round.round == null || msg.round.round >= (state.liveStatus.data?.round ?? 0))) {
      state.liveStatus = null;
      renderLiveStatusCard();
    }
    appendLiveRound(msg.round);
    return;
  }
  if (msg.type === "evt" && msg.name === "overlay.state") {
    refreshOverlayState();
    return;
  }
  if (msg.type !== "res") return;
  const entry = _pendingIpc.get(msg.id);
  if (!entry) return;
  _pendingIpc.delete(msg.id);
  if (msg.ok) entry.resolve(msg.data);
  else entry.reject(new Error(msg.error || "IPC error"));
});

function ipc(method, args = {}) {
  return new Promise((resolve, reject) => {
    const id = String(_nextIpcId++);
    _pendingIpc.set(id, { resolve, reject });
    window.chrome.webview.postMessage({ id, method, args });
  });
}

// The host closes this page while in the tray to free memory, then reopens it with ?resume=1.
const RESUME_SELECTS = ["sel-coach-player", "sel-coach-map", "sel-coach-limit"];

function saveViewForResume() {
  const values = Object.fromEntries(RESUME_SELECTS.map((id) => [id, $(id)?.value || ""]));
  try { localStorage.setItem("coachResume", JSON.stringify({ tab: state.activeTab, values })); } catch { /* storage unavailable */ }
}

function restoreViewAfterTray() {
  if (!new URLSearchParams(location.search).has("resume")) return;
  try {
    const saved = JSON.parse(localStorage.getItem("coachResume") || "null");
    if (!saved) return;
    for (const id of RESUME_SELECTS) {
      const sel = $(id);
      const value = saved.values?.[id];
      if (!sel || !value) continue;
      // Players and maps are only listed after the first load, so add the saved one for that request.
      if (![...sel.options].some((o) => o.value === value)) sel.add(new Option("…", value));
      sel.value = value;
    }
    if (document.querySelector(`.tab[data-tab="${CSS.escape(saved.tab || "")}"]`)) switchTab(saved.tab);
  } catch { /* ignore corrupt state */ }
}

function switchTab(tab) {
  if (tab !== "mechanics" && typeof _cleanupSprayTrainer === "function") _cleanupSprayTrainer();
  state.activeTab = tab;
  document.querySelectorAll(".tab[data-tab]").forEach((b) => {
    const on = b.dataset.tab === tab;
    b.classList.toggle("active", on);
    b.setAttribute("aria-selected", on ? "true" : "false");
  });
  document.querySelectorAll("main .view").forEach((v) => v.classList.remove("active"));
  $(`view-${tab}`)?.classList.add("active");

  // Hide the global stats filter bar on Live so the companion uses full height
  const isLive = tab === "live";
  const isMechanics = tab === "mechanics";
  $("global-filter-bar")?.classList.toggle("hidden", isLive);
  if (isLive) {
    $("coach-empty")?.classList.add("hidden");
    $("coach-body")?.classList.add("hidden");
    refreshOverlayState();
    renderLiveStatusCard();
    renderLiveFeed();
  } else {
    const hasMatches = Boolean(state.coachData?.report && state.coachData.report.match_count > 0);
    $("coach-empty")?.classList.toggle("hidden", hasMatches || isMechanics);
    $("coach-body")?.classList.toggle("hidden", !hasMatches);
    if (hasMatches) {
      renderCoachViews(state.coachData.report);
    } else if (isMechanics) {
      renderMechanicsView(null);
    }
  }
}

function renderCoachViews(r) {
  if (!r) return;
  renderHomeSessionStrip(state.coachData?.latest_session);
  renderHomeHub(r);
  renderOverviewMatches(r);
  renderMechanicsView(r);
  renderTacticsView(r);
  renderMapsView(r);
}

function renderRoleBadgeHtml(role, compact = false) {
  if (!role || !role.label) return "";
  const tone = ["gold", "amber", "emerald", "cyan", "red", "slate"].includes(role.tone) ? role.tone : "slate";
  const tip = [role.tagline, role.reason].filter(Boolean).join(" · ");
  return `<span class="role-badge tone-${tone}${compact ? " compact" : ""}" title="${esc(tip)}">${esc(role.label)}</span>`;
}

function formatTierArrow(key, val) {
  if (val == null || !Number.isFinite(val) || typeof COACH_BENCHMARKS === "undefined") return "";
  const b = COACH_BENCHMARKS.find((x) => x.key === key);
  if (!b) return "";
  const idx = Math.max(0, Math.min(3, state.benchTierIdx ?? 2));
  const target = b.tiers[idx];
  const diff = val - target;
  const ok = b.higherBetter ? diff >= 0 : diff <= 0;
  const absTxt = b.unit === "ms" ? `${Math.round(Math.abs(diff))}ms` : b.unit === "°" ? `${Math.abs(diff).toFixed(1)}°` : `${Math.abs(diff).toFixed(key === "score" ? 2 : 0)}${b.unit}`;
  const arrow = ok ? "▲" : "▼";
  const label = typeof BENCH_LABELS !== "undefined" ? BENCH_LABELS[idx] : "Tier";
  return `<span class="tier-arrow ${ok ? "ok" : "err"}" title="vs ${esc(label)} target (${target}${b.unit})">${arrow} ${absTxt}</span>`;
}

function renderHomeSessionStrip(session) {
  const el = $("home-session-strip");
  if (!el) return;
  if (!session || !session.matches) {
    el.classList.add("hidden");
    el.innerHTML = "";
    return;
  }
  const day = session.end_utc ? fmtShortMatchDate(session.end_utc) : "";
  const wlCls = session.wins > session.losses ? "st-ok" : session.wins < session.losses ? "st-err" : "";
  el.classList.remove("hidden");
  el.innerHTML = `
    <div class="session-left">
      <span class="session-k">Latest Session${day ? ` · ${esc(day)}` : ""}</span>
      <span class="session-v mono ${wlCls}">${session.wins}W–${session.losses}L</span>
      <span class="meta-text mono">${session.matches} match${session.matches === 1 ? "" : "es"}</span>
      <span class="session-sep">·</span>
      <span class="meta-text mono"><strong>${Number(session.avg_rating || 0).toFixed(2)}</strong> Score</span>
      <span class="meta-text mono"><strong>${Number(session.avg_adr || 0).toFixed(0)}</strong> ADR</span>
      ${session.top_role ? `<span class="role-badge compact tone-cyan">${esc(session.top_role)}</span>` : ""}
    </div>
    <div class="session-right meta-text">
      ${session.best_map ? `<span>Best: <strong>${esc(session.best_map)}</strong></span>` : ""}
      ${session.top_leak ? `<span>Focus: <strong>${esc(session.top_leak)}</strong></span>` : ""}
    </div>`;
}

function renderHomeHub(r) {
  const hub = $("home-hub-grid");
  if (!hub) return;

  // 1. Maps & radar summary
  const maps = r.maps || [];
  const topMap = maps.slice().sort((a, b) => b.matches - a.matches)[0];
  const mapEvents = (r.heatmap_points || []).length;
  const mapVal = topMap ? `${topMap.map_display} ${topMap.win_pct.toFixed(0)}% WR` : "No maps yet";
  const mapSubHtml = topMap
    ? `<span>${maps.length} map${maps.length === 1 ? "" : "s"}</span><span>${mapEvents} points</span>`
    : `<span>Scan demos to unlock 2D radar</span>`;

  // 2. Spray & weapons summary
  const wpns = (r.weapons || []).slice().sort((a, b) => (b.kills || 0) - (a.kills || 0));
  const topWpn = wpns[0];
  const wIco = topWpn && typeof csWeaponIcon === "function" ? csWeaponIcon(topWpn.weapon) : "";
  const wName = topWpn ? (typeof csWeaponName === "function" ? csWeaponName(topWpn.weapon) : topWpn.weapon) : "No weapons";
  const wVal = topWpn ? `${wIco}<span>${esc(wName)}</span>` : "—";
  const wSubHtml = topWpn
    ? `<span>${topWpn.kills}K</span><span>${topWpn.hs_pct.toFixed(0)}% HS</span><span>${r.spray_acc_pct.toFixed(0)}% spray</span>`
    : `<span>Open Mechanics for spray paths</span>`;

  // 3. Tactics & discipline summary
  const disc = r.discipline || {};
  const discScore = disc.score ?? 0;
  const discCls = discScore >= 75 ? "st-ok" : discScore < 50 ? "st-err" : "";
  const leaks = [];
  if (disc.greedy_repeeks > 0) leaks.push(`${disc.greedy_repeeks} re-peek${disc.greedy_repeeks === 1 ? "" : "s"}`);
  if (disc.bad_reload_deaths > 0) leaks.push(`${disc.bad_reload_deaths} reload`);
  const caught = (disc.caught_util_deaths || 0) + (disc.caught_knife_deaths || 0) + (disc.caught_c4_deaths || 0);
  if (caught > 0) leaks.push(`${caught} caught`);
  const tacSubHtml = leaks.length
    ? leaks.slice(0, 2).map((s) => `<span>${esc(s)}</span>`).join("")
    : `<span>Clean round discipline</span>`;

  // 4. Live overlay summary
  const ov = state.overlayState;
  const gsiLive = Boolean(ov?.gsi_running);
  const ovOn = ov ? Boolean(ov.overlay_enabled) : true;
  const liveVal = ov?.gsi_map
    ? `In match · ${String(ov.gsi_map).replace(/^(de|cs)_/, "")}`
    : (gsiLive ? "Live sync ready" : "Live sync off");
  const liveSubHtml = `<span>Overlay ${ovOn ? "ON" : "OFF"}</span><span>${state.liveRounds.length} round${state.liveRounds.length === 1 ? "" : "s"}</span>`;

  const topMapArt = topMap ? mapArtFileForMap(topMap.map) : null;
  const mapHubBg = topMapArt ? ` style="--hub-bg:url('${esc(topMapArt)}')"` : "";
  hub.innerHTML = `
    <button class="hub-card${topMapArt ? " has-bg-art" : ""}"${mapHubBg} type="button" data-jump-tab="maps">
      <div class="hub-card-top">
        <span class="hub-card-k">Maps &amp; radar</span>
        <span class="hub-card-go" aria-hidden="true">›</span>
      </div>
      <div class="hub-card-v mono">${esc(mapVal)}</div>
      <div class="hub-card-s hub-meta-row">${mapSubHtml}</div>
    </button>
    <button class="hub-card" type="button" data-jump-tab="mechanics" data-jump-sub="spray">
      <div class="hub-card-top">
        <span class="hub-card-k">Spray &amp; weapons</span>
        <span class="hub-card-go" aria-hidden="true">›</span>
      </div>
      <div class="hub-card-v wpn-chip mono">${wVal}</div>
      <div class="hub-card-s hub-meta-row">${wSubHtml}</div>
    </button>
    <button class="hub-card" type="button" data-jump-tab="tactics" data-jump-sub="discipline">
      <div class="hub-card-top">
        <span class="hub-card-k">Tactics &amp; discipline</span>
        <span class="hub-card-go" aria-hidden="true">›</span>
      </div>
      <div class="hub-card-v mono ${discCls}">${discScore}/100</div>
      <div class="hub-card-s hub-meta-row">${tacSubHtml}</div>
    </button>
    <button class="hub-card" type="button" data-jump-tab="live">
      <div class="hub-card-top">
        <span class="hub-card-k">Live overlay</span>
        <span class="hub-card-go" aria-hidden="true">›</span>
      </div>
      <div class="hub-card-v mono ${gsiLive ? "st-ok" : ""}">${esc(liveVal)}</div>
      <div class="hub-card-s hub-meta-row">${liveSubHtml}</div>
    </button>`;
}

function extractMatchHighlights(heatmapPoints, matchId) {
  const byRound = new Map();
  for (const p of (heatmapPoints || [])) {
    if (p.k !== "k" || !p.r) continue;
    if (matchId && p.mid && p.mid !== matchId) continue;
    let bucket = byRound.get(p.r);
    if (!bucket) {
      bucket = { round: p.r, kills: 0, hs: 0, side: p.s === 3 ? "CT" : p.s === 2 ? "T" : "", weapons: [] };
      byRound.set(p.r, bucket);
    }
    bucket.kills++;
    if (p.hs) bucket.hs++;
    if (p.w && !bucket.weapons.includes(p.w)) bucket.weapons.push(p.w);
  }
  return [...byRound.values()]
    .filter((b) => b.kills >= 3)
    .sort((a, b) => (b.kills - a.kills) || (a.round - b.round));
}

function mapArtFileForMap(mapLabel) {
  if (!mapLabel || typeof CS2_RADARS === "undefined") return null;
  const clean = String(mapLabel).trim().toLowerCase().replace(/\s+/g, "");
  const key = CS2_RADARS[clean] ? clean
    : CS2_RADARS[`de_${clean}`] ? `de_${clean}`
    : CS2_RADARS[`cs_${clean}`] ? `cs_${clean}`
    : (clean === "dustii" && CS2_RADARS.de_dust2) ? "de_dust2"
    : null;
  return key ? `maps/${key}.webp` : null;
}

function renderOverviewMatches(r) {
  const cardsEl = $("overview-matches-cards");
  const tblWrap = $("overview-matches-table-wrap");
  const head = $("overview-matches-head");
  const body = $("overview-matches-body");
  const box = $("home-matches-box");
  const hint = $("home-matches-hint");
  const showAllBtn = $("btn-matches-show-all");
  if (!head || !body) return;

  const clipperFound = Boolean(state.coachData?.clipper_exe_found);
  const rolesByMatch = state.coachData?.match_roles || {};
  const hlByMatch = new Map();
  for (const p of (r.heatmap_points || [])) {
    if (p.k !== "k" || !p.mid || !p.r) continue;
    let rm = hlByMatch.get(p.mid);
    if (!rm) { rm = new Map(); hlByMatch.set(p.mid, rm); }
    rm.set(p.r, (rm.get(p.r) || 0) + 1);
  }

  const base = (r.trends || []).slice().reverse();
  const sort = state.matchSort;
  const sorted = typeof sortCoachRows === "function" && sort.col
    ? sortCoachRows(base, sort.col, sort.dir)
    : base;

  const expanded = Boolean(state.homeMatchesExpanded);
  if (box) box.classList.toggle("is-expanded", expanded);
  if (cardsEl) cardsEl.classList.toggle("hidden", expanded);
  if (tblWrap) tblWrap.classList.toggle("hidden", !expanded);

  if (showAllBtn) {
    showAllBtn.classList.remove("hidden");
    showAllBtn.textContent = expanded ? "⤡ Compact 5 cards" : `⤢ Expand all ${sorted.length} + metrics`;
  }
  if (hint) {
    hint.textContent = expanded
      ? `All ${sorted.length} matches · full metrics`
      : `Latest ${Math.min(5, sorted.length)} · click to review`;
  }

  const getHlInfo = (mid) => {
    const rm = hlByMatch.get(mid);
    let bestK = 0, hlCount = 0;
    if (rm) {
      for (const k of rm.values()) {
        if (k >= 3) { hlCount++; if (k > bestK) bestK = k; }
      }
    }
    const hlTag = bestK >= 5 ? "ACE" : bestK === 4 ? "4K" : bestK === 3 ? "3K" : "";
    return { bestK, hlCount, hlTag };
  };

  if (!expanded && cardsEl) {
    const latest5 = sorted.slice(0, 5);
    cardsEl.innerHTML = latest5.map((t) => {
      const { bestK, hlCount, hlTag } = getHlInfo(t.match_id);
      const art = mapArtFileForMap(t.map);
      const bgStyle = art ? ` style="--card-bg:url('${esc(art)}')"` : "";
      const hlBadge = hlCount > 0
        ? `<span class="hl-badge${bestK >= 5 ? " ace" : ""}" title="${hlCount} possible highlight round${hlCount === 1 ? "" : "s"}">${hlTag}${hlCount > 1 ? ` +${hlCount - 1}` : ""}</span>`
        : "";
      const clipBtn = `<button class="btn btn-sm row-clip-btn" type="button" data-open-clipper="${esc(t.match_id)}" title="${clipperFound ? "Open this match demo in ClipSharp" : "ClipSharp not detected — open GitHub page"}">${clipperFound ? "Clip ↗" : "Clipper ↗"}</button>`;
      return `<div class="match-card ${t.won ? "is-win" : "is-loss"}"${bgStyle} data-open-match="${esc(t.match_id)}" role="button" tabindex="0" title="Click to review match &amp; possible highlights">
        <div class="match-card-left">
          <div class="match-card-top">
            <span class="match-card-wl ${t.won ? "win" : "loss"}">${t.won ? "WIN" : "LOSS"}</span>
            <strong class="match-card-map">${esc(t.map)}</strong>
            ${renderRoleBadgeHtml(rolesByMatch[t.match_id], true)}
            <span class="meta-text mono">${esc(fmtShortMatchDate(t.played_at_utc))}</span>
          </div>
          <div class="match-card-stats mono">
            <span><strong>${t.kills}/${t.deaths}/${t.assists}</strong> K/D/A</span>
            <span><strong>${t.rating.toFixed(2)}</strong> Score</span>
            <span><strong>${t.adr.toFixed(0)}</strong> ADR</span>
            <span><strong>${t.kast_pct.toFixed(0)}%</strong> KAST</span>
          </div>
        </div>
        <div class="match-card-right">
          ${hlBadge}
          ${clipBtn}
        </div>
      </div>`;
    }).join("") || `<div class="view-empty-hint">No matches in this filter range.</div>`;
    return;
  }

  // Expanded full-metrics table across all matches
  const cols = [
    ["map", "Map", false], ["won", "W/L", false], ["", "Role", false], ["kills", "K/D/A", true],
    ["rating", "Score", true], ["adr", "ADR", true], ["kast_pct", "KAST", true],
    ["hs_pct", "HS%", true], ["counter_strafe_pct", "Strafe%", true],
    ["ttd_ms", "TTD", true], ["crosshair_err_deg", "Pre-aim", true],
    ["", "Highlights", false],
  ];
  head.innerHTML = `<tr>${cols.map(([k, lbl, num]) => {
    if (!k) return `<th${num ? ` class="num"` : ""}>${esc(lbl)}</th>`;
    const on = sort.col === k;
    const ind = on ? (sort.dir === "asc" ? " ▴" : " ▾") : "";
    return `<th class="sortable${num ? " num" : ""}${on ? " sort-on" : ""}" data-match-sort="${esc(k)}">${esc(lbl)}<span class="sort-ind">${ind}</span></th>`;
  }).join("")}</tr>`;

  body.innerHTML = sorted.map((t) => {
    const { bestK, hlCount, hlTag } = getHlInfo(t.match_id);
    const hlBadge = hlCount > 0
      ? `<span class="hl-badge${bestK >= 5 ? " ace" : ""}" title="${hlCount} possible highlight round${hlCount === 1 ? "" : "s"}">${hlTag}${hlCount > 1 ? ` +${hlCount - 1}` : ""}</span>`
      : `<span class="meta-text">—</span>`;
    const clipBtn = `<button class="btn btn-sm row-clip-btn" type="button" data-open-clipper="${esc(t.match_id)}" title="${clipperFound ? "Open this match demo in ClipSharp" : "ClipSharp not detected — open GitHub page"}">${clipperFound ? "Clip ↗" : "Clipper ↗"}</button>`;
    return `<tr data-open-match="${esc(t.match_id)}" title="Click to review match &amp; possible highlights">
    <td><strong>${esc(t.map)}</strong> <span class="meta-text mono">${esc(fmtShortMatchDate(t.played_at_utc))}</span></td>
    <td class="${t.won ? "coach-won" : "coach-lost"}"><strong>${t.won ? "W" : "L"}</strong></td>
    <td>${renderRoleBadgeHtml(rolesByMatch[t.match_id], true) || `<span class="meta-text">—</span>`}</td>
    <td class="mono num">${t.kills}/${t.deaths}/${t.assists}</td>
    <td class="mono num">${t.rating.toFixed(2)}</td>
    <td class="mono num">${t.adr.toFixed(1)}</td>
    <td class="mono num">${t.kast_pct.toFixed(0)}%</td>
    <td class="mono num cell-bar" ${inlineBarStyle(t.hs_pct, 100, "rgba(56,189,248,0.13)")}>${t.hs_pct.toFixed(0)}%</td>
    <td class="mono num">${t.counter_strafe_pct.toFixed(0)}%</td>
    <td class="mono num">${t.ttd_ms != null ? `${Math.round(t.ttd_ms)}ms` : "—"}</td>
    <td class="mono num">${t.crosshair_err_deg != null ? `${t.crosshair_err_deg.toFixed(1)}°` : "—"}</td>
    <td class="hl-cell">${hlBadge}${clipBtn}</td>
  </tr>`;
  }).join("");
}

function renderMechanicsView(r) {
  const hasMatches = Boolean(r && r.match_count > 0);
  if (typeof renderCoachSpray === "function") {
    renderCoachSpray();
  }

  const head = $("mech-weapons-head");
  const body = $("mech-weapons-body");
  if (head && body) {
    const cols = [
      ["weapon", "Weapon", false], ["kills", "Kills", true], ["shots", "Shots", true],
      ["accuracy_pct", "Acc%", true], ["hs_pct", "HS%", true], ["spray_acc_pct", "Spray%", true],
      ["counter_strafe_pct", "Strafe%", true],
    ];
    const sort = state.weaponSort;
    head.innerHTML = `<tr>${cols.map(([k, lbl, num]) => {
      const on = sort.col === k;
      const ind = on ? (sort.dir === "asc" ? " ▴" : " ▾") : "";
      return `<th class="sortable${num ? " num" : ""}${on ? " sort-on" : ""}" data-wpn-sort="${esc(k)}">${esc(lbl)}<span class="sort-ind">${ind}</span></th>`;
    }).join("")}</tr>`;
    const weapons = hasMatches
      ? (typeof sortCoachRows === "function" && sort.col ? sortCoachRows(r.weapons || [], sort.col, sort.dir) : (r.weapons || []))
      : [];
    if (!weapons.length) {
      body.innerHTML = `<tr><td colspan="7" class="meta-text" style="padding:14px 8px;">No weapon telemetry yet. Scan demos in the filter bar or use the practice modes above.</td></tr>`;
    } else {
      const maxKills = Math.max(1, ...weapons.map((w) => w.kills || 0));
      body.innerHTML = weapons.map((w) => {
        const hasSpray = Array.isArray(w.spray_pattern) && w.spray_pattern.length > 0;
        const wIco = typeof csWeaponIcon === "function" ? csWeaponIcon(w.weapon) : "";
        const wName = typeof csWeaponName === "function" ? csWeaponName(w.weapon) : w.weapon;
        return `<tr${hasSpray ? ` class="spray-wpn-row" data-jump-spray="${esc(w.weapon)}" title="Click to inspect ${esc(wName)} spray pattern"` : ""}>
          <td><span class="wpn-chip mono">${wIco}<strong>${esc(wName)}</strong></span></td>
          <td class="mono num cell-bar" ${inlineBarStyle(w.kills, maxKills, "rgba(245,158,11,0.16)")}>${w.kills}</td>
          <td class="mono num">${w.shots}</td>
          <td class="mono num cell-bar" ${inlineBarStyle(w.accuracy_pct, 100, "rgba(16,185,129,0.13)")}>${w.accuracy_pct.toFixed(1)}%</td>
          <td class="mono num cell-bar" ${inlineBarStyle(w.hs_pct, 100, "rgba(56,189,248,0.13)")}>${w.hs_pct.toFixed(0)}%</td>
          <td class="mono num">${w.spray_acc_pct.toFixed(1)}%</td>
          <td class="mono num">${w.counter_strafe_pct.toFixed(0)}%</td>
        </tr>`;
      }).join("");
      body.querySelectorAll("[data-jump-spray]").forEach((trEl) => {
        trEl.addEventListener("click", () => {
          state.coachSprayWeapon = trEl.dataset.jumpSpray;
          if (typeof renderCoachSpray === "function") renderCoachSpray();
          $("mech-pane-spray")?.scrollIntoView({ behavior: "smooth", block: "start" });
        });
      });
    }
  }

  const breakdowns = $("coach-breakdowns");
  if (breakdowns && !hasMatches) {
    breakdowns.innerHTML = `<div class="view-empty-hint">No hit-region telemetry yet. Scan demos to compare Head, Chest, Stomach, and range K/D stats.</div>`;
  }

  const bw = $("mech-benchmarks-wrap");
  if (bw) {
    if (hasMatches && typeof renderCoachBenchmarks === "function") {
      renderCoachBenchmarks(r, bw);
    } else {
      bw.innerHTML = `
        <div class="ce-head"><span class="section-title">Rank Benchmarks</span></div>
        <div class="view-empty-hint">Scan demos for historical rank benchmarks, or open Peek Duel above for live Premier and Faceit rank simulation.</div>`;
    }
  }
}

function renderTacticsView(r) {
  const sub = state.tacticsSubtab || "all";
  document.querySelectorAll("[data-tactics-subtab]").forEach((b) => b.classList.toggle("active", b.dataset.tacticsSubtab === sub));
  const board = $("tactics-board");
  if (!board || typeof renderCoachExtraTab !== "function") return;

  if (sub === "all") {
    board.innerHTML = `
      <div class="tactics-all-grid">
        <div class="coach-section-panel"><div id="tac-p-discipline" class="coach-extra-wrap"></div></div>
        <div class="coach-section-panel"><div id="tac-p-trades" class="coach-extra-wrap"></div></div>
        <div class="coach-section-panel"><div id="tac-p-sides" class="coach-extra-wrap"></div></div>
        <div class="coach-section-panel"><div id="tac-p-utility" class="coach-extra-wrap"></div></div>
      </div>`;
    renderCoachExtraTab("discipline", r, $("tac-p-discipline"));
    renderCoachExtraTab("trades", r, $("tac-p-trades"));
    renderCoachExtraTab("sides", r, $("tac-p-sides"));
    renderCoachExtraTab("utility", r, $("tac-p-utility"));
    return;
  }

  board.innerHTML = `<div class="coach-section-panel"><div id="tactics-stage" class="coach-extra-wrap"></div></div>`;
  renderCoachExtraTab(sub, r, $("tactics-stage"));
}

function renderMapsView(r) {
  const rail = $("maps-rail");
  const countEl = $("maps-rail-count");
  const stage = $("maps-radar-stage");
  if (!rail || !stage) return;

  const maps = r.maps || [];
  if (countEl) countEl.textContent = `${maps.length}`;
  if (!maps.length) {
    rail.innerHTML = `<div class="view-empty-hint">No maps recorded yet.</div>`;
    stage.innerHTML = `<div class="view-empty-hint">Scan demos to view radar heatmaps.</div>`;
    return;
  }

  const sel = state.coachHeatMap && maps.some((m) => m.map === state.coachHeatMap)
    ? state.coachHeatMap
    : maps[0].map;
  state.coachHeatMap = sel;

  rail.innerHTML = maps.map((m) => {
    const fillCls = m.win_pct >= 55 ? "" : m.win_pct >= 45 ? "mid" : "low";
    const active = m.map === sel ? " active" : "";
    const art = mapArtFileForMap(m.map);
    const bgStyle = art ? ` style="--rail-bg:url('${esc(art)}')"` : "";
    return `<button class="map-rail-item${active}${art ? " has-art" : ""}"${bgStyle} type="button" data-select-map="${esc(m.map)}">
      <div class="map-rail-top">
        <span class="map-rail-name">${esc(m.map_display)}</span>
        <span class="map-rail-wr mono ${m.win_pct >= 55 ? "st-ok" : m.win_pct < 45 ? "st-err" : ""}">${m.win_pct.toFixed(0)}% WR</span>
      </div>
      <div class="map-rail-meta">
        <span>${m.matches} match${m.matches === 1 ? "" : "es"} · ${m.rating.toFixed(2)} Score</span>
        <span>${m.adr.toFixed(0)} ADR · ${m.opening_wr.toFixed(0)}% op</span>
      </div>
      <div class="map-rail-bar"><span class="map-rail-fill ${fillCls}" style="width:${Math.max(4, Math.min(100, m.win_pct)).toFixed(0)}%"></span></div>
    </button>`;
  }).join("");

  rail.querySelectorAll("[data-select-map]").forEach((btn) => {
    btn.addEventListener("click", () => {
      state.coachHeatMap = btn.dataset.selectMap;
      renderMapsView(r);
    });
  });

  if (typeof renderCoachHeatmaps === "function") {
    renderCoachHeatmaps(r, stage);
  }
}

async function openMatchDrawer(matchId) {
  if (!matchId) return;
  const drawer = $("match-drawer");
  const back = $("match-drawer-backdrop");
  const title = $("match-drawer-title");
  const body = $("match-drawer-body");
  if (!drawer || !back || !body) return;

  if (title) title.textContent = "Loading match…";
  body.innerHTML = `<div class="view-empty-hint">Loading match report…</div>`;
  back.classList.remove("hidden");
  drawer.classList.remove("hidden");

  try {
    const steamid64 = $("sel-coach-player")?.value || state.coachData?.steamid64 || "";
    const detail = await ipc("coach.match", { steamid64, match_id: matchId });
    if (!detail || !detail.report) {
      body.innerHTML = `<div class="view-empty-hint">Match details not found in local database.</div>`;
      return;
    }
    const r = detail.report;
    const role = detail.role || null;
    const deltas = Array.isArray(detail.baseline_deltas) ? detail.baseline_deltas : [];
    const deltaMap = new Map(deltas.map((x) => [x.key, x]));
    const hs = detail.half_split || null;
    const belt = detail.utility_belt || null;
    const wlCls = detail.won ? "win" : "loss";
    const wlTxt = detail.won ? "WIN" : "LOSS";
    if (title) {
      title.innerHTML = `<span>${esc(detail.map_display)}</span>
        <span class="drawer-wl ${wlCls}">${wlTxt} ${detail.rounds_won}–${Math.max(0, detail.rounds_played - detail.rounds_won)}</span>
        ${renderRoleBadgeHtml(role, true)}
        <span class="meta-text mono">${esc(fmtShortMatchDate(detail.played_at_utc))}</span>`;
    }

    const fmtBaseDelta = (key) => {
      const dm = deltaMap.get(key);
      if (!dm || dm.delta === 0) return "";
      const sign = dm.delta > 0 ? "+" : "";
      const valTxt = key === "score" ? dm.delta.toFixed(2) : dm.unit === "ms" ? `${Math.round(dm.delta)}ms` : `${dm.delta.toFixed(1)}${dm.unit}`;
      return `<span class="kpi-delta ${dm.better ? "ok" : "err"}" title="vs your rolling average (${dm.baseline}${dm.unit})">${sign}${valTxt}</span>`;
    };

    const kpis = [
      ["score", "Score", r.local_score.toFixed(2), null],
      ["kda", "K / D / A", `${detail.kills}/${detail.deaths}/${detail.assists}`, null],
      ["adr", "ADR", r.adr.toFixed(1), r.adr],
      ["kast", "KAST", `${r.kast_pct.toFixed(0)}%`, r.kast_pct],
      ["hs", "HS%", `${r.hs_pct.toFixed(0)}%`, r.rifle_hs_pct ?? r.hs_pct],
      ["strafe", "Strafe%", `${r.counter_strafe_pct.toFixed(0)}%`, r.counter_strafe_pct],
      ["ttd", "TTD", r.avg_ttd_ms != null ? `${Math.round(r.avg_ttd_ms)}ms` : "—", r.avg_ttd_ms],
      ["preaim", "Pre-aim", r.avg_crosshair_err_deg != null ? `${r.avg_crosshair_err_deg.toFixed(1)}°` : "—", r.avg_crosshair_err_deg],
    ];

    const topWinCard = (r.cards || []).slice().sort((a, b) => (b.score || 0) - (a.score || 0))[0];
    const topLeakSpot = (r.weak_spots || [])[0];
    const tierOptions = (typeof BENCH_LABELS !== "undefined" ? BENCH_LABELS : ["Silver / Nova", "MG / DMG", "LE / FACEIT 6", "FACEIT 10+"])
      .map((lbl, idx) => `<option value="${idx}"${idx === (state.benchTierIdx ?? 2) ? " selected" : ""}>${esc(lbl)}</option>`).join("");

    const roleHeroHtml = role ? `
      <div class="drawer-role-hero tone-${esc(role.tone || "slate")}">
        <div class="drawer-role-top">
          ${renderRoleBadgeHtml(role, false)}
          <span class="drawer-role-tagline">${esc(role.tagline || "")}</span>
        </div>
        <div class="drawer-role-reason mono">${esc(role.reason || "")}</div>
        <div class="drawer-role-split">
          <div class="drawer-role-mini ok"><span class="drawer-mini-k">Top Strength</span><span>${esc(topWinCard ? `${topWinCard.label} ${topWinCard.score}/100` : `${r.adr.toFixed(0)} ADR`)}</span></div>
          <div class="drawer-role-mini err"><span class="drawer-mini-k">Top Leak</span><span>${esc(topLeakSpot ? `${topLeakSpot.title} (${topLeakSpot.metric})` : "Clean match")}</span></div>
        </div>
      </div>` : "";

    const halfHtml = hs && (hs.h1_rounds > 0 || hs.h2_rounds > 0) ? `
      <div class="drawer-section">
        <div class="drawer-sec-title">Half Split (H1 vs H2) <span class="half-tag mono">${esc(hs.tag || "")}</span></div>
        <div class="half-split-grid">
          <div class="half-box">
            <span class="drawer-kpi-lbl">Half 1${hs.h1_side ? ` · ${esc(hs.h1_side)}` : ""} (${hs.h1_rounds}R)</span>
            <span class="drawer-kpi-val mono">${Number(hs.h1_adr || 0).toFixed(1)} ADR</span>
            <span class="meta-text mono">${Number(hs.h1_kd || 0).toFixed(2)} K/D</span>
          </div>
          <div class="half-delta mono ${hs.delta_adr >= 0 ? "st-ok" : "st-err"}">${hs.delta_adr >= 0 ? "+" : ""}${Number(hs.delta_adr || 0).toFixed(1)}<br><span>ADR</span></div>
          <div class="half-box">
            <span class="drawer-kpi-lbl">Half 2${hs.h2_side ? ` · ${esc(hs.h2_side)}` : ""} (${hs.h2_rounds}R)</span>
            <span class="drawer-kpi-val mono">${Number(hs.h2_adr || 0).toFixed(1)} ADR</span>
            <span class="meta-text mono">${Number(hs.h2_kd || 0).toFixed(2)} K/D</span>
          </div>
        </div>
      </div>` : "";

    const beltHtml = belt && belt.total_deaths > 0 ? `
      <div class="drawer-section">
        <div class="drawer-sec-title">Pre-Round Utility Belt</div>
        <div class="ce-kv-grid">
          <div class="ce-kv"><span class="ce-k">Unused / Death</span><span class="ce-v mono">${Number(belt.unused_per_death || 0).toFixed(2)}</span><span class="meta-text">${belt.total_unused} nades total</span></div>
          <div class="ce-kv"><span class="ce-k">Value Lost</span><span class="ce-v mono">$${Number(belt.total_value || 0).toLocaleString()}</span><span class="meta-text">$${Math.round(belt.value_per_death || 0)}/death · ${belt.early_unused || 0} early</span></div>
        </div>
      </div>` : "";

    const pillars = (r.cards || []).map((c) => {
      const sev = c.score >= 80 ? "sev-ok" : c.score < 40 ? "sev-err" : "";
      return `<div class="drawer-pillar ${sev}">
        <div class="drawer-pillar-top"><span>${esc(c.label)}</span><span class="drawer-pillar-score">${c.score}</span></div>
        <div class="drawer-pillar-sub">${esc(c.primary)} · ${esc(c.detail)}</div>
      </div>`;
    }).join("");

    const d = r.discipline || {};
    const spots = (r.weak_spots || []).slice(0, 4).map((w) => `
      <div class="coach-spot ${esc(w.severity)}" style="padding:8px 0;">
        <div class="coach-spot-main">
          <div class="coach-spot-top">
            <span class="coach-spot-dot"></span>
            <span class="coach-spot-title">${esc(w.title)}</span>
            <span class="coach-spot-metric">${esc(w.metric)} · ${esc(w.target)}</span>
          </div>
          <div class="coach-spot-advice">${esc(w.advice)}</div>
        </div>
      </div>`).join("");

    const highlights = extractMatchHighlights(r.heatmap_points || [], detail.match_id);
    const clipperFound = Boolean(detail.clipper_exe_found);
    const ghUrl = detail.clipper_github_url || "https://github.com/irinikoni/ClipSharp";
    const hlRowsHtml = highlights.length
      ? `<div class="drawer-hl-list">${highlights.map((h) => {
          const tag = h.kills >= 5 ? "ACE" : `${h.kills}K`;
          const wpns = h.weapons.slice(0, 3).map((w) => {
            const ico = typeof csWeaponIcon === "function" ? csWeaponIcon(w) : "";
            const nm = typeof csWeaponName === "function" ? csWeaponName(w) : w;
            return `<span class="wpn-chip mono">${ico}<span>${esc(nm)}</span></span>`;
          }).join("");
          return `<div class="drawer-hl-row">
            <span class="hl-badge${h.kills >= 5 ? " ace" : ""}">${tag}</span>
            <span class="mono">R${h.round}</span>
            <span class="meta-text">${esc(h.side)}</span>
            <span class="drawer-hl-wpns">${wpns}</span>
            <span class="meta-text mono">${h.hs}/${h.kills} HS</span>
          </div>`;
        }).join("")}</div>`
      : `<div class="meta-text">No 3K+ multi-kill rounds flagged in this demo.</div>`;

    const clipPrompt = highlights.length
      ? `${highlights.length} possible highlight${highlights.length === 1 ? "" : "s"} in this match. Want to clip ${highlights.length === 1 ? "it" : "them"}?`
      : "Want to inspect or clip rounds from this demo?";
    const clipActions = clipperFound
      ? `<button class="btn btn-primary btn-sm" type="button" data-open-clipper="${esc(detail.match_id)}">Open in ClipSharp ↗</button>
         <button class="btn btn-sm" type="button" data-open-url="${esc(ghUrl)}">GitHub ↗</button>`
      : `<button class="btn btn-primary btn-sm" type="button" data-open-url="${esc(ghUrl)}">Get ClipSharp on GitHub ↗</button>`;

    body.innerHTML = `
      <div class="drawer-section">
        <div class="drawer-match-id mono">${esc(detail.match_id)}</div>
        ${roleHeroHtml}
      </div>
      <div class="drawer-section">
        <div class="drawer-sec-head-row">
          <div class="drawer-sec-title" style="margin-bottom:0;">Match Summary</div>
          <label class="tier-picker meta-text">vs tier
            <select id="sel-drawer-bench-tier" class="select select-xs">${tierOptions}</select>
          </label>
        </div>
        <div class="drawer-kpi-strip">
          ${kpis.map(([key, l, v, raw]) => `<div class="drawer-kpi-cell">
            <span class="drawer-kpi-lbl">${esc(l)}</span>
            <span class="drawer-kpi-val">${esc(v)} ${fmtBaseDelta(key)}</span>
            ${raw != null ? `<span class="drawer-kpi-tier" data-tier-key="${esc(key)}" data-tier-val="${raw}">${formatTierArrow(key, raw)}</span>` : ""}
          </div>`).join("")}
        </div>
      </div>
      ${halfHtml}
      ${beltHtml}
      <div class="drawer-section">
        <div class="drawer-sec-title">Possible Highlights &amp; Clipper</div>
        ${hlRowsHtml}
        <div class="drawer-clip-cta">
          <span class="meta-text">${esc(clipPrompt)}</span>
          <div class="bar-group">${clipActions}</div>
        </div>
      </div>
      <div class="drawer-section">
        <div class="drawer-sec-title">Category Pillars</div>
        <div class="drawer-pillars">${pillars}</div>
      </div>
      <div class="drawer-section">
        <div class="drawer-sec-title">Discipline Snapshot</div>
        <div class="ce-kv-grid">
          <div class="ce-kv"><span class="ce-k">Discipline Score</span><span class="ce-v mono">${d.score ?? 0}/100</span></div>
          <div class="ce-kv"><span class="ce-k">Greedy Re-peeks</span><span class="ce-v mono">${d.greedy_repeeks ?? 0}</span></div>
          <div class="ce-kv"><span class="ce-k">Bad Reload Deaths</span><span class="ce-v mono">${d.bad_reload_deaths ?? 0}</span></div>
          <div class="ce-kv"><span class="ce-k">Caught Util/Knife/C4</span><span class="ce-v mono">${(d.caught_util_deaths ?? 0) + (d.caught_knife_deaths ?? 0) + (d.caught_c4_deaths ?? 0)}</span></div>
        </div>
      </div>
      <div class="drawer-section">
        <div class="drawer-sec-title">Match Leaks &amp; Action Notes</div>
        <div class="coach-spots">${spots || `<div class="meta-text">No major leaks flagged in this match.</div>`}</div>
      </div>`;
    $("sel-drawer-bench-tier")?.addEventListener("change", (ev) => {
      state.benchTierIdx = parseInt(ev.target.value, 10) || 0;
      try { localStorage.setItem("coachBenchTier", String(state.benchTierIdx)); } catch {}
      body.querySelectorAll("[data-tier-key][data-tier-val]").forEach((el) => {
        el.innerHTML = formatTierArrow(el.dataset.tierKey, parseFloat(el.dataset.tierVal));
      });
    });
  } catch (err) {
    body.innerHTML = `<div class="view-empty-hint">Failed to load match: ${esc(err.message)}</div>`;
  }
}

function closeMatchDrawer() {
  $("match-drawer")?.classList.add("hidden");
  $("match-drawer-backdrop")?.classList.add("hidden");
}

function recordBaselineMatches(data) {
  const sid = String(data?.steamid64 || "");
  const trends = data?.report?.trends || [];
  const ids = trends.map((t) => t.match_id).filter(Boolean);
  const maxTs = trends.reduce((m, t) => Math.max(m, t.played_at_utc || 0), 0);
  if (state.seenMatchIds === null || state.seenMatchPlayer !== sid) {
    state.seenMatchPlayer = sid;
    state.seenMatchIds = new Set(ids);
    state.seenMaxPlayedAt = maxTs;
    return;
  }
  for (const id of ids) state.seenMatchIds.add(id);
  if (maxTs > state.seenMaxPlayedAt) state.seenMaxPlayedAt = maxTs;
}

function closePostMatchCard() {
  $("post-match-card")?.classList.add("hidden");
}

async function onLedgerUpdated() {
  if (state.postMatchBusy) return;
  state.postMatchBusy = true;
  try {
    const sid = $("sel-coach-player")?.value || state.coachData?.steamid64 || "";
    const latest = await ipc("coach.overview", { steamid64: sid, map: "__all__", limit: 25 });
    const latestSid = String(latest?.steamid64 || sid || "");
    const trends = (latest?.report?.trends || []).slice().sort((a, b) => (b.played_at_utc || 0) - (a.played_at_utc || 0));
    const maxTs = trends.length ? (trends[0].played_at_utc || 0) : 0;

    let newMatchId = null;
    if (state.seenMatchIds !== null && state.seenMatchPlayer === latestSid && trends.length > 0) {
      const newest = trends[0];
      if (newest.match_id && !state.seenMatchIds.has(newest.match_id) && (newest.played_at_utc || 0) >= state.seenMaxPlayedAt) {
        newMatchId = newest.match_id;
      }
    }

    if (typeof refreshCoach === "function") await refreshCoach();
    if (state.seenMatchIds === null || state.seenMatchPlayer !== latestSid) {
      state.seenMatchPlayer = latestSid;
      state.seenMatchIds = new Set(trends.map((t) => t.match_id).filter(Boolean));
      state.seenMaxPlayedAt = maxTs;
    } else {
      for (const t of trends) if (t.match_id) state.seenMatchIds.add(t.match_id);
      if (maxTs > state.seenMaxPlayedAt) state.seenMaxPlayedAt = maxTs;
    }

    if (newMatchId) {
      await showPostMatchSummaryCard(newMatchId, latestSid);
    }
  } catch { /* ignore background ledger sync error */ }
  finally {
    state.postMatchBusy = false;
  }
}

async function showPostMatchSummaryCard(matchId, steamid64) {
  const card = $("post-match-card");
  if (!card || !matchId) return;
  try {
    const detail = await ipc("coach.match", { steamid64: steamid64 || "", match_id: matchId });
    if (!detail || !detail.report) return;
    const r = detail.report;
    const highlights = extractMatchHighlights(r.heatmap_points || [], detail.match_id);
    const positives = [];

    for (const h of highlights) {
      if (positives.length >= 3) break;
      const tag = h.kills >= 5 ? "ACE" : `${h.kills}K`;
      positives.push(`${tag} in R${h.round}${h.hs ? ` (${h.hs} HS)` : ""}`);
    }
    for (const c of (r.cards || []).slice().sort((a, b) => (b.score || 0) - (a.score || 0))) {
      if (positives.length >= 3) break;
      if (c.score >= 70) positives.push(`${c.label}: ${c.score}/100`);
    }
    if (positives.length < 3) {
      const oppR = Math.max(0, detail.rounds_played - detail.rounds_won);
      positives.push(`${detail.won ? "Win" : "Loss"} ${detail.rounds_won}-${oppR}, ${detail.kills}/${detail.deaths}/${detail.assists}, ${r.adr.toFixed(0)} ADR`);
    }

    const fixes = (r.weak_spots || []).slice(0, 2);
    const clipperFound = Boolean(detail.clipper_exe_found);
    const wlCls = detail.won ? "win" : "loss";
    const wlTxt = detail.won ? "WIN" : "LOSS";

    card.innerHTML = `
      <div class="pmc-head">
        <div class="bar-group">
          <span class="drawer-wl ${wlCls}">${wlTxt}</span>
          ${renderRoleBadgeHtml(detail.role, true)}
          <strong>${esc(detail.map_display)}</strong>
          <span class="meta-text mono">${detail.rounds_won}-${Math.max(0, detail.rounds_played - detail.rounds_won)}</span>
        </div>
        <button class="btn-ghost" type="button" id="btn-close-post-match" aria-label="Dismiss match summary">✕</button>
      </div>
      <div class="pmc-sub meta-text mono">${detail.kills}/${detail.deaths}/${detail.assists} · ${r.adr.toFixed(0)} ADR · ${r.local_score.toFixed(2)} score</div>
      ${detail.role?.tagline ? `<div class="pmc-quip">${esc(detail.role.tagline)}</div>` : ""}
      <div class="pmc-sec">
        <span class="pmc-lbl">Highlights &amp; wins</span>
        <ul class="pmc-list pmc-ok">${positives.map((item) => `<li>${esc(item)}</li>`).join("")}</ul>
      </div>
      <div class="pmc-sec">
        <span class="pmc-lbl">Focus fixes</span>
        ${fixes.length
          ? `<ul class="pmc-list pmc-fix">${fixes.map((w) => `<li><strong>${esc(w.title)}</strong> <span class="meta-text">${esc(w.metric)}</span></li>`).join("")}</ul>`
          : `<div class="meta-text">No major leaks flagged in this match.</div>`}
      </div>
      <div class="pmc-actions">
        <button class="btn btn-primary btn-sm" type="button" data-open-clipper="${esc(detail.match_id)}">${clipperFound ? "Open in ClipSharp ↗" : "Get ClipSharp ↗"}</button>
        <button class="btn btn-sm" type="button" data-open-match="${esc(detail.match_id)}">Details</button>
      </div>`;
    card.classList.remove("hidden");
    $("btn-close-post-match")?.addEventListener("click", closePostMatchCard);
  } catch { /* ignore */ }
}

function renderLiveStatusCard() {
  const card = $("live-status-card");
  if (!card) return;
  const st = state.liveStatus;
  if (!st || !st.data) {
    card.classList.add("hidden");
    card.innerHTML = "";
    return;
  }
  const d = st.data;
  const sev = d.severity === "ok" ? "ok" : d.severity === "err" ? "err" : "warn";
  card.className = `live-status-card ${sev}`;

  if (st.kind === "buy") {
    const startW = Number(d.start_wealth || 0);
    const curCash = Number(d.current_money || 0);
    const equipVal = Number(d.equip_value || 0);
    const targetSpend = Number(d.target_spend || 0);
    const reserveFloor = Number(d.reserve_floor || 0);
    const spent = Math.max(0, startW - curCash);
    const spendPct = targetSpend > 0 ? Math.max(0, Math.min(100, (spent / targetSpend) * 100)) : 100;
    const items = Array.isArray(d.checklist) && d.checklist.length
      ? `<ul class="live-status-list">${d.checklist.map((x) => `<li>${esc(x)}</li>`).join("")}</ul>`
      : "";
    const tip = d.historical_tip ? `<div class="live-round-tip"><strong>TIP:</strong> ${esc(d.historical_tip)}</div>` : "";
    card.innerHTML = `
      <div class="live-status-head">
        <div class="bar-group">
          <span class="live-status-badge">${esc(d.buy_call || "BUY PHASE")}</span>
          <strong>R${d.round ?? 0} ${esc(d.team || "")}${d.map ? ` · ${esc(String(d.map).replace(/^(de|cs)_/, ""))}` : ""}</strong>
        </div>
        <button class="btn-ghost" type="button" id="btn-live-status-dismiss" aria-label="Dismiss live status">✕</button>
      </div>
      <div class="live-status-metrics mono">
        <span>Start <strong>$${startW}</strong></span>
        <span>Cash <strong>$${curCash}</strong></span>
        <span>Gear <strong>$${equipVal}</strong></span>
        <span>Target spend <strong>$${targetSpend}</strong></span>
        ${reserveFloor > 0 ? `<span>Save floor <strong>$${reserveFloor}</strong></span>` : ""}
        <span>Loss +<strong>$${d.next_loss_bonus ?? 1400}</strong></span>
      </div>
      <div class="live-spend-bar" title="Buy spend progress: $${spent} of $${targetSpend}">
        <span class="live-spend-fill" style="width:${spendPct.toFixed(0)}%"></span>
      </div>
      ${d.action_headline ? `<div style="font-size:12px;font-weight:600;">${esc(d.action_headline)}</div>` : ""}
      ${items}
      ${tip}`;
  } else {
    const items = Array.isArray(d.issues) && d.issues.length
      ? `<ul class="live-status-list">${d.issues.map((x) => `<li>${esc(x)}</li>`).join("")}</ul>`
      : "";
    const tip = d.tip ? `<div class="live-round-tip"><strong>ACTION:</strong> ${esc(d.tip)}</div>` : "";
    card.innerHTML = `
      <div class="live-status-head">
        <div class="bar-group">
          <span class="live-status-badge">POST-DEATH</span>
          <strong>R${d.round ?? 0} ${esc(d.team || "")}${d.map ? ` · ${esc(String(d.map).replace(/^(de|cs)_/, ""))}` : ""}</strong>
        </div>
        <div class="bar-group">
          <span class="mono meta-text">${d.kills ?? 0}K · ${d.damage ?? 0} DMG</span>
          <button class="btn-ghost" type="button" id="btn-live-status-dismiss" aria-label="Dismiss live status">✕</button>
        </div>
      </div>
      <div class="live-status-metrics mono">
        <span>Cash <strong>$${d.money ?? 0}</strong></span>
        <span>Bonus <strong>+$${d.next_loss_bonus ?? 1400}</strong></span>
        <span>Next round <strong>$${d.projected_next_cash ?? 0}</strong></span>
        <span>Forecast <strong>${esc(d.next_buy_forecast || "")}</strong></span>
      </div>
      ${d.headline ? `<div style="font-size:12px;font-weight:600;">${esc(d.headline)}</div>` : ""}
      ${items}
      ${tip}`;
  }
  $("btn-live-status-dismiss")?.addEventListener("click", () => {
    state.liveStatus = null;
    renderLiveStatusCard();
  });
}

function appendLiveRound(round) {
  if (!round) return;
  const list = state.liveRounds;
  if (list.length > 0) {
    const prev = list[list.length - 1];
    if ((round.map && prev.map && round.map !== prev.map) || (round.round <= 1 && list.length > 1)) {
      list.length = 0;
    }
  }
  list.push(round);
  if (list.length > 40) list.shift();
  renderLiveFeed();
}

function renderLiveFeed() {
  const feed = $("live-round-feed");
  const count = $("live-feed-count");
  const tiltBanner = $("live-tilt-banner");
  const list = state.liveRounds;
  if (count) count.textContent = `${list.length} round${list.length === 1 ? "" : "s"}`;

  // #4 GSI Tilt & Economy Coach — zero extra tabs, computed live from the active match feed
  if (tiltBanner) {
    let lossStreak = 0;
    for (let i = list.length - 1; i >= 0; i--) {
      if (list[i].won === false) lossStreak++;
      else break;
    }
    const recent = list.slice(-5);
    const utilDeaths = recent.filter((rd) => rd.died && (rd.issues || []).some((x) => /unused|nade|flash|smoke/i.test(x))).length;
    const reloadDeaths = recent.filter((rd) => rd.died && (rd.issues || []).some((x) => /reload/i.test(x))).length;
    const alerts = [];
    if (lossStreak >= 3) alerts.push(`Loss streak (${lossStreak}R). Slow down and call a default or eco reset.`);
    if (utilDeaths >= 2) alerts.push(`${utilDeaths} of last ${recent.length} rounds ended with unused util. Throw early delay nades.`);
    if (reloadDeaths >= 2) alerts.push(`${reloadDeaths} recent reload deaths. Only reload behind cover.`);
    if (alerts.length) {
      tiltBanner.classList.remove("hidden");
      tiltBanner.innerHTML = `<strong>LIVE GUARD:</strong> ${esc(alerts.join(" · "))}`;
    } else {
      tiltBanner.classList.add("hidden");
    }
  }

  if (!feed) return;
  if (!list.length) {
    feed.innerHTML = `<div class="view-empty-hint">Waiting for CS2 rounds via GSI (port 30078). Round mistakes appear here as each round ends.</div>`;
    return;
  }
  feed.innerHTML = list.slice().reverse().map((rd) => {
    const sev = rd.severity === "ok" ? "ok" : rd.severity === "err" ? "err" : "warn";
    const outcome = rd.won === true ? "WON" : rd.won === false ? "LOST" : "OVER";
    const issues = Array.isArray(rd.issues) && rd.issues.length > 0
      ? `<ul class="live-round-issues">${rd.issues.map((i) => `<li>${esc(i)}</li>`).join("")}</ul>`
      : `<div class="meta-text">${esc(rd.headline)}</div>`;
    const tip = rd.tip ? `<div class="live-round-tip"><strong>ACTION:</strong> ${esc(rd.tip)}</div>` : "";
    return `<div class="live-round-row ${sev}">
      <div class="live-round-head">
        <span class="live-round-title ${sev}">ROUND ${rd.round} · ${outcome}${rd.map ? ` · ${esc(String(rd.map).replace(/^(de|cs)_/, ""))}` : ""}</span>
        <span class="mono meta-text">${rd.kills}K · ${rd.damage} DMG</span>
      </div>
      ${issues}
      ${tip}
    </div>`;
  }).join("");
}

function applyOverlayState(st) {
  if (!st) return;
  state.overlayState = st;
  if (state.coachData?.report) renderHomeHub(state.coachData.report);
  const toggleBtn = $("btn-overlay-toggle");
  if (toggleBtn) toggleBtn.textContent = `Overlay: ${st.overlay_enabled ? "ON" : "OFF"}`;
  const tipBtn = $("btn-freezetime-tip-toggle");
  if (tipBtn) {
    const tipOn = st.freezetime_tip_enabled !== false;
    tipBtn.textContent = `Tips: ${tipOn ? "ON" : "OFF"}`;
    tipBtn.classList.toggle("btn-primary", tipOn);
  }
  const hkDet = $("ov-hotkey-detail");
  if (hkDet) {
    const hkStatus = st.hotkey_status || "disabled";
    const hkText = st.hotkey_text || "";
    hkDet.classList.remove("st-ok", "st-err");
    if (hkStatus === "active") {
      hkDet.textContent = `${hkText} (active)`;
      hkDet.title = `Global toggle shortcut active: ${hkText}`;
      hkDet.classList.add("st-ok");
    } else if (hkStatus === "conflict") {
      hkDet.textContent = `${hkText} (in use)`;
      hkDet.title = `Another app already registered ${hkText}.`;
      hkDet.classList.add("st-err");
    } else if (hkStatus === "invalid") {
      hkDet.textContent = `${hkText || "?"} (invalid)`;
      hkDet.title = `Could not parse overlay_hotkey in settings.json.`;
      hkDet.classList.add("st-err");
    } else {
      hkDet.textContent = "Off";
      hkDet.title = "Global overlay hotkey disabled.";
    }
  }
  const cornerSel = $("sel-overlay-corner");
  if (cornerSel && st.overlay_corner) cornerSel.value = st.overlay_corner;

  const dot = $("gsi-status-dot");
  const txt = $("gsi-status-text");
  if (dot) dot.classList.toggle("on", Boolean(st.gsi_running && st.gsi_cfg_installed));
  const gsiMapShort = st.gsi_map ? String(st.gsi_map).replace(/^(de|cs)_/, "") : "";
  const gsiLabel = st.gsi_error
    ? `Live sync: ${st.gsi_error}`
    : st.gsi_running
      ? (gsiMapShort ? `In match · ${gsiMapShort}` : "Live sync ready")
      : "Live sync off";
  if (txt) txt.textContent = gsiLabel;

  const aiDot = $("autoimport-status-dot");
  const aiTxt = $("autoimport-status-text");
  const aiPill = $("autoimport-status-pill");
  if (aiDot) aiDot.classList.toggle("on", Boolean(st.auto_import_active));
  const aiLabel = st.clipper_detected
    ? "Clipper active"
    : !st.auto_import_enabled
      ? "Auto-import off"
      : st.auto_import_active
        ? `Auto-import (${st.auto_import_count} added)`
        : "Auto-import ready";
  if (aiTxt) aiTxt.textContent = aiLabel;
  if (aiPill && st.backup_dir) {
    aiPill.title = st.clipper_detected
      ? `Paused because ClipSharp is present (${st.clipper_reason}). Clipper owns demo archiving.`
      : `Watching CS2 replays/ and backing up to ${st.backup_dir}`;
  }

  const aiDet = $("ov-autoimport-detail");
  if (aiDet) aiDet.textContent = st.clipper_detected ? `Paused (ClipSharp detected: ${st.clipper_reason})` : aiLabel;
  const bkpDir = $("ov-backup-dir");
  if (bkpDir) bkpDir.textContent = st.backup_dir || "—";
  const gsiDet = $("ov-gsi-detail");
  if (gsiDet) gsiDet.textContent = gsiLabel;

  const dispDet = $("ov-display-detail");
  if (dispDet) {
    const di = st.display_info;
    if (di && di.monitor_width && di.monitor_height) {
      const dpiPct = di.dpi_pct || Math.round((di.dpi_scale || 1) * 100);
      const monPart = `${di.monitor_width}x${di.monitor_height} @ ${dpiPct}%`;
      const csPart = di.cs2_detected
        ? `CS2 ${di.viewport_width}x${di.viewport_height}${di.aspect_label ? ` (${di.aspect_label})` : ""}`
        : (di.cs2_video_res ? `CS2 cfg ${di.cs2_video_res}` : "Monitor fallback");
      const zonePart = di.resolved_zone ? ` · ${di.resolved_zone}` : "";
      dispDet.textContent = `${monPart} · ${csPart}${zonePart}`;
      dispDet.title = `Monitor: ${monPart} | ${csPart} | Safe-zone: ${di.resolved_zone || "auto"} | Overlay scale: ${(di.effective_scale ?? 1).toFixed(2)}x${di.shifted_for_safety ? " (shifted for safety)" : ""}`;
    } else {
      dispDet.textContent = "—";
      dispDet.title = "Display and CS2 viewport info";
    }
  }
}

async function refreshOverlayState() {
  try {
    const st = await ipc("coach.overlay.state");
    applyOverlayState(st);
  } catch { /* ignore */ }
}

async function loadLiveHistory() {
  try {
    const rows = await ipc("coach.live.history");
    if (Array.isArray(rows)) {
      state.liveRounds = rows;
      renderLiveFeed();
    }
  } catch { /* ignore */ }
}

document.addEventListener("DOMContentLoaded", () => {
  if (typeof restoreCoachRange === "function") restoreCoachRange();

  // Frameless resize handles
  $("resize-top")?.addEventListener("mousedown", (e) => { if (e.button === 0) ipc("window.dragTop"); });
  $("resize-tl")?.addEventListener("mousedown", (e) => { if (e.button === 0) ipc("window.dragTopLeft"); });
  $("resize-tr")?.addEventListener("mousedown", (e) => { if (e.button === 0) ipc("window.dragTopRight"); });

  // Custom titlebar drag, maximize, close
  const titlebar = $("titlebar");
  const isInteractiveTopbar = (target) => target && target.closest && target.closest("button, input, select, a, .win-controls, .coach-pill");
  titlebar?.addEventListener("mousedown", (e) => {
    if (e.button !== 0 || e.detail !== 1 || isInteractiveTopbar(e.target)) return;
    ipc("window.drag");
  });
  titlebar?.addEventListener("dblclick", (e) => {
    if (isInteractiveTopbar(e.target)) return;
    ipc("window.toggleMaximize");
  });
  $("btn-win-tray")?.addEventListener("click", () => {
    saveViewForResume();
    ipc("window.tray");
  });
  $("btn-win-min")?.addEventListener("click", () => ipc("window.minimize"));
  $("btn-win-max")?.addEventListener("click", () => ipc("window.toggleMaximize"));
  $("btn-win-close")?.addEventListener("click", () => ipc("window.close"));

  // Topbar tabs (Overview | Mechanics | Tactics | Maps | Live)
  document.querySelectorAll(".tab[data-tab]").forEach((btn) => {
    btn.addEventListener("click", () => switchTab(btn.dataset.tab));
  });

  // Sub-tabs
  document.querySelectorAll("[data-mech-subtab]").forEach((btn) => {
    btn.addEventListener("click", () => {
      state.mechSubtab = btn.dataset.mechSubtab;
      if (state.coachData?.report) renderMechanicsView(state.coachData.report);
    });
  });
  document.querySelectorAll("[data-tactics-subtab]").forEach((btn) => {
    btn.addEventListener("click", () => {
      state.tacticsSubtab = btn.dataset.tacticsSubtab;
      if (state.coachData?.report) renderTacticsView(state.coachData.report);
    });
  });

  // Global filters
  $("sel-coach-player")?.addEventListener("change", () => refreshCoach());
  $("sel-coach-map")?.addEventListener("change", () => refreshCoach());
  $("sel-coach-limit")?.addEventListener("change", () => refreshCoach());
  $("sel-coach-range")?.addEventListener("change", () => onCoachRangeChange());
  $("coach-from")?.addEventListener("change", () => onCoachRangeChange());
  $("coach-to")?.addEventListener("change", () => onCoachRangeChange());
  $("btn-coach-refresh")?.addEventListener("click", () => { refreshCoach(); refreshOverlayState(); });

  // Modals & drawer
  $("btn-coach-help")?.addEventListener("click", () => $("modal-coach-help")?.classList.remove("hidden"));
  $("btn-close-coach-help")?.addEventListener("click", () => $("modal-coach-help")?.classList.add("hidden"));
  $("btn-close-match-drawer")?.addEventListener("click", closeMatchDrawer);
  $("match-drawer-backdrop")?.addEventListener("click", closeMatchDrawer);
  document.querySelectorAll("[data-close-modal]").forEach((el) => {
    el.addEventListener("click", () => $(el.dataset.closeModal)?.classList.add("hidden"));
  });

  $("btn-trends-expand")?.addEventListener("click", () => {
    state.coachTrendsExpanded = !state.coachTrendsExpanded;
    if (state.coachData) renderCoach(state.coachData);
  });
  $("btn-matches-show-all")?.addEventListener("click", () => {
    state.homeMatchesExpanded = !state.homeMatchesExpanded;
    if (state.coachData?.report) renderOverviewMatches(state.coachData.report);
  });

  document.addEventListener("click", (e) => {
    const jumpBtn = e.target.closest("[data-jump-tab]");
    if (jumpBtn) {
      const tab = jumpBtn.dataset.jumpTab;
      const sub = jumpBtn.dataset.jumpSub;
      if (tab === "mechanics" && sub) state.mechSubtab = sub;
      if (tab === "tactics" && sub) state.tacticsSubtab = sub;
      switchTab(tab);
      return;
    }
    const clipBtn = e.target.closest("[data-open-clipper]");
    if (clipBtn) {
      e.preventDefault();
      e.stopPropagation();
      const mid = clipBtn.dataset.openClipper;
      ipc("coach.clipper.open", { match_id: mid }).then((res) => {
        if (res?.action === "focused") {
          toast("Opened match in ClipSharp.", 3000, "ok");
        } else if (res?.action === "launched") {
          toast(res.demo_found ? "Opened demo in ClipSharp." : "Launched ClipSharp.", 3200, "ok");
        } else {
          toast("ClipSharp is not installed. Opened GitHub page.", 3200);
        }
      }).catch((err) => toast(`Clipper error: ${err.message}`, 4000, "err"));
      return;
    }
    const openLink = e.target.closest("[data-open-url]");
    if (openLink) {
      e.preventDefault();
      ipc("open_url", { url: openLink.dataset.openUrl });
      return;
    }
    const matchTarget = e.target.closest("[data-open-match]");
    if (matchTarget) {
      openMatchDrawer(matchTarget.dataset.openMatch);
      return;
    }
    const metricEl = e.target.closest("[data-metric]");
    if (metricEl) {
      const m = metricEl.dataset.metric;
      state.coachActiveMetric = state.coachActiveMetric === m ? null : m;
      syncCoachActiveMetricClasses();
      renderCoachMetricDetail();
      return;
    }
    const mSort = e.target.closest("[data-match-sort]");
    if (mSort) {
      const col = mSort.dataset.matchSort;
      const dir = (state.matchSort.col === col && state.matchSort.dir === "desc") ? "asc" : "desc";
      state.matchSort = { col, dir };
      if (state.coachData?.report) renderOverviewMatches(state.coachData.report);
      return;
    }
    const wSort = e.target.closest("[data-wpn-sort]");
    if (wSort) {
      const col = wSort.dataset.wpnSort;
      const dir = (state.weaponSort.col === col && state.weaponSort.dir === "desc") ? "asc" : "desc";
      state.weaponSort = { col, dir };
      if (state.coachData?.report) renderMechanicsView(state.coachData.report);
    }
  });

  document.addEventListener("pointermove", (e) => {
    const plot = e.target.closest?.(".spark-plot");
    if (plot && typeof showSparkTooltip === "function") showSparkTooltip(plot, e.clientX);
    else if (typeof _activeSparkPlot !== "undefined" && _activeSparkPlot && typeof hideSparkTooltip === "function") hideSparkTooltip();
  });
  document.addEventListener("scroll", () => { if (typeof hideSparkTooltip === "function") hideSparkTooltip(); }, true);
  document.addEventListener("keydown", (e) => {
    if (e.key !== "Escape") return;
    if (!$("post-match-card")?.classList.contains("hidden")) { closePostMatchCard(); return; }
    if (!$("match-drawer")?.classList.contains("hidden")) { closeMatchDrawer(); return; }
    const modal = $("modal-coach-help");
    if (modal && !modal.classList.contains("hidden")) { modal.classList.add("hidden"); return; }
    if (state.coachActiveMetric) {
      state.coachActiveMetric = null;
      syncCoachActiveMetricClasses();
      renderCoachMetricDetail();
      return;
    }
    if (state.coachTrendsExpanded) {
      state.coachTrendsExpanded = false;
      if (state.coachData) renderCoach(state.coachData);
    }
  });

  // Live overlay controls
  $("btn-overlay-toggle")?.addEventListener("click", async () => {
    const st = await ipc("coach.overlay.toggle");
    applyOverlayState(st);
    toast(`End-of-round overlay ${st.overlay_enabled ? "enabled" : "disabled"}.`);
  });
  $("btn-freezetime-tip-toggle")?.addEventListener("click", async () => {
    const st = await ipc("coach.freezetime_tip.toggle");
    applyOverlayState(st);
    toast(`Freezetime tips ${st.freezetime_tip_enabled ? "enabled" : "disabled"}.`);
  });
  $("sel-overlay-corner")?.addEventListener("change", async (e) => {
    const st = await ipc("coach.overlay.corner", { corner: e.target.value });
    applyOverlayState(st);
  });
  $("btn-overlay-test")?.addEventListener("click", () => ipc("coach.overlay.test"));
  $("btn-overlay-test-buy")?.addEventListener("click", () => ipc("coach.overlay.test_buy"));
  $("btn-overlay-test-death")?.addEventListener("click", () => ipc("coach.overlay.test_death"));
  $("btn-overlay-hide")?.addEventListener("click", () => ipc("coach.overlay.hide"));

  // Scan archive
  $("btn-scan-archive")?.addEventListener("click", async (e) => {
    const btn = e.currentTarget;
    btn.disabled = true;
    btn.textContent = "Scanning…";
    try {
      const res = await ipc("coach.archive.scan");
      toast(res.message || "Archive scan finished.", 4000, res.ok ? "ok" : "err");
      await refreshCoach();
    } catch (err) {
      toast(`Scan error: ${err.message}`, 4500, "err");
    } finally {
      btn.disabled = false;
      btn.textContent = "Scan Archive";
    }
  });

  if (typeof renderCoach === "function" && !renderCoach.__wrappedForZeroMatch) {
    const origRenderCoach = renderCoach;
    renderCoach = function patchedRenderCoach(data) {
      origRenderCoach(data);
      const r = data?.report;
      const hasMatches = Boolean(r && r.match_count > 0);
      if (state.activeTab === "live" || state.activeTab === "mechanics") {
        $("coach-empty")?.classList.add("hidden");
      }
      if (!hasMatches && state.activeTab === "mechanics") {
        renderMechanicsView(null);
      }
    };
    renderCoach.__wrappedForZeroMatch = true;
  }

  restoreViewAfterTray();
  refreshOverlayState();
  loadLiveHistory();
  refreshCoach();
  ipc("coach.suite.ready").catch(() => {});
  setInterval(refreshOverlayState, 5000);
});
