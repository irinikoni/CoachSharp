/* Tactics pages, rank comparison and the map radar. */

const COACH_BENCHMARKS = [
  { key: "adr", label: "Damage per round", unit: "", higherBetter: true, tiers: [62, 74, 84, 96], get: (r) => r.adr },
  { key: "kast", label: "KAST", unit: "%", higherBetter: true, tiers: [62, 68, 73, 78], get: (r) => r.kast_pct },
  { key: "hs", label: "Headshots, rifles and pistols", unit: "%", higherBetter: true, tiers: [36, 44, 51, 58], get: (r) => r.rifle_hs_pct ?? r.hs_pct },
  { key: "strafe", label: "Stopped when shooting", unit: "%", higherBetter: true, tiers: [62, 72, 80, 88], get: (r) => r.counter_strafe_pct },
  { key: "spray", label: "Spray accuracy", unit: "%", higherBetter: true, tiers: [16, 22, 28, 34], get: (r) => r.spray_acc_pct },
  { key: "ttd", label: "Time to damage", unit: "ms", higherBetter: false, tiers: [620, 530, 460, 390], get: (r) => r.avg_ttd_ms },
  { key: "preaim", label: "Pre-aim error", unit: "°", higherBetter: false, tiers: [12.5, 9.5, 7.0, 5.0], get: (r) => r.avg_crosshair_err_deg },
  { key: "util", label: "Grenade damage per 24 rounds", unit: "", higherBetter: true, tiers: [30, 52, 76, 105], get: (r) => r.rounds_played > 0 ? ((r.utility ? (r.utility.he_damage + r.utility.fire_damage) : (r.util_dmg_per_match * r.match_count)) * 24) / r.rounds_played : r.util_dmg_per_match },
];
const BENCH_LABELS = ["Silver / Nova", "MG / DMG", "LE / FACEIT 6", "FACEIT 10+"];

function renderCoachExtraTab(tab, r, wrap) {
  ({ sides: renderCoachSidesAndEcon, trades: renderCoachTradesAndClutch, discipline: renderCoachDiscipline, utility: renderCoachUtility }[tab])(r, wrap);
}

function adviceHtml(text) {
  return `<div class="notice advice"><span><strong>Try this:</strong> ${esc(text)}</span></div>`;
}
function linesHtml(rows) {
  return rows.map(([label, value, note, cls]) => statLine(label, value, note, cls)).join("");
}
const NO_ROWS = (cols, text) => `<tr><td colspan="${cols}" class="meta-text">${text}</td></tr>`;

function renderCoachSidesAndEcon(r, wrap) {
  const ct = r.side_ct, t = r.side_t, econ = r.econ || [];
  const sideRow = (s) => `<tr>
      <td><span class="side-${s.side.toLowerCase()}">${esc(s.side)}</span></td><td class="num">${s.rounds}</td>
      ${barCell(num(s.win_pct, 0, "%"), s.win_pct, 100)}
      <td class="num">${num(s.kd, 2)}</td><td class="num">${num(s.adr)}</td><td class="num">${num(s.kast_pct, 0, "%")}</td><td class="num">${num(s.opening_wr, 0, "%")}</td>
    </tr>`;
  const band = (start) => econ.find((e) => String(e.band || "").startsWith(start));
  const antiEco = band("Anti-Eco"), pistol = band("Pistol"), even = band("Even buys");
  let tip = "";
  if (antiEco && antiEco.deaths >= 4 && antiEco.kd < 1.6) {
    tip = `Your K/D against eco buys is only ${antiEco.kd.toFixed(2)}, with ${antiEco.deaths} deaths while holding a rifle. Hold long angles and don't swing into pistols up close.`;
  } else if (pistol && pistol.kills + pistol.deaths >= 6 && pistol.kd < 0.8) {
    tip = `Your pistol-round K/D is ${pistol.kd.toFixed(2)}. Tap slower in rounds 1 and 13 so each shot is accurate.`;
  } else if (ct && t && ct.rounds >= 10 && t.rounds >= 10) {
    const gap = ct.adr - t.adr;
    if (gap <= -12) tip = `You do ${Math.abs(gap).toFixed(0)} less damage per round on CT side. Hold angles you can fall back from and throw grenades early to delay them.`;
    else if (gap >= 12) tip = `You do ${gap.toFixed(0)} less damage per round on T side. Peek off a teammate's flash instead of swinging dry.`;
    else tip = `Your CT and T sides are close, ${Math.abs(gap).toFixed(0)} damage per round apart.${even && even.deaths > 0 ? ` With equal buys your K/D is ${even.kd.toFixed(2)}.` : ""}`;
  }
  wrap.innerHTML =
    reportSection("CT and T side", `<table class="hl-table">
      <thead><tr><th>Side</th><th class="num">Rounds</th><th class="num">Won</th><th class="num">K/D</th><th class="num">Damage/round</th><th class="num">KAST</th><th class="num">Opening duels won</th></tr></thead>
      <tbody>${[ct, t].filter(Boolean).map(sideRow).join("") || NO_ROWS(7, "Read your demos again in Settings to see your sides.")}</tbody></table>`) +
    reportSection("Fights by buy", `<table class="hl-table">
      <thead><tr><th>Buy</th><th class="num">Kills</th><th class="num">Deaths</th><th class="num">K/D</th><th class="num">Damage</th></tr></thead>
      <tbody>${econ.map((e) => `<tr><td>${esc(e.band)}</td><td class="num">${e.kills}</td><td class="num">${e.deaths}</td><td class="num"><strong>${num(e.kd, 2)}</strong></td><td class="num">${e.damage}</td></tr>`).join("") || NO_ROWS(5, "No buy data yet.")}</tbody></table>`,
      r.eco_adjusted_rating != null ? `<span class="meta-text">Score without the easy eco kills: ${num(r.eco_adjusted_rating, 2)} (normally ${num(r.local_score, 2)})</span>` : "") +
    (tip ? adviceHtml(tip) : "");
}

function renderCoachTradesAndClutch(r, wrap) {
  const td = r.trade_detail || {}, pos = r.positioning || {}, tiers = r.clutch_tiers || [];
  const dist = pos.avg_mate_dist_m, crossfire = pos.crossfire_pct ?? 0, traded = td.death_traded_pct ?? 0;
  const tip = dist != null && dist > 13
    ? `Your nearest teammate is ${dist.toFixed(0)} m away when you die. Stay 8 to 12 m apart so they can trade you.`
    : crossfire >= 28
      ? `${crossfire.toFixed(0)}% of your deaths are to two or more enemies. Clear one angle at a time, or smoke one off before you swing.`
      : traded < 24 && (td.total_deaths ?? 0) >= 10
        ? `Only ${traded.toFixed(0)}% of your deaths get traded. Call it a second before you swing.`
        : "Your spacing is good. Keep swinging together.";
  wrap.innerHTML =
    reportSection("Trades and positioning", linesHtml([
      ["Trade kills", td.trade_kills ?? 0, td.avg_trade_ms != null ? `${(td.avg_trade_ms / 1000).toFixed(1)} s after your teammate died, on average` : ""],
      ["Your deaths that got traded", `${traded.toFixed(0)}%`, `${td.deaths_traded ?? 0} of ${td.total_deaths ?? 0}, clutches not counted`],
      ["Distance to a teammate when you die", num(dist, 0, " m"), "8 to 12 m is good"],
      ["Died to 2 or more enemies at once", pos.crossfire_deaths ?? 0, `${crossfire.toFixed(0)}% of your deaths`],
    ])) +
    reportSection("Clutches", `<table class="hl-table">
      <thead><tr><th>Situation</th><th class="num">Tries</th><th class="num">Won</th><th class="num">Saved</th><th class="num">Win rate</th></tr></thead>
      <tbody>${tiers.map((c) => `<tr><td>${esc(c.tier)}</td><td class="num">${c.attempts}</td><td class="num">${c.wins}</td><td class="num">${c.saves ?? 0}</td>${barCell(num(c.win_pct, 0, "%"), c.win_pct, 100)}</tr>`).join("") || NO_ROWS(5, "No clutches yet.")}</tbody></table>`,
      `<span class="meta-text">${num(r.clutch_wr, 0, "%")} won overall</span>`) +
    adviceHtml(tip);
}

function renderCoachDiscipline(r, wrap) {
  const d = r.discipline || {};
  const score = d.score ?? 0;
  const pct = (v, digits = 0) => num(v ?? 0, digits, "%");
  const noGun = (d.caught_util_deaths ?? 0) + (d.caught_knife_deaths ?? 0) + (d.caught_c4_deaths ?? 0);
  const habits = [
    ["reloading at the wrong time", (d.bad_reload_pct_of_deaths ?? 0) * 1.8, "Reload behind cover, or only when under 10 bullets."],
    ["getting caught without a gun out", (d.caught_pct_of_deaths ?? 0) * 1.4, "Check the angles before you pull out a grenade, knife or bomb."],
    ["peeking the same angle again", (d.greedy_repeeks_per_100k ?? 0) * 1.2, "Move after your first kill."],
    ["losing fights after your first hit", d.first_hit_conv_pct != null && d.first_hit_conv_pct < 65 ? (65 - d.first_hit_conv_pct) * 0.9 : 0, "After your first hit, pull down sooner."],
    ["dying while your team is a player up", Math.max(0, (d.man_up_pct_of_deaths ?? 0) - 25) * 0.9, "Hold crossfires and make them peek two guns."],
  ].sort((a, b) => b[1] - a[1]);
  const top = habits[0][1] > 2 ? `Your most costly habit is ${habits[0][0]}. ${habits[0][2]}` : "Looking good. Keep moving after your kills.";

  wrap.innerHTML =
    reportSection("Avoidable mistakes", linesHtml([
      ["Peeked the same angle again", d.greedy_repeeks ?? 0, `${num(d.greedy_repeeks_per_100k ?? 0, 1)} per 100 kills`],
      ["Died reloading", d.bad_reload_deaths ?? 0, `${pct(d.bad_reload_pct_of_deaths)} of deaths, with 10 or more bullets left`],
      ["Caught without a gun out", noGun, `${d.caught_util_deaths ?? 0} grenade, ${d.caught_knife_deaths ?? 0} knife, ${d.caught_c4_deaths ?? 0} bomb`],
      ["Died while a player up", d.man_up_deaths ?? 0, `${pct(d.man_up_pct_of_deaths)} of deaths`],
      ["Fights won after hitting first", d.first_hit_conv_pct != null ? pct(d.first_hit_conv_pct) : "–", `${d.b1_hit_lost ?? 0} lost`],
      ["Crouched on the first two bullets", pct(d.early_crouch_pct), "Rifles only"],
      ["Flashed yourself", d.self_flashes ?? 0, d.self_blind_deaths ? `Died from it ${plural(d.self_blind_deaths, "time")}` : ""],
      ["Died on T side after the plant", d.post_plant_t_deaths ?? 0, ""],
      ["Forced swings after a kill", d.swung_after_kill ?? 0, "Retakes, flanks and two or more enemies. Not counted against you"],
    ]), `<span>Discipline <strong class="${score >= 80 ? "good" : score < 50 ? "bad" : ""}">${score} of 100</strong></span>`) +
    `<div class="cols-2 section">` +
    reportSection("First and second half", `<table class="hl-table"><thead><tr><th>Half</th><th class="num">Damage/round</th><th class="num">K/D</th></tr></thead>
      <tbody><tr><td>First</td><td class="num">${num(d.h1_adr)}</td><td class="num">${num(d.h1_kd, 2)}</td></tr><tr><td>Second</td><td class="num">${num(d.h2_adr)}</td><td class="num">${num(d.h2_kd, 2)}</td></tr></tbody></table>
      ${d.side_adj_h2_delta != null ? `<p class="meta-text">With the side you played taken out, you do ${Math.abs(d.side_adj_h2_delta).toFixed(1)} ${d.side_adj_h2_delta < 0 ? "less" : "more"} damage per round in the second half.</p>` : ""}`) +
    reportSection("Playing several matches in a row", `<table class="hl-table"><thead><tr><th>Match of the day</th><th class="num">Matches</th><th class="num">Score</th><th class="num">Damage/round</th></tr></thead>
      <tbody>${(d.fatigue || []).map((f) => `<tr><td>${esc(f.game_num)}</td><td class="num">${f.matches}</td><td class="num">${num(f.avg_rating, 2)}</td><td class="num">${num(f.avg_adr)}</td></tr>`).join("") || NO_ROWS(4, "Not enough matches yet.")}</tbody></table>`) +
    `</div>` + adviceHtml(top);
}

function renderCoachUtility(r, wrap) {
  const u = r.utility || {};
  const audit = state.coachData?.utility_belt_audit;
  const perMatch = (n) => `${((n ?? 0) / Math.max(1, r.match_count)).toFixed(1)} per match`;
  const lost = Number(u.unused_util_value ?? 0);
  const icon = (w, label) => `${csWeaponIcon(w)}${label}`;
  const tip = (u.team_flash_s ?? 0) >= Math.max(4, (u.enemy_flash_s ?? 0) * 0.6)
    ? "You blind teammates almost as long as enemies. Throw high pop flashes from behind your team."
    : lost >= 800 && r.unused_util_per_death >= 1.2
      ? `You died with $${lost.toLocaleString("en-US")} of grenades on you. Throw HEs and molotovs early.`
      : (u.enemies_per_flash ?? 0) < 0.7 && (u.flashes_thrown ?? 0) >= 5
        ? `Your flashes blind ${(u.enemies_per_flash ?? 0).toFixed(2)} enemies each. Learn one pop flash for each site.`
        : "Good grenade use. Keep flashing for your teammates.";
  wrap.innerHTML =
    reportSection("What you threw", linesHtml([
      [icon("flashbang", "Flashbangs"), u.flashes_thrown ?? 0, `${(u.enemies_per_flash ?? 0).toFixed(2)} enemies blinded per flash`],
      [icon("smokegrenade", "Smokes"), u.smokes_thrown ?? 0, perMatch(u.smokes_thrown)],
      [icon("hegrenade", "HE grenades"), u.hes_thrown ?? 0, `${u.he_damage ?? 0} damage`],
      [icon("molotov", "Molotovs"), u.molotovs_thrown ?? 0, `${u.fire_damage ?? 0} damage`],
    ]), `<span class="meta-text">${num(r.util_dmg_per_match)} grenade damage per match</span>`) +
    reportSection("What it did", linesHtml([
      ["Enemies blinded", u.enemies_flashed ?? 0, `${(u.enemy_flash_s ?? 0).toFixed(0)} seconds in total, ${plural(u.flash_assists ?? 0, "flash assist")}`],
      ["Teammates blinded", u.team_flashes ?? 0, `${(u.team_flash_s ?? 0).toFixed(0)} seconds in total`],
      ["Grenades you died with", u.unused_util_count ?? 0, `$${lost.toLocaleString("en-US")} lost, ${num(r.unused_util_per_death, 1)} per death`],
    ])) +
    (audit?.by_map?.length ? reportSection("Grenades you died with, by map", `<table class="hl-table">
      <thead><tr><th>Map</th><th class="num">Matches</th><th class="num">Per death</th><th class="num">Money per death</th><th class="num">In total</th><th class="num">Early in the round</th></tr></thead>
      <tbody>${audit.by_map.map((m) => `<tr><td>${esc(m.map_display)}</td><td class="num">${m.matches}</td><td class="num"><strong class="${m.unused_per_death >= 1.2 ? "bad" : m.unused_per_death < 0.7 ? "good" : ""}">${num(m.unused_per_death, 2)}</strong></td><td class="num">$${Math.round(m.value_per_death)}</td><td class="num">${m.unused_count}</td><td class="num">${m.early_unused}</td></tr>`).join("")}</tbody></table>`) : "") +
    adviceHtml(tip);
}

function renderCoachBenchmarks(r, wrap) {
  const rows = COACH_BENCHMARKS.map((b) => {
    const val = b.get(r);
    if (val == null || !Number.isFinite(val)) return null;
    const first = b.tiers[0], last = b.tiers[3];
    const reached = b.tiers.filter((t) => (b.higherBetter ? val >= t : val <= t)).length;
    return { ...b, val, reached, pct: ((val - first) / (last - first)) * 100, text: num(val, b.unit === "°" ? 1 : 0, b.unit === "ms" ? " ms" : b.unit) };
  }).filter(Boolean);
  const weakest = rows.slice().sort((a, b) => a.pct - b.pct)[0];
  const goal = BENCH_LABELS[state.benchTierIdx];
  wrap.innerHTML = reportSection("Compared by rank", `
    <table class="hl-table">
      <thead><tr><th>Stat</th><th class="num">You</th><th>Low to high rank</th><th>Plays like</th></tr></thead>
      <tbody>${rows.map((b) => `<tr><td>${b.label}</td><td class="num"><strong>${b.text}</strong></td>
        <td><div class="bench-track">${[33.3, 66.6].map((x) => `<span class="bench-tick" style="left:${x}%"></span>`).join("")}<span class="bench-marker" style="left:${Math.max(2, Math.min(98, b.pct)).toFixed(1)}%"></span></div></td>
        <td class="${b.reached >= 3 ? "good" : b.reached <= 1 ? "bad" : ""}">${b.reached ? BENCH_LABELS[b.reached - 1] : "Below Nova"}</td></tr>`).join("") || NO_ROWS(4, "Not enough data yet.")}</tbody>
    </table>`, `<label class="check meta-text">Your goal <select id="sel-bench-goal" class="select">${BENCH_LABELS.map((l, i) => `<option value="${i}" ${i === state.benchTierIdx ? "selected" : ""}>${l}</option>`).join("")}</select></label>`) +
    (weakest ? adviceHtml(`Practice ${weakest.label.toLowerCase()} first. You're at ${weakest.text}, and ${goal} players are at ${weakest.tiers[state.benchTierIdx]}${weakest.unit === "ms" ? " ms" : weakest.unit}.`) : "");
  $("sel-bench-goal").addEventListener("change", (e) => {
    state.benchTierIdx = parseInt(e.target.value, 10) || 0;
    try { localStorage.setItem("coachBenchTier", String(state.benchTierIdx)); } catch { /* storage unavailable */ }
    renderCoachBenchmarks(r, wrap);
  });
}

const CS2_SMOKE_LINEUPS = {
  de_mirage: [
    { name: "Window", side: "T", kind: "Jump-throw", sx: 878, sy: 342, tx: 468, ty: 452, aim: "From T Spawn trashcan, aim bottom-right of antenna frame" },
    { name: "Stairs", side: "T", kind: "Stand", sx: 702, sy: 690, tx: 528, ty: 618, aim: "On T Roof ledge, aim between middle stair & wall crease" },
    { name: "Jungle / Conn", side: "T", kind: "Stand", sx: 702, sy: 690, tx: 468, ty: 642, aim: "On T Roof, aim top corner of left wall recess" },
    { name: "CT Spawn", side: "T", kind: "Jump-throw", sx: 745, sy: 675, tx: 422, ty: 782, aim: "Back against T Roof pillars, aim middle of wood beam" },
    { name: "A Ramp (CT)", side: "CT", kind: "Stand", sx: 486, sy: 668, tx: 672, ty: 676, aim: "Bank off ramp wall from Stairs/Ticket" },
  ],
  de_dust2: [
    { name: "Xbox", side: "T", kind: "Jump-throw", sx: 382, sy: 816, tx: 446, ty: 456, aim: "Back corner of T Spawn, aim top corner of arch" },
    { name: "CT Spawn", side: "T", kind: "Stand", sx: 688, sy: 614, tx: 544, ty: 266, aim: "Long corner crate, bank off A site wall edge" },
    { name: "Long Cross", side: "T", kind: "Stand", sx: 726, sy: 552, tx: 688, ty: 292, aim: "Behind blue/pit wall, throw deep across Long corner" },
  ],
  de_inferno: [
    { name: "Coffins", side: "T", kind: "Stand", sx: 348, sy: 492, tx: 374, ty: 214, aim: "Wood pile top of Banana, aim center of dark roof corner" },
    { name: "CT Spawn (B)", side: "T", kind: "Stand", sx: 348, sy: 492, tx: 482, ty: 238, aim: "Banana log, aim top-left of chimney wire" },
    { name: "Banana Deep", side: "CT", kind: "Run-throw", sx: 468, sy: 256, tx: 368, ty: 542, aim: "Early CT round start off right wall arch" },
  ],
  de_anubis: [
    { name: "Connector (Mid)", side: "T", kind: "Jump-throw", sx: 492, sy: 804, tx: 488, ty: 488, aim: "Bridge corner, aim right edge of stone ornament" },
    { name: "A Heaven", side: "T", kind: "Stand", sx: 696, sy: 590, tx: 690, ty: 312, aim: "A Main wall seam, aim mid window frame" },
  ],
  de_nuke: [
    { name: "Garage / Red", side: "T", kind: "Jump-throw", sx: 362, sy: 690, tx: 562, ty: 618, aim: "T Spawn truck corner, aim right corner of silo" },
    { name: "Outside Cross", side: "T", kind: "Jump-throw", sx: 382, sy: 668, tx: 602, ty: 556, aim: "T Roof rail, aim corner of AC unit" },
  ],
};

function buildSmokeLineupsSvg(mapKey, zScale) {
  const list = CS2_SMOKE_LINEUPS[mapKey.toLowerCase()];
  if (!list || !list.length) return "";
  return `<g class="smoke-lineups-layer">${list.map((l, idx) => {
    const mx = (l.sx + l.tx) * 0.5;
    const my = Math.min(l.sy, l.ty) - 65;
    const col = l.side === "CT" ? "#67C1F5" : "#E3B65B";
    return `<g class="lineup-item" data-lineup-idx="${idx}">
      <title>${esc(`${l.name}, ${l.side} side, ${l.kind.toLowerCase()}. ${l.aim}`)}</title>
      <path d="M${l.sx} ${l.sy} Q${mx} ${my} ${l.tx} ${l.ty}" fill="none" stroke="${col}" stroke-width="${(3.2 * zScale).toFixed(2)}" stroke-dasharray="${(10 * zScale).toFixed(1)} ${(6 * zScale).toFixed(1)}" opacity="0.86"/>
      <circle cx="${l.sx}" cy="${l.sy}" r="${(9 * zScale).toFixed(2)}" fill="#07090D" stroke="${col}" stroke-width="${(3 * zScale).toFixed(2)}"/>
      <circle cx="${l.tx}" cy="${l.ty}" r="${(26 * zScale).toFixed(2)}" fill="rgba(103,193,245,0.22)" stroke="#67C1F5" stroke-width="${(2.2 * zScale).toFixed(2)}" stroke-dasharray="${(6 * zScale).toFixed(1)} ${(4 * zScale).toFixed(1)}"/>
      <text x="${l.tx}" y="${(l.ty + 5 * zScale).toFixed(1)}" text-anchor="middle" font-size="${(16 * zScale).toFixed(1)}" font-weight="700" fill="#E6EDF3" stroke="#07090D" stroke-width="${(3 * zScale).toFixed(2)}" paint-order="stroke" font-family="Barlow, sans-serif">${esc(l.name)}</text>
    </g>`;
  }).join("")}</g>`;
}

const CS2_RADARS = {
  de_dust2:    { file: "radars/de_dust2.webp",    pos_x: -2476, pos_y: 3239, scale: 4.4 },
  de_mirage:   { file: "radars/de_mirage.webp",   pos_x: -3230, pos_y: 1713, scale: 5 },
  de_inferno:  { file: "radars/de_inferno.webp",  pos_x: -2087, pos_y: 3870, scale: 4.9 },
  de_nuke:     { file: "radars/de_nuke.webp",     lowerFile: "radars/de_nuke_lower.webp",    splitZ: -495,  pos_x: -3453, pos_y: 2887, scale: 7 },
  de_ancient:  { file: "radars/de_ancient.webp",  pos_x: -2953, pos_y: 2164, scale: 5 },
  de_anubis:   { file: "radars/de_anubis.webp",   pos_x: -2796, pos_y: 3328, scale: 5.22 },
  de_overpass: { file: "radars/de_overpass.webp", pos_x: -4831, pos_y: 1781, scale: 5.2 },
  de_vertigo:  { file: "radars/de_vertigo.webp",  lowerFile: "radars/de_vertigo_lower.webp", splitZ: 11700, pos_x: -3168, pos_y: 1762, scale: 4 },
  de_train:    { file: "radars/de_train.webp",    pos_x: -2308, pos_y: 2078, scale: 4.082077 },
  de_cache:    { file: "radars/de_cache.webp",    pos_x: -2000, pos_y: 3250, scale: 5.5 },
  cs_office:   { file: "radars/cs_office.webp",   pos_x: -1838, pos_y: 1858, scale: 4.1 },
  cs_italy:    { file: "radars/cs_italy.webp",    pos_x: -2647, pos_y: 2592, scale: 4.6 },
};

function renderCoachHeatmaps(r, wrap) {
  const allPts = r.heatmap_points || [];
  const maps = [...new Set(allPts.map((p) => p.map))];
  if (!maps.length) {
    wrap.innerHTML = `<div class="empty"><h2>No positions yet</h2><p>Read your demos again in Settings to see where you get kills and die.</p></div>`;
    return;
  }
  const selMap = maps.includes(state.coachHeatMap) ? state.coachHeatMap : maps[0];
  state.coachHeatMap = selMap;
  if (state.coachHeatZoomMap !== selMap) {
    state.coachHeatZoomMap = selMap;
    state.coachHeatZoom = 1;
    state.coachHeatPan = { x: 0, y: 0 };
    state.coachHeatLevel = "all";
    state.coachHeatSelectedKey = null;
  }
  const sideFilter = state.coachHeatSide || "all";
  if (!state.coachHeatKinds) state.coachHeatKinds = { k: true, d: true, f: true, s: true };
  const kinds = state.coachHeatKinds;
  const radar = CS2_RADARS[selMap.toLowerCase()];
  const isMultiLevel = Boolean(radar && radar.lowerFile && radar.splitZ != null);
  const rawLevel = state.coachHeatLevel || "all";
  const levelFilter = isMultiLevel && (rawLevel === "upper" || rawLevel === "lower") ? rawLevel : "all";
  state.coachHeatLevel = levelFilter;
  const hasZ = (p) => typeof p.z === "number" && Number.isFinite(p.z);

  const ptKeys = new Map();
  for (let i = 0; i < allPts.length; i++) {
    const p = allPts[i];
    ptKeys.set(p, `${p.map || ""}:${p.mid || ""}:${p.r || 0}:${p.k}:${p.x}:${p.y}:${p.z ?? ""}:${p.tk ?? ""}:${i}`);
  }

  const clampView = (zRaw, vxRaw, vyRaw) => {
    const z = Math.max(1, Math.min(5, zRaw || 1));
    const vw = 1024 / z;
    const x = Math.max(0, Math.min(1024 - vw, vxRaw || 0));
    const y = Math.max(0, Math.min(1024 - vw, vyRaw || 0));
    return { z, x, y, vw };
  };
  let view = clampView(state.coachHeatZoom, state.coachHeatPan?.x, state.coachHeatPan?.y);
  state.coachHeatZoom = view.z;
  state.coachHeatPan = { x: view.x, y: view.y };
  const zoomScale = (z) => 1 / Math.pow(z, 0.72);
  const zScale = zoomScale(view.z);

  const mapSidePts = allPts.filter((p) =>
    p.map === selMap &&
    (sideFilter === "all" || String(p.s) === sideFilter));
  const legacyHiddenCount = (isMultiLevel && levelFilter !== "all")
    ? mapSidePts.filter((p) => !hasZ(p)).length
    : 0;
  const legacyNote = legacyHiddenCount > 0
    ? `${plural(legacyHiddenCount, "dot")} from older matches can't be sorted by floor. Read your demos again in Settings to fix that.`
    : "";
  const mapLevelPts = (isMultiLevel && levelFilter !== "all")
    ? mapSidePts.filter((p) => hasZ(p) && (levelFilter === "upper" ? p.z >= radar.splitZ : p.z < radar.splitZ))
    : mapSidePts;
  const kindCounts = { k: 0, d: 0, f: 0, s: 0 };
  for (const p of mapLevelPts) {
    if (kindCounts[p.k] != null) kindCounts[p.k]++;
  }
  const pts = mapLevelPts.filter((p) => kinds[p.k] !== false);

  if (state.coachHeatSelectedKey && !pts.some((p) => ptKeys.get(p) === state.coachHeatSelectedKey)) {
    state.coachHeatSelectedKey = null;
  }

  let bgSvg, toSvg, dotR, strokeW;
  if (radar) {
    const radarFile = (isMultiLevel && levelFilter === "lower") ? radar.lowerFile : radar.file;
    bgSvg = `<image href="${esc(radarFile)}" x="0" y="0" width="1024" height="1024" opacity="0.88" preserveAspectRatio="xMidYMid meet" />`;
    toSvg = (x, y) => [
      Math.max(0, Math.min(1024, (x - radar.pos_x) / radar.scale)),
      Math.max(0, Math.min(1024, (radar.pos_y - y) / radar.scale)),
    ];
    dotR = (k) => (k === "k" || k === "d" ? 12.5 : 9);
    strokeW = 3.2;
  } else {
    let minX = Infinity, maxX = -Infinity, minY = Infinity, maxY = -Infinity;
    for (const p of allPts.filter((q) => q.map === selMap)) {
      if (p.x < minX) minX = p.x; if (p.x > maxX) maxX = p.x;
      if (p.y < minY) minY = p.y; if (p.y > maxY) maxY = p.y;
    }
    const padX = Math.max(200, (maxX - minX) * 0.08);
    const padY = Math.max(200, (maxY - minY) * 0.08);
    minX -= padX; maxX += padX; minY -= padY; maxY += padY;
    const spanX = Math.max(1, maxX - minX), spanY = Math.max(1, maxY - minY);
    bgSvg = `<line x1="512" y1="0" x2="512" y2="1024" stroke="rgba(255,255,255,0.05)" stroke-width="2" />
             <line x1="0" y1="512" x2="1024" y2="512" stroke="rgba(255,255,255,0.05)" stroke-width="2" />`;
    toSvg = (x, y) => [
      ((x - minX) / spanX) * 1024,
      1024 - ((y - minY) / spanY) * 1024,
    ];
    dotR = (k) => (k === "k" || k === "d" ? 11 : 8);
    strokeW = 2.5;
  }

  let selectedIdx = -1;
  const ptMeta = pts.map((p, idx) => {
    const key = ptKeys.get(p);
    if (key === state.coachHeatSelectedKey) selectedIdx = idx;
    const [cx, cy] = toSvg(p.x, p.y);
    const opp = (p.ox != null && p.oy != null) ? toSvg(p.ox, p.oy) : null;
    return { p, idx, key, cx, cy, opp, baseR: dotR(p.k) };
  });

  const circles = ptMeta.map(({ p, idx, cx, cy, baseR }) => {
    const isSel = idx === selectedIdx;
    const col = p.k === "k" ? "#10B981" : p.k === "d" ? "#F0625A" : p.k === "f" ? "#FBBF24" : "#67C1F5";
    const lbl = p.k === "k" ? "Kill" : p.k === "d" ? "Death" : p.k === "f" ? "Flash" : "Smoke";
    const rTag = p.r ? ` in round ${p.r}` : "";
    const wTag = p.w ? `, ${csWeaponName(p.w)}` : "";
    const dimOp = selectedIdx >= 0 && !isSel ? "0.42" : "0.92";
    const curR = (baseR * zScale).toFixed(2);
    const curSw = (strokeW * zScale).toFixed(2);

    return `<circle class="heat-dot${isSel ? " is-sel" : ""}" data-heat-idx="${idx}" data-base-r="${baseR}"
      cx="${cx.toFixed(1)}" cy="${cy.toFixed(1)}" r="${curR}"
      fill="${col}" fill-opacity="${dimOp}"
      stroke="rgba(7,9,13,0.92)" stroke-width="${curSw}">
      <title>${esc(`${lbl}${rTag}, ${p.s === 3 ? "CT" : "T"} side${wTag}${p.rs ? ". " + p.rs : ""}`)}</title>
    </circle>`;
  }).join("");

  const buildSightlineMarkup = (selIdx, sc) => {
    if (selIdx < 0 || !ptMeta[selIdx]) return "";
    const { p, cx, cy, opp, baseR } = ptMeta[selIdx];
    const ring = `<circle data-heat-sl="ring" data-base-r="${baseR + 8}" cx="${cx.toFixed(1)}" cy="${cy.toFixed(1)}" r="${((baseR + 8) * sc).toFixed(2)}"
      fill="none" stroke="#F8FAFC" stroke-width="${(3.5 * sc).toFixed(2)}" stroke-opacity="0.95" pointer-events="none" />`;
    if (!opp) return ring;
    const [ox, oy] = opp;
    const lineCol = p.k === "d" ? "#F0625A" : "#10B981";
    return `
      <line data-heat-sl="line" x1="${ox.toFixed(1)}" y1="${oy.toFixed(1)}" x2="${cx.toFixed(1)}" y2="${cy.toFixed(1)}"
            stroke="${lineCol}" stroke-width="${(4.5 * sc).toFixed(2)}" stroke-dasharray="${(14 * sc).toFixed(1)} ${(9 * sc).toFixed(1)}" stroke-opacity="0.9" pointer-events="none" />
      <circle data-heat-sl="opp" cx="${ox.toFixed(1)}" cy="${oy.toFixed(1)}" r="${(10.5 * sc).toFixed(2)}"
              fill="#07090D" stroke="${lineCol}" stroke-width="${(4.5 * sc).toFixed(2)}" pointer-events="none" />
      ${ring}`;
  };

  const mapObj = (r.maps || []).find((m) => m.map === selMap);
  const choice = (attr, id, label, on) => `<button class="choice ${on ? "active" : ""}" type="button" data-heat-${attr}="${id}" aria-pressed="${on}">${label}</button>`;
  const sides = [["all", "Both sides"], ["3", "CT"], ["2", "T"]].map(([id, l]) => choice("side", id, l, sideFilter === id)).join("");
  const levels = isMultiLevel ? `<div class="choices">${[["all", "All floors"], ["upper", "Upper"], ["lower", "Lower"]].map(([id, l]) => choice("level", id, l, levelFilter === id)).join("")}</div>` : "";
  const kindToggles = [["k", "Kills", "var(--good)"], ["d", "Deaths", "var(--bad)"], ["f", "Flashes", "var(--warn)"], ["s", "Smokes", "var(--link)"]].map(([k, l, col]) =>
    `<label class="check"><input type="checkbox" data-heat-kind="${k}" ${kinds[k] !== false ? "checked" : ""} /><i class="heat-key" style="background:${col}"></i>${l} <span class="meta-text num">${kindCounts[k] || 0}</span></label>`).join("");
  const showLineups = Boolean(state.coachHeatShowLineups);
  const lineupToggle = (CS2_SMOKE_LINEUPS[selMap.toLowerCase()] || []).length
    ? `<label class="check"><input type="checkbox" id="btn-heat-lineups" ${showLineups ? "checked" : ""} />Smoke lineups</label>` : "";
  const lineupSvg = showLineups ? buildSmokeLineupsSvg(selMap, zScale) : "";
  const zoomControls = `<div class="heat-zoom" title="Scroll to zoom, drag to move">
      <button class="btn btn-sm" type="button" id="btn-heat-zout" ${view.z <= 1.01 ? "disabled" : ""} aria-label="Zoom out">−</button>
      <button class="btn btn-sm" type="button" id="btn-heat-zreset" title="Show the whole map">${view.z <= 1.01 ? "100%" : `${view.z.toFixed(1)}x`}</button>
      <button class="btn btn-sm" type="button" id="btn-heat-zin" ${view.z >= 4.99 ? "disabled" : ""} aria-label="Zoom in">+</button>
    </div>`;

  const buildMapAnalysisHtml = () => {
    const mPts = allPts.filter((p) => p.map === selMap);
    const calloutFn = typeof resolveCallout === "function" ? resolveCallout : () => null;
    const normWpnFn = typeof normalizeSprayWpn === "function" ? normalizeSprayWpn : () => null;

    let ctK = 0, ctD = 0, tK = 0, tD = 0, flashes = 0, smokes = 0;
    const rangeB = { close: [0, 0], mid: [0, 0], long: [0, 0] };
    const zones = new Map();
    const utilZones = new Map();
    const roundKills = new Set();
    const roundDeaths = new Set();

    for (const p of mPts) {
      if (p.k === "k") {
        if (p.s === 3) ctK++; else if (p.s === 2) tK++;
        if (p.dm) {
          if (p.dm < 10) rangeB.close[0]++;
          else if (p.dm <= 22) rangeB.mid[0]++;
          else rangeB.long[0]++;
        }
        if (p.mid && p.r) roundKills.add(`${p.mid}:${p.r}`);
      } else if (p.k === "d") {
        if (p.s === 3) ctD++; else if (p.s === 2) tD++;
        if (p.dm) {
          if (p.dm < 10) rangeB.close[1]++;
          else if (p.dm <= 22) rangeB.mid[1]++;
          else rangeB.long[1]++;
        }
        if (p.mid && p.r) roundDeaths.add(`${p.mid}:${p.r}`);
      } else if (p.k === "f") flashes++;
      else if (p.k === "s") smokes++;

      const c = calloutFn(selMap, p.x, p.y) || "Other";
      if (p.k === "k" || p.k === "d") {
        let z = zones.get(c);
        if (!z) { z = { name: c, k: 0, d: 0, distSum: 0, distCnt: 0, held: {} }; zones.set(c, z); }
        if (p.k === "k") z.k++; else z.d++;
        if (p.dm && p.dm >= 3 && p.dm <= 75) { z.distSum += p.dm; z.distCnt++; }
        const rawW = p.k === "d" ? (p.hw || p.w) : p.w;
        const wk = normWpnFn(rawW);
        if (wk) z.held[wk] = (z.held[wk] || 0) + 1;
      } else if (p.k === "f" || p.k === "s") {
        let u = utilZones.get(c);
        if (!u) { u = { name: c, f: 0, s: 0, good: 0, bad: 0 }; utilZones.set(c, u); }
        if (p.k === "f") u.f++; else u.s++;
        const rk = p.mid && p.r ? `${p.mid}:${p.r}` : "";
        if (rk && roundKills.has(rk)) u.good++;
        else if (rk && roundDeaths.has(rk)) u.bad++;
      }
    }

    const zoneList = [...zones.values()].filter((z) => z.name !== "Other");
    const strongSpots = zoneList
      .filter((z) => z.k >= 2 && z.k > z.d)
      .sort((a, b) => (b.k - b.d) - (a.k - a.d))
      .slice(0, 2);
    const avoidSpots = zoneList
      .filter((z) => z.d >= 2 && z.d > z.k)
      .sort((a, b) => (b.d - b.k) - (a.d - a.k))
      .slice(0, 2);

    const utilList = [...utilZones.values()].filter((u) => u.name !== "Other");
    const goodUtil = utilList.filter((u) => u.good > u.bad && u.good >= 1).sort((a, b) => b.good - a.good).slice(0, 2);
    const badUtil = utilList.filter((u) => u.bad >= u.good && u.bad >= 2).sort((a, b) => b.bad - a.bad).slice(0, 2);

    const kd = (k, d) => (d > 0 ? (k / d).toFixed(2) : k > 0 ? k.toFixed(2) : "–");
    const mapTitle = mapObj ? mapObj.map_display : shortMap(selMap);
    const row = (label, k, d) => `<tr><td>${label}</td><td class="num">${k}</td><td class="num">${d}</td><td class="num"><strong>${kd(k, d)}</strong></td></tr>`;
    const spotLine = (z, cls, action = "") => `<div class="ma-line"><span><strong>${esc(z.name)}</strong> <span class="${cls} num">${plural(z.k, "kill")}, ${plural(z.d, "death")}</span></span>${action}</div>`;
    const practice = (z) => {
      const dist = z.distCnt ? Math.round(z.distSum / z.distCnt) : 16;
      const wpn = Object.entries(z.held).sort((a, b) => b[1] - a[1])[0]?.[0] || "ak47";
      return `<button class="link-btn" type="button" data-map-drill-wpn="${esc(wpn)}" data-map-drill-dist="${dist}" data-map-drill-lbl="${esc(`${mapTitle}, ${z.name}`)}" title="${esc(csWeaponName(wpn))} at ${dist} m">Practice this fight</button>`;
    };
    const nadeLine = (label, cls, list) => (list.length ? `<div><span class="${cls}">${label}:</span> ${list.map((u) => esc(u.name)).join(", ")}</div>` : "");
    return reportSection("Where you do well", strongSpots.map((z) => spotLine(z, "good")).join("") || `<p class="meta-text">No clear spot yet.</p>`) +
      reportSection("Where you die", avoidSpots.map((z) => spotLine(z, "bad", practice(z))).join("") || `<p class="meta-text">No clear spot yet.</p>`) +
      reportSection("Fights", `<table class="hl-table"><thead><tr><th></th><th class="num">Kills</th><th class="num">Deaths</th><th class="num">K/D</th></tr></thead><tbody>
        ${row(`<span class="side-ct">CT</span>`, ctK, ctD)}${row(`<span class="side-t">T</span>`, tK, tD)}${row("Under 10 m", ...rangeB.close)}${row("10 to 22 m", ...rangeB.mid)}${row("Over 22 m", ...rangeB.long)}</tbody></table>`) +
      (goodUtil.length || badUtil.length ? reportSection("Flashes and smokes", nadeLine("Led to kills", "good", goodUtil) + nadeLine("Didn't help", "warn", badUtil)) : "");
  };

  const buildInspectorHtml = (selIdx) => {
    const analysis = buildMapAnalysisHtml();
    if (selIdx < 0 || !ptMeta[selIdx]) return `<p class="meta-text">Pick a dot to see what happened there.</p>${analysis}`;
    const p = ptMeta[selIdx].p;
    const isDeath = p.k === "d";
    const [word, cls] = { k: ["Kill", "good"], d: ["Death", "bad"], f: ["Flash", "warn"], s: ["Smoke", ""] }[p.k] || ["", ""];
    const side = p.s === 3 ? "CT" : p.s === 2 ? "T" : "";
    const facts = [p.w && `${isDeath ? "to " : "with "}${csWeaponName(p.w)}${p.hs ? ", headshot" : ""}`, p.dm != null && `${p.dm} m`, side && `${side} side`].filter(Boolean).join(", ");
    const clip = !isDeath ? "" : p.tk != null && p.mid
      ? `<button class="btn btn-sm btn-primary" type="button" data-death-clip-mid="${esc(p.mid)}" data-death-clip-round="${esc(p.r || 0)}" data-death-clip-tick="${esc(p.tk)}" title="ClipSharp makes a 6 second video, which takes up to half a minute">Watch it</button>` : "";
    return `
      <div class="event">
        <h2><span class="${cls}">${word}</span>${p.r ? ` in round ${p.r}` : ""}</h2>
        <p>${esc(facts)}</p>
        ${isDeath ? (p.rs ? `<p><strong>Why you died:</strong> ${esc(p.rs)}</p>` : `<p class="meta-text">Read your demos again in Settings to see why.</p>`) : ""}
        ${p.tip ? `<p><strong>Next time:</strong> ${esc(p.tip)}</p>` : ""}
        <div class="bar-group">${clip}${p.mid ? `<button class="btn btn-sm" type="button" data-open-match="${esc(p.mid)}">Open match</button>` : ""}
          <button class="btn btn-sm" type="button" data-heat-step="-1">Previous</button><button class="btn btn-sm" type="button" data-heat-step="1">Next</button><button class="link-btn" type="button" data-heat-clear="1">Clear</button></div>
      </div>${analysis}`;
  };

  wrap.innerHTML = `
    <div class="heat-tools">
      <h1>${esc(mapObj ? mapObj.map_display : shortMap(selMap))}</h1>
      <div class="choices">${sides}</div>${levels}
      ${mapObj?.workshop_url ? `<a href="#" data-open-url="${esc(mapObj.workshop_url)}">Practice map on the Workshop</a>` : ""}
    </div>
    <div class="heat-tools">${kindToggles}${lineupToggle}</div>
    ${legacyNote ? `<p class="meta-text">${esc(legacyNote)}</p>` : ""}
    <div class="heat-frame">
      <div class="heat-canvas-wrap">
        <svg viewBox="${view.x.toFixed(1)} ${view.y.toFixed(1)} ${view.vw.toFixed(1)} ${view.vw.toFixed(1)}" class="heat-svg${view.z > 1.01 ? " is-zoomed" : ""}" role="img" aria-label="Radar of ${esc(shortMap(selMap))} with your kills and deaths">
          <rect x="0" y="0" width="1024" height="1024" style="fill:var(--bg-well)" data-heat-bg="1" />
          ${bgSvg}
          ${lineupSvg}
          <g id="heat-sightline-layer" pointer-events="none">${buildSightlineMarkup(selectedIdx, zScale)}</g>
          <g id="heat-dots-layer">${circles}</g>
        </svg>
        ${zoomControls}
      </div>
      <div class="heat-inspector-dock" id="heat-inspector-dock">${buildInspectorHtml(selectedIdx)}</div>
    </div>`;

  const svg = wrap.querySelector(".heat-svg");
  const slLayer = wrap.querySelector("#heat-sightline-layer");
  const dock = wrap.querySelector("#heat-inspector-dock");
  const zOutBtn = wrap.querySelector("#btn-heat-zout");
  const zResetBtn = wrap.querySelector("#btn-heat-zreset");
  const zInBtn = wrap.querySelector("#btn-heat-zin");
  wrap.querySelector("#btn-heat-lineups")?.addEventListener("change", () => {
    state.coachHeatShowLineups = !state.coachHeatShowLineups;
    renderCoachHeatmaps(r, wrap);
  });

  const updateSelection = (nextIdx) => {
    selectedIdx = (nextIdx >= 0 && nextIdx < ptMeta.length) ? nextIdx : -1;
    state.coachHeatSelectedKey = selectedIdx >= 0 ? ptMeta[selectedIdx].key : null;
    const sc = zoomScale(view.z);
    if (slLayer) slLayer.innerHTML = buildSightlineMarkup(selectedIdx, sc);
    if (svg) {
      svg.querySelectorAll(".heat-dot").forEach((el) => {
        const i = parseInt(el.dataset.heatIdx, 10);
        const isSel = i === selectedIdx;
        el.classList.toggle("is-sel", isSel);
        el.setAttribute("fill-opacity", selectedIdx >= 0 && !isSel ? "0.42" : "0.92");
      });
    }
    if (dock) dock.innerHTML = buildInspectorHtml(selectedIdx);
  };

  const applyView = (nextZ, nextX, nextY) => {
    view = clampView(nextZ, nextX, nextY);
    state.coachHeatZoom = view.z;
    state.coachHeatPan = { x: view.x, y: view.y };
    if (!svg) return;
    svg.setAttribute("viewBox", `${view.x.toFixed(1)} ${view.y.toFixed(1)} ${view.vw.toFixed(1)} ${view.vw.toFixed(1)}`);
    svg.classList.toggle("is-zoomed", view.z > 1.01);
    const sc = zoomScale(view.z);
    svg.querySelectorAll(".heat-dot").forEach((el) => {
      const br = parseFloat(el.dataset.baseR || "10");
      el.setAttribute("r", (br * sc).toFixed(2));
      el.setAttribute("stroke-width", (strokeW * sc).toFixed(2));
    });
    if (slLayer && selectedIdx >= 0) {
      slLayer.innerHTML = buildSightlineMarkup(selectedIdx, sc);
    }
    if (zOutBtn) zOutBtn.disabled = view.z <= 1.01;
    if (zInBtn) zInBtn.disabled = view.z >= 4.99;
    if (zResetBtn) {
      zResetBtn.textContent = view.z <= 1.01 ? "100%" : `${view.z.toFixed(1)}x`;
      zResetBtn.classList.toggle("is-zoomed", view.z > 1.01);
    }
  };

  const zoomAt = (factor, clientX, clientY) => {
    if (!svg) return;
    const rect = svg.getBoundingClientRect();
    if (rect.width <= 0 || rect.height <= 0) return;
    const fx = clientX != null ? Math.max(0, Math.min(1, (clientX - rect.left) / rect.width)) : 0.5;
    const fy = clientY != null ? Math.max(0, Math.min(1, (clientY - rect.top) / rect.height)) : 0.5;
    const anchorX = view.x + fx * view.vw;
    const anchorY = view.y + fy * view.vw;
    const nextZ = Math.max(1, Math.min(5, view.z * factor));
    const nextVw = 1024 / nextZ;
    applyView(nextZ, anchorX - fx * nextVw, anchorY - fy * nextVw);
  };

  let dragging = false;
  let dragged = false;
  let capturedId = null;
  let dragStartX = 0, dragStartY = 0, panStartX = 0, panStartY = 0;

  if (svg) {
    svg.addEventListener("wheel", (e) => {
      e.preventDefault();
      zoomAt(e.deltaY < 0 ? 1.24 : 1 / 1.24, e.clientX, e.clientY);
    }, { passive: false });

    svg.addEventListener("dblclick", (e) => {
      if (e.target?.closest?.("[data-heat-idx]")) return;
      e.preventDefault();
      if (view.z >= 3.5) applyView(1, 0, 0);
      else zoomAt(1.85, e.clientX, e.clientY);
    });

    svg.addEventListener("pointerdown", (e) => {
      if (e.button !== 0 || view.z <= 1.01) return;
      dragging = true;
      dragged = false;
      capturedId = null;
      dragStartX = e.clientX;
      dragStartY = e.clientY;
      panStartX = view.x;
      panStartY = view.y;
    });

    svg.addEventListener("pointermove", (e) => {
      if (!dragging) return;
      const dxPx = e.clientX - dragStartX;
      const dyPx = e.clientY - dragStartY;
      if (!dragged && Math.hypot(dxPx, dyPx) > 4) {
        dragged = true;
        capturedId = e.pointerId;
        svg.classList.add("is-panning");
        try { svg.setPointerCapture(e.pointerId); } catch {}
      }
      if (!dragged) return;
      const rect = svg.getBoundingClientRect();
      if (rect.width <= 0) return;
      const unitsPerPx = view.vw / rect.width;
      applyView(view.z, panStartX - dxPx * unitsPerPx, panStartY - dyPx * unitsPerPx);
    });

    const endDrag = () => {
      if (!dragging) return;
      dragging = false;
      svg.classList.remove("is-panning");
      if (capturedId != null) {
        try { svg.releasePointerCapture(capturedId); } catch {}
        capturedId = null;
      }
    };
    svg.addEventListener("pointerup", endDrag);
    svg.addEventListener("pointercancel", endDrag);

    svg.addEventListener("click", (e) => {
      if (dragged) { dragged = false; return; }
      const dot = e.target?.closest?.("[data-heat-idx]");
      if (dot) {
        const idx = parseInt(dot.dataset.heatIdx, 10);
        updateSelection(idx === selectedIdx ? -1 : idx);
        return;
      }
      if (selectedIdx >= 0) updateSelection(-1);
    });
  }

  dock?.addEventListener("click", (e) => {
    const deathBtn = e.target?.closest?.("[data-death-clip-tick]");
    if (deathBtn) {
      if (deathBtn.disabled) return;
      const mid = deathBtn.dataset.deathClipMid || "";
      const round = parseInt(deathBtn.dataset.deathClipRound || "0", 10);
      const tick = parseInt(deathBtn.dataset.deathClipTick || "0", 10);
      const steamid64 = selectedPlayer();
      if (!mid || !steamid64 || !Number.isFinite(tick) || tick < 0) { toast("There's no recording data for this death.", 3500, "err"); return; }
      ipc("coach.death_clip", { match_id: mid, steamid64, round: Number.isFinite(round) ? round : 0, tick })
        .then((res) => {
          if (res?.action === "queued" || res?.action === "launched") toast("ClipSharp is making the video. It opens there in up to half a minute.", 4500, "ok");
          else if (res?.action === "github") toast("Videos need ClipSharp, so its download page is open.", 4000);
          else if (res?.ok === false) toast(res.error || "ClipSharp couldn't make the video.", 4000, "err");
        })
        .catch((e) => toast(`Couldn't make the video: ${e.message}`, 4000, "err"));
      return;
    }
    const drillBtn = e.target?.closest?.("[data-map-drill-wpn]");
    if (drillBtn) {
      state.coachSprayWeapon = drillBtn.dataset.mapDrillWpn;
      state.sprayDistM = parseInt(drillBtn.dataset.mapDrillDist, 10) || 16;
      state.sprayContextLabel = drillBtn.dataset.mapDrillLbl || null;
      state.coachSprayMode = "practice";
      switchTab("mechanics");
      return;
    }
    const stepBtn = e.target?.closest?.("[data-heat-step]");
    if (stepBtn && ptMeta.length) {
      const delta = parseInt(stepBtn.dataset.heatStep, 10);
      const nextIdx = (selectedIdx + delta + ptMeta.length) % ptMeta.length;
      updateSelection(nextIdx);
      return;
    }
    if (e.target?.closest?.("[data-heat-clear]")) {
      updateSelection(-1);
    }
  });

  zInBtn?.addEventListener("click", () => zoomAt(1.4));
  zOutBtn?.addEventListener("click", () => zoomAt(1 / 1.4));
  zResetBtn?.addEventListener("click", () => applyView(1, 0, 0));

  wrap.querySelectorAll("[data-heat-side]").forEach((btn) => btn.addEventListener("click", () => {
    state.coachHeatSide = btn.dataset.heatSide;
    state.coachHeatSelectedKey = null;
    renderCoachHeatmaps(r, wrap);
  }));
  wrap.querySelectorAll("[data-heat-level]").forEach((btn) => btn.addEventListener("click", () => {
    state.coachHeatLevel = btn.dataset.heatLevel;
    renderCoachHeatmaps(r, wrap);
  }));
  wrap.querySelectorAll("[data-heat-kind]").forEach((btn) => btn.addEventListener("change", () => {
    const k = btn.dataset.heatKind;
    state.coachHeatKinds[k] = state.coachHeatKinds[k] === false;
    state.coachHeatSelectedKey = null;
    renderCoachHeatmaps(r, wrap);
  }));
}
