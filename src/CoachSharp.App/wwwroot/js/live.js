/* Live page: what is happening in the match right now, and the in-game overlay. */

function setLiveStatus(status) {
  state.liveStatus = status;
  renderLiveStatusCard();
}

/** "FULL BUY" reads as "Full buy". */
function sentence(s) {
  const t = String(s || "").toLowerCase();
  return t && t[0].toUpperCase() + t.slice(1);
}

function bulletList(items) {
  return Array.isArray(items) && items.length ? `<ul class="bullets">${items.map((x) => `<li>${esc(x)}</li>`).join("")}</ul>` : "";
}

/** The current buy phase, or what just went wrong after a death. */
function renderLiveStatusCard() {
  const card = $("live-status-card");
  const st = state.liveStatus;
  card.classList.toggle("hidden", !st);
  if (!st) { card.innerHTML = ""; return; }
  const d = st.data;
  const money = (label, v, plus = "") => `<span>${label} <b>${plus}$${Number(v || 0).toLocaleString("en-US")}</b></span>`;
  const place = [`Round ${d.round ?? 0}`, d.team, shortMap(d.map)].filter(Boolean).join(", ");
  const tip = st.kind === "buy" ? d.historical_tip : d.tip;
  const body = st.kind === "buy"
    ? `<div class="live-money">${money("You have", d.current_money)}${money("Spend about", d.target_spend)}${d.reserve_floor > 0 ? money("Keep", d.reserve_floor) : ""}${money("If you lose", d.next_loss_bonus ?? 1400, "+")}</div>
       ${d.action_headline ? `<strong>${esc(d.action_headline)}</strong>` : ""}${bulletList(d.checklist)}`
    : `<div class="live-money"><span>Kills <b>${d.kills ?? 0}</b></span>${d.damage == null ? "" : `<span>Damage <b>${d.damage}</b></span>`}${money("Next round", d.projected_next_cash)}<span>Next buy <b>${esc(d.next_buy_forecast || "–")}</b></span></div>
       ${d.headline && !(d.issues || []).includes(d.headline) ? `<strong>${esc(d.headline)}</strong>` : ""}${bulletList(d.issues)}`;
  card.innerHTML = `
    <div class="round-head"><h2>${st.kind === "buy" ? esc(sentence(d.buy_call) || "Buy phase") : "You died"}</h2><span class="meta-text">${esc(place)}</span></div>
    ${body}
    ${tip ? `<p class="meta-text">Tip: ${facts(tip)}</p>` : ""}`;
}

function appendLiveRound(round) {
  const list = state.liveRounds;
  const prev = list[list.length - 1];
  const newMatch = prev && ((round.map && prev.map && round.map !== prev.map) || (round.round <= 1 && list.length > 1));
  if (newMatch) list.length = 0;
  list.push(round);
  if (list.length > 40) list.shift();
  renderLiveFeed();
}

/** Habits that show up across the last rounds of this match. */
function liveWarnings(list) {
  let losses = 0;
  while (losses < list.length && list[list.length - 1 - losses].won === false) losses++;
  const recent = list.slice(-5);
  const diedWith = (re) => recent.filter((r) => r.died && (r.issues || []).some((x) => re.test(x))).length;
  const nades = diedWith(/unused|nade|flash|smoke/i), reloads = diedWith(/reload/i);
  const out = [];
  if (losses >= 3) out.push(`${losses} rounds lost in a row. Slow down and play a default, or save.`);
  if (nades >= 2) out.push(`You died with grenades in ${nades} of the last ${recent.length} rounds. Throw them earlier.`);
  if (reloads >= 2) out.push(`You died reloading ${reloads} times lately. Reload behind cover.`);
  return out;
}

function renderLiveFeed() {
  const list = state.liveRounds;
  const warnings = liveWarnings(list);
  $("live-feed-count").textContent = list.length ? plural(list.length, "round") : "";
  $("live-tilt-banner").classList.toggle("hidden", !warnings.length);
  $("live-tilt-banner").textContent = warnings.join(" ");
  if (!list.length) {
    $("live-round-feed").innerHTML = `<div class="empty"><h2>No match running</h2><p>Start a match in CS2. After each round, you'll see here what went well and what didn't.</p></div>`;
    return;
  }
  $("live-round-feed").innerHTML = list.slice().reverse().map((r) => {
    const [word, cls] = r.won === true ? ["won", "good"] : r.won === false ? ["lost", "bad"] : ["over", ""];
    return `<div class="round">
      <div class="round-head"><b class="${cls}">Round ${r.round} ${word}</b><span class="meta-text num">${plural(r.kills ?? 0, "kill")}${r.damage == null ? "" : `, ${r.damage} damage`}</span></div>
      ${bulletList(r.issues) || `<div>${esc(r.headline || "")}</div>`}
      ${r.tip ? `<p class="meta-text">Next time: ${esc(r.tip)}</p>` : ""}
    </div>`;
  }).join("");
}

function gsiText(st) {
  if (st.gsi_error) return [`Not working: ${st.gsi_error}`, "bad"];
  if (!st.gsi_running) return ["Off. Turn it on in Settings", "warn"];
  return st.gsi_map ? [`In a match on ${shortMap(st.gsi_map)}`, "good"] : ["Waiting for a match", ""];
}

function hotkeyText(st) {
  const key = st.hotkey_text || "";
  return {
    active: [`${key} shows or hides it`, ""],
    conflict: [`${key} is used by another program. Pick another one`, "bad"],
    invalid: [`${key || "This shortcut"} doesn't work. Pick another one`, "bad"],
  }[st.hotkey_status] || ["No shortcut set", ""];
}

function screenText(di) {
  if (!di?.monitor_width) return "";
  const cs2 = di.cs2_detected ? `CS2 runs at ${di.viewport_width}x${di.viewport_height}` : di.cs2_video_res ? `CS2 is set to ${di.cs2_video_res}` : "";
  return [`Your screen is ${di.monitor_width}x${di.monitor_height}`, cs2].filter(Boolean).join(", ") + ".";
}

function applyOverlayState(st) {
  if (!st) return;
  state.overlayState = st;
  const [gsi, gsiCls] = gsiText(st);
  const [key, keyCls] = hotkeyText(st);
  $("gsi-status-text").textContent = st.gsi_running && st.gsi_map ? `In a match on ${shortMap(st.gsi_map)}` : "";
  $("live-sub").textContent = st.gsi_running ? "Updates by itself while you play. If CS2 was open when you first started CoachSharp, restart CS2 once." : "CS2 isn't connected yet. Turn it on in Settings, CS2 and startup.";
  $("live-facts").innerHTML = [["CS2", gsi, gsiCls], ["Overlay", st.overlay_enabled ? "On" : "Off", st.overlay_enabled ? "good" : ""], ["Shortcut", key, keyCls]]
    .map(([k, v, c]) => `<dt>${k}</dt><dd class="${c}">${esc(v)}</dd>`).join("");
  $("ov-gsi-detail").textContent = st.gsi_error || (st.gsi_running ? `${gsi}.` : "");
  $("ov-gsi-detail").className = gsiCls;
  $("ov-hotkey-detail").textContent = `${key}. Click the box and press the keys you want.`;
  $("ov-hotkey-detail").className = keyCls;
  $("ov-display-detail").textContent = screenText(st.display_info);
  $("set-overlay_enabled").checked = Boolean(st.overlay_enabled);
  $("set-freezetime_tip_enabled").checked = st.freezetime_tip_enabled !== false;
  if (st.overlay_corner && document.activeElement !== $("sel-overlay-corner")) $("sel-overlay-corner").value = st.overlay_corner;
}

async function refreshOverlayState() {
  try { applyOverlayState(await ipc("coach.overlay.state")); } catch { /* the next poll tries again */ }
}

async function loadLiveHistory() {
  try {
    const rows = await ipc("coach.live.history");
    if (Array.isArray(rows)) { state.liveRounds = rows; renderLiveFeed(); }
  } catch { /* nothing to show yet */ }
}

function bindLive() {
  const preview = (id, method) => $(id).addEventListener("click", () => ipcOrToast(method));
  preview("btn-overlay-test", "coach.overlay.test");
  preview("btn-overlay-test-buy", "coach.overlay.test_buy");
  preview("btn-overlay-test-death", "coach.overlay.test_death");
  preview("btn-overlay-hide", "coach.overlay.hide");
  renderLiveFeed();
}
