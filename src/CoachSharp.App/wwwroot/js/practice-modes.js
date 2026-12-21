(function (global) {
  "use strict";

  let _activeCleanup = null;

  function runCleanup() {
    if (typeof _activeCleanup === "function") {
      try { _activeCleanup(); } catch {}
      _activeCleanup = null;
    }
  }

  function registerCleanup(fn) {
    _activeCleanup = fn;
    try {
      if (typeof _cleanupSprayTrainer !== "undefined") {
        _cleanupSprayTrainer = fn;
      }
    } catch {}
    global._cleanupSprayTrainer = fn;
  }

  function getSim() {
    return global.CoachSim || null;
  }

  function safeEsc(s) {
    if (typeof esc === "function") return esc(s);
    return String(s ?? "")
      .replace(/&/g, "&amp;")
      .replace(/</g, "&lt;")
      .replace(/>/g, "&gt;")
      .replace(/"/g, "&quot;")
      .replace(/'/g, "&#39;");
  }

  function getStateObj() {
    if (typeof state !== "undefined") return state;
    if (!global.__coachPracticeState) global.__coachPracticeState = {};
    return global.__coachPracticeState;
  }

  function getMouseCfg(st, onLoaded) {
    const cfg = st.cs2MouseCfg || { found: false, sensitivity: 1.0, m_yaw: 0.022, m_pitch: 0.022, source: "default" };
    if (!st._mouseCfgLoaded && typeof ipc === "function") {
      st._mouseCfgLoaded = true;
      const selEl = typeof $ === "function" ? $("sel-coach-player") : document.getElementById("sel-coach-player");
      const sid = selEl?.value || st.coachData?.steamid64 || "";
      ipc("coach.mouse.config", { steamid64: sid }).then((res) => {
        if (res && typeof res.sensitivity === "number") {
          st.cs2MouseCfg = res;
          if (typeof onLoaded === "function") onLoaded(res);
        }
      }).catch(() => {});
    }
    return cfg;
  }

  function isEditableEl(el) {
    if (!el) return false;
    const tag = el.tagName;
    return tag === "INPUT" || tag === "TEXTAREA" || tag === "SELECT" || Boolean(el.isContentEditable);
  }

  function renderModeSwitchHtml(activeMode) {
    if (typeof renderSprayModeSwitch === "function") {
      return renderSprayModeSwitch(activeMode);
    }
    const modes = [
      ["analysis", "Match Analysis"],
      ["practice", "2D Practice"],
      ["strafe", "Counter-Strafe"],
      ["duel", "Peek Duel"],
      ["entry", "Entry Scenarios"],
    ];
    return `<div class="spray-mode-switch" role="tablist">${modes.map(([id, lbl]) => {
      const on = activeMode === id;
      return `<button class="spray-mode-btn${on ? " active" : ""}" role="tab" aria-selected="${on ? "true" : "false"}" type="button" data-spray-mode="${id}">${lbl}</button>`;
    }).join("")}</div>`;
  }

  function wireModeSwitch(wrap) {
    const st = getStateObj();
    wrap.querySelectorAll("[data-spray-mode]").forEach((btn) => {
      btn.addEventListener("click", () => {
        st.coachSprayMode = btn.dataset.sprayMode;
        if (typeof renderCoachSpray === "function") renderCoachSpray();
      });
    });
  }

  function wireAudioButton(wrap) {
    const btn = wrap.querySelector("#btn-spray-audio");
    if (!btn) return;
    btn.addEventListener("click", () => {
      if (typeof isSprayAudioEnabled !== "function" || typeof setSprayAudioEnabled !== "function") return;
      const next = setSprayAudioEnabled(!isSprayAudioEnabled());
      btn.classList.toggle("btn-sib-active", next);
      btn.setAttribute("aria-pressed", next ? "true" : "false");
      btn.textContent = next ? "Audio: On" : "Audio: Off";
      if (next && typeof ensureSprayAudioContext === "function") {
        ensureSprayAudioContext();
        if (typeof playSprayShotTick === "function") playSprayShotTick(1);
      }
    });
  }

  function buildWeaponOptionsHtml(sim, selectedKey) {
    return Object.values(sim.WEAPON_SPECS).map((w) =>
      `<option value="${safeEsc(w.key)}"${w.key === selectedKey ? " selected" : ""}>${safeEsc(w.label)} (${w.maxSpeed} u/s)</option>`
    ).join("");
  }

  function buildTierOptionsHtml(sim, selectedId) {
    return sim.RANK_TIERS.map((t) =>
      `<option value="${safeEsc(t.id)}"${t.id === selectedId ? " selected" : ""}>${safeEsc(t.premierLabel)} / ${safeEsc(t.faceitLabel)}</option>`
    ).join("");
  }

  function renderRankEvalCardHtml(sim, evalRes, selectedTierId) {
    if (!evalRes) {
      return `<div class="rank-eval-card">
        <div class="rank-eval-summary">
          <span class="spray-stat-k">Premier &amp; Faceit Benchmark</span>
          <div class="meta-text" style="margin-top:4px;">Finish the fight to see which Premier Elo and Faceit tiers you beat, how fast, and why.</div>
        </div>
      </div>`;
    }

    const high = evalRes.highestBeaten;
    const summaryTitle = high
      ? `Beats up to ${safeEsc(high.premierLabel)} (${safeEsc(high.faceitLabel)})`
      : "No tiers beaten this round";
    const summaryCls = high ? "is-win" : "is-loss";

    const rows = evalRes.tiers.map((t) => {
      const cls = t.beaten ? "is-win" : "is-loss";
      const isSelected = t.id === selectedTierId;
      const badgeTxt = t.beaten ? "BEAT" : "LOSS";
      const deltaTxt = t.deltaMs == null
        ? `${t.tierTtkMs}ms target`
        : `${t.deltaMs <= 0 ? "" : "+"}${t.deltaMs}ms vs ${t.tierTtkMs}ms`;
      return `<div class="rank-tier-row ${cls}${isSelected ? " is-selected" : ""}">
        <div class="rank-tier-main">
          <span class="rank-tier-badge">${badgeTxt}</span>
          <div class="rank-tier-labels">
            <strong>${safeEsc(t.premierLabel)}</strong>
            <span class="meta-text">${safeEsc(t.faceitLabel)}</span>
          </div>
        </div>
        <div class="rank-tier-meta">
          <span class="mono">${safeEsc(deltaTxt)}</span>
          <span class="meta-text">${safeEsc(t.when)}</span>
        </div>
      </div>`;
    }).join("");

    return `<div class="rank-eval-card">
      <div class="rank-eval-summary ${summaryCls}">
        <span class="spray-stat-k">Who You Beat / How Fast / When</span>
        <strong class="rank-eval-headline">${summaryTitle}</strong>
      </div>
      <div class="rank-tier-list">${rows}</div>
    </div>`;
  }

  function buildCrosshairColor(cfg) {
    return `rgb(${cfg.ch_r ?? 56},${cfg.ch_g ?? 189},${cfg.ch_b ?? 248})`;
  }

  function drawCrosshair(ctx, cx, cy, cfg, spreadPx) {
    const chLen = Math.max(4, Math.round((cfg.ch_size ?? 2.5) * 3.0));
    const chGap = Math.max(2, Math.round(4 + (cfg.ch_gap ?? -2.0) * 1.1 + spreadPx));
    const chThick = Math.max(1.2, (cfg.ch_thick ?? 1.0) * 1.5);
    const chCol = buildCrosshairColor(cfg);

    if (cfg.ch_outline !== false) {
      ctx.strokeStyle = "rgba(0,0,0,0.85)";
      ctx.lineWidth = chThick + 2;
      ctx.beginPath();
      ctx.moveTo(cx - chGap - chLen, cy); ctx.lineTo(cx - chGap, cy);
      ctx.moveTo(cx + chGap, cy); ctx.lineTo(cx + chGap + chLen, cy);
      ctx.moveTo(cx, cy - chGap - chLen); ctx.lineTo(cx, cy - chGap);
      ctx.moveTo(cx, cy + chGap); ctx.lineTo(cx, cy + chGap + chLen);
      ctx.stroke();
    }
    ctx.strokeStyle = chCol;
    ctx.lineWidth = chThick;
    ctx.beginPath();
    ctx.moveTo(cx - chGap - chLen, cy); ctx.lineTo(cx - chGap, cy);
    ctx.moveTo(cx + chGap, cy); ctx.lineTo(cx + chGap + chLen, cy);
    ctx.moveTo(cx, cy - chGap - chLen); ctx.lineTo(cx, cy - chGap);
    ctx.moveTo(cx, cy + chGap); ctx.lineTo(cx, cy + chGap + chLen);
    ctx.stroke();
    if (cfg.ch_dot) {
      ctx.fillStyle = chCol;
      ctx.fillRect(cx - chThick / 2, cy - chThick / 2, chThick, chThick);
    }
  }

  // ==================== PEEK DUEL MODE ====================

  function renderPeekDuelMode(wrap) {
    runCleanup();
    const sim = getSim();
    if (!wrap || !sim) return;

    const st = getStateObj();
    if (!st.duelWeapon || !sim.WEAPON_SPECS[st.duelWeapon]) st.duelWeapon = "ak47";
    if (!st.duelTier) st.duelTier = "p15k_f6";
    if (!st.duelPattern) st.duelPattern = "random";

    const audioOn = typeof isSprayAudioEnabled === "function" ? isSprayAudioEnabled() : true;
    const cfg = getMouseCfg(st);
    const patterns = [
      ["random", "Random Peek"],
      ["wide", "Wide Swing"],
      ["jiggle", "Jiggle Peek"],
      ["crouch", "Crouch Peek"],
      ["ferrari", "Ferrari Swing"],
    ];
    const patOptions = patterns.map(([v, l]) =>
      `<option value="${v}"${v === st.duelPattern ? " selected" : ""}>${l}</option>`
    ).join("");

    wrap.innerHTML = `
      <div class="spray-toolbar practice-controls-bar">
        <div class="bar-group">
          ${renderModeSwitchHtml("duel")}
          <label class="meta-text" for="sel-duel-wpn">Weapon
            <select id="sel-duel-wpn" class="select spray-strafe-select">${buildWeaponOptionsHtml(sim, st.duelWeapon)}</select>
          </label>
          <label class="meta-text" for="sel-duel-tier">Opponent
            <select id="sel-duel-tier" class="select spray-strafe-select">${buildTierOptionsHtml(sim, st.duelTier)}</select>
          </label>
          <label class="meta-text" for="sel-duel-pat">Peek
            <select id="sel-duel-pat" class="select spray-strafe-select">${patOptions}</select>
          </label>
        </div>
        <div class="bar-group">
          <label class="meta-text" title="CS2 mouse sensitivity">Sens
            <input type="number" id="inp-duel-sens" class="spray-sens-input" step="0.05" min="0.05" max="20" value="${Number(cfg.sensitivity).toFixed(2)}" />
          </label>
          <button class="btn btn-sm${audioOn ? " btn-sib-active" : ""}" id="btn-spray-audio" type="button" aria-pressed="${audioOn ? "true" : "false"}">${audioOn ? "Audio: On" : "Audio: Off"}</button>
          <button class="btn btn-sm btn-primary" id="btn-duel-reset" type="button">Next Duel</button>
        </div>
      </div>
      <div class="practice-arena-grid">
        <div class="practice-stage" id="duel-stage">
          <div class="practice-hud-bar">
            <span class="practice-stat-pill mono" id="duel-hp-pill">HP 100 | AR 100</span>
            <span class="practice-stat-pill mono" id="duel-enemy-pill">BOT 100 | AR 100</span>
            <span class="practice-stat-pill mono" id="duel-vel-pill">0 u/s | ACCURATE</span>
            <span class="practice-stat-pill mono" id="duel-sight-pill">OCCLUDED</span>
          </div>
          <canvas class="spray-practice-canvas" id="duel-canvas"></canvas>
          <svg class="practice-mini-radar" id="duel-mini-radar" viewBox="0 0 800 520" aria-label="Duel top-down mini-radar"></svg>
          <div class="spray-practice-overlay" id="duel-lock-overlay">
            <strong>Click to Lock Mouse &amp; Duel</strong>
            <span class="meta-text">Move with W/A/S/D (Shift walk, Ctrl crouch) - Left-Click to fire - ESC to unlock - R next duel</span>
          </div>
        </div>
        <div class="practice-sidebar">
          <div class="coach-section-head" style="margin:0;padding-bottom:6px;">
            <strong class="section-title" id="duel-sidebar-title">Peeking Duel</strong>
            <span class="meta-text mono" id="duel-pat-badge">--</span>
          </div>
          <div class="spray-stat-grid">
            <div class="spray-stat-box"><span class="spray-stat-k">Outcome</span><span class="spray-stat-v mono" id="duel-stat-outcome">LIVE</span></div>
            <div class="spray-stat-box"><span class="spray-stat-k">Reaction</span><span class="spray-stat-v mono" id="duel-stat-rx">--</span></div>
            <div class="spray-stat-box"><span class="spray-stat-k">TTK</span><span class="spray-stat-v mono" id="duel-stat-ttk">--</span></div>
            <div class="spray-stat-box"><span class="spray-stat-k">First Shot</span><span class="spray-stat-v mono" id="duel-stat-strafe">--</span></div>
          </div>
          <div id="duel-rank-eval">${renderRankEvalCardHtml(sim, null, st.duelTier)}</div>
        </div>
      </div>`;

    wireModeSwitch(wrap);
    wireAudioButton(wrap);

    const stage = wrap.querySelector("#duel-stage");
    const canvas = wrap.querySelector("#duel-canvas");
    const overlay = wrap.querySelector("#duel-lock-overlay");
    const radarSvg = wrap.querySelector("#duel-mini-radar");
    const hpPill = wrap.querySelector("#duel-hp-pill");
    const enemyPill = wrap.querySelector("#duel-enemy-pill");
    const velPill = wrap.querySelector("#duel-vel-pill");
    const sightPill = wrap.querySelector("#duel-sight-pill");
    const patBadge = wrap.querySelector("#duel-pat-badge");
    const statOutcome = wrap.querySelector("#duel-stat-outcome");
    const statRx = wrap.querySelector("#duel-stat-rx");
    const statTtk = wrap.querySelector("#duel-stat-ttk");
    const statStrafe = wrap.querySelector("#duel-stat-strafe");
    const rankEvalEl = wrap.querySelector("#duel-rank-eval");
    const sensInput = wrap.querySelector("#inp-duel-sens");

    const ctx = canvas.getContext("2d");
    const keys = { w: false, a: false, s: false, d: false, shift: false, ctrl: false };
    let locked = false;
    let rafId = 0;
    let lastFrame = 0;
    let accum = 0;
    let shotFlashMs = 0;
    let hitMarkerMs = 0;
    let hitMarkerHead = false;
    let evalRendered = false;
    let session = null;

    const resize = () => {
      const rect = stage.getBoundingClientRect();
      const dpr = Math.max(1, Math.min(2, window.devicePixelRatio || 1));
      canvas.width = Math.max(320, Math.round(rect.width * dpr));
      canvas.height = Math.max(240, Math.round(rect.height * dpr));
      ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
    };
    resize();

    const startNewDuel = () => {
      session = sim.createDuelSession({
        weaponKey: st.duelWeapon,
        rankTierId: st.duelTier,
        pattern: st.duelPattern,
      });
      evalRendered = false;
      shotFlashMs = 0;
      hitMarkerMs = 0;
      accum = 0;
      if (patBadge) patBadge.textContent = `${session.pattern.toUpperCase()} | ${session.tier.premierLabel}`;
      if (rankEvalEl) rankEvalEl.innerHTML = renderRankEvalCardHtml(sim, null, st.duelTier);
      updateHud();
    };

    const updateHud = () => {
      if (!session) return;
      const spec = sim.getWeaponSpec(session.weaponKey);
      const spd = Math.round(session.player.speed || 0);
      const pct = spec.maxSpeed > 0 ? Math.round((spd / spec.maxSpeed) * 100) : 0;
      const acc = session.player.accurate;

      if (hpPill) hpPill.textContent = `HP ${Math.ceil(session.player.hp)} | AR ${Math.ceil(session.player.armor)}`;
      if (enemyPill) enemyPill.textContent = `BOT ${Math.ceil(session.bot.hp)} | AR ${Math.ceil(session.bot.armor)}`;
      if (velPill) {
        velPill.textContent = `${spd} u/s (${pct}%) | ${acc ? "ACCURATE" : "MOVING"}`;
        velPill.style.color = acc ? "var(--ok, #10B981)" : "var(--err, #EF4444)";
      }
      if (sightPill) {
        if (session.outcome === "win") sightPill.textContent = "WIN";
        else if (session.outcome === "loss") sightPill.textContent = "LOSS";
        else if (session.enemyVisible) sightPill.textContent = "SPOTTED";
        else sightPill.textContent = "OCCLUDED";
      }
      if (statOutcome) {
        statOutcome.textContent = session.outcome ? session.outcome.toUpperCase() : "LIVE";
        statOutcome.style.color = session.outcome === "win" ? "var(--ok, #10B981)" : session.outcome === "loss" ? "var(--err, #EF4444)" : "";
      }
      if (statRx) statRx.textContent = session.playerReactionMs != null ? `${session.playerReactionMs}ms` : "--";
      if (statTtk) statTtk.textContent = session.playerTtkMs != null ? `${session.playerTtkMs}ms` : "--";
      if (statStrafe) {
        if (session.counterStrafeOnFirstShot === null) statStrafe.textContent = "--";
        else statStrafe.textContent = session.counterStrafeOnFirstShot ? "STOPPED" : `MOVING (${Math.round(session.firstShotSpeedPct || 0)}%)`;
      }

      if (session.outcome !== null && !evalRendered) {
        evalRendered = true;
        const evalRes = sim.evaluateRankBenchmarks({
          won: session.outcome === "win",
          reactionMs: session.playerReactionMs,
          ttkMs: session.playerTtkMs,
          counterStrafeAccurate: Boolean(session.counterStrafeOnFirstShot),
          playerHp: session.player.hp,
          moveSpeedPct: session.firstShotSpeedPct,
        });
        if (rankEvalEl) rankEvalEl.innerHTML = renderRankEvalCardHtml(sim, evalRes, st.duelTier);
        if (document.pointerLockElement === canvas) {
          try { document.exitPointerLock(); } catch {}
        }
      }

      if (radarSvg) {
        const wallsHtml = session.walls.map((b) =>
          `<rect x="${b.x}" y="${b.y}" width="${b.w}" height="${b.h}" fill="#1E2634" stroke="rgba(245,158,11,0.45)" stroke-width="2"/>`
        ).join("");
        const p = session.player;
        const yawRad = (p.aimYawDeg * Math.PI) / 180;
        const fx = p.x + Math.cos(yawRad) * 68;
        const fy = p.y + Math.sin(yawRad) * 68;
        const showBot = session.enemyVisible || session.outcome !== null;
        const botHtml = showBot
          ? `<circle cx="${session.bot.x.toFixed(1)}" cy="${session.bot.y.toFixed(1)}" r="15" fill="#EF4444" stroke="#F8FAFC" stroke-width="2"/>`
          : "";
        const losHtml = session.outcome !== null
          ? `<line x1="${p.x.toFixed(1)}" y1="${p.y.toFixed(1)}" x2="${session.bot.x.toFixed(1)}" y2="${session.bot.y.toFixed(1)}" stroke="rgba(245,158,11,0.75)" stroke-width="2" stroke-dasharray="6 5"/>`
          : "";
        radarSvg.innerHTML = `
          <rect x="0" y="0" width="800" height="520" fill="#0B0E14"/>
          ${wallsHtml}
          ${losHtml}
          <line x1="${p.x.toFixed(1)}" y1="${p.y.toFixed(1)}" x2="${fx.toFixed(1)}" y2="${fy.toFixed(1)}" stroke="#38BDF8" stroke-width="3"/>
          <circle cx="${p.x.toFixed(1)}" cy="${p.y.toFixed(1)}" r="14" fill="#38BDF8" stroke="#0B0E14" stroke-width="2"/>
          ${botHtml}`;
      }
    };

    const draw25D = () => {
      if (!session) return;
      const w = canvas.clientWidth || 640;
      const h = canvas.clientHeight || 380;
      const p = session.player;
      const pxPerDeg = w / 76;
      const horizonY = h * 0.5 - p.aimPitchDeg * pxPerDeg;

      // Sky & floor
      ctx.fillStyle = "#0B0E14";
      ctx.fillRect(0, 0, w, Math.max(0, horizonY));
      ctx.fillStyle = "#111620";
      ctx.fillRect(0, Math.max(0, horizonY), w, h - Math.max(0, horizonY));

      // Floor perspective grid lines
      ctx.strokeStyle = "rgba(255,255,255,0.04)";
      ctx.lineWidth = 1;
      for (let i = 1; i <= 6; i++) {
        const y = horizonY + Math.pow(i / 6, 1.55) * (h - horizonY);
        ctx.beginPath(); ctx.moveTo(0, y); ctx.lineTo(w, y); ctx.stroke();
      }
      ctx.strokeStyle = "rgba(245,158,11,0.16)";
      ctx.beginPath(); ctx.moveTo(0, horizonY); ctx.lineTo(w, horizonY); ctx.stroke();

      const projectPoint = (wx, wy, heightM) => {
        const dx = wx - p.x;
        const dy = wy - p.y;
        const distPx = Math.max(10, Math.hypot(dx, dy));
        const distM = distPx / 24;
        const worldYaw = (Math.atan2(dy, dx) * 180) / Math.PI;
        let relYaw = ((worldYaw - p.aimYawDeg) % 360 + 540) % 360 - 180;
        const sx = w * 0.5 + relYaw * pxPerDeg;
        const sy = horizonY - ((Math.atan2(heightM, distM) * 180) / Math.PI) * pxPerDeg;
        return { sx, sy, distPx, distM, relYaw };
      };

      // Build depth-sorted drawables (cover boxes + bot)
      const drawables = [];
      for (const box of session.walls) {
        const corners = [
          { x: box.x, y: box.y },
          { x: box.x + box.w, y: box.y },
          { x: box.x + box.w, y: box.y + box.h },
          { x: box.x, y: box.y + box.h },
        ];
        const centerDist = Math.hypot(box.x + box.w * 0.5 - p.x, box.y + box.h * 0.5 - p.y);
        const minRel = Math.min(...corners.map((c) => projectPoint(c.x, c.y, 0).relYaw));
        const maxRel = Math.max(...corners.map((c) => projectPoint(c.x, c.y, 0).relYaw));
        if (maxRel < -50 || minRel > 50) continue;
        const sx1 = w * 0.5 + minRel * pxPerDeg;
        const sx2 = w * 0.5 + maxRel * pxPerDeg;
        const topP = projectPoint(box.x + box.w * 0.5, box.y + box.h * 0.5, 0.72);
        const botP = projectPoint(box.x + box.w * 0.5, box.y + box.h * 0.5, -1.45);
        drawables.push({
          dist: centerDist,
          draw: () => {
            ctx.fillStyle = "#171D2A";
            ctx.strokeStyle = "rgba(245,158,11,0.55)";
            ctx.lineWidth = 1.5;
            ctx.fillRect(sx1, topP.sy, Math.max(4, sx2 - sx1), Math.max(12, botP.sy - topP.sy));
            ctx.strokeRect(sx1, topP.sy, Math.max(4, sx2 - sx1), Math.max(12, botP.sy - topP.sy));
          },
        });
      }

      if (session.enemyVisible || session.outcome !== null) {
        const b = session.bot;
        const dist = Math.hypot(b.x - p.x, b.y - p.y);
        const crouchOffset = b.crouched ? -0.52 : 0;
        const headP = projectPoint(b.x, b.y, crouchOffset);
        const footP = projectPoint(b.x, b.y, -1.42);
        const bodyW = Math.max(12, (28 / Math.max(2, headP.distM)) * pxPerDeg * 1.1);
        const headR = Math.max(4, bodyW * 0.24);
        drawables.push({
          dist,
          draw: () => {
            const alpha = session.enemyVisible ? 0.95 : 0.45;
            ctx.save();
            ctx.globalAlpha = alpha;
            // Torso
            ctx.fillStyle = b.hp <= 0 ? "#475569" : "#EF4444";
            ctx.strokeStyle = "#F8FAFC";
            ctx.lineWidth = 1.2;
            const torsoTop = headP.sy + headR * 1.2;
            const torsoH = Math.max(14, footP.sy - torsoTop);
            ctx.fillRect(headP.sx - bodyW * 0.5, torsoTop, bodyW, torsoH);
            ctx.strokeRect(headP.sx - bodyW * 0.5, torsoTop, bodyW, torsoH);
            // Head
            ctx.beginPath();
            ctx.arc(headP.sx, headP.sy, headR, 0, Math.PI * 2);
            ctx.fillStyle = b.hp <= 0 ? "#64748B" : "#F59E0B";
            ctx.fill();
            ctx.stroke();
            ctx.restore();
          },
        });
      }

      drawables.sort((a, b) => b.dist - a.dist);
      for (const d of drawables) d.draw();

      // Hitmarker & shot flash
      if (shotFlashMs > 0) {
        ctx.fillStyle = "rgba(245, 158, 11, 0.08)";
        ctx.fillRect(0, 0, w, h);
      }
      if (hitMarkerMs > 0) {
        ctx.strokeStyle = hitMarkerHead ? "#38BDF8" : "#10B981";
        ctx.lineWidth = 2;
        const cx = w * 0.5;
        const cy = h * 0.5;
        for (const [sx, sy] of [[-1, -1], [1, -1], [-1, 1], [1, 1]]) {
          ctx.beginPath();
          ctx.moveTo(cx + sx * 6, cy + sy * 6);
          ctx.lineTo(cx + sx * 13, cy + sy * 13);
          ctx.stroke();
        }
      }

      // Dynamic crosshair spread
      const spec = sim.getWeaponSpec(session.weaponKey);
      const spreadDeg = sim.computeShotSpreadDeg(p.speed, spec.maxSpeed, session.weaponKey, 0);
      drawCrosshair(ctx, w * 0.5, h * 0.5, cfg, Math.min(18, spreadDeg * 3.5));
    };

    const tick = (now) => {
      if (!session) return;
      const dt = lastFrame ? Math.min(0.05, Math.max(0, (now - lastFrame) / 1000)) : sim.FIXED_DT;
      lastFrame = now;
      shotFlashMs = Math.max(0, shotFlashMs - dt * 1000);
      hitMarkerMs = Math.max(0, hitMarkerMs - dt * 1000);

      if (session.outcome === null) {
        accum += dt;
        while (accum >= sim.FIXED_DT && session.outcome === null) {
          sim.stepDuelTick(session, keys, sim.FIXED_DT);
          accum -= sim.FIXED_DT;
        }
      }
      updateHud();
      draw25D();
      rafId = requestAnimationFrame(tick);
    };

    const onKeyDown = (e) => {
      if (e.ctrlKey && e.code !== "ControlLeft" && e.code !== "ControlRight") return;
      if (e.metaKey || e.altKey) return;
      if (isEditableEl(e.target) || isEditableEl(document.activeElement)) return;
      if (e.code === "KeyR" && !e.repeat) {
        startNewDuel();
        return;
      }
      if (e.code === "KeyW") { keys.w = true; e.preventDefault(); }
      else if (e.code === "KeyS") { keys.s = true; e.preventDefault(); }
      else if (e.code === "KeyA") { keys.a = true; e.preventDefault(); }
      else if (e.code === "KeyD") { keys.d = true; e.preventDefault(); }
      else if (e.code === "ShiftLeft" || e.code === "ShiftRight") keys.shift = true;
      else if (e.code === "ControlLeft" || e.code === "ControlRight") keys.ctrl = true;
    };

    const onKeyUp = (e) => {
      if (e.code === "KeyW") keys.w = false;
      else if (e.code === "KeyS") keys.s = false;
      else if (e.code === "KeyA") keys.a = false;
      else if (e.code === "KeyD") keys.d = false;
      else if (e.code === "ShiftLeft" || e.code === "ShiftRight") keys.shift = false;
      else if (e.code === "ControlLeft" || e.code === "ControlRight") keys.ctrl = false;
    };

    const clearKeys = () => {
      keys.w = keys.a = keys.s = keys.d = keys.shift = keys.ctrl = false;
    };

    const onVisibilityChange = () => {
      if (document.hidden) clearKeys();
    };

    const onPointerLockChange = () => {
      locked = document.pointerLockElement === canvas;
      overlay?.classList.toggle("hidden", locked);
    };

    const onMouseMove = (e) => {
      if (!locked || !session) return;
      const sens = Math.max(0.05, parseFloat(sensInput?.value || cfg.sensitivity) || 1.0);
      session.player.aimYawDeg = Math.max(-70, Math.min(70, session.player.aimYawDeg + (e.movementX || 0) * sens * (cfg.m_yaw || 0.022)));
      session.player.aimPitchDeg = Math.max(-30, Math.min(30, session.player.aimPitchDeg + (e.movementY || 0) * sens * (cfg.m_pitch || 0.022)));
    };

    const onMouseDown = (e) => {
      if (e.button !== 0 || !session) return;
      if (typeof isSprayAudioEnabled === "function" && isSprayAudioEnabled() && typeof ensureSprayAudioContext === "function") {
        ensureSprayAudioContext();
      }
      if (!locked) {
        if (session.outcome !== null) startNewDuel();
        try {
          const res = canvas.requestPointerLock({ unadjustedMovement: true });
          if (res && typeof res.catch === "function") res.catch(() => canvas.requestPointerLock());
        } catch {
          try { canvas.requestPointerLock(); } catch {}
        }
        return;
      }
      const res = sim.fireDuelPlayerShot(session, {});
      if (res.fired) {
        shotFlashMs = 70;
        if (typeof playSprayShotTick === "function") playSprayShotTick(session.shotsFired);
        if (res.hit) {
          hitMarkerMs = 150;
          hitMarkerHead = res.region === "head";
        }
        updateHud();
      }
    };

    wrap.querySelector("#sel-duel-wpn")?.addEventListener("change", (e) => {
      st.duelWeapon = e.target.value;
      startNewDuel();
    });
    wrap.querySelector("#sel-duel-tier")?.addEventListener("change", (e) => {
      st.duelTier = e.target.value;
      startNewDuel();
    });
    wrap.querySelector("#sel-duel-pat")?.addEventListener("change", (e) => {
      st.duelPattern = e.target.value;
      startNewDuel();
    });
    sensInput?.addEventListener("change", (e) => {
      const v = parseFloat(e.target.value);
      if (Number.isFinite(v) && v >= 0.05 && v <= 20) {
        st.cs2MouseCfg = { ...cfg, sensitivity: v };
      }
    });
    wrap.querySelector("#btn-duel-reset")?.addEventListener("click", startNewDuel);

    window.addEventListener("keydown", onKeyDown);
    window.addEventListener("keyup", onKeyUp);
    window.addEventListener("blur", clearKeys);
    document.addEventListener("visibilitychange", onVisibilityChange);
    document.addEventListener("pointerlockchange", onPointerLockChange);
    document.addEventListener("mousemove", onMouseMove);
    canvas.addEventListener("mousedown", onMouseDown);
    window.addEventListener("resize", resize);

    startNewDuel();
    lastFrame = performance.now();
    rafId = requestAnimationFrame(tick);

    registerCleanup(() => {
      cancelAnimationFrame(rafId);
      clearKeys();
      window.removeEventListener("keydown", onKeyDown);
      window.removeEventListener("keyup", onKeyUp);
      window.removeEventListener("blur", clearKeys);
      document.removeEventListener("visibilitychange", onVisibilityChange);
      document.removeEventListener("pointerlockchange", onPointerLockChange);
      document.removeEventListener("mousemove", onMouseMove);
      canvas.removeEventListener("mousedown", onMouseDown);
      window.removeEventListener("resize", resize);
      if (document.pointerLockElement === canvas) {
        try { document.exitPointerLock(); } catch {}
      }
      _cleanupSprayTrainer = null;
    });
  }

  // ==================== SVG ENTRY SCENARIO MODE ====================

  function renderEntryScenarioMode(wrap) {
    runCleanup();
    const sim = getSim();
    if (!wrap || !sim) return;

    const st = getStateObj();
    if (!st.entryScenarioId || !sim.ENTRY_SCENARIOS[st.entryScenarioId]) st.entryScenarioId = "mirage_a_ramp";
    if (!st.entryWeapon || !sim.WEAPON_SPECS[st.entryWeapon]) st.entryWeapon = "ak47";
    if (!st.entryTier) st.entryTier = "p15k_f6";

    const audioOn = typeof isSprayAudioEnabled === "function" ? isSprayAudioEnabled() : true;
    const scenarioOptions = Object.values(sim.ENTRY_SCENARIOS).map((sc) =>
      `<option value="${safeEsc(sc.id)}"${sc.id === st.entryScenarioId ? " selected" : ""}>${safeEsc(sc.shortName)}</option>`
    ).join("");

    wrap.innerHTML = `
      <div class="spray-toolbar practice-controls-bar">
        <div class="bar-group">
          ${renderModeSwitchHtml("entry")}
          <label class="meta-text" for="sel-entry-map">Scenario
            <select id="sel-entry-map" class="select spray-strafe-select">${scenarioOptions}</select>
          </label>
          <label class="meta-text" for="sel-entry-wpn">Weapon
            <select id="sel-entry-wpn" class="select spray-strafe-select">${buildWeaponOptionsHtml(sim, st.entryWeapon)}</select>
          </label>
          <label class="meta-text" for="sel-entry-tier">Opponent
            <select id="sel-entry-tier" class="select spray-strafe-select">${buildTierOptionsHtml(sim, st.entryTier)}</select>
          </label>
        </div>
        <div class="bar-group">
          <button class="btn btn-sm${audioOn ? " btn-sib-active" : ""}" id="btn-spray-audio" type="button" aria-pressed="${audioOn ? "true" : "false"}">${audioOn ? "Audio: On" : "Audio: Off"}</button>
          <button class="btn btn-sm btn-primary" id="btn-entry-reset" type="button">New Attempt</button>
        </div>
      </div>
      <div class="practice-arena-grid">
        <div class="practice-stage" id="entry-stage">
          <div class="practice-hud-bar">
            <span class="practice-stat-pill mono" id="entry-hp-pill">HP 100 | AR 100</span>
            <span class="practice-stat-pill mono" id="entry-vel-pill">0 u/s | ACCURATE</span>
            <span class="practice-stat-pill mono" id="entry-state-pill">CLEAR COVER</span>
            <span class="practice-stat-pill mono" id="entry-callout-pill">--</span>
          </div>
          <svg class="entry-svg" id="entry-svg" viewBox="0 0 800 520" role="img" aria-label="Interactive CS2 top-down entry arena"></svg>
        </div>
        <div class="practice-sidebar">
          <div class="coach-section-head" style="margin:0;padding-bottom:6px;">
            <strong class="section-title" id="entry-title">Entry Scenario</strong>
            <span class="meta-text mono" id="entry-spot-badge">HIDDEN</span>
          </div>
          <div class="meta-text" id="entry-brief" style="font-size:11.5px;line-height:1.4;"></div>
          <div class="spray-stat-grid">
            <div class="spray-stat-box"><span class="spray-stat-k">Outcome</span><span class="spray-stat-v mono" id="entry-stat-outcome">LIVE</span></div>
            <div class="spray-stat-box"><span class="spray-stat-k">Reaction</span><span class="spray-stat-v mono" id="entry-stat-rx">--</span></div>
            <div class="spray-stat-box"><span class="spray-stat-k">TTK</span><span class="spray-stat-v mono" id="entry-stat-ttk">--</span></div>
            <div class="spray-stat-box"><span class="spray-stat-k">First Shot</span><span class="spray-stat-v mono" id="entry-stat-strafe">--</span></div>
          </div>
          <div id="entry-rank-eval">${renderRankEvalCardHtml(sim, null, st.entryTier)}</div>
        </div>
      </div>`;

    wireModeSwitch(wrap);
    wireAudioButton(wrap);

    const svgEl = wrap.querySelector("#entry-svg");
    const hpPill = wrap.querySelector("#entry-hp-pill");
    const velPill = wrap.querySelector("#entry-vel-pill");
    const statePill = wrap.querySelector("#entry-state-pill");
    const calloutPill = wrap.querySelector("#entry-callout-pill");
    const titleEl = wrap.querySelector("#entry-title");
    const spotBadge = wrap.querySelector("#entry-spot-badge");
    const briefEl = wrap.querySelector("#entry-brief");
    const statOutcome = wrap.querySelector("#entry-stat-outcome");
    const statRx = wrap.querySelector("#entry-stat-rx");
    const statTtk = wrap.querySelector("#entry-stat-ttk");
    const statStrafe = wrap.querySelector("#entry-stat-strafe");
    const rankEvalEl = wrap.querySelector("#entry-rank-eval");

    const keys = { w: false, a: false, s: false, d: false, shift: false, ctrl: false };
    let aimPt = { x: 350, y: 260 };
    let rafId = 0;
    let lastFrame = 0;
    let accum = 0;
    let tracerAlpha = 0;
    let evalRendered = false;
    let session = null;

    const buildStaticSvg = (sc) => {
      const gridLines = [];
      for (let gx = 40; gx < 800; gx += 40) {
        const major = gx % 160 === 0;
        gridLines.push(`<line x1="${gx}" y1="0" x2="${gx}" y2="520" stroke="rgba(255,255,255,${major ? "0.055" : "0.024"})" stroke-width="1"/>`);
      }
      for (let gy = 40; gy < 520; gy += 40) {
        const major = gy % 160 === 0;
        gridLines.push(`<line x1="0" y1="${gy}" x2="800" y2="${gy}" stroke="rgba(255,255,255,${major ? "0.055" : "0.024"})" stroke-width="1"/>`);
      }
      const zones = (sc.siteZones || []).map((z) => {
        const cx = z.x + z.w * 0.5;
        const bLen = 10;
        return `<g>
          <rect x="${z.x}" y="${z.y}" width="${z.w}" height="${z.h}" rx="4" fill="url(#entry-zone-grad)" stroke="rgba(56,189,248,0.28)" stroke-dasharray="5 4"/>
          <path d="M${z.x} ${z.y + bLen} V${z.y} H${z.x + bLen} M${z.x + z.w - bLen} ${z.y} H${z.x + z.w} V${z.y + bLen} M${z.x} ${z.y + z.h - bLen} V${z.y + z.h} H${z.x + bLen} M${z.x + z.w - bLen} ${z.y + z.h} H${z.x + z.w} V${z.y + z.h - bLen}" fill="none" stroke="rgba(56,189,248,0.65)" stroke-width="1.5"/>
          <text x="${cx}" y="${z.y + 18}" text-anchor="middle" font-size="11" font-weight="600" letter-spacing="0.06em" fill="rgba(186,230,253,0.72)" font-family="Barlow, sans-serif">${safeEsc(String(z.label || "").toUpperCase())}</text>
        </g>`;
      }).join("");
      const walls = sc.walls.map((w) => {
        const bev = Math.min(6, Math.min(w.w, w.h) * 0.18);
        return `<g filter="url(#entry-wall-shadow)">
          <rect x="${w.x}" y="${w.y}" width="${w.w}" height="${w.h}" rx="2" fill="#171D2A" stroke="rgba(245,158,11,0.58)" stroke-width="1.8"/>
          <rect x="${w.x + 1}" y="${w.y + 1}" width="${Math.max(2, w.w - 2)}" height="${Math.max(2, w.h - 2)}" rx="1.5" fill="url(#entry-wall-hatch)" opacity="0.55"/>
          <rect x="${w.x + bev}" y="${w.y + bev}" width="${Math.max(2, w.w - bev * 2)}" height="${Math.max(2, w.h - bev * 2)}" rx="1" fill="#1E2636" stroke="rgba(245,158,11,0.22)" stroke-width="1"/>
          <line x1="${w.x + 2}" y1="${w.y + 2}" x2="${w.x + w.w - 2}" y2="${w.y + 2}" stroke="rgba(255,255,255,0.12)" stroke-width="1"/>
          <text x="${w.x + w.w * 0.5}" y="${w.y + w.h * 0.5 + 4}" text-anchor="middle" font-size="10.5" font-weight="600" fill="#A6B2C4" font-family="JetBrains Mono, monospace">${safeEsc(w.label || "Cover")}</text>
        </g>`;
      }).join("");

      const spawnHint = sc.playerSpawn
        ? `<g opacity="0.7">
            <circle cx="${sc.playerSpawn.x}" cy="${sc.playerSpawn.y}" r="18" fill="none" stroke="rgba(52,211,153,0.45)" stroke-width="1.2" stroke-dasharray="3 3"/>
            <text x="${sc.playerSpawn.x}" y="${sc.playerSpawn.y + 30}" text-anchor="middle" font-size="9.5" fill="rgba(52,211,153,0.75)" font-family="JetBrains Mono, monospace">ENTRY</text>
          </g>`
        : "";

      svgEl.innerHTML = `
        <defs>
          <radialGradient id="entry-bg-glow" cx="50%" cy="42%" r="65%">
            <stop offset="0%" stop-color="#131926"/>
            <stop offset="100%" stop-color="#090C12"/>
          </radialGradient>
          <linearGradient id="entry-zone-grad" x1="0" y1="0" x2="0" y2="1">
            <stop offset="0%" stop-color="rgba(56,189,248,0.10)"/>
            <stop offset="100%" stop-color="rgba(56,189,248,0.02)"/>
          </linearGradient>
          <pattern id="entry-wall-hatch" width="8" height="8" patternUnits="userSpaceOnUse" patternTransform="rotate(45)">
            <line x1="0" y1="0" x2="0" y2="8" stroke="rgba(245,158,11,0.18)" stroke-width="1.5"/>
          </pattern>
          <filter id="entry-wall-shadow" x="-12%" y="-12%" width="128%" height="128%">
            <feDropShadow dx="2" dy="4" stdDeviation="3" flood-color="#000000" flood-opacity="0.55"/>
          </filter>
        </defs>
        <rect x="0" y="0" width="800" height="520" fill="url(#entry-bg-glow)"/>
        ${gridLines.join("")}
        ${zones}
        ${spawnHint}
        ${walls}
        <g id="entry-replay-layer"></g>
        <g id="entry-enemy-layer"></g>
        <g id="entry-trace-layer"></g>
        <g id="entry-player-layer"></g>
        <g id="entry-reticle-layer"></g>`;
    };

    const startNewEntry = () => {
      session = sim.createEntrySession({
        scenarioId: st.entryScenarioId,
        weaponKey: st.entryWeapon,
        rankTierId: st.entryTier,
      });
      evalRendered = false;
      tracerAlpha = 0;
      accum = 0;
      aimPt = { x: session.player.x + 150, y: session.player.y - 120 };
      buildStaticSvg(session.scenario);
      if (titleEl) titleEl.textContent = session.scenario.shortName;
      if (calloutPill) calloutPill.textContent = session.scenario.callout;
      if (briefEl) briefEl.textContent = `${session.scenario.description} ${session.scenario.entryHint}`;
      if (spotBadge) spotBadge.textContent = "HIDDEN";
      if (rankEvalEl) rankEvalEl.innerHTML = renderRankEvalCardHtml(sim, null, st.entryTier);
      updateSvgAndHud();
    };

    const updateSvgAndHud = () => {
      if (!session) return;
      const spec = sim.getWeaponSpec(session.weaponKey);
      const p = session.player;
      const spd = Math.round(p.speed || 0);
      const pct = spec.maxSpeed > 0 ? Math.round((spd / spec.maxSpeed) * 100) : 0;
      const acc = p.accurate;

      if (hpPill) hpPill.textContent = `HP ${Math.ceil(p.hp)} | AR ${Math.ceil(p.armor)}`;
      if (velPill) {
        velPill.textContent = `${spd} u/s (${pct}%) | ${acc ? "ACCURATE" : "MOVING"}`;
        velPill.style.color = acc ? "var(--ok, #10B981)" : "var(--err, #EF4444)";
      }
      if (statePill) {
        if (session.outcome === "win") statePill.textContent = "SITE CLEARED";
        else if (session.outcome === "loss") statePill.textContent = "ELIMINATED";
        else if (session.enemyVisible) statePill.textContent = "CONTACT";
        else statePill.textContent = "CLEAR COVER";
      }
      if (spotBadge) {
        spotBadge.textContent = (session.enemyVisible || session.outcome !== null)
          ? session.enemy.spotLabel.toUpperCase()
          : "HIDDEN";
      }
      if (statOutcome) {
        statOutcome.textContent = session.outcome ? session.outcome.toUpperCase() : "LIVE";
        statOutcome.style.color = session.outcome === "win" ? "var(--ok, #10B981)" : session.outcome === "loss" ? "var(--err, #EF4444)" : "";
      }
      if (statRx) statRx.textContent = session.playerReactionMs != null ? `${session.playerReactionMs}ms` : "--";
      if (statTtk) statTtk.textContent = session.playerTtkMs != null ? `${session.playerTtkMs}ms` : "--";
      if (statStrafe) {
        if (session.counterStrafeOnFirstShot === null) statStrafe.textContent = "--";
        else statStrafe.textContent = session.counterStrafeOnFirstShot ? "STOPPED" : `MOVING (${Math.round(session.firstShotSpeedPct || 0)}%)`;
      }

      if (session.outcome !== null && !evalRendered) {
        evalRendered = true;
        const evalRes = sim.evaluateRankBenchmarks({
          won: session.outcome === "win",
          reactionMs: session.playerReactionMs,
          ttkMs: session.playerTtkMs,
          counterStrafeAccurate: Boolean(session.counterStrafeOnFirstShot),
          playerHp: session.player.hp,
          moveSpeedPct: session.firstShotSpeedPct,
        });
        if (rankEvalEl) rankEvalEl.innerHTML = renderRankEvalCardHtml(sim, evalRes, st.entryTier);
      }

      const enemyLayer = svgEl.querySelector("#entry-enemy-layer");
      const replayLayer = svgEl.querySelector("#entry-replay-layer");
      const traceLayer = svgEl.querySelector("#entry-trace-layer");
      const playerLayer = svgEl.querySelector("#entry-player-layer");
      const reticleLayer = svgEl.querySelector("#entry-reticle-layer");

      // Strict DOM omission while enemyVisible === false and round still active
      if (enemyLayer) {
        if (session.enemyVisible || session.outcome !== null) {
          const e = session.enemy;
          const eHpPct = Math.max(0, Math.min(100, e.hp));
          const opacity = session.enemyVisible ? 1 : 0.65;
          enemyLayer.innerHTML = `<g id="entry-enemy-group" opacity="${opacity}">
            <circle cx="${e.x}" cy="${e.y}" r="14" fill="${e.hp <= 0 ? "#475569" : "#EF4444"}" stroke="#F8FAFC" stroke-width="2"/>
            <circle cx="${e.x}" cy="${e.y}" r="5.5" fill="${e.hp <= 0 ? "#94A3B8" : "#F59E0B"}"/>
            <rect x="${e.x - 16}" y="${e.y - 24}" width="32" height="4" rx="1" fill="#111620"/>
            <rect x="${e.x - 16}" y="${e.y - 24}" width="${(32 * eHpPct / 100).toFixed(1)}" height="4" rx="1" fill="#EF4444"/>
            <text x="${e.x}" y="${e.y + 26}" text-anchor="middle" font-size="10.5" font-weight="700" fill="#F8FAFC" font-family="JetBrains Mono, monospace">${safeEsc(e.spotLabel)}</text>
          </g>`;
        } else {
          enemyLayer.innerHTML = "";
        }
      }

      if (replayLayer) {
        if (session.outcome !== null) {
          replayLayer.innerHTML = `<line x1="${p.x.toFixed(1)}" y1="${p.y.toFixed(1)}" x2="${session.enemy.x}" y2="${session.enemy.y}" stroke="rgba(245,158,11,0.75)" stroke-width="2" stroke-dasharray="5 4"/>`;
        } else {
          replayLayer.innerHTML = "";
        }
      }

      if (traceLayer) {
        const tr = session.lastShotTrace;
        if (tr && tracerAlpha > 0.02) {
          const col = tr.hit ? "#10B981" : tr.blockedByWall ? "#F59E0B" : "#94A3B8";
          traceLayer.innerHTML = `<g opacity="${tracerAlpha.toFixed(2)}">
            <line x1="${tr.x1.toFixed(1)}" y1="${tr.y1.toFixed(1)}" x2="${tr.x2.toFixed(1)}" y2="${tr.y2.toFixed(1)}" stroke="${col}" stroke-width="2"/>
            <circle cx="${tr.x2.toFixed(1)}" cy="${tr.y2.toFixed(1)}" r="4" fill="${col}"/>
          </g>`;
        } else {
          traceLayer.innerHTML = "";
        }
      }

      if (playerLayer) {
        const ang = Math.atan2(aimPt.y - p.y, aimPt.x - p.x);
        const ax = p.x + Math.cos(ang) * 26;
        const ay = p.y + Math.sin(ang) * 26;
        const ringCol = acc ? "#10B981" : "#EF4444";
        const rad = p.crouched ? 12 : 15;
        playerLayer.innerHTML = `<g id="entry-player-group">
          <line x1="${p.x.toFixed(1)}" y1="${p.y.toFixed(1)}" x2="${ax.toFixed(1)}" y2="${ay.toFixed(1)}" stroke="#38BDF8" stroke-width="2.5" stroke-linecap="round"/>
          <circle cx="${p.x.toFixed(1)}" cy="${p.y.toFixed(1)}" r="${rad}" fill="#38BDF8" stroke="${ringCol}" stroke-width="2.5"/>
        </g>`;
      }

      if (reticleLayer) {
        const spreadDeg = sim.computeShotSpreadDeg(p.speed, spec.maxSpeed, session.weaponKey, 0);
        const gap = Math.round(4 + Math.min(16, spreadDeg * 3.2));
        const col = acc ? "#38BDF8" : "#F59E0B";
        reticleLayer.innerHTML = `<g pointer-events="none">
          <line x1="${aimPt.x - gap - 6}" y1="${aimPt.y}" x2="${aimPt.x - gap}" y2="${aimPt.y}" stroke="${col}" stroke-width="1.6"/>
          <line x1="${aimPt.x + gap}" y1="${aimPt.y}" x2="${aimPt.x + gap + 6}" y2="${aimPt.y}" stroke="${col}" stroke-width="1.6"/>
          <line x1="${aimPt.x}" y1="${aimPt.y - gap - 6}" x2="${aimPt.x}" y2="${aimPt.y - gap}" stroke="${col}" stroke-width="1.6"/>
          <line x1="${aimPt.x}" y1="${aimPt.y + gap}" x2="${aimPt.x}" y2="${aimPt.y + gap + 6}" stroke="${col}" stroke-width="1.6"/>
        </g>`;
      }
    };

    const clientToSvg = (evt) => {
      const rect = svgEl.getBoundingClientRect();
      if (!rect.width || !rect.height) return { x: 400, y: 260 };
      const ctm = typeof svgEl.getScreenCTM === "function" ? svgEl.getScreenCTM() : null;
      if (ctm && typeof DOMPoint === "function") {
        const pt = new DOMPoint(evt.clientX, evt.clientY).matrixTransform(ctm.inverse());
        return {
          x: Math.max(0, Math.min(800, pt.x)),
          y: Math.max(0, Math.min(520, pt.y)),
        };
      }
      return {
        x: Math.max(0, Math.min(800, ((evt.clientX - rect.left) / rect.width) * 800)),
        y: Math.max(0, Math.min(520, ((evt.clientY - rect.top) / rect.height) * 520)),
      };
    };

    const tick = (now) => {
      if (!session) return;
      const dt = lastFrame ? Math.min(0.05, Math.max(0, (now - lastFrame) / 1000)) : sim.FIXED_DT;
      lastFrame = now;
      tracerAlpha = Math.max(0, tracerAlpha - dt * 3.5);

      if (session.outcome === null) {
        accum += dt;
        while (accum >= sim.FIXED_DT && session.outcome === null) {
          sim.stepEntryTick(session, keys, sim.FIXED_DT);
          accum -= sim.FIXED_DT;
        }
      }
      updateSvgAndHud();
      rafId = requestAnimationFrame(tick);
    };

    const onKeyDown = (e) => {
      if (e.ctrlKey && e.code !== "ControlLeft" && e.code !== "ControlRight") return;
      if (e.metaKey || e.altKey) return;
      if (isEditableEl(e.target) || isEditableEl(document.activeElement)) return;
      if (e.code === "KeyR" && !e.repeat) {
        startNewEntry();
        return;
      }
      if (e.code === "KeyW") { keys.w = true; e.preventDefault(); }
      else if (e.code === "KeyS") { keys.s = true; e.preventDefault(); }
      else if (e.code === "KeyA") { keys.a = true; e.preventDefault(); }
      else if (e.code === "KeyD") { keys.d = true; e.preventDefault(); }
      else if (e.code === "ShiftLeft" || e.code === "ShiftRight") keys.shift = true;
      else if (e.code === "ControlLeft" || e.code === "ControlRight") keys.ctrl = true;
    };

    const onKeyUp = (e) => {
      if (e.code === "KeyW") keys.w = false;
      else if (e.code === "KeyS") keys.s = false;
      else if (e.code === "KeyA") keys.a = false;
      else if (e.code === "KeyD") keys.d = false;
      else if (e.code === "ShiftLeft" || e.code === "ShiftRight") keys.shift = false;
      else if (e.code === "ControlLeft" || e.code === "ControlRight") keys.ctrl = false;
    };

    const clearKeys = () => {
      keys.w = keys.a = keys.s = keys.d = keys.shift = keys.ctrl = false;
    };

    const onVisibilityChange = () => {
      if (document.hidden) clearKeys();
    };

    const onSvgMove = (e) => {
      aimPt = clientToSvg(e);
    };

    const onSvgMouseDown = (e) => {
      if (e.button !== 0 || !session) return;
      if (typeof isSprayAudioEnabled === "function" && isSprayAudioEnabled() && typeof ensureSprayAudioContext === "function") {
        ensureSprayAudioContext();
      }
      aimPt = clientToSvg(e);
      if (session.outcome !== null) {
        startNewEntry();
        return;
      }
      const res = sim.fireEntryShot(session, aimPt);
      if (res.fired) {
        tracerAlpha = 1.0;
        if (typeof playSprayShotTick === "function") playSprayShotTick(session.shotsFired);
        updateSvgAndHud();
      }
    };

    wrap.querySelector("#sel-entry-map")?.addEventListener("change", (e) => {
      st.entryScenarioId = e.target.value;
      startNewEntry();
    });
    wrap.querySelector("#sel-entry-wpn")?.addEventListener("change", (e) => {
      st.entryWeapon = e.target.value;
      startNewEntry();
    });
    wrap.querySelector("#sel-entry-tier")?.addEventListener("change", (e) => {
      st.entryTier = e.target.value;
      startNewEntry();
    });
    wrap.querySelector("#btn-entry-reset")?.addEventListener("click", startNewEntry);

    window.addEventListener("keydown", onKeyDown);
    window.addEventListener("keyup", onKeyUp);
    window.addEventListener("blur", clearKeys);
    document.addEventListener("visibilitychange", onVisibilityChange);
    svgEl.addEventListener("mousemove", onSvgMove);
    svgEl.addEventListener("mousedown", onSvgMouseDown);

    startNewEntry();
    lastFrame = performance.now();
    rafId = requestAnimationFrame(tick);

    registerCleanup(() => {
      cancelAnimationFrame(rafId);
      clearKeys();
      window.removeEventListener("keydown", onKeyDown);
      window.removeEventListener("keyup", onKeyUp);
      window.removeEventListener("blur", clearKeys);
      document.removeEventListener("visibilitychange", onVisibilityChange);
      svgEl.removeEventListener("mousemove", onSvgMove);
      svgEl.removeEventListener("mousedown", onSvgMouseDown);
      _cleanupSprayTrainer = null;
    });
  }

  global.renderPeekDuelMode = renderPeekDuelMode;
  global.renderEntryScenarioMode = renderEntryScenarioMode;
})(typeof window !== "undefined" ? window : globalThis);
