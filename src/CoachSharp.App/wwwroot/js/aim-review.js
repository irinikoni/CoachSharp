// Match drawer: where shots landed, how the others missed, and where the player got hit.
// Data comes from AimReview.cs. Coordinates are game units on a 72-unit body: x right of the middle, y above the feet.

const AIM_PART_LABELS = { head: "Head", chest: "Chest", stomach: "Stomach", arms: "Arms", legs: "Legs" };
const AIM_PART_KEYS = Object.keys(AIM_PART_LABELS);

function aimPartOf(hitGroup) {
  if (hitGroup === 1) return "head";
  if (hitGroup === 3) return "stomach";
  if (hitGroup === 4 || hitGroup === 5) return "arms";
  if (hitGroup === 6 || hitGroup === 7) return "legs";
  return "chest";
}

// Same rule as AimReview.Direction
function aimDirection(x, y) {
  const half = y > 60 ? 6 : 14;
  if (y >= 0 && y <= 72 && Math.abs(x) <= half) return "on";
  const aside = Math.abs(x) - half;
  if (y > 72 && y - 72 >= aside) return "high";
  if (y < 0 && -y >= aside) return "low";
  return x < 0 ? "left" : "right";
}

function aimShotText(s) {
  if (s.h) return `${AIM_PART_LABELS[aimPartOf(s.h)]} ${s.d}`;
  if (s.c === "m") return "On target, but moving";
  if (s.c === "s") return "On target, lost to spread or cover";
  return `Missed ${aimDirection(s.x, s.y)}`;
}

function aimCountParts(hits) {
  const out = Object.fromEntries(AIM_PART_KEYS.map((p) => [p, { hits: 0, damage: 0 }]));
  hits.forEach((h) => { const p = out[aimPartOf(h.h)]; p.hits++; p.damage += h.d; });
  return out;
}

const AIM_BODY_SHAPES = {
  head: `<ellipse cx="0" cy="-66" rx="5.4" ry="6.4"/>`,
  chest: `<path d="M-9.5 -58 Q0 -61 9.5 -58 L9 -43 L-9 -43 Z"/>`,
  stomach: `<path d="M-9 -42.2 L9 -42.2 L8.6 -33 L-8.6 -33 Z"/>`,
  arms: `<path d="M-10.4 -57.6 L-14 -54 L-14.6 -34 L-11.4 -34 L-9.9 -48 Z"/><path d="M10.4 -57.6 L14 -54 L14.6 -34 L11.4 -34 L9.9 -48 Z"/>`,
  legs: `<path d="M-8.6 -32.2 L-0.6 -32.2 L-2.4 0 L-7.4 0 Z"/><path d="M8.6 -32.2 L0.6 -32.2 L2.4 0 L7.4 0 Z"/>`,
};

function aimBodySvg(cls, label, partStyle, extra = "", viewBox = "-60 -92 120 98") {
  const parts = AIM_PART_KEYS.map((p) => `<g class="aim-part" ${partStyle ? partStyle(p) : ""}>${AIM_BODY_SHAPES[p]}</g>`).join("");
  return `<svg class="aim-body ${cls}" viewBox="${viewBox}" role="img" aria-label="${esc(label)}">${parts}${extra}</svg>`;
}

function aimShotsSvg(shots, numbered) {
  const clamp = (v, lo, hi) => Math.max(lo, Math.min(hi, v));
  const dots = shots.slice().sort((a, b) => (a.h ? 1 : 0) - (b.h ? 1 : 0)).map((s) => {
    const x = clamp(s.x, -56, 56);
    const y = clamp(-s.y, -88, 3);
    const r = numbered ? 3.4 : 1.7;
    const num = numbered ? `<text x="${x}" y="${y + 1.5}">${s.i}</text>` : "";
    return `<g class="aim-dot ${s.h ? "hit" : "miss"}"><circle cx="${x}" cy="${y}" r="${r}"/>${num}<title>Bullet ${s.i}: ${esc(aimShotText(s))}</title></g>`;
  }).join("");
  const hits = shots.filter((s) => s.h).length;
  return aimBodySvg(numbered ? "numbered" : "", `Aim of ${shots.length} bullets on the enemy: ${hits} hit, ${shots.length - hits} missed`, null, dots);
}

function aimTakenSvg(hits) {
  const parts = aimCountParts(hits);
  const max = Math.max(1, ...AIM_PART_KEYS.map((p) => parts[p].hits));
  const style = (p) => (parts[p].hits ? `style="fill:var(--err);fill-opacity:${(0.25 + 0.65 * parts[p].hits / max).toFixed(2)}"` : "");
  const label = `Hits you took: ${AIM_PART_KEYS.filter((p) => parts[p].hits).map((p) => `${p} ${parts[p].hits}`).join(", ") || "none"}`;
  return aimBodySvg("taken", label, style, "", "-32 -80 64 86");
}

function aimPartsList(hits) {
  const parts = aimCountParts(hits);
  const total = hits.length;
  if (!total) return `<div class="meta-text">None recorded.</div>`;
  return `<ul class="aim-parts">${AIM_PART_KEYS.filter((p) => parts[p].hits).map((p) =>
    `<li><span>${AIM_PART_LABELS[p]}</span><span class="mono">${parts[p].hits} <span class="meta-text">(${Math.round(parts[p].hits * 100 / total)}%)</span></span><span class="mono meta-text">${parts[p].damage} dmg</span></li>`).join("")}</ul>`;
}

function aimMissList(shots) {
  const misses = shots.filter((s) => !s.h);
  if (!misses.length) return `<div class="meta-text">No misses.</div>`;
  const rows = [["high", "High"], ["low", "Low"], ["left", "Left"], ["right", "Right"]]
    .map(([k, l]) => [l, misses.filter((s) => aimDirection(s.x, s.y) === k).length]);
  rows.push(["On target, moving", misses.filter((s) => s.c === "m").length]);
  rows.push(["On target, spread or cover", misses.filter((s) => s.c === "s").length]);
  return `<ul class="aim-parts">${rows.filter(([, n]) => n).map(([l, n]) =>
    `<li><span>${l}</span><span class="mono">${n} <span class="meta-text">(${Math.round(n * 100 / misses.length)}%)</span></span></li>`).join("")}</ul>`;
}

function aimFightRow(f, idx) {
  const hits = f.sh.filter((s) => s.h).length;
  const taken = Math.min(100, f.ht.reduce((sum, h) => sum + h.d, 0));
  const res = f.k && f.x ? ["TRADED", "warn"] : f.k ? ["KILL", "ok"] : f.x ? ["DIED", "err"] : ["", ""];
  const wpn = typeof csWeaponName === "function" && f.w ? csWeaponName(f.w) : f.w || "";
  const ewpn = typeof csWeaponName === "function" && f.ew ? csWeaponName(f.ew) : f.ew || "";
  return `<button type="button" class="aim-fight ${res[1]}" data-aim-fight="${idx}" aria-pressed="false">
    <span class="mono">R${f.r}</span>
    <span class="aim-fight-who">${esc(f.en || "Enemy")}<span class="meta-text">${ewpn ? ` · ${esc(ewpn)}` : ""}</span></span>
    <span class="meta-text">${esc(wpn)}${f.dm ? ` · ${f.dm}m` : ""}</span>
    <span class="mono">${f.sh.length ? `${hits}/${f.sh.length} hit` : "no shot"}</span>
    <span class="mono meta-text">${taken ? `-${taken} HP` : ""}</span>
    <span class="aim-fight-res">${res[0]}</span>
  </button>`;
}

function aimSummaryText(aim) {
  const misses = aim.first.misses + aim.spray.misses;
  const shots = aim.first.shots + aim.spray.shots;
  if (!shots) return "";
  const pct = (h, n) => (n ? `${Math.round(h * 100 / n)}%` : "—");
  return `<strong class="mono">${shots - misses}/${shots}</strong> bullets hit · bullets 1-3 <strong class="mono">${pct(aim.first.hits, aim.first.shots)}</strong> · after that <strong class="mono">${pct(aim.spray.hits, aim.spray.shots)}</strong>`;
}

function renderAimReview(aim) {
  if (!aim) {
    return `<div class="drawer-section"><div class="drawer-sec-title">Where your shots landed</div>
      <div class="meta-text">This match has no shot data yet. Click Scan demos to add it.</div></div>`;
  }
  if (!aim.fights.length) return "";
  const finding = aim.finding ? `<div class="live-round-tip"><strong>Pattern:</strong> ${esc(aim.finding)}</div>` : "";
  return `<div class="drawer-section" id="aim-review">
    <div class="drawer-sec-title">Where your shots landed</div>
    <div class="aim-summary">${aimSummaryText(aim)}</div>
    ${finding}
    <div id="aim-view"></div>
    <div class="aim-filter" role="group" aria-label="Fights to list">
      <button type="button" class="btn btn-sm" data-aim-filter="died">Deaths</button>
      <button type="button" class="btn btn-sm" data-aim-filter="killed">Kills</button>
      <button type="button" class="btn btn-sm" data-aim-filter="all">All fights</button>
      <span class="meta-text">Pick a fight to see each bullet. Miss directions are estimates.</span>
    </div>
    <div class="aim-fights" id="aim-fights"></div>
  </div>`;
}

function bindAimReview(root, aim) {
  const box = root.querySelector("#aim-review");
  if (!box || !aim) return;
  const view = box.querySelector("#aim-view");
  const list = box.querySelector("#aim-fights");
  let filter = aim.fights.some((f) => f.x) ? "died" : "all";
  let picked = -1;

  const draw = () => {
    const f = picked >= 0 ? aim.fights[picked] : null;
    const shots = f ? f.sh : aim.fights.flatMap((x) => x.sh);
    const taken = f ? f.ht : aim.fights.flatMap((x) => x.ht);
    view.innerHTML = `
      <div class="aim-view">
        <div><figure><figcaption>${f ? `Your shots at ${esc(f.en)}` : "Your shots"}</figcaption>${aimShotsSvg(shots, Boolean(f) && shots.length <= 20)}
          <div class="aim-legend meta-text"><span class="aim-key hit"></span>Hit <span class="aim-key miss"></span>Miss</div></figure>
        <div class="aim-sub">Hits</div>${aimPartsList(shots.filter((s) => s.h))}<div class="aim-sub">Misses</div>${aimMissList(shots)}</div>
        <div><figure><figcaption>Where you got hit</figcaption>${aimTakenSvg(taken)}</figure>
        <div class="aim-sub">Hits taken</div>${aimPartsList(taken)}</div>
      </div>
      ${f ? `<ol class="aim-bullets">${f.sh.map((s) => `<li class="${s.h ? "hit" : "miss"}"><span class="mono">${s.i}</span>${esc(aimShotText(s))}</li>`).join("")}</ol>
        <button type="button" class="btn-ghost" data-aim-clear>Show whole match</button>` : ""}`;
    view.querySelector("[data-aim-clear]")?.addEventListener("click", () => { picked = -1; draw(); });
    box.querySelectorAll("[data-aim-filter]").forEach((b) => {
      b.classList.toggle("is-active", b.dataset.aimFilter === filter);
      b.setAttribute("aria-pressed", String(b.dataset.aimFilter === filter));
    });
    list.querySelectorAll("[data-aim-fight]").forEach((b) => {
      b.classList.toggle("is-active", Number(b.dataset.aimFight) === picked);
      b.setAttribute("aria-pressed", String(Number(b.dataset.aimFight) === picked));
    });
  };
  const fill = () => {
    const rows = aim.fights.map((f, i) => [f, i]).filter(([f]) => filter === "all" || (filter === "died" ? f.x : f.k));
    list.innerHTML = rows.map(([f, i]) => aimFightRow(f, i)).join("") || `<div class="meta-text">None in this match.</div>`;
    list.querySelectorAll("[data-aim-fight]").forEach((b) => b.addEventListener("click", () => {
      const i = Number(b.dataset.aimFight);
      picked = picked === i ? -1 : i;
      draw();
    }));
  };
  box.querySelectorAll("[data-aim-filter]").forEach((b) => b.addEventListener("click", () => {
    filter = b.dataset.aimFilter;
    picked = -1;
    fill();
    draw();
  }));
  fill();
  draw();
}

if (typeof module !== "undefined") module.exports = { aimDirection, aimPartOf, aimShotText };
