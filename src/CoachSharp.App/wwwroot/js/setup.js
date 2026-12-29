/* First run and the Settings page. Both read coach.setup.state. */

async function refreshSetup() {
  try { applySetup(await ipc("coach.setup.state")); }
  catch (e) { toast(`Couldn't read your settings: ${e.message}`, 5000, "err"); }
}

function applySetup(st) {
  if (!st) return;
  state.setup = st;
  for (const key of ["auto_import_enabled", "backup_demos_enabled", "gsi_enabled", "launch_on_boot"]) $(`set-${key}`).checked = Boolean(st.settings[key]);
  $("set-overlay_hotkey").value = st.settings.overlay_hotkey || "";
  $("set-csgo_dir_override").value = st.settings.csgo_dir_override || "";
  $("csgo-dir-note").textContent = st.csgo_dir ? (st.csgo_auto ? `Found through Steam: ${st.csgo_dir}` : "") : "Not found. Choose the Counter-Strike Global Offensive folder.";
  $("csgo-dir-note").className = st.csgo_dir ? "path" : "bad";
  $("backup-note").textContent = st.clipper_installed ? "ClipSharp already keeps them for you." : `Copies go to ${st.backup_dir}${st.backup_bytes > 0 ? ` and use ${(st.backup_bytes / 1e9).toFixed(1)} GB` : ""}.`;
  $("about-version").textContent = st.version ? `Version ${st.version}` : "";
  if (!$("setup").classList.contains("hidden")) renderSetup();
}

/** Three steps until the first match is in. Most people only need the green button. */
function renderSetup() {
  const st = state.setup;
  if (!st) return;
  const cs2 = Boolean(st.csgo_dir);
  const found = st.new_count || st.demo_count || 0;
  const step = (n, done, title, text, action = "", extra = "") => `
    <div class="step ${done ? "done" : ""}"><span class="step-mark" aria-label="${done ? "Done" : `Step ${n}`}">${done ? "✓" : n}</span>
      <div><div class="step-title">${title}</div><div class="step-text">${text}</div></div>
      <div class="bar-group">${action}</div>${extra}
    </div>`;
  const progress = state.scanning
    ? `<div class="progress"><span>${esc($("scan-msg").textContent)}</span><span class="bar"><i style="width:${$("scan-bar").style.width}"></i></span></div>` : "";

  $("setup-steps").innerHTML =
    step(1, cs2, cs2 ? "Counter-Strike 2 found" : "Find Counter-Strike 2",
      cs2 ? `<span class="path">${esc(st.csgo_dir)}</span>` : "Steam didn't tell us where it is. Choose the Counter-Strike Global Offensive folder.",
      cs2 ? "" : `<button class="btn btn-primary" type="button" data-setup="folder">Choose folder</button>`) +
    step(2, st.gsi_ready, st.gsi_ready ? "Connected to CS2" : "Connect to CS2",
      st.gsi_ready
        ? (st.cs2_running ? "Restart CS2 once so it notices." : "You'll get tips on screen and a summary after each round.")
        : esc(st.gsi_error || "This gives you tips on screen while you play. It's safe with VAC."),
      st.gsi_ready || !cs2 ? "" : `<button class="btn" type="button" data-setup="gsi">Connect</button>`) +
    step(3, false, found ? `${plural(found, "replay")} found on this PC` : "Add your matches",
      found
        ? `Reading them takes a few minutes. You can keep using your PC.`
        : "In CS2, open Watch, then Your Matches, and download a match. It shows up here by itself.",
      found
        ? `<button class="btn btn-primary" type="button" data-setup="scan" ${state.scanning ? "disabled" : ""}>Add my matches</button>`
        : `<button class="btn" type="button" data-setup="check">Check again</button>`, progress) +
    `<p class="meta-text set-note">No matches yet? <button class="link-btn" type="button" data-jump-tab="mechanics">Practice your aim</button> in the meantime.</p>`;
}

async function onSetupClick(e) {
  const btn = e.target.closest("[data-setup]");
  if (!btn) return;
  if (btn.dataset.setup === "folder") await chooseCs2Folder();
  else if (btn.dataset.setup === "gsi") await saveSetting("gsi_enabled", true);
  else if (btn.dataset.setup === "scan") await scanMatches();
  else {
    await refreshSetup();
    if (!state.setup?.demo_count) toast("No replays yet. Download one in CS2 under Watch, Your Matches.", 4500);
  }
}

/* ---------- Settings ---------- */
function showSaveState(text, bad = false) {
  $("save-state").textContent = text;
  $("save-state").classList.toggle("bad", bad);
}

function openSettings(pane) {
  switchTab("settings");
  activatePane(pane);
}

/** Settings is one page; this jumps to a part of it. */
function activatePane(id) {
  $(id)?.scrollIntoView({ block: "start" });
}

/** Runs one change. When the host refuses it, the page goes back to what is really saved. */
async function applyChange(change) {
  try {
    await change();
    showSaveState("Saved.");
    return true;
  } catch (e) {
    showSaveState("Not saved.", true);
    toast(`Couldn't save that: ${e.message}`, 5000, "err");
    return false;
  } finally {
    refreshOverlayState();
    refreshSetup();
  }
}

const saveSetting = (key, value) => applyChange(() => ipc("coach.settings.save", { [key]: value }));

async function chooseCs2Folder() {
  const res = await ipcOrToast("coach.dialog.folder", { title: "Choose the Counter-Strike Global Offensive folder" });
  if (res?.result) await saveSetting("csgo_dir_override", res.result);
}

/** Turns a key press into "Ctrl+Alt+O". Empty while only modifiers are down. */
function shortcutFromKey(e) {
  if (["Control", "Alt", "Shift", "Meta"].includes(e.key)) return "";
  const key = /^Key[A-Z]$/.test(e.code) ? e.code.slice(3) : /^Digit\d$/.test(e.code) ? e.code.slice(5) : /^F\d+$/.test(e.code) ? e.code : "";
  if (!key) return "";
  return [e.ctrlKey && "Ctrl", e.altKey && "Alt", e.shiftKey && "Shift", key].filter(Boolean).join("+");
}

function bindSettings() {
  $("setup").addEventListener("click", onSetupClick);
  document.querySelectorAll("#view-settings .side-btn").forEach((b) => b.addEventListener("click", () => activatePane(b.dataset.pane)));
  for (const key of ["auto_import_enabled", "backup_demos_enabled", "gsi_enabled", "launch_on_boot"])
    $(`set-${key}`).addEventListener("change", (e) => saveSetting(key, e.target.checked));
  $("set-csgo_dir_override").addEventListener("change", (e) => saveSetting("csgo_dir_override", e.target.value.trim()));
  $("btn-browse-csgo").addEventListener("click", chooseCs2Folder);
  $("btn-rescan-all").addEventListener("click", () => scanMatches(true));
  $("set-overlay_enabled").addEventListener("change", (e) => applyChange(() => ipc("coach.overlay.toggle", { enabled: e.target.checked })));
  $("set-freezetime_tip_enabled").addEventListener("change", (e) => applyChange(() => ipc("coach.freezetime_tip.toggle", { enabled: e.target.checked })));
  $("sel-overlay-corner").addEventListener("change", (e) => applyChange(() => ipc("coach.overlay.corner", { corner: e.target.value })));
  $("set-overlay_hotkey").addEventListener("keydown", (e) => {
    if (e.key === "Tab") return;
    e.preventDefault();
    if (e.key === "Backspace" || e.key === "Delete") { saveSetting("overlay_hotkey", ""); return; }
    const combo = shortcutFromKey(e);
    if (!combo) return;
    if (!combo.includes("+") && !/^F\d+$/.test(combo)) { toast("Add Ctrl, Alt or Shift, so it doesn't clash with typing.", 3500, "err"); return; }
    e.target.value = combo;
    saveSetting("overlay_hotkey", combo);
  });
}
