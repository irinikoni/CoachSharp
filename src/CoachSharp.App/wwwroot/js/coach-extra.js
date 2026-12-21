/* ==================== COACH EXTENDED SUB-TABS ==================== */
/* Sides & Econ | Trades & Clutch | Utility | Benchmarks | Heatmaps */

const COACH_BENCHMARKS = [
  { key: "adr", label: "ADR", unit: "", higherBetter: true, tiers: [62, 74, 84, 96], get: (r) => r.adr },
  { key: "kast", label: "KAST %", unit: "%", higherBetter: true, tiers: [62, 68, 73, 78], get: (r) => r.kast_pct },
  { key: "hs", label: "Rifle / Pistol HS %", unit: "%", higherBetter: true, tiers: [36, 44, 51, 58], get: (r) => r.rifle_hs_pct ?? r.hs_pct },
  { key: "strafe", label: "Counter-Strafe %", unit: "%", higherBetter: true, tiers: [62, 72, 80, 88], get: (r) => r.counter_strafe_pct },
  { key: "spray", label: "Spray Acc %", unit: "%", higherBetter: true, tiers: [16, 22, 28, 34], get: (r) => r.spray_acc_pct },
  { key: "ttd", label: "Time-to-Damage", unit: "ms", higherBetter: false, tiers: [620, 530, 460, 390], get: (r) => r.avg_ttd_ms },
  { key: "preaim", label: "Pre-aim Error", unit: "°", higherBetter: false, tiers: [12.5, 9.5, 7.0, 5.0], get: (r) => r.avg_crosshair_err_deg },
  { key: "util", label: "Utility Dmg / 24 Rds", unit: "", higherBetter: true, tiers: [30, 52, 76, 105], get: (r) => r.rounds_played > 0 ? ((r.utility ? (r.utility.he_damage + r.utility.fire_damage) : (r.util_dmg_per_match * r.match_count)) * 24) / r.rounds_played : r.util_dmg_per_match },
];
const BENCH_LABELS = ["Silver / Nova", "MG / DMG", "LE / FACEIT 6", "FACEIT 10+"];

function renderCoachExtraTab(tab, r, wrap) {
  if (!wrap || !r) return;
  if (tab === "sides") return renderCoachSidesAndEcon(r, wrap);
  if (tab === "trades") return renderCoachTradesAndClutch(r, wrap);
  if (tab === "discipline") return renderCoachDiscipline(r, wrap);
  if (tab === "utility") return renderCoachUtility(r, wrap);
  if (tab === "benchmarks") return renderCoachBenchmarks(r, wrap);
  if (tab === "heatmaps") return renderCoachHeatmaps(r, wrap);
}

function renderCoachSidesAndEcon(r, wrap) {
  const ct = r.side_ct;
  const t = r.side_t;
  const econ = r.econ || [];
  const ecoDelta = r.eco_adjusted_rating != null ? (r.eco_adjusted_rating - r.local_score) : null;

  const sideRow = (s) => {
    if (!s) return `<tr><td colspan="8" class="meta-text">Rescan demos to populate CT/T side splits.</td></tr>`;
    const cls = s.side === "CT" ? "side-ct" : "side-t";
    return `<tr>
      <td><span class="side-tag ${cls}">${esc(s.side)}</span></td>
      <td class="mono num">${s.rounds}</td>
      <td class="mono num cell-bar" ${inlineBarStyle(s.win_pct, 100, s.side === "CT" ? "rgba(56,189,248,0.16)" : "rgba(245,158,11,0.16)")}>${s.win_pct.toFixed(0)}%</td>
      <td class="mono num">${s.kills}/${s.deaths}</td>
      <td class="mono num">${s.kd.toFixed(2)}</td>
      <td class="mono num">${s.adr.toFixed(1)}</td>
      <td class="mono num">${s.kast_pct.toFixed(0)}%</td>
      <td class="mono num">${s.opening_wr.toFixed(0)}%</td>
    </tr>`;
  };

  const maxEconK = Math.max(1, ...econ.map((e) => e.kills || 0));
  const econRows = econ.map((e) => `<tr>
    <td><strong>${esc(e.band)}</strong></td>
    <td class="mono num cell-bar" ${inlineBarStyle(e.kills, maxEconK, "rgba(245,158,11,0.15)")}>${e.kills}</td>
    <td class="mono num">${e.deaths}</td>
    <td class="mono num">${e.kd.toFixed(2)}</td>
    <td class="mono num">${e.damage}</td>
  </tr>`).join("");

  const hasData = Boolean(ct || t || econ.some((e) => e.kills || e.deaths || e.damage));
  const antiEcoRow = econ.find((e) => String(e.band || "").startsWith("Anti-Eco"));
  const pistolRow = econ.find((e) => String(e.band || "").startsWith("Pistol"));
  const gunRow = econ.find((e) => String(e.band || "").startsWith("Gun vs Gun"));
  let sideTip = "";
  if (antiEcoRow && antiEcoRow.deaths >= 4 && antiEcoRow.kd < 1.6) {
    sideTip = `Anti-Eco K/D is only ${antiEcoRow.kd.toFixed(2)} (${antiEcoRow.deaths} rifle deaths vs eco gear). Hold long sightlines against sub-$2000 buys instead of swinging tight pistol corners.`;
  } else if (pistolRow && (pistolRow.kills + pistolRow.deaths) >= 6 && pistolRow.kd < 0.8) {
    sideTip = `Pistol round K/D is ${pistolRow.kd.toFixed(2)} (${pistolRow.kills}K/${pistolRow.deaths}D). Slow your tap cadence on R1/R13 so recoil resets between head-level shots.`;
  } else if (ct && t && ct.rounds >= 10 && t.rounds >= 10) {
    const gap = ct.adr - t.adr;
    if (gap <= -12) sideTip = `CT side trails T by ${Math.abs(gap).toFixed(1)} ADR. Anchor from safer fall-back angles and spend utility earlier to delay executes.`;
    else if (gap >= 12) sideTip = `T side trails CT by ${gap.toFixed(1)} ADR. Pair entry peeks with teammate flashes instead of dry-swinging anchors.`;
    else sideTip = `CT and T sides are balanced (${Math.abs(gap).toFixed(1)} ADR gap)${gunRow && gunRow.deaths > 0 ? ` · Even-buy Gun vs Gun K/D: ${gunRow.kd.toFixed(2)}` : ""}.`;
  }
  wrap.innerHTML = `
    <div class="coach-extra-grid">
      <div class="ce-pane">
        <div class="ce-head"><span class="section-title">CT vs T Split</span></div>
        <table class="hl-table">
          <thead><tr><th>Side</th><th class="num">Rds</th><th class="num">Win%</th><th class="num">K/D</th><th class="num">Ratio</th><th class="num">ADR</th><th class="num">KAST</th><th class="num">Open%</th></tr></thead>
          <tbody>${sideRow(ct)}${sideRow(t)}</tbody>
        </table>
      </div>
      <div class="ce-pane">
        <div class="ce-head">
          <span class="section-title">Economy Duels</span>
          ${r.eco_adjusted_rating != null ? `<span class="meta-text mono">Eco-adj: <strong class="ce-hi">${r.eco_adjusted_rating.toFixed(2)}</strong> (${ecoDelta >= 0 ? "+" : ""}${ecoDelta.toFixed(2)})</span>` : ""}
        </div>
        <table class="hl-table">
          <thead><tr><th>Duel Context</th><th class="num">Kills</th><th class="num">Deaths</th><th class="num">K/D</th><th class="num">Damage</th></tr></thead>
          <tbody>${econRows || `<tr><td colspan="5" class="meta-text">No economy data yet.</td></tr>`}</tbody>
        </table>
        ${!hasData ? `<div class="meta-text mt8">Rescan demos in <strong>Demos</strong> to fill side and economy breakdowns for older cached matches.</div>` : ""}
      </div>
    </div>
    ${sideTip ? `<div class="ce-action-note"><strong>Action:</strong> ${esc(sideTip)}</div>` : ""}`;
}

function renderCoachTradesAndClutch(r, wrap) {
  const td = r.trade_detail || {};
  const pos = r.positioning || {};
  const tiers = r.clutch_tiers || [];

  const tradeStats = [
    ["Trade Kills (You → Mate)", td.trade_kills ?? 0, td.avg_trade_ms != null ? `${Math.round(td.avg_trade_ms)}ms avg refrag` : "—"],
    ["Tradeable Deaths Traded", `${td.deaths_traded ?? 0} / ${td.total_deaths ?? 0}`, `${(td.death_traded_pct ?? 0).toFixed(0)}% traded (excl. 1vX)`],
    ["Avg Mate Distance on Death", pos.avg_mate_dist_m != null ? `${pos.avg_mate_dist_m.toFixed(1)}m` : "—", "8–12m = ideal refrag spacing"],
    ["Crossfire Deaths (2+ enemies)", `${pos.crossfire_deaths ?? 0}`, `${(pos.crossfire_pct ?? 0).toFixed(0)}% of deaths`],
  ];

  const clutchRows = tiers.map((c) => `<tr>
    <td><strong>${esc(c.tier)}</strong></td>
    <td class="mono num">${c.attempts}</td>
    <td class="mono num">${c.wins}</td>
    <td class="mono num">${c.saves ?? 0}</td>
    <td class="mono num cell-bar" ${inlineBarStyle(c.win_pct, 100, "rgba(16,185,129,0.16)")}>${c.win_pct.toFixed(0)}%</td>
  </tr>`).join("");
  const mateDist = pos.avg_mate_dist_m;
  const tradeTip = mateDist != null && mateDist > 13
    ? `Average nearest teammate on tradeable deaths is ${mateDist.toFixed(1)}m away. Tighten entry/hold spacing to 8–12m so teammates can refrag.`
    : (pos.crossfire_pct ?? 0) >= 28
      ? `${(pos.crossfire_pct ?? 0).toFixed(0)}% of deaths are 2+ enemy crossfires. Slice angles thinner or smoke off one lane before swinging.`
      : (td.death_traded_pct ?? 0) < 24 && (td.total_deaths ?? 0) >= 10
        ? `Only ${(td.death_traded_pct ?? 0).toFixed(0)}% of your tradeable deaths are refragged. Call your contact 1s before swinging.`
        : "Solid trade spacing. Keep swinging together on entries and retakes.";

  wrap.innerHTML = `
    <div class="coach-extra-grid">
      <div class="ce-pane">
        <div class="ce-head"><span class="section-title">Trades &amp; Positioning</span></div>
        <div class="ce-kv-grid">
          ${tradeStats.map(([lbl, val, sub]) => `<div class="ce-kv"><span class="ce-k">${esc(lbl)}</span><span class="ce-v mono">${esc(val)}</span><span class="meta-text">${esc(sub)}</span></div>`).join("")}
        </div>
      </div>
      <div class="ce-pane">
        <div class="ce-head"><span class="section-title">Clutch Breakdown</span><span class="meta-text mono">Overall ${r.clutch_wr.toFixed(0)}% WR</span></div>
        <table class="hl-table">
          <thead><tr><th>Situation</th><th class="num">Attempts</th><th class="num">Wins</th><th class="num">Saved</th><th class="num">Win%</th></tr></thead>
          <tbody>${clutchRows || `<tr><td colspan="5" class="meta-text">No clutches tracked yet.</td></tr>`}</tbody>
        </table>
      </div>
    </div>
    <div class="ce-action-note"><strong>Action:</strong> ${esc(tradeTip)}</div>`;
}

function renderCoachDiscipline(r, wrap) {
  const d = r.discipline || {};
  const score = d.score ?? 0;
  const sCls = score >= 80 ? "st-ok" : score < 50 ? "st-err" : "st-miss";
  const convTxt = d.first_hit_conv_pct != null ? `${d.first_hit_conv_pct.toFixed(0)}% finish` : `${d.b1_hit_lost ?? 0} lost`;
  const cards = [
    ["Greedy Re-peeks", d.greedy_repeeks ?? 0, `${(d.greedy_repeeks_per_100k ?? 0).toFixed(1)} per 100 kills`],
    ["2v1 / Forced Swings", d.swung_after_kill ?? 0, "Multi-enemy / retake / flank"],
    ["Bad Reload Deaths", d.bad_reload_deaths ?? 0, `${(d.bad_reload_pct_of_deaths ?? 0).toFixed(1)}% of deaths (≥10 left)`],
    ["Caught w/ Util / Knife", `${d.caught_util_deaths ?? 0} / ${d.caught_knife_deaths ?? 0}`, `${(d.caught_pct_of_deaths ?? 0).toFixed(1)}% of deaths · ${d.caught_c4_deaths ?? 0} C4`],
    ["Early Crouch %", `${(d.early_crouch_pct ?? 0).toFixed(0)}%`, "Bullets 1–2 crouched (rifles)"],
    ["First-Hit Conversion", convTxt, `${d.b1_hit_lost ?? 0} lost after tagging first`],
    ["Man-Up Throw Deaths", d.man_up_deaths ?? 0, `${(d.man_up_pct_of_deaths ?? 0).toFixed(1)}% of deaths (advantage)`],
    ["Post-Plant T / Saves", `${d.post_plant_t_deaths ?? 0} / ${d.saves ?? 0}`, "T post-plant / outnumbered saves"],
    ["Self-Flashes", d.self_flashes ?? 0, `${d.self_blind_deaths ?? 0} died self-blinded`],
  ];

  const fat = d.fatigue || [];
  const fatRows = fat.map((f) => `<tr>
    <td><strong>${esc(f.game_num)}</strong></td>
    <td class="mono num">${f.matches}</td>
    <td class="mono num">${f.avg_rating.toFixed(2)}</td>
    <td class="mono num cell-bar" ${inlineBarStyle(f.avg_adr, 110, "rgba(245,158,11,0.16)")}>${f.avg_adr.toFixed(1)}</td>
  </tr>`).join("");

  const h1Adr = d.h1_adr ?? 0, h2Adr = d.h2_adr ?? 0;
  const hDelta = h2Adr - h1Adr;
  const sideAdjTxt = d.side_adj_h2_delta != null
    ? ` · Side-adj: ${d.side_adj_h2_delta >= 0 ? "+" : ""}${d.side_adj_h2_delta.toFixed(1)}`
    : "";

  const leaks = [
    ["bad reload", (d.bad_reload_pct_of_deaths ?? 0) * 1.8, `${(d.bad_reload_pct_of_deaths ?? 0).toFixed(1)}% of deaths`, "Only reload behind hard cover or under 10 bullets."],
    ["caught out", (d.caught_pct_of_deaths ?? 0) * 1.4, `${(d.caught_pct_of_deaths ?? 0).toFixed(1)}% of deaths`, "Clear danger angles before pulling out nades, knife, or C4."],
    ["greedy re-peek", (d.greedy_repeeks_per_100k ?? 0) * 1.2, `${(d.greedy_repeeks_per_100k ?? 0).toFixed(1)} per 100K`, "Reposition right after kill 1 instead of re-peeking the same angle."],
    ["failed first-hit conversion", d.first_hit_conv_pct != null && d.first_hit_conv_pct < 65 ? (65 - d.first_hit_conv_pct) * 0.9 : 0, `${(d.first_hit_conv_pct ?? 0).toFixed(0)}% finish`, "Pull down earlier on bullets 2–5 when you land the opening tag."],
    ["man-up throw", Math.max(0, (d.man_up_pct_of_deaths ?? 0) - 25) * 0.9, `${(d.man_up_pct_of_deaths ?? 0).toFixed(1)}% of deaths`, "Pair up in crossfires when up 5v4/4v3; make enemies swing into two guns."],
  ].sort((a, b) => b[1] - a[1]);
  const topLeak = leaks[0] && leaks[0][1] > 2 ? `Biggest leak: ${leaks[0][0]} (${leaks[0][2]}). ${leaks[0][3]}` : "Clean discipline so far. Keep resetting angles after picks.";

  wrap.innerHTML = `
    <div class="coach-extra-grid">
      <div class="ce-pane">
        <div class="ce-head">
          <span class="section-title">Fight &amp; Round Discipline</span>
          <span class="meta-text mono">Score: <strong class="${sCls}">${score}/100</strong></span>
        </div>
        <div class="ce-util-grid" style="grid-template-columns:repeat(3,minmax(0,1fr));">
          ${cards.map(([lbl, val, sub]) => `<div class="ce-kv"><span class="ce-k">${esc(lbl)}</span><span class="ce-v mono">${esc(val)}</span><span class="meta-text">${esc(sub)}</span></div>`).join("")}
        </div>
      </div>
      <div class="ce-pane">
        <div class="ce-head">
          <span class="section-title">Halves &amp; Session Fatigue</span>
          <span class="meta-text mono">H1→H2 ADR: ${hDelta >= 0 ? "+" : ""}${hDelta.toFixed(1)}${sideAdjTxt}</span>
        </div>
        <div class="ce-kv-grid" style="margin-bottom:10px;">
          <div class="ce-kv"><span class="ce-k">Half 1 (R1–12)</span><span class="ce-v mono">${h1Adr.toFixed(1)} ADR</span><span class="meta-text">${(d.h1_kd ?? 0).toFixed(2)} K/D</span></div>
          <div class="ce-kv"><span class="ce-k">Half 2 (R13–24)</span><span class="ce-v mono">${h2Adr.toFixed(1)} ADR</span><span class="meta-text">${(d.h2_kd ?? 0).toFixed(2)} K/D</span></div>
        </div>
        <table class="hl-table">
          <thead><tr><th>Session Game</th><th class="num">Matches</th><th class="num">Avg Score</th><th class="num">Avg ADR</th></tr></thead>
          <tbody>${fatRows || `<tr><td colspan="4" class="meta-text">No session history yet.</td></tr>`}</tbody>
        </table>
      </div>
    </div>
    <div class="ce-action-note"><strong>Action:</strong> ${esc(topLeak)}</div>`;
}

function renderCoachUtility(r, wrap) {
  const u = r.utility || {};
  const flashIco = typeof csWeaponIcon === "function" ? csWeaponIcon("flashbang") : "";
  const heIco = typeof csWeaponIcon === "function" ? csWeaponIcon("hegrenade") : "";
  const smkIco = typeof csWeaponIcon === "function" ? csWeaponIcon("smokegrenade") : "";
  const molIco = typeof csWeaponIcon === "function" ? csWeaponIcon("molotov") : "";

  const cards = [
    [flashIco, "Flashes Thrown", u.flashes_thrown ?? 0, `${(u.enemies_per_flash ?? 0).toFixed(2)} enemies / flash`],
    [flashIco, "Enemies Blinded", u.enemies_flashed ?? 0, `${(u.enemy_flash_s ?? 0).toFixed(1)}s total · ${u.flash_assists ?? 0} assists`],
    [flashIco, "Team Flashes", u.team_flashes ?? 0, `${(u.team_flash_s ?? 0).toFixed(1)}s total friendly blind`],
    [smkIco, "Smokes Thrown", u.smokes_thrown ?? 0, `${((u.smokes_thrown ?? 0) / Math.max(1, r.match_count)).toFixed(1)} / match`],
    [heIco, "HE Grenades", u.hes_thrown ?? 0, `${u.he_damage ?? 0} dmg total`],
    [molIco, "Molotov / Incendiary", u.molotovs_thrown ?? 0, `${u.fire_damage ?? 0} dmg total`],
    [heIco, "Unused on Death", u.unused_util_count ?? 0, `$${(u.unused_util_value ?? 0).toLocaleString()} lost`],
    [heIco, "Util Dmg / Match", r.util_dmg_per_match.toFixed(1), `${r.unused_util_per_death.toFixed(2)} nades left / death`],
  ];

  const utilTip = (u.team_flash_s ?? 0) >= Math.max(4, (u.enemy_flash_s ?? 0) * 0.6)
    ? `Team blind time (${(u.team_flash_s ?? 0).toFixed(1)}s) is almost matching enemy blind time. Throw high pop-flashes behind teammates.`
    : (u.unused_util_value ?? 0) >= 800 && r.unused_util_per_death >= 1.2
      ? `$${(u.unused_util_value ?? 0).toLocaleString()} in unused utility lost on death. Spend early HEs/mollies on defaults before taking dry duels.`
      : (u.enemies_per_flash ?? 0) < 0.7 && (u.flashes_thrown ?? 0) >= 5
        ? `Only ${(u.enemies_per_flash ?? 0).toFixed(2)} enemies blinded per flash. Learn one pop-flash per site entry.`
        : "Good utility discipline. Keep trading info smokes and pop-flashes for teammates.";
  const beltAudit = state.coachData?.utility_belt_audit;
  const beltRows = (beltAudit?.by_map || []).map((m) => `<tr>
    <td><strong>${esc(m.map_display)}</strong></td>
    <td class="mono num">${m.matches}</td>
    <td class="mono num ${m.unused_per_death >= 1.2 ? "st-err" : m.unused_per_death < 0.7 ? "st-ok" : ""}">${m.unused_per_death.toFixed(2)}</td>
    <td class="mono num">$${Math.round(m.value_per_death).toLocaleString()}</td>
    <td class="mono num">${m.unused_count}</td>
    <td class="mono num">${m.early_unused}</td>
  </tr>`).join("");
  const beltSection = beltRows ? `
    <div class="ce-head" style="margin-top:12px;">
      <span class="section-title">Pre-Round Utility Belt Audit</span>
      <span class="meta-text mono">${beltAudit.total_unused} nades · $${Number(beltAudit.total_value || 0).toLocaleString()} lost</span>
    </div>
    <table class="hl-table">
      <thead><tr><th>Map</th><th class="num">Matches</th><th class="num">Unused/D</th><th class="num">$/Death</th><th class="num">Total</th><th class="num">Early</th></tr></thead>
      <tbody>${beltRows}</tbody>
    </table>
    <div class="meta-text" style="margin-top:6px;">${esc(beltAudit.tip || "")}</div>` : "";
  wrap.innerHTML = `
    <div class="ce-head"><span class="section-title">Utility Efficiency</span></div>
    <div class="ce-util-grid">
      ${cards.map(([ico, lbl, val, sub]) => `<div class="ce-kv">
        <span class="ce-k">${ico}<span>${esc(lbl)}</span></span>
        <span class="ce-v mono">${esc(val)}</span>
        <span class="meta-text">${esc(sub)}</span>
      </div>`).join("")}
    </div>
    ${beltSection}
    <div class="ce-action-note"><strong>Action:</strong> ${esc(utilTip)}</div>`;
}

function renderCoachBenchmarks(r, wrap) {
  const rows = COACH_BENCHMARKS.map((b) => {
    const val = b.get(r);
    if (val == null || !Number.isFinite(val)) {
      return `<tr><td><strong>${esc(b.label)}</strong></td><td class="mono num">—</td><td colspan="4" class="meta-text">Insufficient data</td></tr>`;
    }
    let tierIdx = 0;
    for (let i = 0; i < b.tiers.length; i++) {
      if (b.higherBetter ? val >= b.tiers[i] : val <= b.tiers[i]) tierIdx = i + 1;
    }
    const min = b.tiers[0], max = b.tiers[3];
    const pct = b.higherBetter
      ? Math.max(2, Math.min(98, ((val - min) / (max - min)) * 100))
      : Math.max(2, Math.min(98, ((min - val) / (min - max)) * 100));
    const badge = tierIdx >= 4 ? "FACEIT 10+" : tierIdx === 0 ? "Below Nova" : BENCH_LABELS[tierIdx - 1];
    const bCls = tierIdx >= 3 ? "st-ok" : tierIdx <= 1 ? "st-err" : "meta-text";
    return `<tr>
      <td><strong>${esc(b.label)}</strong></td>
      <td class="mono num"><strong>${val.toFixed(b.unit === "ms" ? 0 : b.unit === "°" ? 1 : 0)}${esc(b.unit)}</strong></td>
      <td class="bench-bar-cell">
        <div class="bench-track">
          <span class="bench-tick" style="left:25%"></span>
          <span class="bench-tick" style="left:50%"></span>
          <span class="bench-tick" style="left:75%"></span>
          <span class="bench-marker" style="left:${pct.toFixed(1)}%"></span>
        </div>
      </td>
      <td class="mono num ${bCls}">${esc(badge)}</td>
    </tr>`;
  }).join("");

  const scored = COACH_BENCHMARKS.map((b) => {
    const val = b.get(r);
    if (val == null || !Number.isFinite(val)) return null;
    const min = b.tiers[0], max = b.tiers[3];
    const pct = b.higherBetter ? ((val - min) / (max - min)) * 100 : ((min - val) / (min - max)) * 100;
    return { label: b.label, pct, val, unit: b.unit, target: b.tiers[2] };
  }).filter(Boolean).sort((a, b) => a.pct - b.pct);
  const weakBench = scored[0];
  const benchTip = weakBench
    ? `Lowest benchmark: ${weakBench.label} (${weakBench.val.toFixed(weakBench.unit === "ms" ? 0 : weakBench.unit === "°" ? 1 : 0)}${weakBench.unit} vs LE/FACEIT 6 target ${weakBench.target}${weakBench.unit}). Focus drills on that metric first.`
    : "Scan more matches to compare against rank benchmarks.";

  wrap.innerHTML = `
    <div class="ce-head">
      <span class="section-title">Rank Benchmarks</span>
      <span class="meta-text mono">${BENCH_LABELS.join(" · ")}</span>
    </div>
    <table class="hl-table">
      <thead><tr><th>Metric</th><th class="num">You</th><th>Tier Scale (Low → Pro)</th><th class="num">Bracket</th></tr></thead>
      <tbody>${rows}</tbody>
    </table>
    <div class="ce-action-note"><strong>Action:</strong> ${esc(benchTip)}</div>`;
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
    const col = l.side === "CT" ? "#38BDF8" : "#F5A623";
    return `<g class="lineup-item" data-lineup-idx="${idx}">
      <title>${esc(`${l.name} (${l.side} · ${l.kind}): ${l.aim}`)}</title>
      <path d="M${l.sx} ${l.sy} Q${mx} ${my} ${l.tx} ${l.ty}" fill="none" stroke="${col}" stroke-width="${(3.2 * zScale).toFixed(2)}" stroke-dasharray="${(10 * zScale).toFixed(1)} ${(6 * zScale).toFixed(1)}" opacity="0.86"/>
      <circle cx="${l.sx}" cy="${l.sy}" r="${(9 * zScale).toFixed(2)}" fill="#0B0E14" stroke="${col}" stroke-width="${(3 * zScale).toFixed(2)}"/>
      <circle cx="${l.tx}" cy="${l.ty}" r="${(26 * zScale).toFixed(2)}" fill="rgba(56,189,248,0.22)" stroke="#38BDF8" stroke-width="${(2.2 * zScale).toFixed(2)}" stroke-dasharray="${(6 * zScale).toFixed(1)} ${(4 * zScale).toFixed(1)}"/>
      <text x="${l.tx}" y="${(l.ty + 5 * zScale).toFixed(1)}" text-anchor="middle" font-size="${(16 * zScale).toFixed(1)}" font-weight="700" fill="#E6EDF3" stroke="#0B0E14" stroke-width="${(3 * zScale).toFixed(2)}" paint-order="stroke" font-family="JetBrains Mono, monospace">${esc(l.name)}</text>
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
    wrap.innerHTML = `<div class="meta-text" style="padding:12px 0;">No map coordinates recorded yet. Click <strong>Scan Archive</strong> to capture kill, death, flash, and smoke positions.</div>`;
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
    ? `${legacyHiddenCount} legacy dot${legacyHiddenCount === 1 ? "" : "s"} hidden (rescan demo for elevation)`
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

  let bgSvg, toSvg, dotR, strokeW, modeLabel;
  if (radar) {
    const radarFile = (isMultiLevel && levelFilter === "lower") ? radar.lowerFile : radar.file;
    bgSvg = `<image href="${esc(radarFile)}" x="0" y="0" width="1024" height="1024" opacity="0.88" preserveAspectRatio="xMidYMid meet" />`;
    toSvg = (x, y) => [
      Math.max(0, Math.min(1024, (x - radar.pos_x) / radar.scale)),
      Math.max(0, Math.min(1024, (radar.pos_y - y) / radar.scale)),
    ];
    dotR = (k) => (k === "k" || k === "d" ? 12.5 : 9);
    strokeW = 3.2;
    modeLabel = "official radar overview (click any dot to inspect)";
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
    modeLabel = "world X/Y auto-fit (click any dot to inspect)";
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
    const col = p.k === "k" ? "#10B981" : p.k === "d" ? "#EF4444" : p.k === "f" ? "#F59E0B" : "#38BDF8";
    const lbl = p.k === "k" ? "Kill" : p.k === "d" ? "Death" : p.k === "f" ? "Flash" : "Smoke";
    const rTag = p.r ? ` R${p.r}` : "";
    const wTag = p.w ? ` · ${typeof csWeaponName === "function" ? csWeaponName(p.w) : p.w}` : "";
    const dimOp = selectedIdx >= 0 && !isSel ? "0.42" : "0.92";
    const curR = (baseR * zScale).toFixed(2);
    const curSw = (strokeW * zScale).toFixed(2);

    return `<circle class="heat-dot${isSel ? " is-sel" : ""}" data-heat-idx="${idx}" data-base-r="${baseR}"
      cx="${cx.toFixed(1)}" cy="${cy.toFixed(1)}" r="${curR}"
      fill="${col}" fill-opacity="${dimOp}"
      stroke="rgba(11,14,20,0.92)" stroke-width="${curSw}">
      <title>${esc(`${lbl}${rTag} (${p.s === 3 ? "CT" : "T"})${wTag}${p.rs ? ": " + p.rs : ""}`)}</title>
    </circle>`;
  }).join("");

  const buildSightlineMarkup = (selIdx, sc) => {
    if (selIdx < 0 || !ptMeta[selIdx]) return "";
    const { p, cx, cy, opp, baseR } = ptMeta[selIdx];
    const ring = `<circle data-heat-sl="ring" data-base-r="${baseR + 8}" cx="${cx.toFixed(1)}" cy="${cy.toFixed(1)}" r="${((baseR + 8) * sc).toFixed(2)}"
      fill="none" stroke="#F8FAFC" stroke-width="${(3.5 * sc).toFixed(2)}" stroke-opacity="0.95" pointer-events="none" />`;
    if (!opp) return ring;
    const [ox, oy] = opp;
    const lineCol = p.k === "d" ? "#EF4444" : "#10B981";
    return `
      <line data-heat-sl="line" x1="${ox.toFixed(1)}" y1="${oy.toFixed(1)}" x2="${cx.toFixed(1)}" y2="${cy.toFixed(1)}"
            stroke="${lineCol}" stroke-width="${(4.5 * sc).toFixed(2)}" stroke-dasharray="${(14 * sc).toFixed(1)} ${(9 * sc).toFixed(1)}" stroke-opacity="0.9" pointer-events="none" />
      <circle data-heat-sl="opp" cx="${ox.toFixed(1)}" cy="${oy.toFixed(1)}" r="${(10.5 * sc).toFixed(2)}"
              fill="#0B0E14" stroke="${lineCol}" stroke-width="${(4.5 * sc).toFixed(2)}" pointer-events="none" />
      ${ring}`;
  };

  const inMapsTab = wrap.id === "maps-radar-stage";
  const mapObj = (r.maps || []).find((m) => m.map === selMap);
  const leftControls = inMapsTab
    ? `<div class="bar-group">
         <strong class="section-title">${esc(mapObj ? mapObj.map_display : selMap.replace(/^(de|cs)_/, ""))}</strong>
         ${mapObj?.workshop_url ? `<a class="ext-link" href="#" data-open-url="${esc(mapObj.workshop_url)}">Lineups ↗</a>` : ""}
       </div>`
    : `<div class="spray-weapon-pills">${maps.map((m) => `<button class="spray-pill${m === selMap ? " active" : ""}" data-heat-map="${esc(m)}">${esc(m.replace(/^(de|cs)_/, ""))}</button>`).join("")}</div>`;

  const sides = [["all", "All"], ["3", "CT"], ["2", "T"]].map(([id, lbl]) =>
    `<button class="spray-pill${sideFilter === id ? " active" : ""}" data-heat-side="${id}">${lbl}</button>`).join("");

  const levelControls = isMultiLevel
    ? `<div class="spray-weapon-pills heat-level-pills" role="group" aria-label="Radar level"${legacyNote ? ` title="${esc(legacyNote)}"` : ""}>${
        [["all", "All"], ["upper", "Upper"], ["lower", "Lower"]].map(([id, lbl]) =>
          `<button class="spray-pill${levelFilter === id ? " active" : ""}" type="button" data-heat-level="${id}" aria-pressed="${levelFilter === id}">${lbl}</button>`).join("")
      }</div>`
    : "";

  const kindMeta = [
    ["k", "Kill", "#10B981"],
    ["d", "Death", "#EF4444"],
    ["f", "Flash", "#F59E0B"],
    ["s", "Smoke", "#38BDF8"],
  ];
  const kindToggles = kindMeta.map(([k, lbl, col]) => {
    const isOn = kinds[k] !== false;
    const cnt = kindCounts[k] || 0;
    return `<button class="heat-kind-btn${isOn ? " on" : ""}" type="button" data-heat-kind="${k}" aria-pressed="${isOn}" title="Toggle ${lbl} points">
      <i class="spray-leg-dot" style="background:${col}"></i>${lbl}<span class="heat-kind-cnt mono">${cnt}</span>
    </button>`;
  }).join("");

  const showLineups = Boolean(state.coachHeatShowLineups);
  const lineupCount = (CS2_SMOKE_LINEUPS[selMap.toLowerCase()] || []).length;
  const lineupToggle = lineupCount > 0
    ? `<button class="heat-kind-btn${showLineups ? " on" : ""}" type="button" id="btn-heat-lineups" aria-pressed="${showLineups}" title="Show SVG smoke lineup arcs">
        <i class="spray-leg-dot" style="background:#38BDF8"></i>Lineups<span class="heat-kind-cnt mono">${lineupCount}</span>
      </button>`
    : "";
  const lineupSvg = showLineups ? buildSmokeLineupsSvg(selMap, zScale) : "";
  const zoomPctLabel = view.z <= 1.01 ? "100%" : `${view.z.toFixed(1)}x`;
  const zoomControls = `
    <div class="heat-zoom-group" title="Scroll wheel to zoom · Drag to pan · Double-click to zoom in">
      <button class="heat-zoom-btn" type="button" id="btn-heat-zout" ${view.z <= 1.01 ? "disabled" : ""} aria-label="Zoom out">−</button>
      <button class="heat-zoom-btn heat-zoom-pct mono${view.z > 1.01 ? " is-zoomed" : ""}" type="button" id="btn-heat-zreset" title="Reset zoom">${zoomPctLabel}</button>
      <button class="heat-zoom-btn" type="button" id="btn-heat-zin" ${view.z >= 4.99 ? "disabled" : ""} aria-label="Zoom in">+</button>
    </div>`;

  const deathCount = pts.filter((p) => p.k === "d").length;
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

    const fmtKd = (k, d) => d > 0 ? (k / d).toFixed(2) : (k > 0 ? `${k}.0` : "—");
    const mapTitle = mapObj ? mapObj.map_display : selMap.replace(/^(de|cs)_/, "");
    const kpiHtml = mapObj
      ? `<div class="ma-kpis mono">
           <div><span>Win%</span><strong class="${mapObj.win_pct >= 55 ? "st-ok" : mapObj.win_pct < 45 ? "st-err" : ""}">${mapObj.win_pct.toFixed(0)}%</strong></div>
           <div><span>Score</span><strong>${mapObj.rating.toFixed(2)}</strong></div>
           <div><span>ADR</span><strong>${mapObj.adr.toFixed(0)}</strong></div>
           <div><span>Opening</span><strong>${mapObj.opening_wr.toFixed(0)}%</strong></div>
         </div>`
      : "";

    const sideHtml = `<div class="ma-row-kv mono">
      <span>CT: <strong>${ctK}K/${ctD}D</strong> (${fmtKd(ctK, ctD)})</span>
      <span>T: <strong>${tK}K/${tD}D</strong> (${fmtKd(tK, tD)})</span>
    </div>`;

    const rangeHtml = `<div class="ma-ranges mono">
      <span>&lt;10m <strong>${rangeB.close[0]}/${rangeB.close[1]}</strong></span>
      <span>10–22m <strong>${rangeB.mid[0]}/${rangeB.mid[1]}</strong></span>
      <span>&gt;22m <strong>${rangeB.long[0]}/${rangeB.long[1]}</strong></span>
    </div>`;

    const strongHtml = strongSpots.length
      ? strongSpots.map((z) => `<div class="ma-chip ok"><strong>Hold ${esc(z.name)}</strong><span class="mono">${z.k}K / ${z.d}D</span></div>`).join("")
      : `<div class="meta-text" style="font-size:11px;">Not enough kill-heavy angles yet.</div>`;

    const avoidHtml = avoidSpots.length
      ? avoidSpots.map((z) => {
          const avgD = z.distCnt ? Math.round(z.distSum / z.distCnt) : 16;
          const topW = Object.entries(z.held).sort((a, b) => b[1] - a[1])[0]?.[0] || "ak47";
          const wLbl = typeof csWeaponName === "function" ? csWeaponName(topW) : topW;
          return `<div class="ma-chip err">
            <div><strong>Avoid ${esc(z.name)}</strong> <span class="meta-text mono">~${avgD}m · ${esc(wLbl)}</span></div>
            <div class="bar-group" style="gap:5px;">
              <span class="mono st-err">${z.k}K / ${z.d}D</span>
              <button class="btn btn-sm" style="height:20px;padding:0 6px;font-size:10.5px;" type="button" data-map-drill-wpn="${esc(topW)}" data-map-drill-dist="${avgD}" data-map-drill-lbl="${esc(`${mapTitle} · ${z.name}`)}">Practice</button>
            </div>
          </div>`;
        }).join("")
      : `<div class="meta-text" style="font-size:11px;">No clear losing zones flagged yet.</div>`;

    const utilParts = [];
    if (goodUtil.length) {
      utilParts.push(`<div class="ma-util-line ok">✓ <strong>Good utility:</strong> ${goodUtil.map((u) => `${esc(u.name)} (${u.f}F/${u.s}S)`).join(", ")}</div>`);
    }
    if (badUtil.length) {
      utilParts.push(`<div class="ma-util-line err">✗ <strong>Low-impact:</strong> ${badUtil.map((u) => `${esc(u.name)} (${u.f}F/${u.s}S)`).join(", ")}</div>`);
    }
    if (!utilParts.length) {
      utilParts.push(`<div class="meta-text" style="font-size:11px;">${flashes} flash${flashes === 1 ? "" : "es"} · ${smokes} smoke${smokes === 1 ? "" : "s"} plotted on ${esc(mapTitle)}.</div>`);
    }

    return `<div class="ma-panel">
      <div class="ma-head">
        <strong>${esc(mapTitle)} Analysis</strong>
        <span class="meta-text mono">${pts.length} pts</span>
      </div>
      ${kpiHtml}
      ${sideHtml}
      <div class="ma-sec"><span class="ma-lbl">Engagement ranges</span>${rangeHtml}</div>
      <div class="ma-sec"><span class="ma-lbl">Strong holds</span>${strongHtml}</div>
      <div class="ma-sec"><span class="ma-lbl">Zones to avoid</span>${avoidHtml}</div>
      <div class="ma-sec"><span class="ma-lbl">Flashes &amp; smokes</span>${utilParts.join("")}</div>
    </div>`;
  };

  const buildInspectorHtml = (selIdx) => {
    const analysis = buildMapAnalysisHtml();
    if (selIdx < 0 || !ptMeta[selIdx]) {
      return `<div class="heat-event-slot">
        <div class="heat-event-empty meta-text">Click any dot on the radar to inspect its kill/death sightline &amp; fix.</div>
      </div>${analysis}`;
    }
    const p = ptMeta[selIdx].p;
    const isDeath = p.k === "d";
    const isKill = p.k === "k";
    const badgeCls = isDeath ? "err" : isKill ? "ok" : "warn";
    const badgeTxt = isDeath ? "DEATH" : isKill ? "KILL" : p.k === "f" ? "FLASH" : "SMOKE";
    const sideTxt = p.s === 3 ? "CT" : p.s === 2 ? "T" : "";
    const wIco = p.w && typeof csWeaponIcon === "function" ? csWeaponIcon(p.w) : "";
    const wName = p.w ? (typeof csWeaponName === "function" ? csWeaponName(p.w) : p.w) : "";
    const metaParts = [
      p.r ? `R${p.r}` : "",
      sideTxt,
      wName ? `${isDeath ? "vs " : ""}${wName}${p.hs ? " (HS)" : ""}` : "",
      p.dm != null ? `${p.dm}m` : "",
    ].filter(Boolean).join(" · ");

    const reasonHtml = isDeath
      ? (p.rs
          ? `<div class="heat-ins-reason"><strong>Why you died:</strong> ${esc(p.rs)}</div>`
          : `<div class="heat-ins-reason meta-text">Rescan demos via <strong>Scan Archive</strong> to generate per-death diagnosis and killer sightlines for older matches.</div>`)
      : isKill
        ? `<div class="heat-ins-reason"><strong>Kill event:</strong> ${esc(metaParts || "Elimination")}${p.ox != null ? " · Dashed green line points to victim position." : ""}</div>`
        : `<div class="heat-ins-reason"><strong>${esc(badgeTxt)} detonation</strong> ${p.r ? `in R${p.r}` : ""} (${esc(sideTxt)} side).</div>`;

    const tipHtml = p.tip
      ? `<div class="heat-ins-tip"><strong>How to do better:</strong> ${esc(p.tip)}</div>`
      : "";

    const deathClipHtml = isDeath
      ? (p.tk != null
          ? `<div class="heat-death-clip-row">
               <button class="btn btn-sm btn-primary" type="button"
                 data-death-clip-mid="${esc(p.mid || "")}"
                 data-death-clip-round="${esc(p.r || 0)}"
                 data-death-clip-tick="${esc(p.tk)}"
                 ${p.mid ? "" : `disabled title="Match ID missing for this event"`}>Watch Death (6s)</button>
               <span class="meta-text mono heat-death-hint">~25s cold · ~10s warm</span>
             </div>`
          : `<div class="heat-death-clip-row">
               <button class="btn btn-sm" type="button" disabled title="Rescan demo to enable tick-accurate death clips">Watch Death (6s)</button>
               <span class="meta-text heat-death-hint">Rescan demo to enable</span>
             </div>`)
      : "";

    return `
      <div class="heat-event-slot">
        <div class="heat-dock-content ${badgeCls}">
          <div class="heat-ins-head">
            <div class="bar-group">
              <span class="heat-ins-badge ${badgeCls}">${badgeTxt}</span>
              <span class="wpn-chip mono">${wIco}<span>${esc(metaParts)}</span></span>
            </div>
            <div class="bar-group">
              <button class="btn btn-sm" type="button" data-heat-step="-1" title="Previous event">◀</button>
              <span class="meta-text mono">${selIdx + 1}/${pts.length}</span>
              <button class="btn btn-sm" type="button" data-heat-step="1" title="Next event">▶</button>
              ${p.mid ? `<button class="btn btn-sm" type="button" data-open-match="${esc(p.mid)}">Match ↗</button>` : ""}
              <button class="btn btn-sm" type="button" data-heat-clear="1" title="Clear selection">✕</button>
            </div>
          </div>
          ${reasonHtml}
          ${tipHtml}
          ${deathClipHtml}
        </div>
      </div>${analysis}`;
  };

  wrap.innerHTML = `
    <div class="spray-toolbar">
      ${leftControls}
      <div class="bar-group">
        <div class="spray-weapon-pills">${sides}</div>
        ${levelControls}
        <div class="heat-kind-group">${kindToggles}${lineupToggle}</div>
        ${zoomControls}
      </div>
    </div>
    ${legacyNote ? `<div class="heat-legacy-note meta-text" title="${esc(legacyNote)}">${esc(legacyNote)}</div>` : ""}
    <div class="heat-stage">
      <div class="heat-frame">
        <div class="heat-canvas-wrap">
          <svg viewBox="${view.x.toFixed(1)} ${view.y.toFixed(1)} ${view.vw.toFixed(1)} ${view.vw.toFixed(1)}" class="heat-svg${view.z > 1.01 ? " is-zoomed" : ""}" role="img" aria-label="Interactive 2D match event radar for ${esc(selMap)}${isMultiLevel && levelFilter !== "all" ? ` (${esc(levelFilter)})` : ""}">
            <rect x="0" y="0" width="1024" height="1024" fill="#0B0E14" data-heat-bg="1" />
            ${bgSvg}
            ${lineupSvg}
            <g id="heat-sightline-layer" pointer-events="none">${buildSightlineMarkup(selectedIdx, zScale)}</g>
            <g id="heat-dots-layer">${circles}</g>
          </svg>
        </div>
        <div class="heat-inspector-dock" id="heat-inspector-dock">${buildInspectorHtml(selectedIdx)}</div>
      </div>
    </div>`;

  const svg = wrap.querySelector(".heat-svg");
  const slLayer = wrap.querySelector("#heat-sightline-layer");
  const dock = wrap.querySelector("#heat-inspector-dock");
  const zOutBtn = wrap.querySelector("#btn-heat-zout");
  const zResetBtn = wrap.querySelector("#btn-heat-zreset");
  const zInBtn = wrap.querySelector("#btn-heat-zin");
  wrap.querySelector("#btn-heat-lineups")?.addEventListener("click", () => {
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
      const steamid64 = $("sel-coach-player")?.value || state.coachData?.steamid64 || "";
      if (!mid || !steamid64 || !Number.isFinite(tick) || tick < 0) {
        if (typeof toast === "function") toast("Missing death event details.", 3500, "err");
        return;
      }
      ipc("coach.death_clip", { match_id: mid, steamid64, round: Number.isFinite(round) ? round : 0, tick })
        .then((res) => {
          if (typeof toast !== "function") return;
          if (res?.action === "queued" || res?.action === "launched")
            toast(`Sent death clip request for R${round} to ClipSharp.`, 3500, "ok");
          else if (res?.action === "github")
            toast("ClipSharp is not installed. Opened GitHub page.", 3200);
          else if (res?.ok === false)
            toast(res.error || "Death clip request failed.", 4000, "err");
        })
        .catch((err) => {
          if (typeof toast === "function") toast(`Death clip error: ${err.message}`, 4000, "err");
        });
      return;
    }
    const drillBtn = e.target?.closest?.("[data-map-drill-wpn]");
    if (drillBtn) {
      state.coachSprayWeapon = drillBtn.dataset.mapDrillWpn;
      state.sprayDistM = parseInt(drillBtn.dataset.mapDrillDist, 10) || 16;
      state.sprayContextLabel = drillBtn.dataset.mapDrillLbl || null;
      state.coachSprayMode = "practice";
      state.mechSubtab = "spray";
      if (typeof switchTab === "function") switchTab("mechanics");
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

  wrap.querySelectorAll("[data-heat-map]").forEach((btn) => btn.addEventListener("click", () => {
    state.coachHeatMap = btn.dataset.heatMap;
    state.coachHeatSelectedKey = null;
    renderCoachHeatmaps(r, wrap);
  }));
  wrap.querySelectorAll("[data-heat-side]").forEach((btn) => btn.addEventListener("click", () => {
    state.coachHeatSide = btn.dataset.heatSide;
    state.coachHeatSelectedKey = null;
    renderCoachHeatmaps(r, wrap);
  }));
  wrap.querySelectorAll("[data-heat-level]").forEach((btn) => btn.addEventListener("click", () => {
    state.coachHeatLevel = btn.dataset.heatLevel;
    renderCoachHeatmaps(r, wrap);
  }));
  wrap.querySelectorAll("[data-heat-kind]").forEach((btn) => btn.addEventListener("click", () => {
    const k = btn.dataset.heatKind;
    state.coachHeatKinds[k] = state.coachHeatKinds[k] === false;
    state.coachHeatSelectedKey = null;
    renderCoachHeatmaps(r, wrap);
  }));
}
