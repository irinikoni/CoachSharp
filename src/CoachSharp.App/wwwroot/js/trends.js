/* Small line charts: one dot per match. */
function fmtShortMatchDate(ts) {
  if (!ts) return "";
  try { return new Date(ts * 1000).toLocaleDateString("en-GB", { day: "numeric", month: "short" }); }
  catch { return ""; }
}

const _sparkStore = new Map();
let _sparkSeq = 1;

function buildSparklinePlot(trends, getter, fmtVal, invert = false, metricLabel = "") {
  const all = (trends || []).map((t, i) => ({ t, i, v: getter(t) }));
  const valid = all.filter((p) => typeof p.v === "number" && Number.isFinite(p.v));
  if (valid.length < 2) return `<div class="spark-empty">Needs at least 2 matches</div>`;
  const min = Math.min(...valid.map((p) => p.v));
  const max = Math.max(...valid.map((p) => p.v));
  const avg = valid.reduce((s, p) => s + p.v, 0) / valid.length;
  const span = Math.max(0.001, max - min);
  // Better is always up, so metrics where lower is better are drawn upside down.
  const y = (v) => (invert ? 14 + ((v - min) / span) * 72 : 86 - ((v - min) / span) * 72);
  const mapped = valid.map((p) => ({ ...p, xPct: 3 + (p.i / Math.max(1, all.length - 1)) * 94, yPct: y(p.v) }));
  const id = `sp${_sparkSeq++}`;
  _sparkStore.set(id, { mapped, fmtVal, metricLabel });
  return `<div class="spark-plot" data-spark-id="${id}" role="img" aria-label="${esc(`${metricLabel}: lowest ${fmtVal(min)}, average ${fmtVal(avg)}, highest ${fmtVal(max)}`)}">
      <div class="spark-avg-line" style="top:${y(avg).toFixed(2)}%"></div>
      <div class="spark-cursor"></div>
      <svg class="spark-svg" viewBox="0 0 100 100" preserveAspectRatio="none"><polyline fill="none" stroke="currentColor" stroke-width="1.6" vector-effect="non-scaling-stroke" stroke-linejoin="round" points="${mapped.map((p) => `${p.xPct.toFixed(2)},${p.yPct.toFixed(2)}`).join(" ")}"/></svg>
      ${mapped.map((p, i) => `<span class="spark-dot ${p.t.won ? "win" : ""}" data-sidx="${i}" style="left:${p.xPct.toFixed(2)}%;top:${p.yPct.toFixed(2)}%"></span>`).join("")}
    </div>
    <div class="spark-axis-x"><span>${esc(fmtShortMatchDate(mapped[0].t.played_at_utc))}</span><span>${esc(fmtShortMatchDate(mapped[mapped.length - 1].t.played_at_utc))}</span></div>`;
}

let _activeSparkPlot = null;
let _activeSparkIdx = -1;

function hideSparkTooltip() {
  const tip = $("spark-tooltip");
  if (tip) tip.classList.add("hidden");
  if (_activeSparkPlot) {
    _activeSparkPlot.classList.remove("is-hovering");
    _activeSparkPlot.querySelectorAll(".is-active").forEach((el) => el.classList.remove("is-active"));
    _activeSparkPlot = null;
    _activeSparkIdx = -1;
  }
}

function showSparkTooltip(plot, clientX) {
  const info = _sparkStore.get(plot.dataset.sparkId);
  if (!info || !info.mapped.length) return;
  const rect = plot.getBoundingClientRect();
  const relX = ((clientX - rect.left) / Math.max(1, rect.width)) * 100;
  let bestIdx = 0;
  let bestDist = Infinity;
  for (let i = 0; i < info.mapped.length; i++) {
    const d = Math.abs(info.mapped[i].xPct - relX);
    if (d < bestDist) { bestDist = d; bestIdx = i; }
  }
  const p = info.mapped[bestIdx];
  const cursor = plot.querySelector(".spark-cursor");
  if (cursor) cursor.style.left = `${p.xPct.toFixed(2)}%`;

  if (_activeSparkPlot !== plot || _activeSparkIdx !== bestIdx) {
    if (_activeSparkPlot && _activeSparkPlot !== plot) hideSparkTooltip();
    plot.querySelectorAll(".spark-dot.is-active").forEach((el) => el.classList.remove("is-active"));
    plot.querySelector(`.spark-dot[data-sidx="${bestIdx}"]`)?.classList.add("is-active");
    plot.classList.add("is-hovering");
    _activeSparkPlot = plot;
    _activeSparkIdx = bestIdx;

    const t = p.t;
    const tip = $("spark-tooltip");
    tip.innerHTML = `
      <div class="stt-head"><strong>${esc(t.map)}, ${esc(fmtShortMatchDate(t.played_at_utc))}</strong><span class="${t.won ? "good" : "bad"}">${t.won ? "Won" : "Lost"}</span></div>
      <dl class="facts num"><dt>${esc(info.metricLabel)}</dt><dd>${esc(info.fmtVal(p.v))}</dd><dt>K / D / A</dt><dd>${t.kills} / ${t.deaths} / ${t.assists}</dd><dt>Damage/round</dt><dd>${t.adr.toFixed(0)}</dd></dl>`;
    tip.classList.remove("hidden");
  }

  const tip = $("spark-tooltip");
  const dotX = rect.left + (p.xPct / 100) * rect.width;
  const dotY = rect.top + (p.yPct / 100) * rect.height;
  const tw = tip.offsetWidth || 220;
  const th = tip.offsetHeight || 150;
  let left = dotX + 14;
  if (left + tw > window.innerWidth - 10) left = dotX - tw - 14;
  left = Math.max(8, left);
  let top = dotY - th / 2;
  top = Math.max(46, Math.min(window.innerHeight - th - 10, top));
  tip.style.left = `${Math.round(left)}px`;
  tip.style.top = `${Math.round(top)}px`;
}

