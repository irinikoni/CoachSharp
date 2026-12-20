/* Standalone bootstrap, 5-tab navigation, single-match drawer & live GSI feed for CS2Coach.exe */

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
  coachSort: { tab: "", col: "", dir: "desc" },
  matchSort: { col: "", dir: "desc" },
  weaponSort: { col: "kills", dir: "desc" },
  liveRounds: [],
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
    refreshCoach();
    refreshOverlayState();
    return;
  }
  if (msg.type === "evt" && msg.name === "scan.progress") {
    const btn = $("btn-scan-archive");
    if (btn && btn.disabled) btn.textContent = `Scanning ${msg.done}/${msg.total}…`;
    return;
  }
  if (msg.type === "evt" && msg.name === "gsi.round" && msg.round) {
    appendLiveRound(msg.round);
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
  $("global-filter-bar")?.classList.toggle("hidden", isLive);
  if (isLive) {
    $("coach-empty")?.classList.add("hidden");
    $("coach-body")?.classList.add("hidden");
    refreshOverlayState();
    renderLiveFeed();
  } else {
    const hasMatches = Boolean(state.coachData?.report && state.coachData.report.match_count > 0);
    $("coach-empty")?.classList.toggle("hidden", hasMatches);
    $("coach-body")?.classList.toggle("hidden", !hasMatches);
    if (hasMatches) renderCoachViews(state.coachData.report);
  }
}

function renderCoachViews(r) {
  if (!r) return;
  renderHomeHub(r);
  renderOverviewMatches(r);
  renderMechanicsView(r);
  renderTacticsView(r);
  renderMapsView(r);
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
      const clipBtn = `<button class="btn btn-sm row-clip-btn" type="button" data-open-clipper="${esc(t.match_id)}" title="${clipperFound ? "Open this match demo in CS2 Clipper" : "CS2 Clipper not detected — open GitHub page"}">${clipperFound ? "Clip ↗" : "Clipper ↗"}</button>`;
      return `<div class="match-card ${t.won ? "is-win" : "is-loss"}"${bgStyle} data-open-match="${esc(t.match_id)}" role="button" tabindex="0" title="Click to review match &amp; possible highlights">
        <div class="match-card-left">
          <div class="match-card-top">
            <span class="match-card-wl ${t.won ? "win" : "loss"}">${t.won ? "WIN" : "LOSS"}</span>
            <strong class="match-card-map">${esc(t.map)}</strong>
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
    ["map", "Map", false], ["won", "W/L", false], ["kills", "K/D/A", true],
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
    const clipBtn = `<button class="btn btn-sm row-clip-btn" type="button" data-open-clipper="${esc(t.match_id)}" title="${clipperFound ? "Open this match demo in CS2 Clipper" : "CS2 Clipper not detected — open GitHub page"}">${clipperFound ? "Clip ↗" : "Clipper ↗"}</button>`;
    return `<tr data-open-match="${esc(t.match_id)}" title="Click to review match &amp; possible highlights">
    <td><strong>${esc(t.map)}</strong> <span class="meta-text mono">${esc(fmtShortMatchDate(t.played_at_utc))}</span></td>
    <td class="${t.won ? "coach-won" : "coach-lost"}"><strong>${t.won ? "W" : "L"}</strong></td>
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
    const weapons = typeof sortCoachRows === "function" && sort.col
      ? sortCoachRows(r.weapons || [], sort.col, sort.dir)
      : (r.weapons || []);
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

  if (typeof renderCoachBenchmarks === "function") {
    const bw = $("mech-benchmarks-wrap");
    if (bw) renderCoachBenchmarks(r, bw);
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
    const wlCls = detail.won ? "win" : "loss";
    const wlTxt = detail.won ? "WIN" : "LOSS";
    if (title) {
      title.innerHTML = `<span>${esc(detail.map_display)}</span>
        <span class="drawer-wl ${wlCls}">${wlTxt} ${detail.rounds_won}–${Math.max(0, detail.rounds_played - detail.rounds_won)}</span>
        <span class="meta-text mono">${esc(fmtShortMatchDate(detail.played_at_utc))}</span>`;
    }

    const kpis = [
      ["Score", r.local_score.toFixed(2)],
      ["K / D / A", `${detail.kills}/${detail.deaths}/${detail.assists}`],
      ["ADR", r.adr.toFixed(1)],
      ["KAST", `${r.kast_pct.toFixed(0)}%`],
      ["HS%", `${r.hs_pct.toFixed(0)}%`],
      ["Strafe%", `${r.counter_strafe_pct.toFixed(0)}%`],
      ["TTD", r.avg_ttd_ms != null ? `${Math.round(r.avg_ttd_ms)}ms` : "—"],
      ["Pre-aim", r.avg_crosshair_err_deg != null ? `${r.avg_crosshair_err_deg.toFixed(1)}°` : "—"],
    ];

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
    const ghUrl = detail.clipper_github_url || "https://github.com/paigedjj/cs2-clipper";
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
      ? `<button class="btn btn-primary btn-sm" type="button" data-open-clipper="${esc(detail.match_id)}">Open in CS2 Clipper ↗</button>
         <button class="btn btn-sm" type="button" data-open-url="${esc(ghUrl)}">GitHub ↗</button>`
      : `<button class="btn btn-primary btn-sm" type="button" data-open-url="${esc(ghUrl)}">Get CS2 Clipper on GitHub ↗</button>`;

    body.innerHTML = `
      <div class="drawer-section">
        <div class="drawer-match-id mono">${esc(detail.match_id)}</div>
      </div>
      <div class="drawer-section">
        <div class="drawer-sec-title">Match Summary</div>
        <div class="drawer-kpi-strip">
          ${kpis.map(([l, v]) => `<div class="drawer-kpi-cell"><span class="drawer-kpi-lbl">${esc(l)}</span><span class="drawer-kpi-val">${esc(v)}</span></div>`).join("")}
        </div>
      </div>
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
  } catch (err) {
    body.innerHTML = `<div class="view-empty-hint">Failed to load match: ${esc(err.message)}</div>`;
  }
}

function closeMatchDrawer() {
  $("match-drawer")?.classList.add("hidden");
  $("match-drawer-backdrop")?.classList.add("hidden");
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
    if (lossStreak >= 3) alerts.push(`Loss streak (${lossStreak}R) — slow down, coordinate a default/eco reset.`);
    if (utilDeaths >= 2) alerts.push(`${utilDeaths} of last ${recent.length} rounds died with unused util — throw early delay nades.`);
    if (reloadDeaths >= 2) alerts.push(`${reloadDeaths} recent reload deaths — only reload behind hard cover.`);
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
      ? `Paused because CS2 Clipper is present (${st.clipper_reason}). Clipper owns demo archiving.`
      : `Watching CS2 replays/ and backing up to ${st.backup_dir}`;
  }

  const aiDet = $("ov-autoimport-detail");
  if (aiDet) aiDet.textContent = st.clipper_detected ? `Paused — Clipper detected (${st.clipper_reason})` : aiLabel;
  const bkpDir = $("ov-backup-dir");
  if (bkpDir) bkpDir.textContent = st.backup_dir || "—";
  const gsiDet = $("ov-gsi-detail");
  if (gsiDet) gsiDet.textContent = gsiLabel;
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
        if (res?.action === "launched") {
          toast(res.demo_found ? "Opened demo in CS2 Clipper." : "Launched CS2 Clipper.", 3200, "ok");
        } else {
          toast("CS2 Clipper not installed — opened GitHub page.", 3200);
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
  $("sel-overlay-corner")?.addEventListener("change", async (e) => {
    const st = await ipc("coach.overlay.corner", { corner: e.target.value });
    applyOverlayState(st);
  });
  $("btn-overlay-test")?.addEventListener("click", () => ipc("coach.overlay.test"));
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

  refreshOverlayState();
  loadLiveHistory();
  refreshCoach();
  setInterval(refreshOverlayState, 5000);
});
