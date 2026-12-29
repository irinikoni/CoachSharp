const COACH_METRIC_DOCS = {
  score: {
    title: "Score (CoachSharp rating)",
    scale: "~1.00 avg, 1.20+ strong",
    def: "CoachSharp's own rating, worked out from your demos. It uses KAST, ADR, kills and deaths per round, and how much you swung rounds (opening duels, trades, clutches, flash assists), so those count for more than late exit kills.",
    formula: "0.0073×KAST + 0.3591×KPR − 0.5329×DPR + 0.2372×SwingImpact + 0.0032×ADR + 0.1587",
    tips: [
      "Stay alive when you don't need to fight. Deaths cost the most rating.",
      "Trade your teammates to get KAST above 72%.",
      "Opening kills, trades and clutches count far more than exit kills.",
    ],
    getVal: (t) => t.rating,
    fmt: (v) => v.toFixed(2),
    classify: (v) => v >= 1.15 ? "ok" : v < 0.85 ? "err" : "",
    invert: false,
  },
  adr: {
    title: "ADR (average damage per round)",
    scale: "75–85 solid, 95+ strong",
    def: "Damage to enemies from guns, HEs and molotovs, divided by rounds. It counts even when a teammate gets the kill.",
    tips: [
      "Throw HEs and molotovs at common spots for early damage.",
      "Don't peek into two angles alone. Play with a teammate so you aren't left with 0 damage.",
    ],
    getVal: (t) => t.adr,
    fmt: (v) => v.toFixed(1),
    classify: (v) => v >= 90 ? "ok" : v < 65 ? "err" : "",
    invert: false,
  },
  kd: {
    title: "K/D Ratio",
    scale: "1.00 even, 1.20+ positive",
    def: "Kills divided by deaths in the matches shown. Read it with KAST and ADR, because eco kills and baiting can inflate it.",
    tips: [
      "On CT side, back off after your first kill.",
      "Hold off angles with a way out instead of wide swinging.",
    ],
    getVal: (t) => t.deaths > 0 ? t.kills / t.deaths : t.kills,
    fmt: (v) => v.toFixed(2),
    classify: (v) => v >= 1.15 ? "ok" : v < 0.85 ? "err" : "",
    invert: false,
  },
  kast: {
    title: "KAST %",
    scale: "68–72% avg, 75%+ strong",
    def: "Rounds where you got a kill or assist, survived, or were traded within 5 seconds.",
    tips: [
      "Stay close enough to be traded when you take map control.",
      "In a lost retake, save instead of dying.",
    ],
    getVal: (t) => t.kast_pct,
    fmt: (v) => `${v.toFixed(0)}%`,
    classify: (v) => v >= 74 ? "ok" : v < 60 ? "err" : "",
    invert: false,
  },
  hs: {
    title: "Headshot % (kills)",
    scale: "42–54% with rifles is typical",
    def: "Kills that ended with a headshot. Your Aim score and rank comparison only count rifles and pistols, so AWP and shotgun kills don't hurt you.",
    tips: [
      "Keep your crosshair at head height on door edges.",
      "Fire 2 or 3 bullets standing still before you spray.",
    ],
    getVal: (t) => t.hs_pct,
    fmt: (v) => `${v.toFixed(0)}%`,
    classify: (v) => v >= 48 ? "ok" : v < 28 ? "err" : "",
    invert: false,
  },
  strafe: {
    title: "Counter-Strafe %",
    scale: "Aim for 78% or more",
    def: "How often you had stopped when you fired, for rifles, snipers and most pistols. It counts your first 3 bullets and any later ones fired while moving. A shot counts as stopped when the game added no movement or jump inaccuracy.",
    tips: [
      "Tap the opposite strafe key before your first bullet.",
      "With a scoped AWP, stop completely before you shoot.",
    ],
    getVal: (t) => t.counter_strafe_pct,
    fmt: (v) => `${v.toFixed(0)}%`,
    classify: (v) => v >= 78 ? "ok" : v < 65 ? "err" : "",
    invert: false,
  },
  ttd: {
    title: "Time to damage (TTD)",
    scale: "Lower is better, aim for 520 ms or less",
    def: "Time from first seeing an enemy to your first hit on them. Shots fired while flashed don't count, and neither do waits over 850 ms on an enemy who hadn't seen you.",
    tips: [
      "Hold a little wider off corners so you click instead of flick.",
      "Warm up on moving bots before you queue.",
    ],
    getVal: (t) => t.ttd_ms,
    fmt: (v) => `${Math.round(v)}ms`,
    classify: (v) => v <= 420 ? "ok" : v >= 600 ? "err" : "",
    invert: true,
  },
  preaim: {
    title: "Pre-aim error (°)",
    scale: "Lower is better, under 6° is strong",
    def: "How far your crosshair was from the enemy's head when you could first see them. Enemies behind walls don't count.",
    tips: [
      "Keep your crosshair at head height as you clear each angle. Prefire maps help.",
      "If the Aim page says you aim low or high, practice on teammates' head height.",
    ],
    getVal: (t) => t.crosshair_err_deg,
    fmt: (v) => `${v.toFixed(1)}°`,
    classify: (v) => v <= 6 ? "ok" : v >= 12 ? "err" : "",
    invert: true,
  },
  aim: {
    title: "Aim score (0–100)",
    scale: "80+ is strong, under 40 needs work",
    def: "How well you start a fight: headshots, accuracy on bullets 1 to 3, pre-aim and time to damage. Spam through smoke isn't counted.",
    formula: "RoleHS%×0.78 + BurstAcc%×1.25 + clamp((14−PreAim°)×2.2, −16..21) + clamp((600−TTD)/18, −16..17)",
    tips: [
      "Land your first 3 bullets. That raises Aim the most.",
      "Better crosshair placement improves pre-aim and time to damage together.",
    ],
    getVal: (t) => t.accuracy_pct,
    fmt: (v) => `${v.toFixed(1)}% acc`,
    classify: (v) => v >= 24 ? "ok" : v < 15 ? "err" : "",
    invert: false,
    matchLabel: "Recent accuracy",
  },
  movement: {
    title: "Movement score (0–100)",
    scale: "80+ is strong, under 40 needs work",
    def: "Mostly your counter-strafing. You lose points for crouching on your first bullets too often and for dying with your knife out.",
    formula: "curve(CounterStrafe%) − CrouchCommitPenalty − KnifeOutPenalty",
    tips: [
      "Stop before your first bullet and stay standing for three, so you can strafe back to cover.",
      "Have your gun out before you turn a corner you haven't cleared.",
    ],
    getVal: (t) => t.counter_strafe_pct,
    fmt: (v) => `${v.toFixed(0)}%`,
    classify: (v) => v >= 78 ? "ok" : v < 65 ? "err" : "",
    invert: false,
    matchLabel: "Recent counter-strafing",
  },
  spray: {
    title: "Spray score (0–100)",
    scale: "80+ is strong, under 40 needs work",
    def: "Accuracy from bullet 4 on, and how often you finish a fight after landing the first hit. Spam through smoke isn't counted.",
    formula: "clamp(SprayAcc%×2.85 + BurstAcc%×0.45 + FirstHitConvBonus, 0..100)",
    tips: [
      "The Aim page shows where your pull-down differs from the ideal, bullet by bullet.",
      "If you hit first and still lose, start pulling down sooner.",
    ],
    getVal: (t) => t.spray_acc_pct,
    fmt: (v) => `${v.toFixed(1)}%`,
    classify: (v) => v >= 25 ? "ok" : v < 15 ? "err" : "",
    invert: false,
    matchLabel: "Recent spray accuracy",
  },
  utility: {
    title: "Utility score (0–100)",
    scale: "80+ is strong, under 40 needs work",
    def: "Counted per 24 rounds, so short and long games compare fairly. Blinding enemies, grenade damage, smokes and flash assists add points. Blinding teammates and dying with grenades take them away.",
    formula: "32 + Blind24×1.55 + Dmg24×0.22 + Smokes24×0.85 + FlashAst24×3.8 + Eff − TeamBlind24×4.2 − Unused/D×7.5",
    tips: [
      "Throw your smokes and molotovs before you take even fights.",
      "Pop flash over your teammate's shoulder. They get the kill and aren't blinded.",
    ],
    getVal: (t) => t.util_dmg || 0,
    fmt: (v) => `${Math.round(v)} dmg`,
    classify: (v) => v >= 70 ? "ok" : v < 25 ? "err" : "",
    invert: false,
    matchLabel: "Recent utility damage",
  },
  opening: {
    title: "Opening score (0–100)",
    scale: "80+ is strong, under 40 needs work",
    def: "Your first fights of each round. 65 is average. Taking more of them and entering on T side raise it.",
    formula: "65 + (SmoothedWR% − 50)×1.35 + InvolvementBonus + TEntryBonus",
    tips: [
      "On CT side, don't go looking for a fight when your setup already favors you.",
      "On T side, peek off a flash or with a teammate.",
    ],
    getVal: (t) => {
      const tot = (t.opening_wins || 0) + (t.opening_losses || 0);
      return tot > 0 ? (t.opening_wins * 100) / tot : null;
    },
    fmt: (v) => `${v.toFixed(0)}% WR`,
    classify: (v) => v >= 55 ? "ok" : v < 40 ? "err" : "",
    invert: false,
    matchLabel: "Recent opening duels won",
  },
  teamplay: {
    title: "Teamplay score (0–100)",
    scale: "80+ is strong, under 40 needs work",
    def: "KAST, trade kills and flash assists, minus deaths nobody could trade. Dying as the last player alive doesn't count against you.",
    formula: "KAST%×0.98 + TradeKills24×3.0 + FlashAst24×1.8 − max(0, UntradedTradeable% − 58)×0.55",
    tips: [
      "Stay 8 to 12 m from a teammate in contested areas.",
      "Say you're swinging a second before you do.",
    ],
    getVal: (t) => t.kast_pct,
    fmt: (v) => `${v.toFixed(0)}% KAST`,
    classify: (v) => v >= 74 ? "ok" : v < 60 ? "err" : "",
    invert: false,
    matchLabel: "Recent KAST",
  },
};

/* Resolve the Coach date-range picker to unix-second bounds in local time (null = open end). */
function coachRangeBounds() {
  const preset = $("sel-coach-range").value;
  const now = new Date();
  const sod = (d) => new Date(d.getFullYear(), d.getMonth(), d.getDate());
  const secs = (d) => Math.floor(d.getTime() / 1000);
  const daysBack = (n) => { const d = sod(now); d.setDate(d.getDate() - (n - 1)); return d; };
  switch (preset) {
    case "today": return { from: secs(sod(now)), to: null };
    case "week": { const d = sod(now); d.setDate(d.getDate() - ((d.getDay() + 6) % 7)); return { from: secs(d), to: null }; }
    case "month": return { from: secs(new Date(now.getFullYear(), now.getMonth(), 1)), to: null };
    case "lastmonth": return {
      from: secs(new Date(now.getFullYear(), now.getMonth() - 1, 1)),
      to: secs(new Date(now.getFullYear(), now.getMonth(), 1)) - 1,
    };
    case "year": return { from: secs(new Date(now.getFullYear(), 0, 1)), to: null };
    case "custom": {
      const f = $("coach-from").value, t = $("coach-to").value;
      const parse = (v, end) => {
        if (!v) return null;
        const [y, m, d] = v.split("-").map(Number);
        return secs(end ? new Date(y, m - 1, d, 23, 59, 59) : new Date(y, m - 1, d));
      };
      return { from: parse(f, false), to: parse(t, true) };
    }
    default: {
      const m = /^(\d+)d$/.exec(preset);
      return m ? { from: secs(daysBack(parseInt(m[1], 10))), to: null } : { from: null, to: null };
    }
  }
}

function onCoachRangeChange() {
  const custom = $("sel-coach-range").value === "custom";
  $("coach-custom-range").classList.toggle("hidden", !custom);
  try {
    localStorage.setItem("coachRange", JSON.stringify({
      preset: $("sel-coach-range").value, from: $("coach-from").value, to: $("coach-to").value,
    }));
  } catch { /* storage unavailable */ }
  refreshCoach();
}

function restoreCoachRange() {
  try {
    const saved = JSON.parse(localStorage.getItem("coachRange") || "null");
    if (!saved) return;
    const sel = $("sel-coach-range");
    if ([...sel.options].some((o) => o.value === saved.preset)) sel.value = saved.preset;
    $("coach-from").value = saved.from || "";
    $("coach-to").value = saved.to || "";
    $("coach-custom-range").classList.toggle("hidden", sel.value !== "custom");
  } catch { /* ignore corrupt state */ }
}

let _coachSeq = 0;
async function refreshCoach() {
  const seq = ++_coachSeq; // a slow answer for older filters must not replace a newer one
  const range = coachRangeBounds();
  try {
    const data = await ipc("coach.overview", {
      steamid64: $("sel-coach-player").value || "",
      map: $("sel-coach-map").value || "__all__",
      limit: parseInt($("sel-coach-limit").value || "25", 10),
      from: range.from,
      to: range.to,
    });
    if (seq !== _coachSeq) return;
    // A date filter kept from last time ("Today") must not make the app start empty.
    const first = state.coachData === null;
    if (first && !data.report?.match_count && data.players?.length && $("sel-coach-range").value !== "all") {
      $("sel-coach-range").value = "all";
      onCoachRangeChange();
      return;
    }
    state.coachData = data;
    state.matchDetail = null; // the open report may have newer numbers now
    renderCoach(data);
    recordBaselineMatches(data);
  } catch (e) {
    if (seq === _coachSeq) toast(`Couldn't load your stats: ${e.message}`, 4500, "err");
  }
}

function renderCoach(data) {
  const players = data.players || [];
  const playerSel = $("sel-coach-player");
  playerSel.innerHTML = players.map((p) => `<option value="${esc(p.steamid64)}">${esc(p.name)}${p.is_local ? " (you)" : ""}</option>`).join("");
  if (data.steamid64) playerSel.value = data.steamid64;
  $("sel-coach-map").innerHTML = `<option value="__all__">All maps</option>` +
    (data.available_maps || []).map((m) => `<option value="${esc(m.map)}">${esc(m.label)} (${m.matches})</option>`).join("");
  $("sel-coach-map").value = data.map_filter || "__all__";
  renderPage();
}

function sortCoachRows(rows, col, dir) {
  if (!col) return rows;
  const mult = dir === "asc" ? 1 : -1;
  return rows.slice().sort((a, b) => {
    const va = a[col], vb = b[col];
    if (typeof va === "string" || typeof vb === "string") return String(va || "").localeCompare(String(vb || "")) * mult;
    return (Number(va ?? -Infinity) - Number(vb ?? -Infinity)) * mult;
  });
}

/** A header cell that sorts when clicked or activated with the keyboard. */
function sortTh(attr, sort, [key, label, isNum, title]) {
  const cls = [isNum && "num", sort.col === key && "sort-on"].filter(Boolean).join(" ");
  if (!key) return `<th class="${cls}">${esc(label)}</th>`;
  const aria = sort.col === key ? ` aria-sort="${sort.dir === "asc" ? "ascending" : "descending"}"` : "";
  return `<th class="${cls}"${aria}><button class="th-sort" type="button" data-${attr}="${esc(key)}"${title ? ` title="${esc(title)}"` : ""}>${esc(label)}${sort.col === key ? (sort.dir === "asc" ? " ▴" : " ▾") : ""}</button></th>`;
}

/** Number with a thin bar under it. */
function barCell(text, val, max) {
  const pct = max > 0 ? Math.max(0, Math.min(100, (val / max) * 100)) : 0;
  return `<td class="num cell-bar">${text}<span class="bar"><i style="width:${pct.toFixed(0)}%"></i></span></td>`;
}

/* ==================== OVERVIEW ==================== */
const KPIS = [
  ["score", "Score", (r) => num(r.local_score, 2), (r) => r.local_score],
  ["kd", "K/D", (r) => num(r.kd, 2), (r) => r.kd],
  ["adr", "Damage/round", (r) => num(r.adr, 0), (r) => r.adr],
  ["kast", "KAST", (r) => num(r.kast_pct, 0, "%"), (r) => r.kast_pct],
  ["hs", "Headshots", (r) => num(r.hs_pct, 0, "%"), (r) => r.hs_pct],
  ["strafe", "Stopped to shoot", (r) => num(r.counter_strafe_pct, 0, "%"), (r) => r.counter_strafe_pct],
  ["ttd", "Time to damage", (r) => num(r.avg_ttd_ms, 0, " ms"), (r) => r.avg_ttd_ms],
  ["preaim", "Pre-aim error", (r) => num(r.avg_crosshair_err_deg, 1, "°"), (r) => r.avg_crosshair_err_deg],
];

function kpiNote(key, value) {
  if (value == null || !Number.isFinite(value)) return "";
  return { ok: `<span class="good">Strong</span>`, err: `<span class="bad">Needs work</span>` }[COACH_METRIC_DOCS[key].classify(value)] || `<span class="meta-text">Average</span>`;
}

function renderOverview(r) {
  const data = state.coachData;
  const day = (ts) => new Date(ts * 1000).toLocaleDateString("en-GB", { day: "numeric", month: "short", year: "numeric" });
  const span = data.first_played_at ? `, ${day(data.first_played_at)} to ${day(data.last_played_at)}` : "";
  const total = data.range_total > r.match_count ? ` of ${data.range_total}` : "";
  $("coach-meta").textContent = `${r.match_count}${total} ${r.match_count === 1 ? "match" : "matches"}, ${r.rounds_played} rounds${span}`;

  const s = data.latest_session;
  $("home-session-strip").textContent = s?.matches
    ? `Last session: ${s.wins} won, ${s.losses} lost, score ${num(s.avg_rating, 2)}.${s.best_map ? ` Best map: ${s.best_map}.` : ""}`
    : "";

  const stale = data.reread_count || 0;
  $("reread-notice").classList.toggle("hidden", !stale || rereadDone());
  $("reread-text").textContent = `${plural(stale, "match", "matches")} added with an older version ${stale === 1 ? "is" : "are"} missing newer details, such as how each round ended.`;

  _sparkStore.clear();
  const cards = (r.cards || []).slice().sort((a, b) => a.score - b.score);
  if (!COACH_METRIC_DOCS[state.coachActiveMetric]) state.coachActiveMetric = cards[0]?.id || "score";
  $("coach-cards").innerHTML = cards.map((c) => {
    const change = c.delta ? `<span class="${c.delta > 0 ? "good" : "bad"}" title="Compared with your matches before">${c.delta > 0 ? "Up" : "Down"} ${Math.abs(c.delta)}</span>` : "";
    return `<button class="row-btn" type="button" data-metric="${esc(c.id)}"><b>${esc(c.label)}</b><span class="val">${c.score}</span><span class="bar"><i style="width:${c.score}%"></i></span><span class="note">${change}</span><small>${facts(skillFact(c))}</small></button>`;
  }).join("");
  $("coach-kpis").innerHTML = KPIS.map(([key, label, text, raw]) => `<button class="row-btn plain" type="button" data-metric="${key}"><b>${label}</b><span class="val">${text(r)}</span><span class="note">${kpiNote(key, raw(r))}</span></button>`).join("");

  renderSpots(r);
  renderMetricDetail();
  const tr = r.trends || [];
  renderRecentMatches(tr.slice(-5).reverse());
}

// After one full read, whatever is left really ended that way (a surrender), so stop asking.
function rereadDone() {
  try { return localStorage.getItem("rereadDone2") === "1"; } catch { return false; }
}

/** The host's short fact in full words: "59%" alone says nothing. */
const SKILL_FACTS = {
  aim: ["% HS", "% headshots"], movement: ["%", "% of shots fired standing still"], spray: ["%", "% of bullets hit, from the fourth on"],
  opening: ["% WR", "% of opening duels won"], teamplay: ["% KAST", "% of rounds with a kill, assist, survival or trade"], utility: [" dmg/24r", " grenade damage per 24 rounds"],
};
function skillFact(c) {
  const text = String(c.primary || ""), [short, full] = SKILL_FACTS[c.id] || [];
  return short && text.endsWith(short) ? text.slice(0, -short.length) + full : text;
}

const SPOTS_SHOWN = 3;
/** The biggest problems first, each with what to do about it. */
function renderSpots(r) {
  const rank = { critical: 0, warn: 1 };
  const spots = (r.weak_spots || []).slice().sort((a, b) => (rank[a.severity] ?? 2) - (rank[b.severity] ?? 2));
  const [first, ...rest] = spots;
  const art = mapArtFileForMap((r.trends || []).at(-1)?.map) || "maps/de_mirage.webp";
  const own = OWN_PRACTICE[first?.id];
  $("coach-lesson").innerHTML = `<div class="match-hero lesson"><div class="art" style="background-image:url('${esc(art)}')"></div><div>
    <p class="meta-text">${first ? "Work on this next" : "Nothing big to fix"}</p><h1>${first ? esc(first.title) : "Keep playing like this"}</h1>
    ${first ? `<p>${esc(first.advice)}</p><p class="lesson-goal">Now ${facts(first.metric)}, goal ${facts(first.target)}</p>
    <div class="bar-group">${own ? `<button class="btn btn-primary" type="button" data-practice="${own[0]}">${own[1]}</button>` : ""}${drillLinks(first)}</div>` : ""}</div></div>`;
  const shown = state.showAllSpots ? rest : rest.slice(0, SPOTS_SHOWN);
  const more = $("btn-more-spots");
  $("more-spots-part").classList.toggle("hidden", !rest.length);
  more.classList.toggle("hidden", rest.length <= SPOTS_SHOWN);
  more.textContent = state.showAllSpots ? "Show fewer" : `Show all ${rest.length}`;
  $("coach-weak-spots").innerHTML = shown.map((w) => spotHtml(w)).join("");
}

/** Links to practice maps and videos for one weak spot. */
function drillLinks(w) {
  return (w.drills || []).map((d) => `<a href="#" data-open-url="${esc(d.url)}" title="${esc(`${d.name}. ${d.focus}`)}">${esc(String(d.name || "").replace(/\s*\([^)]*\)/g, "").split(/\s+[—–-]\s+/)[0])}</a>`).join("");
}

/** Weak spots the Mechanics page can train itself: id to practice mode and its name. */
const OWN_PRACTICE = {
  counter_strafe: ["strafe", "Stopping practice"],
  spray_control: ["practice", "Spray practice"],
  ttd: ["duel", "Duel practice"],
  duel_conversion: ["duel", "Duel practice"],
};

function startPractice(mode) {
  state.coachSprayMode = mode;
  switchTab("mechanics");
}

function spotHtml(w) {
  const own = OWN_PRACTICE[w.id];
  const cls = w.severity === "critical" ? "bad" : w.severity === "warn" ? "warn" : "";
  return `<div class="spot">
    <div class="spot-top"><span class="spot-title">${esc(w.title)}</span><span class="spot-num"><span class="${cls}">${facts(w.metric)}</span> <span class="meta-text">goal ${facts(w.target)}</span></span></div>
    <div>${esc(w.advice)}</div>
    ${own || (w.drills || []).length ? `<div class="spot-drills"><span class="meta-text">Practice</span>${own ? `<button class="link-btn own" type="button" data-practice="${own[0]}">${own[1]} here</button>` : ""}${drillLinks(w)}</div>` : ""}
  </div>`;
}

function toggleMetric(key) {
  state.coachActiveMetric = key;
  hideSparkTooltip();
  renderMetricDetail();
}

/** What the picked number means, how it went lately, and how to improve it. */
function renderMetricDetail() {
  const el = $("coach-metric-detail");
  const key = state.coachActiveMetric;
  const r = state.coachData?.report;
  const doc = COACH_METRIC_DOCS[key];
  document.querySelectorAll("[data-metric]").forEach((b) => b.setAttribute("aria-pressed", String(b.dataset.metric === key)));
  if (!doc || !r) { el.innerHTML = ""; return; }
  const name = (r.cards || []).find((c) => c.id === key)?.label || KPIS.find((k) => k[0] === key)?.[1] || doc.title;
  el.innerHTML = `<h2>${esc(name)}</h2><p>${esc(doc.def)}</p><p class="meta-text">${esc(doc.scale)}</p>
    <h3 class="sub-head">${esc(doc.matchLabel || "Match by match")}</h3>${buildSparklinePlot(r.trends || [], doc.getVal, doc.fmt, Boolean(doc.invert), doc.matchLabel || doc.title)}
    <h3 class="sub-head">How to improve</h3><ul>${doc.tips.map((t) => `<li>${esc(t)}</li>`).join("")}</ul>
    ${doc.formula ? `<p class="formula">Formula: ${esc(doc.formula)}</p>` : ""}`;
}

/* ==================== MATCHES ==================== */
function mapArtFileForMap(label) {
  const clean = String(label || "").trim().toLowerCase().replace(/\s+/g, "").replace("dustii", "dust2");
  const key = [clean, `de_${clean}`, `cs_${clean}`].find((k) => CS2_RADARS[k]);
  return key ? `maps/${key}.webp` : null;
}

/** Best round of each match, from the kills on the radar: match id to kill count. */
function bestRounds(points) {
  const rounds = new Map(), best = new Map();
  for (const p of points || []) {
    if (p.k !== "k" || !p.mid || !p.r) continue;
    const id = `${p.mid}:${p.r}`;
    const n = (rounds.get(id) || 0) + 1;
    rounds.set(id, n);
    if (n > (best.get(p.mid) || 0)) best.set(p.mid, n);
  }
  return best;
}

/** The last matches on Home: map art behind the row, result on the left edge. */
function renderRecentMatches(rows) {
  const roles = state.coachData.match_roles || {};
  $("recent-matches").innerHTML = rows.map((t) => {
    const art = mapArtFileForMap(t.map);
    const role = roles[t.match_id]?.label;
    const stat = (value, label) => `<span><b>${value}</b> ${label}</span>`;
    return `<button class="recent" type="button" data-open-match="${esc(t.match_id)}"><span class="map-thumb"${art ? ` style="background-image:url('${esc(art)}')"` : ""}></span>
      <span class="recent-top"><span class="recent-map">${esc(t.map)}</span><span class="${t.won ? "good" : "bad"}">${t.won ? "Won" : "Lost"}</span><span class="meta-text">${esc(fmtShortMatchDate(t.played_at_utc))}${role ? `, ${esc(role)}` : ""}</span></span>
      <span class="recent-stats">${stat(`${t.kills}/${t.deaths}/${t.assists}`, "K/D/A")}${stat(num(t.rating, 2), "score")}${stat(num(t.adr, 0), "damage per round")}</span>
    </button>`;
  }).join("");
}

const MATCH_COLS = [
  ["map", "Map"], ["won", "Result"], ["kills", "K / D / A", true], ["rating", "Score", true], ["adr", "Damage/round", true], ["kast_pct", "KAST", true],
  ["hs_pct", "Headshots", true], ["counter_strafe_pct", "Stopped", true, "How often you had stopped when you fired"],
  ["ttd_ms", "Time to dmg", true], ["crosshair_err_deg", "Pre-aim", true],
];

function renderMatchTable(table, rows) {
  const best = bestRounds(state.coachData.report.heatmap_points);
  const roles = state.coachData.match_roles || {};
  table.innerHTML = `<thead><tr>${MATCH_COLS.map((c) => sortTh("match-sort", state.matchSort, c)).join("")}<th>Best round</th></tr></thead>
    <tbody>${rows.map((t) => {
      const art = mapArtFileForMap(t.map);
      const k = best.get(t.match_id) || 0;
      const role = roles[t.match_id]?.label;
      return `<tr class="is-link" tabindex="0" data-open-match="${esc(t.match_id)}" aria-label="Open the report for ${esc(t.map)}, ${esc(fmtShortMatchDate(t.played_at_utc))}">
        <td><span class="map-cell"><span class="map-thumb"${art ? ` style="background-image:url('${esc(art)}')"` : ""}></span><span><b>${esc(t.map)}</b><span class="cell-sub">${esc(fmtShortMatchDate(t.played_at_utc))}</span></span></span></td>
        <td><span class="result ${t.won ? "good" : "bad"}">${t.won ? "Won" : "Lost"}</span>${role ? `<span class="cell-sub">${esc(role)}</span>` : ""}</td>
        <td class="num">${t.kills} / ${t.deaths} / ${t.assists}</td>
        <td class="num"><strong>${num(t.rating, 2)}</strong></td>
        <td class="num">${num(t.adr)}</td>
        <td class="num">${num(t.kast_pct, 0, "%")}</td>
        <td class="num">${num(t.hs_pct, 0, "%")}</td><td class="num">${num(t.counter_strafe_pct, 0, "%")}</td><td class="num">${num(t.ttd_ms, 0, " ms")}</td><td class="num">${num(t.crosshair_err_deg, 1, "°")}</td>
        <td>${k >= 5 ? `<span class="warn">Ace</span>` : k >= 3 ? `${k} kills` : ""}</td>
      </tr>`;
    }).join("")}</tbody>`;
}

function renderMatchesPage(r) {
  const rows = (r.trends || []).slice().reverse();
  if (!state.openMatchId && rows.length) state.openMatchId = rows[0].match_id;
  let day = "";
  $("coach-rail").innerHTML = `<button class="rail-all" type="button" data-all-matches ${state.matchList ? `aria-current="true"` : ""}>All matches</button>` + rows.map((t) => {
    const when = fmtShortMatchDate(t.played_at_utc), head = when !== day ? `<h2>${esc(when)}</h2>` : "", art = mapArtFileForMap(t.map);
    day = when;
    return `${head}<button class="rail-item" type="button" data-open-match="${esc(t.match_id)}" ${!state.matchList && t.match_id === state.openMatchId ? `aria-current="true"` : ""}>
      <span class="thumb"${art ? ` style="background-image:url('${esc(art)}')"` : ""}></span><b>${esc(t.map)}</b><span class="res ${t.won ? "" : "lost"}">${t.won ? "Won" : "Lost"}</span><small>${plural(t.kills, "kill")}, score ${num(t.rating, 2)}</small></button>`;
  }).join("");
  $("all-matches").classList.toggle("hidden", !state.matchList);
  $("match-report").classList.toggle("hidden", state.matchList);
  if (!state.matchList) { loadMatchReport(); return; }
  setLookMap("");
  const won = rows.filter((t) => t.won).length;
  $("matches-sub").textContent = `${won} won, ${rows.length - won} lost. Pick a match to see what happened.`;
  renderMatchTable($("overview-matches-table"), sortCoachRows(rows, state.matchSort.col, state.matchSort.dir));
}

/* ==================== AIM ==================== */
function renderMechanicsView(r) {
  renderCoachSpray();
  if (r) renderMechanicsStats(r);
}

function renderMechanicsStats(r) {
  const cols = [
    ["weapon", "Weapon"], ["kills", "Kills", true], ["shots", "Shots", true], ["accuracy_pct", "Accuracy", true],
    ["hs_pct", "Headshots", true], ["spray_acc_pct", "Spray", true, "Accuracy from bullet 4 on"], ["counter_strafe_pct", "Stopped", true, "How often you had stopped when you fired"],
  ];
  $("mech-weapons-head").innerHTML = `<tr>${cols.map((c) => sortTh("wpn-sort", state.weaponSort, c)).join("")}</tr>`;
  const weapons = sortCoachRows(r.weapons || [], state.weaponSort.col, state.weaponSort.dir);
  const maxKills = Math.max(1, ...weapons.map((w) => w.kills || 0));
  $("mech-weapons-body").innerHTML = weapons.map((w) => {
    const spray = Array.isArray(w.spray_pattern) && w.spray_pattern.length > 0;
    return `<tr${spray ? ` class="row-pick" tabindex="0" data-jump-spray="${esc(w.weapon)}"` : ""}>
      <td><span class="wpn-chip">${csWeaponIcon(w.weapon)}<strong>${esc(csWeaponName(w.weapon))}</strong></span></td>
      ${barCell(w.kills, w.kills, maxKills)}
      <td class="num">${w.shots}</td>
      ${barCell(num(w.accuracy_pct, 1, "%"), w.accuracy_pct, 60)}
      ${barCell(num(w.hs_pct, 0, "%"), w.hs_pct, 100)}
      <td class="num">${num(w.spray_acc_pct, 1, "%")}</td>
      <td class="num">${num(w.counter_strafe_pct, 0, "%")}</td>
    </tr>`;
  }).join("") || `<tr><td colspan="7" class="meta-text">No weapon data in these matches.</td></tr>`;
  $("mech-weapons-body").querySelectorAll("[data-jump-spray]").forEach((tr) => tr.addEventListener("click", () => {
    state.coachSprayWeapon = tr.dataset.jumpSpray;
    state.coachSprayMode = "analysis";
    renderCoachSpray();
    $("main-scroll").scrollTo({ top: 0, behavior: "smooth" });
  }));

  const pitch = r.avg_crosshair_pitch_deg;
  const parts = [["Head", r.hit_head_pct], ["Chest", r.hit_chest_pct], ["Stomach", r.hit_stomach_pct], ["Arms and legs", r.hit_limb_pct]];
  $("coach-breakdowns").innerHTML = `
    <div class="hit-bar" role="img" aria-label="${parts.map(([l, v]) => `${l} ${num(v)}%`).join(", ")}">${parts.map(([, v]) => `<i style="flex:${Math.max(0, v || 0)}"></i>`).join("")}</div>
    <div class="hit-key">${parts.map(([l, v]) => `<span>${l} <b>${num(v, 0, "%")}</b></span>`).join("")}</div>
    ${pitch != null && Math.abs(pitch) > 1.5 ? `<p class="warn">You usually aim ${Math.abs(pitch).toFixed(1)}° too ${pitch < 0 ? "low" : "high"}.</p>` : ""}
    <table class="hl-table"><thead><tr><th>Distance</th><th class="num">Kills</th><th class="num">Deaths</th><th class="num">K/D</th></tr></thead>
      <tbody>${(r.ranges || []).map((g) => `<tr><td>${esc(g.band)}</td><td class="num">${g.kills}</td><td class="num">${g.deaths}</td><td class="num"><strong class="${g.kd >= 1.15 ? "good" : g.kd < 0.85 ? "bad" : ""}">${num(g.kd, 2)}</strong></td></tr>`).join("")}</tbody></table>`;
  renderCoachBenchmarks(r, $("mech-benchmarks-wrap"));
}
