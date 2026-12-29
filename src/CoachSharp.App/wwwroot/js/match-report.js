/* The report of one match on the Matches page, and the short summary that pops up after a match. */

/** Rounds with 3 or more kills, best first. */
function extractMatchHighlights(points, matchId) {
  const rounds = new Map();
  for (const p of points || []) {
    if (p.k !== "k" || !p.r || (matchId && p.mid && p.mid !== matchId)) continue;
    let b = rounds.get(p.r);
    if (!b) rounds.set(p.r, b = { round: p.r, kills: 0, hs: 0, side: p.s === 3 ? "CT" : p.s === 2 ? "T" : "", weapons: [] });
    b.kills++;
    if (p.hs) b.hs++;
    if (p.w && !b.weapons.includes(p.w)) b.weapons.push(p.w);
  }
  return [...rounds.values()].filter((b) => b.kills >= 3).sort((a, b) => b.kills - a.kills || a.round - b.round);
}

function reportSection(title, body, right = "") {
  return `<div class="section"><div class="section-head"><h2>${title}</h2>${right}</div>${body}</div>`;
}
function statLine(label, value, note = "", cls = "") {
  return `<div class="stat-line"><span class="k">${label}</span><span class="v ${cls}">${value}</span><span class="n">${note}</span></div>`;
}

function reportNumbers(detail) {
  const r = detail.report;
  const base = new Map((detail.baseline_deltas || []).map((d) => [d.key, d]));
  const against = (key) => {
    const d = base.get(key);
    if (!d || !d.delta) return "";
    const digits = key === "score" ? 2 : d.unit === "ms" ? 0 : 1;
    return `<span class="${d.better ? "good" : "bad"}">${d.delta > 0 ? "+" : "−"}${Math.abs(d.delta).toFixed(digits)}${d.unit === "ms" ? " ms" : d.unit} vs usual</span>`;
  };
  const cells = KPIS.map(([key, label, text]) => (key === "kd" ? [key, "K / D / A", `${detail.kills} / ${detail.deaths} / ${detail.assists}`] : [key, label, text(r)]));
  return cells.map(([key, label, v]) => `<div class="row-btn plain"><b>${label}</b><span class="val">${v}</span><span class="note">${against(key)}</span></div>`).join("");
}

function reportHtml(detail) {
  const r = detail.report;
  const art = mapArtFileForMap(detail.map_display);
  const lost = Math.max(0, detail.rounds_played - detail.rounds_won);
  const best = (r.cards || []).slice().sort((a, b) => b.score - a.score)[0];
  const worst = (r.weak_spots || [])[0];
  const hs = detail.half_split;
  const belt = detail.utility_belt;
  const d = r.discipline || {};
  const noGun = (d.caught_util_deaths ?? 0) + (d.caught_knife_deaths ?? 0) + (d.caught_c4_deaths ?? 0);

  const hero = `<div class="match-hero">${art ? `<div class="art" style="background-image:url('${esc(art)}')"></div>` : ""}<div>
      <h1>${esc(detail.map_display)}</h1>
      <p class="score">${detail.won ? "Won" : "Lost"} ${detail.rounds_won} : ${lost}, ${esc(fmtShortMatchDate(detail.played_at_utc))}</p>
      ${detail.role?.label ? `<p>Your role: <strong>${esc(detail.role.label)}</strong>${detail.role.reason ? `, ${facts(detail.role.reason)}` : ""}</p>` : ""}
      ${best || worst ? `<p>${best ? `Went well: ${esc(best.label.toLowerCase())}, ${best.score} of 100. ` : ""}${worst ? `Work on: ${esc(worst.title[0].toLowerCase() + worst.title.slice(1))}.` : ""}</p>` : ""}</div></div>`;
  const clipBtn = `<button class="btn" type="button" data-open-clipper="${esc(detail.match_id)}">${detail.clipper_exe_found ? "Make clips in ClipSharp" : "Get ClipSharp to make clips"}</button>`;

  const half = (n, side, adr, kd, count) => `<tr><td>${n} half${side ? `, <span class="side-${esc(side.toLowerCase())}">${esc(side)}</span>` : ""}</td><td class="num">${count}</td><td class="num">${num(adr, 0)}</td><td class="num">${num(kd, 2)}</td></tr>`;

  return hero + `<div class="rounds-head"><h2>Rounds</h2>${roundKey(detail)}</div><div class="round-strip" id="report-strip" role="group" aria-label="Rounds"></div>
    <div class="round-part"><div class="round-top"><div id="report-round"></div><div class="bar-group">${clipBtn}</div></div></div><div class="report-body">` +
    `<div class="home-cols"><div><h2>Compared with your usual</h2><div class="rows">${reportNumbers(detail)}</div></div><div><h2>What to fix</h2>${(r.weak_spots || []).slice(0, 4).map(spotHtml).join("") || `<p class="meta-text">Nothing big to fix in this match.</p>`}</div></div>` +
    renderAimReview(detail.aim_review) +
    reportSection("Skills in this match", (r.cards || []).map((c) => statLine(esc(c.label), c.score, `${facts(c.primary)}, ${facts(c.detail)}`, c.score >= 80 ? "good" : c.score < 40 ? "bad" : "")).join("")) +
    (hs && (hs.h1_rounds > 0 || hs.h2_rounds > 0)
      ? reportSection("First and second half", `<table class="hl-table"><thead><tr><th>Half</th><th class="num">Rounds</th><th class="num">Damage/round</th><th class="num">K/D</th></tr></thead>
          <tbody>${half("First", hs.h1_side, hs.h1_adr, hs.h1_kd, hs.h1_rounds)}${half("Second", hs.h2_side, hs.h2_adr, hs.h2_kd, hs.h2_rounds)}</tbody></table>`) : "") +
    reportSection("Avoidable deaths",
      statLine("Peeked the same angle again", d.greedy_repeeks ?? 0) + statLine("Died reloading", d.bad_reload_deaths ?? 0) + statLine("Caught without a gun out", noGun) +
      (belt && belt.total_deaths > 0 ? statLine("Grenades you died with", belt.total_unused, `$${Number(belt.total_value || 0).toLocaleString("en-US")} lost, ${belt.early_unused || 0} early in the round`) : "")) + `</div>`;
}

/* ---------- Round by round ---------- */
/** Every round with your kills and your death, from the round results and the points on the radar. */
function matchRounds(detail) {
  const log = new Map((detail.round_log || []).map((x) => [x.r, x])), rounds = [];
  for (let n = 1; n <= Math.max(detail.rounds_played, ...log.keys()); n++) rounds.push({ n, won: log.has(n) ? log.get(n).w : null, side: log.get(n)?.s, kills: [], death: null });
  for (const p of detail.report.heatmap_points || []) {
    const at = rounds[p.r - 1];
    if (!at) continue;
    if (p.k === "k") at.kills.push(p);
    else if (p.k === "d") at.death = p;
  }
  return rounds;
}

function roundKey(detail) {
  const known = (detail.round_log || []).length > 0;
  return `<p class="round-key">${known ? `<span><i class="won"></i>Won</span><span><i></i>Lost</span>` : ""}<span><i class="star"></i>3 or more kills</span><span><i class="dm"></i>You died</span><span>Each small bar is a kill</span></p>`;
}

function renderRounds(detail) {
  const rounds = matchRounds(detail);
  // Start at the round worth talking about: the best one, or else the first.
  if (!rounds.some((x) => x.n === state.matchRound)) state.matchRound = rounds.slice().sort((a, b) => b.kills.length - a.kills.length)[0]?.n ?? 1;
  $("report-strip").innerHTML = rounds.map((x) => {
    const k = x.kills.length, on = x.n === state.matchRound;
    const label = `Round ${x.n}${x.won === null ? "" : x.won ? ", won" : ", lost"}, ${plural(k, "kill")}${x.death ? ", died" : ""}`;
    return `<button class="rd ${x.won ? "won" : ""} ${k >= 3 ? "star" : ""} ${x.death ? "died" : ""} ${x.n === 13 ? "half" : ""}" type="button" data-round="${x.n}" aria-pressed="${on}" tabindex="${on ? 0 : -1}" title="${label}" aria-label="${label}">
      ${k >= 3 ? `<b>${k >= 5 ? "Ace" : `${k} kills`}</b>` : `<span class="ks">${"<i></i>".repeat(k)}</span>`}<small>${x.n}</small></button>`;
  }).join("");
  const x = rounds[state.matchRound - 1], hs = x.kills.filter((p) => p.hs).length, side = x.side ?? x.kills[0]?.s ?? x.death?.s;
  const weapons = [...new Set(x.kills.map((p) => p.w).filter(Boolean))];
  $("report-round").innerHTML = `<h2>Round ${x.n}${x.won === null ? "" : x.won ? ", won" : ", lost"}${side ? ` as ${side === 3 ? "CT" : "T"}` : ""} ${weapons.map((w) => `<span class="wpn-chip">${csWeaponIcon(w)}${esc(csWeaponName(w))}</span>`).join("")}</h2>
    <p>${x.kills.length ? `${x.kills.length >= 5 ? "Ace" : plural(x.kills.length, "kill")}${hs ? `, ${plural(hs, "headshot")}` : ""}.` : "No kills."} ${x.death ? (x.death.rs ? `<strong>Why you died:</strong> ${esc(x.death.rs)}` : "You died.") : "You survived."}</p>
    ${x.death?.tip ? `<p><strong>Next time:</strong> ${esc(x.death.tip)}</p>` : ""}`;
}

function pickRound(n) {
  if (!state.matchDetail?.report) return;
  state.matchRound = n;
  renderRounds(state.matchDetail);
  document.querySelector(`#report-strip [data-round="${n}"]`)?.focus();
}

let _reportSeq = 0;

/** Opens the report of one match on the Matches page, from anywhere in the app. */
function openMatchReport(matchId) {
  if (!matchId) return;
  if (state.openMatchId !== matchId) { state.openMatchId = matchId; state.matchDetail = null; state.matchRound = null; }
  state.matchList = false;
  if (state.activeTab === "matches" && hasMatches()) renderMatchesPage(state.coachData.report); else switchTab("matches");
  $("rail-main").scrollTop = 0;
  document.querySelector("#coach-rail [aria-current]")?.focus({ preventScroll: true });
}

async function loadMatchReport() {
  const box = $("match-report"), id = state.openMatchId;
  if (state.matchDetail?.match_id === id) { setLookMap(state.matchDetail.map); return; }
  const seq = ++_reportSeq; // only the match opened last may fill the page
  if (box.dataset.match !== id) box.innerHTML = `<div class="empty">Opening the match...</div>`;
  try {
    const detail = await ipc("coach.match", { steamid64: selectedPlayer(), match_id: id });
    if (seq !== _reportSeq) return;
    box.dataset.match = id;
    if (!detail?.report) {
      box.innerHTML = `<div class="empty"><h2>No stats for this match</h2><p>Read your demos again in Settings to add them.</p></div>`;
      return;
    }
    state.matchDetail = detail;
    if (state.activeTab === "matches" && !state.matchList) setLookMap(detail.map);
    box.innerHTML = reportHtml(detail);
    renderRounds(detail);
    bindAimReview(box, detail.aim_review);
  } catch (e) {
    if (seq === _reportSeq) box.innerHTML = `<div class="empty"><h2>Couldn't open this match</h2><p>${esc(e.message)}</p></div>`;
  }
}

/* ---------- After a match ---------- */
function recordBaselineMatches(data) {
  const sid = String(data?.steamid64 || "");
  const trends = data?.report?.trends || [];
  const newest = trends.reduce((m, t) => Math.max(m, t.played_at_utc || 0), 0);
  if (state.seenMatchIds === null || state.seenMatchPlayer !== sid) {
    state.seenMatchPlayer = sid;
    state.seenMatchIds = new Set();
    state.seenMaxPlayedAt = 0;
  }
  for (const t of trends) if (t.match_id) state.seenMatchIds.add(t.match_id);
  state.seenMaxPlayedAt = Math.max(state.seenMaxPlayedAt, newest);
}

async function onLedgerUpdated() {
  if (state.ledgerBusy) { state.ledgerAgain = true; return; }
  state.ledgerBusy = true;
  try {
    do {
      state.ledgerAgain = false;
      const data = await ipc("coach.overview", { steamid64: selectedPlayer(), map: "__all__", limit: 25 });
      const sid = String(data?.steamid64 || "");
      const newest = (data?.report?.trends || []).slice().sort((a, b) => (b.played_at_utc || 0) - (a.played_at_utc || 0))[0];
      const isNew = newest?.match_id && state.seenMatchIds?.size > 0 && state.seenMatchPlayer === sid &&
        !state.seenMatchIds.has(newest.match_id) && (newest.played_at_utc || 0) >= state.seenMaxPlayedAt;
      await refreshCoach();
      recordBaselineMatches(data);
      if (isNew) await showPostMatchCard(newest.match_id, sid);
    } while (state.ledgerAgain);
  } catch { /* the next update tries again */ }
  finally { state.ledgerBusy = false; }
}

function closePostMatchCard() {
  $("post-match-card").classList.add("hidden");
}

async function showPostMatchCard(matchId, steamid64) {
  const detail = await ipc("coach.match", { steamid64, match_id: matchId });
  if (!detail?.report) return;
  const r = detail.report;
  const well = extractMatchHighlights(r.heatmap_points, detail.match_id).slice(0, 2).map((h) => `${h.kills >= 5 ? "Ace" : `${h.kills} kills`} in round ${h.round}`);
  for (const c of (r.cards || []).slice().sort((a, b) => b.score - a.score)) if (well.length < 3 && c.score >= 70) well.push(`${c.label}: ${c.score} of 100`);
  const fix = (r.weak_spots || []).slice(0, 2).map((w) => w.title);
  const card = $("post-match-card");
  card.className = `post-match${detail.won ? "" : " lost"}`;
  card.innerHTML = `
    <h2>${detail.won ? "Victory" : "Defeat"} ${detail.rounds_won} : ${Math.max(0, detail.rounds_played - detail.rounds_won)} on ${esc(detail.map_display)}</h2>
    <p class="meta-text">${detail.kills} / ${detail.deaths} / ${detail.assists}, ${num(r.adr)} damage per round, score ${num(r.local_score, 2)}</p>
    ${well.length ? `<h3>Went well</h3>${bulletList(well)}` : ""}
    ${fix.length ? `<h3>Work on</h3>${bulletList(fix)}` : ""}
    <div class="bar-group"><button class="btn btn-primary" type="button" data-open-match="${esc(detail.match_id)}">Open report</button><button class="btn" type="button" id="btn-close-post-match">Close</button></div>`;
  $("btn-close-post-match").addEventListener("click", closePostMatchCard);
}
