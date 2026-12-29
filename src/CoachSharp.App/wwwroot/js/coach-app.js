/* CoachSharp: talking to the host, moving between pages, and starting up. */

const $ = (id) => document.getElementById(id);
const state = {
  activeTab: "overview",
  tacticsSubtab: "discipline",
  coachData: null,
  coachActiveMetric: null,
  showAllSpots: false,
  overlayState: null,
  setup: null,
  scanning: false,
  coachSprayWeapon: null,
  coachHeatMap: null,
  coachHeatSide: "all",
  coachHeatLevel: "all",
  openMatchId: null,
  matchRound: null,
  matchDetail: null,
  matchList: false,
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
  ledgerBusy: false,
  ledgerAgain: false,
};

function esc(s) {
  return String(s ?? "").replace(/[&<>"']/g, (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" }[c]));
}
function plural(n, word, many = `${word}s`) {
  return `${n} ${n === 1 ? word : many}`;
}
function shortMap(map) {
  const m = String(map || "").replace(/^(de|cs)_/, "");
  return m === "dust2" ? "Dust II" : m ? m[0].toUpperCase() + m.slice(1) : "";
}
/** Host texts join facts with a middle dot; on the page they read as a list. */
function facts(s) {
  return esc(String(s ?? "").replace(/^Target /, "").replace(/ · /g, ", "));
}
/** A number with its unit, or a dash when the demo has no such data. */
function num(v, digits = 0, unit = "") {
  return v == null || !Number.isFinite(v) ? "–" : `${v.toFixed(digits)}${unit}`;
}
function selectedPlayer() {
  return $("sel-coach-player").value || state.coachData?.steamid64 || "";
}

let _toastTimer = null;
function toast(msg, ms = 3000, kind = "") {
  const el = $("toast");
  el.textContent = msg;
  el.className = `toast${kind ? ` ${kind}` : ""}`;
  clearTimeout(_toastTimer);
  _toastTimer = setTimeout(() => el.classList.add("hidden"), ms);
}

function applyWindowState(maximized) {
  const isMax = Boolean(maximized);
  document.body.classList.toggle("is-maximized", isMax);
  const btn = $("btn-win-max");
  btn.querySelector(".icon-max").classList.toggle("hidden", isMax);
  btn.querySelector(".icon-restore").classList.toggle("hidden", !isMax);
  btn.title = isMax ? "Restore" : "Maximize";
}

/* ---------- Host messages ---------- */
const _pendingIpc = new Map();
let _nextIpcId = 1;

const HOST_EVENTS = {
  "demo.imported": (msg) => { toast(`Added ${msg.file || "a new match"}.`, 3500, "ok"); onLedgerUpdated(); refreshOverlayState(); },
  "suite.ledger_updated": () => onLedgerUpdated(),
  "suite.open_match": (msg) => { if (msg.match_id) openMatchReport(msg.match_id); },
  "scan.progress": (msg) => showScanProgress(msg.done, msg.total),
  "gsi.buy": (msg) => { if (msg.buy) setLiveStatus({ kind: "buy", data: msg.buy }); },
  "gsi.death": (msg) => { if (msg.death) setLiveStatus({ kind: "death", data: msg.death }); },
  "gsi.round": (msg) => {
    if (!msg.round) return;
    if (state.liveStatus && (msg.round.round == null || msg.round.round >= (state.liveStatus.data?.round ?? 0))) setLiveStatus(null);
    appendLiveRound(msg.round);
  },
  "overlay.state": () => refreshOverlayState(),
};

window.chrome?.webview?.addEventListener("message", (evt) => {
  const msg = evt.data;
  if (!msg) return;
  if (msg.event_type === "window_state") { applyWindowState(msg.maximized); return; }
  if (msg.type === "evt") { HOST_EVENTS[msg.name]?.(msg); return; }
  if (msg.type !== "res") return;
  const entry = _pendingIpc.get(msg.id);
  if (!entry) return;
  _pendingIpc.delete(msg.id);
  if (msg.ok) entry.resolve(msg.data);
  else entry.reject(new Error(msg.error || "no answer"));
});

function ipc(method, args = {}) {
  return new Promise((resolve, reject) => {
    const id = String(_nextIpcId++);
    _pendingIpc.set(id, { resolve, reject });
    window.chrome.webview.postMessage({ id, method, args });
  });
}
/** For buttons that only need to say so when something goes wrong. */
function ipcOrToast(method, args) {
  return ipc(method, args).catch((e) => { toast(e.message, 4500, "err"); return null; });
}

/* ---------- Coming back from the tray ---------- */
// The host closes this page while in the tray to free memory, then reopens it with ?resume=1.
const RESUME_SELECTS = ["sel-coach-player", "sel-coach-map", "sel-coach-limit"];

function saveViewForResume() {
  const values = Object.fromEntries(RESUME_SELECTS.map((id) => [id, $(id).value || ""]));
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
      if (!value) continue;
      // Players and maps are only listed after the first load, so add the saved one for that request.
      if (![...sel.options].some((o) => o.value === value)) sel.add(new Option("...", value));
      sel.value = value;
    }
    if (document.querySelector(`.tab[data-tab="${CSS.escape(saved.tab || "")}"]`)) switchTab(saved.tab);
  } catch { /* ignore corrupt state */ }
}

/* ---------- Pages ---------- */
/** Pages about your matches. Aim, Live and Settings also work without any. */
const STATS_TABS = new Set(["overview", "matches", "tactics", "maps"]);

function hasMatches() {
  return (state.coachData?.report?.match_count || 0) > 0;
}

function switchTab(tab) {
  if (tab !== "mechanics" && typeof _cleanupSprayTrainer === "function") _cleanupSprayTrainer();
  state.activeTab = tab;
  document.querySelectorAll(".tab[data-tab]").forEach((b) => {
    b.classList.toggle("active", b.dataset.tab === tab);
    b.setAttribute("aria-selected", String(b.dataset.tab === tab));
  });
  document.querySelectorAll("main .view").forEach((v) => v.classList.toggle("active", v.id === `view-${tab}`));
  $("main-scroll").scrollTop = 0;
  hideSparkTooltip();
  renderPage();
  if (tab === "live") { refreshOverlayState(); renderLiveStatusCard(); renderLiveFeed(); }
  if (tab === "settings") { showSaveState("Changes save by themselves."); refreshSetup(); }
}

/** Shows either the open page or, when it has nothing to show, the setup steps. */
function renderPage() {
  const stats = STATS_TABS.has(state.activeTab);
  const any = hasMatches();
  const everHad = (state.coachData?.players || []).length > 0;
  const loaded = state.coachData !== null;
  $("global-filter-bar").classList.toggle("hidden", !(everHad && (stats || state.activeTab === "mechanics")));
  $("coach-body").classList.toggle("hidden", !(stats && any));
  $("coach-empty").classList.toggle("hidden", !(stats && loaded && !any));
  $("setup").classList.toggle("hidden", everHad);
  $("filter-empty").classList.toggle("hidden", !everHad);
  $("mech-stats").classList.toggle("hidden", !any);
  if (stats && !any && loaded && !everHad) renderSetup();
  const r = state.coachData?.report;
  setLookMap(any && state.activeTab === "maps" ? state.coachHeatMap || r.maps?.[0]?.map : "");
  if (state.activeTab === "mechanics") renderMechanicsView(any ? r : null);
  if (!any) return;
  if (state.activeTab === "overview") renderOverview(r);
  else if (state.activeTab === "matches") renderMatchesPage(r);
  else if (state.activeTab === "tactics") renderTacticsView(r);
  else if (state.activeTab === "maps") renderMapsView(r);
}

function renderTacticsView(r) {
  document.querySelectorAll("[data-tactics-subtab]").forEach((b) => {
    const on = b.dataset.tacticsSubtab === state.tacticsSubtab;
    b.classList.toggle("active", on);
    b.setAttribute("aria-pressed", String(on));
  });
  renderCoachExtraTab(state.tacticsSubtab, r, $("tactics-stage"));
}

function renderMapsView(r) {
  const maps = r.maps || [];
  if (!maps.length) {
    $("maps-rail").innerHTML = "";
    $("maps-radar-stage").innerHTML = `<div class="empty"><h2>No map data</h2><p>Read your demos again in Settings to add it.</p></div>`;
    return;
  }
  if (!maps.some((m) => m.map === state.coachHeatMap)) state.coachHeatMap = maps[0].map;
  $("maps-rail").innerHTML = maps.map((m) => `
    <button class="side-btn map-btn ${m.map === state.coachHeatMap ? "active" : ""}" type="button" data-select-map="${esc(m.map)}" aria-pressed="${m.map === state.coachHeatMap}">
      <span>${esc(m.map_display)}</span><span class="num ${m.win_pct >= 55 ? "good" : m.win_pct < 45 ? "bad" : ""}">${m.win_pct.toFixed(0)}% won</span>
      <span class="cell-sub">${plural(m.matches, "match", "matches")}, score ${m.rating.toFixed(2)}</span>
    </button>`).join("");
  renderCoachHeatmaps(r, $("maps-radar-stage"));
}

/* ---------- New matches ---------- */
function showScanProgress(done, total) {
  if (!state.scanning) return;
  $("scan-msg").textContent = total > 0 ? `Reading demo ${Math.min(done + 1, total)} of ${total}` : "Looking for demos...";
  $("scan-bar").style.width = `${total > 0 ? Math.max(3, (done / total) * 100) : 3}%`;
  if (!$("setup").classList.contains("hidden")) renderSetup();
}

async function scanMatches(all = false) {
  if (state.scanning) return;
  state.scanning = true;
  $("btn-scan-archive").disabled = $("btn-rescan-all").disabled = true;
  showScanProgress(0, 0);
  $("scan-progress").classList.toggle("hidden", !hasMatches());
  try {
    const res = await ipc("coach.archive.scan", { all });
    toast(res.message || "Done.", 5000, res.ok ? "ok" : "err");
    if (all && res.ok) try { localStorage.setItem("rereadDone2", "1"); } catch { /* storage unavailable */ }
  } catch (e) {
    toast(`Couldn't read your demos: ${e.message}`, 6000, "err");
  }
  state.scanning = false;
  $("scan-progress").classList.add("hidden");
  $("btn-scan-archive").disabled = $("btn-rescan-all").disabled = false;
  await refreshSetup();
  await refreshCoach();
}

function openClipSharp(matchId) {
  ipc("coach.clipper.open", { match_id: matchId }).then((res) => {
    if (res?.action === "github") toast("ClipSharp isn't installed, so its download page is open.", 3500);
    else if (res?.action === "focused" || res?.action === "launched") toast("Opened in ClipSharp.", 2500, "ok");
  }).catch((e) => toast(`Couldn't open ClipSharp: ${e.message}`, 4000, "err"));
}

/* ---------- Start ---------- */
function onDocumentClick(e) {
  const hit = (sel) => e.target.closest?.(sel);
  let el;
  if ((el = hit("[data-open-url]"))) { e.preventDefault(); ipcOrToast("open_url", { url: el.dataset.openUrl }); }
  else if ((el = hit("[data-open-clipper]"))) openClipSharp(el.dataset.openClipper);
  else if ((el = hit("[data-open-settings]"))) openSettings(el.dataset.openSettings);
  else if ((el = hit("[data-practice]"))) startPractice(el.dataset.practice);
  else if ((el = hit("[data-jump-tab]"))) switchTab(el.dataset.jumpTab);
  else if ((el = hit("[data-open-match]"))) { closePostMatchCard(); openMatchReport(el.dataset.openMatch); }
  else if (hit("[data-all-matches]")) { state.matchList = true; renderMatchesPage(state.coachData.report); $("rail-main").scrollTop = 0; }
  else if ((el = hit("[data-round]"))) pickRound(Number(el.dataset.round))
  else if ((el = hit("[data-metric]"))) toggleMetric(el.dataset.metric);
  else if ((el = hit("[data-select-map]"))) { state.coachHeatMap = el.dataset.selectMap; setLookMap(state.coachHeatMap); renderMapsView(state.coachData.report); }
  else if ((el = hit("[data-tactics-subtab]"))) { state.tacticsSubtab = el.dataset.tacticsSubtab; if (hasMatches()) renderTacticsView(state.coachData.report); }
  else if ((el = hit("[data-match-sort]"))) { state.matchSort = nextSort(state.matchSort, el.dataset.matchSort); renderMatchesPage(state.coachData.report); }
  else if ((el = hit("[data-wpn-sort]"))) { state.weaponSort = nextSort(state.weaponSort, el.dataset.wpnSort); renderMechanicsStats(state.coachData.report); }
}

function nextSort(sort, col) {
  return { col, dir: sort.col === col && sort.dir === "desc" ? "asc" : "desc" };
}

function onDocumentKey(e) {
  const step = e.target.matches?.(".rd") ? { ArrowLeft: -1, ArrowRight: 1 }[e.key] : 0;
  if (step) {
    e.preventDefault();
    const all = [...document.querySelectorAll("#match-report .rd")];
    all[all.indexOf(e.target) + step]?.click();
    return;
  }
  // Rows that open something act like buttons.
  if ((e.key === "Enter" || e.key === " ") && e.target.matches?.("tr[tabindex]")) { e.preventDefault(); e.target.click(); return; }
  if (e.key !== "Escape") return;
  if (!$("post-match-card").classList.contains("hidden")) closePostMatchCard();
}

document.addEventListener("DOMContentLoaded", () => {
  const on = (id, type, fn) => $(id).addEventListener(type, fn);
  restoreCoachRange();

  // Window frame
  for (const [id, method] of [["resize-top", "window.dragTop"], ["resize-tl", "window.dragTopLeft"], ["resize-tr", "window.dragTopRight"]])
    on(id, "mousedown", (e) => { if (e.button === 0) ipc(method); });
  const overControl = (t) => t?.closest?.("button, input, select, a");
  on("titlebar", "mousedown", (e) => { if (e.button === 0 && e.detail === 1 && !overControl(e.target)) ipc("window.drag"); });
  on("titlebar", "dblclick", (e) => { if (!overControl(e.target)) ipc("window.toggleMaximize"); });
  on("btn-win-tray", "click", () => { saveViewForResume(); ipc("window.tray"); });
  on("btn-win-min", "click", () => ipc("window.minimize"));
  on("btn-win-max", "click", () => ipc("window.toggleMaximize"));
  on("btn-win-close", "click", () => ipc("window.close"));

  const tabs = [...document.querySelectorAll(".tab[data-tab]")];
  tabs.forEach((btn, i) => {
    btn.addEventListener("click", () => switchTab(btn.dataset.tab));
    btn.addEventListener("keydown", (e) => {
      const step = { ArrowRight: 1, ArrowLeft: -1 }[e.key];
      if (!step) return;
      const next = tabs[(i + step + tabs.length) % tabs.length];
      next.focus();
      next.click();
    });
  });

  for (const id of ["sel-coach-player", "sel-coach-map", "sel-coach-limit"]) on(id, "change", () => refreshCoach());
  for (const id of ["sel-coach-range", "coach-from", "coach-to"]) on(id, "change", onCoachRangeChange);
  on("btn-reset-filters", "click", () => {
    $("sel-coach-map").value = "__all__";
    $("sel-coach-range").value = "all";
    onCoachRangeChange();
  });
  on("btn-scan-archive", "click", () => scanMatches());
  on("btn-reread", "click", () => scanMatches(true));
  on("btn-more-spots", "click", () => { state.showAllSpots = !state.showAllSpots; renderSpots(state.coachData.report); });
  on("toast", "click", () => $("toast").classList.add("hidden"));
  document.addEventListener("click", onDocumentClick);
  document.addEventListener("keydown", onDocumentKey);

  document.addEventListener("pointermove", (e) => {
    const plot = e.target.closest?.(".spark-plot");
    if (plot) showSparkTooltip(plot, e.clientX);
    else if (_activeSparkPlot) hideSparkTooltip();
  });
  document.addEventListener("scroll", hideSparkTooltip, true);

  bindLive();
  bindSettings();
  restoreViewAfterTray();
  refreshOverlayState();
  loadLiveHistory();
  refreshSetup().then(refreshCoach);
  ipc("coach.suite.ready").catch(() => {});
  setInterval(refreshOverlayState, 5000);
});
