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

  /**
   * True 3D perspective wall & floor renderer shared by Peek Duel and Entry Scenarios.
   * Projects world-space quads through a pinhole camera with near-plane clipping,
   * back-face culling, directional N/S vs E/W lighting, and perspective-locked wall seams.
   */
  function drawPerspectiveWorld(ctx, w, h, cam, walls, enemySpec, mapOpts) {
    const mapKey = String(mapOpts?.map || "").toLowerCase();
    const palettes = {
      de_mirage: { sky: "#090D16", floor: "#1C1814", wallN: [46, 39, 32], wallE: [34, 28, 22], crate: [74, 55, 36], trim: "rgba(245,158,11,0.58)" },
      de_dust2: { sky: "#0B0E14", floor: "#201B13", wallN: [56, 46, 32], wallE: [42, 34, 24], crate: [68, 52, 36], trim: "rgba(251,191,36,0.55)" },
      de_inferno: { sky: "#090C14", floor: "#181414", wallN: [52, 36, 31], wallE: [38, 26, 22], crate: [84, 50, 32], trim: "rgba(249,115,22,0.55)" },
      de_anubis: { sky: "#080D16", floor: "#191B1E", wallN: [48, 46, 40], wallE: [35, 33, 29], crate: [56, 52, 42], trim: "rgba(56,189,248,0.50)" },
      de_nuke: { sky: "#070B12", floor: "#121821", wallN: [32, 40, 52], wallE: [22, 28, 38], crate: [46, 58, 72], trim: "rgba(250,204,21,0.55)" },
    };
    const pal = palettes[mapKey] || { sky: "#070A10", floor: "#131926", wallN: [31, 40, 56], wallE: [22, 29, 42], crate: [48, 40, 30], trim: "rgba(245,158,11,0.52)" };

    const yawRad = (cam.yawDeg * Math.PI) / 180;
    const cosY = Math.cos(yawRad);
    const sinY = Math.sin(yawRad);
    const fovRad = (76 * Math.PI) / 180;
    const focal = (w * 0.5) / Math.tan(fovRad * 0.5);
    const horizonY = h * 0.5 - Math.tan((cam.pitchDeg * Math.PI) / 180) * focal;
    const eyeZ = cam.eyeZ ?? 40; // ~1.67m (24 units = 1m)
    const defaultWallH = 74;     // ~3.1m cover height
    const nearZ = 8;

    const toCam = (wx, wy) => {
      const dx = wx - cam.x;
      const dy = wy - cam.y;
      return {
        f: dx * cosY + dy * sinY,   // forward depth
        r: -dx * sinY + dy * cosY,  // right offset
      };
    };

    const proj = (c, wz) => {
      const inv = focal / c.f;
      return {
        sx: w * 0.5 + c.r * inv,
        sy: horizonY - (wz - eyeZ) * inv,
      };
    };

    const clipSeg = (a, b) => {
      let c1 = a;
      let c2 = b;
      if (c1.f < nearZ && c2.f < nearZ) return null;
      if (c1.f < nearZ) {
        const t = (nearZ - c1.f) / (c2.f - c1.f);
        c1 = { f: nearZ, r: c1.r + (c2.r - c1.r) * t };
      } else if (c2.f < nearZ) {
        const t = (nearZ - c2.f) / (c1.f - c2.f);
        c2 = { f: nearZ, r: c2.r + (c1.r - c2.r) * t };
      }
      return [c1, c2];
    };

    // 1. Sky & floor base gradient (themed per map)
    const skyGrad = ctx.createLinearGradient(0, 0, 0, Math.max(1, horizonY));
    skyGrad.addColorStop(0, "#06090F");
    skyGrad.addColorStop(1, pal.sky);
    ctx.fillStyle = skyGrad;
    ctx.fillRect(0, 0, w, Math.max(0, horizonY));

    const floorGrad = ctx.createLinearGradient(0, Math.max(0, horizonY), 0, h);
    floorGrad.addColorStop(0, "#0E121B");
    floorGrad.addColorStop(1, pal.floor);
    ctx.fillStyle = floorGrad;
    ctx.fillRect(0, Math.max(0, horizonY), w, h - Math.max(0, horizonY));

    // 2. World-space floor grid (locked in 3D, never slides when rotating)
    ctx.strokeStyle = "rgba(255,255,255,0.045)";
    ctx.lineWidth = 1;
    const gridStep = 80;
    const drawFloorSeg = (x1, y1, x2, y2) => {
      const seg = clipSeg(toCam(x1, y1), toCam(x2, y2));
      if (!seg) return;
      const p1 = proj(seg[0], 0);
      const p2 = proj(seg[1], 0);
      ctx.beginPath();
      ctx.moveTo(p1.sx, p1.sy);
      ctx.lineTo(p2.sx, p2.sy);
      ctx.stroke();
    };
    for (let gx = 0; gx <= 800; gx += gridStep) drawFloorSeg(gx, 0, gx, 520);
    for (let gy = 0; gy <= 520; gy += gridStep) drawFloorSeg(0, gy, 800, gy);

    // Subtle horizon cue
    ctx.strokeStyle = "rgba(56,189,248,0.14)";
    ctx.beginPath();
    ctx.moveTo(0, horizonY);
    ctx.lineTo(w, horizonY);
    ctx.stroke();

    // 3. Build 3D wall faces with back-face culling + directional shading
    const drawables = [];
    for (const box of walls) {
      const x1 = box.x;
      const y1 = box.y;
      const x2 = box.x + box.w;
      const y2 = box.y + box.h;
      const wallH = box.height ?? defaultWallH;
      const faces = [
        { a: [x1, y1], b: [x2, y1], nx: 0, ny: -1, lit: false, len: box.w }, // North
        { a: [x2, y2], b: [x1, y2], nx: 0, ny: 1, lit: false, len: box.w },  // South
        { a: [x2, y1], b: [x2, y2], nx: 1, ny: 0, lit: true, len: box.h },   // East
        { a: [x1, y2], b: [x1, y1], nx: -1, ny: 0, lit: true, len: box.h },  // West
      ];
      for (const face of faces) {
        const mx = (face.a[0] + face.b[0]) * 0.5;
        const my = (face.a[1] + face.b[1]) * 0.5;
        // Back-face cull: only draw faces pointing toward the player
        const dot = (cam.x - mx) * face.nx + (cam.y - my) * face.ny;
        if (dot <= 0) continue;

        const seg = clipSeg(toCam(face.a[0], face.a[1]), toCam(face.b[0], face.b[1]));
        if (!seg) continue;

        const [ca, cb] = seg;
        const tl = proj(ca, wallH);
        const tr = proj(cb, wallH);
        const br = proj(cb, 0);
        const bl = proj(ca, 0);
        if (Math.max(tl.sx, tr.sx) < -40 || Math.min(tl.sx, tr.sx) > w + 40) continue;

        const avgDepth = (ca.f + cb.f) * 0.5;
        const shade = Math.max(0.45, Math.min(1.0, 1.0 - avgDepth / 1050));
        let baseRgb = face.lit ? pal.wallN : pal.wallE;
        if (box.kind === "crate") baseRgb = face.lit ? pal.crate : [Math.round(pal.crate[0] * 0.78), Math.round(pal.crate[1] * 0.78), Math.round(pal.crate[2] * 0.78)];
        else if (box.kind === "blue") baseRgb = face.lit ? [32, 66, 108] : [22, 46, 78];
        else if (box.kind === "wood") baseRgb = face.lit ? [86, 54, 34] : [64, 40, 24];
        else if (box.kind === "step") baseRgb = face.lit ? [54, 58, 66] : [40, 44, 50];
        else if (box.kind === "pillar") baseRgb = face.lit ? [62, 60, 52] : [46, 44, 38];
        const fillCol = `rgb(${Math.round(baseRgb[0] * shade)},${Math.round(baseRgb[1] * shade)},${Math.round(baseRgb[2] * shade)})`;

        drawables.push({
          depth: avgDepth,
          draw: () => {
            // Main shaded polygon face
            ctx.fillStyle = fillCol;
            ctx.beginPath();
            ctx.moveTo(tl.sx, tl.sy);
            ctx.lineTo(tr.sx, tr.sy);
            ctx.lineTo(br.sx, br.sy);
            ctx.lineTo(bl.sx, bl.sy);
            ctx.closePath();
            ctx.fill();

            // Perspective-locked horizontal concrete panel bands
            ctx.strokeStyle = "rgba(255,255,255,0.045)";
            ctx.lineWidth = 1;
            for (const hz of [0.33, 0.66]) {
              const p1 = proj(ca, wallH * hz);
              const p2 = proj(cb, wallH * hz);
              ctx.beginPath();
              ctx.moveTo(p1.sx, p1.sy);
              ctx.lineTo(p2.sx, p2.sy);
              ctx.stroke();
            }

            // Perspective-locked vertical seam ribs (interpolated in 3D camera space)
            const ribs = Math.max(1, Math.min(5, Math.floor(face.len / 64)));
            for (let i = 1; i < ribs; i++) {
              const t = i / ribs;
              const rc = { f: ca.f + (cb.f - ca.f) * t, r: ca.r + (cb.r - ca.r) * t };
              const pt = proj(rc, wallH);
              const pb = proj(rc, 0);
              ctx.beginPath();
              ctx.moveTo(pt.sx, pt.sy);
              ctx.lineTo(pb.sx, pb.sy);
              ctx.stroke();
            }

            // Crisp map-themed top trim + corner vertical seams + base occlusion edge
            ctx.strokeStyle = box.kind === "blue" ? "rgba(56,189,248,0.65)" : pal.trim;
            ctx.lineWidth = 1.4;
            ctx.beginPath();
            ctx.moveTo(tl.sx, tl.sy);
            ctx.lineTo(tr.sx, tr.sy);
            ctx.stroke();

            // World-locked callout label centered on visible face
            const faceW = Math.hypot(tr.sx - tl.sx, tr.sy - tl.sy);
            if (box.label && faceW > 56 && avgDepth < 680) {
              const cx = (tl.sx + tr.sx + br.sx + bl.sx) * 0.25;
              const cy = (tl.sy + tr.sy + br.sy + bl.sy) * 0.25;
              ctx.fillStyle = "rgba(232,236,243,0.42)";
              ctx.font = `600 ${Math.max(8, Math.min(12, Math.round(faceW * 0.085)))}px 'JetBrains Mono', monospace`;
              ctx.textAlign = "center";
              ctx.textBaseline = "middle";
              ctx.fillText(box.label, cx, cy);
            }

            ctx.strokeStyle = "rgba(255,255,255,0.14)";
            ctx.lineWidth = 1;
            ctx.beginPath();
            ctx.moveTo(tl.sx, tl.sy);
            ctx.lineTo(bl.sx, bl.sy);
            ctx.moveTo(tr.sx, tr.sy);
            ctx.lineTo(br.sx, br.sy);
            ctx.stroke();

            ctx.strokeStyle = "rgba(0,0,0,0.55)";
            ctx.lineWidth = 1.6;
            ctx.beginPath();
            ctx.moveTo(bl.sx, bl.sy);
            ctx.lineTo(br.sx, br.sy);
            ctx.stroke();
          },
        });
      }
    }

    // 4. Enemy 3D-projected silhouette sorted at true depth behind/in front of walls
    if (enemySpec) {
      const ec = toCam(enemySpec.x, enemySpec.y);
      if (ec.f > nearZ) {
        const crouchH = enemySpec.crouched ? 30 : 41;
        const headP = proj(ec, crouchH);
        const footP = proj(ec, 0);
        const bodyH = Math.max(16, footP.sy - headP.sy);
        const bodyW = bodyH * 0.40;
        const headR = Math.max(3.5, bodyH * 0.14);
        drawables.push({
          depth: ec.f,
          draw: () => {
            ctx.save();
            ctx.globalAlpha = enemySpec.alpha ?? 0.96;
            const torsoTop = headP.sy + headR * 1.15;
            const torsoH = Math.max(10, footP.sy - torsoTop);
            ctx.fillStyle = enemySpec.hp <= 0 ? "#475569" : "#EF4444";
            ctx.strokeStyle = "#F8FAFC";
            ctx.lineWidth = 1.2;
            ctx.fillRect(headP.sx - bodyW * 0.5, torsoTop, bodyW, torsoH);
            ctx.strokeRect(headP.sx - bodyW * 0.5, torsoTop, bodyW, torsoH);

            ctx.beginPath();
            ctx.arc(headP.sx, headP.sy, headR, 0, Math.PI * 2);
            ctx.fillStyle = enemySpec.hp <= 0 ? "#64748B" : "#F59E0B";
            ctx.fill();
            ctx.stroke();

            if (enemySpec.hp > 0) {
              const hpW = Math.max(22, bodyW * 1.1);
              ctx.fillStyle = "rgba(11,14,20,0.85)";
              ctx.fillRect(headP.sx - hpW * 0.5, headP.sy - headR - 10, hpW, 4);
              ctx.fillStyle = "#EF4444";
              ctx.fillRect(headP.sx - hpW * 0.5, headP.sy - headR - 10, hpW * Math.max(0, Math.min(1, enemySpec.hp / 100)), 4);
            }
            ctx.restore();
          },
        });
      }
    }

    drawables.sort((a, b) => b.depth - a.depth);
    for (const d of drawables) d.draw();
  }


  // ==================== REAL CS2 3D MESH RENDERER (AWMH ENTRY SCENES) ====================
  let _entryScenesCache = null;
  let _entryScenesPromise = null;

  function loadEntryScenes() {
    if (_entryScenesCache) return Promise.resolve(_entryScenesCache);
    if (_entryScenesPromise) return _entryScenesPromise;
    _entryScenesPromise = fetch("data/entry_scenes.json")
      .then((r) => (r.ok ? r.json() : null))
      .then((data) => {
        if (data && typeof data === "object") _entryScenesCache = data;
        return _entryScenesCache;
      })
      .catch(() => null);
    return _entryScenesPromise;
  }

  function sampleFloorZ(scene, x, y, fallbackZ) {
    if (!scene || !Array.isArray(scene.floors)) return fallbackZ;
    let bestZ = null;
    let bestDiff = 1e9;
    const refZ = fallbackZ;
    for (let i = 0; i < scene.floors.length; i++) {
      const t = scene.floors[i];
      const ax = t[0], ay = t[1], az = t[2];
      const bx = t[3], by = t[4], bz = t[5];
      const cx = t[6], cy = t[7], cz = t[8];
      const minX = Math.min(ax, bx, cx), maxX = Math.max(ax, bx, cx);
      const minY = Math.min(ay, by, cy), maxY = Math.max(ay, by, cy);
      if (x < minX || x > maxX || y < minY || y > maxY) continue;
      // Barycentric coordinates in XY plane
      const denom = (by - cy) * (ax - cx) + (cx - bx) * (ay - cy);
      if (Math.abs(denom) < 1e-4) continue;
      const w1 = ((by - cy) * (x - cx) + (cx - bx) * (y - cy)) / denom;
      const w2 = ((cy - ay) * (x - cx) + (ax - cx) * (y - cy)) / denom;
      const w3 = 1 - w1 - w2;
      if (w1 >= -0.02 && w2 >= -0.02 && w3 >= -0.02) {
        const z = w1 * az + w2 * bz + w3 * cz;
        const diff = Math.abs(z - refZ);
        if (diff < bestDiff && diff < 120) {
          bestDiff = diff;
          bestZ = z;
        }
      }
    }
    return bestZ === null ? fallbackZ : bestZ;
  }

  function drawRealCs2Mesh(ctx, w, h, cam, scene, enemySpec) {
    const mapPalettes = {
      de_mirage: { skyTop: "#090E18", skyBot: "#1B1E28", wall: [148, 130, 106], floor: [110, 96, 78], edge: "rgba(245,158,11,0.16)" },
      de_dust2: { skyTop: "#0B111C", skyBot: "#241E16", wall: [158, 136, 104], floor: [118, 100, 72], edge: "rgba(251,191,36,0.16)" },
      de_inferno: { skyTop: "#090E17", skyBot: "#1F1818", wall: [142, 102, 86], floor: [96, 86, 82], edge: "rgba(249,115,22,0.16)" },
      de_anubis: { skyTop: "#08101C", skyBot: "#19202A", wall: [138, 136, 118], floor: [104, 102, 92], edge: "rgba(56,189,248,0.16)" },
      de_nuke: { skyTop: "#080D16", skyBot: "#121A26", wall: [88, 104, 126], floor: [68, 78, 92], edge: "rgba(250,204,21,0.18)" },
    };
    const pal = mapPalettes[scene.map] || mapPalettes.de_mirage;

    const skyGrad = ctx.createLinearGradient(0, 0, 0, h);
    skyGrad.addColorStop(0, pal.skyTop);
    skyGrad.addColorStop(0.55, pal.skyBot);
    skyGrad.addColorStop(1, "#0B0E14");
    ctx.fillStyle = skyGrad;
    ctx.fillRect(0, 0, w, h);

    const yawRad = (cam.yawDeg * Math.PI) / 180;
    const pitchRad = (cam.pitchDeg * Math.PI) / 180;
    const cosY = Math.cos(yawRad), sinY = Math.sin(yawRad);
    const cosP = Math.cos(pitchRad), sinP = Math.sin(pitchRad);
    const focal = (w * 0.5) / Math.tan((76 * Math.PI) / 360);
    const nearZ = 10;

    // World (x,y,z) -> Camera (r=right, u=up, f=forward)
    const toCam = (wx, wy, wz) => {
      const dx = wx - cam.x;
      const dy = wy - cam.y;
      const dz = wz - cam.z;
      const f0 = dx * cosY + dy * sinY;
      const r = -dx * sinY + dy * cosY;
      const f = f0 * cosP - dz * sinP;
      const u = f0 * sinP + dz * cosP;
      return { r, u, f };
    };

    const clipPolyNear = (pts) => {
      const out = [];
      for (let i = 0; i < pts.length; i++) {
        const a = pts[i];
        const b = pts[(i + 1) % pts.length];
        const aIn = a.f >= nearZ;
        const bIn = b.f >= nearZ;
        if (aIn && bIn) out.push(b);
        else if (aIn && !bIn) {
          const t = (nearZ - a.f) / (b.f - a.f);
          out.push({ r: a.r + (b.r - a.r) * t, u: a.u + (b.u - a.u) * t, f: nearZ });
        } else if (!aIn && bIn) {
          const t = (nearZ - a.f) / (b.f - a.f);
          out.push({ r: a.r + (b.r - a.r) * t, u: a.u + (b.u - a.u) * t, f: nearZ });
          out.push(b);
        }
      }
      return out;
    };

    const sunX = 0.45, sunY = -0.35, sunZ = 0.82;
    const drawList = [];

    const pushTris = (arr, isFloor) => {
      if (!arr) return;
      for (let i = 0; i < arr.length; i++) {
        const t = arr[i];
        const nx = t[9], ny = t[10], nz = t[11];
        // Backface check in world space
        const mx = (t[0] + t[3] + t[6]) / 3;
        const my = (t[1] + t[4] + t[7]) / 3;
        const mz = (t[2] + t[5] + t[8]) / 3;
        const vx = cam.x - mx, vy = cam.y - my, vz = cam.z - mz;
        const dot = nx * vx + ny * vy + nz * vz;
        if (!isFloor && dot <= 0) continue;

        const poly = clipPolyNear([
          toCam(t[0], t[1], t[2]),
          toCam(t[3], t[4], t[5]),
          toCam(t[6], t[7], t[8]),
        ]);
        if (poly.length < 3) continue;

        let depthSum = 0;
        let minSx = 1e9, maxSx = -1e9, minSy = 1e9, maxSy = -1e9;
        const spts = new Array(poly.length);
        for (let j = 0; j < poly.length; j++) {
          const c = poly[j];
          depthSum += c.f;
          const inv = focal / c.f;
          const sx = w * 0.5 + c.r * inv;
          const sy = h * 0.5 - c.u * inv;
          if (sx < minSx) minSx = sx;
          if (sx > maxSx) maxSx = sx;
          if (sy < minSy) minSy = sy;
          if (sy > maxSy) maxSy = sy;
          spts[j] = [sx, sy];
        }
        if (maxSx < -20 || minSx > w + 20 || maxSy < -20 || minSy > h + 20) continue;

        const depth = depthSum / poly.length;
        const ndl = Math.abs(nx * sunX + ny * sunY + nz * sunZ);
        const fog = Math.max(0.22, Math.min(1.0, 1.0 - depth / 1800));
        const lit = (0.38 + 0.62 * ndl) * fog;
        const base = isFloor ? pal.floor : pal.wall;
        const rCol = Math.round(base[0] * lit);
        const gCol = Math.round(base[1] * lit);
        const bCol = Math.round(base[2] * lit);

        drawList.push({
          depth: isFloor ? depth + 2000 : depth, // floor beneath walls for clean edges
          fill: `rgb(${rCol},${gCol},${bCol})`,
          stroke: isFloor ? "rgba(255,255,255,0.035)" : pal.edge,
          pts: spts,
        });
      }
    };

    pushTris(scene.floors, true);
    pushTris(scene.walls, false);

    drawList.sort((a, b) => b.depth - a.depth);
    ctx.lineWidth = 0.7;
    for (let i = 0; i < drawList.length; i++) {
      const d = drawList[i];
      ctx.fillStyle = d.fill;
      ctx.strokeStyle = d.stroke;
      ctx.beginPath();
      ctx.moveTo(d.pts[0][0], d.pts[0][1]);
      for (let j = 1; j < d.pts.length; j++) ctx.lineTo(d.pts[j][0], d.pts[j][1]);
      ctx.closePath();
      ctx.fill();
      ctx.stroke();
    }

    // Enemy 3D silhouette at exact CS2 Hammer coordinates
    if (enemySpec) {
      const ecFoot = toCam(enemySpec.x, enemySpec.y, enemySpec.z);
      const ecHead = toCam(enemySpec.x, enemySpec.y, enemySpec.z + 64);
      if (ecFoot.f > nearZ && ecHead.f > nearZ) {
        const fx = w * 0.5 + (ecFoot.r / ecFoot.f) * focal;
        const fy = h * 0.5 - (ecFoot.u / ecFoot.f) * focal;
        const hx = w * 0.5 + (ecHead.r / ecHead.f) * focal;
        const hy = h * 0.5 - (ecHead.u / ecHead.f) * focal;
        const bodyH = Math.max(14, fy - hy);
        const bodyW = bodyH * 0.36;
        const headR = Math.max(3, bodyH * 0.14);
        ctx.save();
        ctx.globalAlpha = enemySpec.alpha ?? 0.96;
        ctx.fillStyle = enemySpec.hp <= 0 ? "#475569" : "#EF4444";
        ctx.strokeStyle = "#F8FAFC";
        ctx.lineWidth = 1.2;
        ctx.fillRect(hx - bodyW * 0.5, hy + headR, bodyW, Math.max(10, bodyH - headR));
        ctx.strokeRect(hx - bodyW * 0.5, hy + headR, bodyW, Math.max(10, bodyH - headR));
        ctx.beginPath();
        ctx.arc(hx, hy, headR, 0, Math.PI * 2);
        ctx.fillStyle = enemySpec.hp <= 0 ? "#64748B" : "#F59E0B";
        ctx.fill();
        ctx.stroke();
        ctx.restore();
      }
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
      const enemySpec = (session.enemyVisible || session.outcome !== null)
        ? { x: session.bot.x, y: session.bot.y, hp: session.bot.hp, crouched: session.bot.crouched, alpha: session.enemyVisible ? 0.96 : 0.45 }
        : null;
      drawPerspectiveWorld(ctx, w, h, { x: p.x, y: p.y, yawDeg: p.aimYawDeg, pitchDeg: p.aimPitchDeg, eyeZ: p.crouched ? 28 : 40 }, session.walls, enemySpec);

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
        if (typeof playSprayShotTick === "function") playSprayShotTick(session.shotsFired, session.weaponKey);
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

  // ==================== FIRST-PERSON POV ENTRY SCENARIO MODE ====================

  function renderEntryScenarioMode(wrap) {
    runCleanup();
    const sim = getSim();
    if (!wrap || !sim) return;

    const st = getStateObj();
    if (!st.entryScenarioId || !sim.ENTRY_SCENARIOS[st.entryScenarioId]) st.entryScenarioId = "mirage_a_ramp";
    if (!st.entryWeapon || !sim.WEAPON_SPECS[st.entryWeapon]) st.entryWeapon = "ak47";
    if (!st.entryTier) st.entryTier = "p15k_f6";

    const audioOn = typeof isSprayAudioEnabled === "function" ? isSprayAudioEnabled() : true;
    const cfg = getMouseCfg(st);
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
          <label class="meta-text" title="CS2 mouse sensitivity">Sens
            <input type="number" id="inp-entry-sens" class="spray-sens-input" step="0.05" min="0.05" max="20" value="${Number(cfg.sensitivity).toFixed(2)}" />
          </label>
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
          <canvas class="spray-practice-canvas" id="entry-canvas"></canvas>
          <svg class="practice-mini-radar" id="entry-mini-radar" viewBox="0 0 800 520" aria-label="Entry scenario top-down mini-radar"></svg>
          <div class="spray-practice-overlay" id="entry-lock-overlay">
            <strong>Click to Lock Mouse &amp; Entry</strong>
            <span class="meta-text">Slice angles with W/A/S/D (Shift walk, Ctrl crouch) - Left-Click to fire - ESC to unlock - R new attempt</span>
          </div>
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

    const stage = wrap.querySelector("#entry-stage");
    const canvas = wrap.querySelector("#entry-canvas");
    const overlay = wrap.querySelector("#entry-lock-overlay");
    const radarSvg = wrap.querySelector("#entry-mini-radar");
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
    const sensInput = wrap.querySelector("#inp-entry-sens");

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
    let aimYawDeg = 0;
    let aimPitchDeg = 0;
    let session = null;

    const resize = () => {
      const rect = stage.getBoundingClientRect();
      const dpr = Math.max(1, Math.min(2, window.devicePixelRatio || 1));
      canvas.width = Math.max(320, Math.round(rect.width * dpr));
      canvas.height = Math.max(240, Math.round(rect.height * dpr));
      ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
    };
    resize();

    const startNewEntry = () => {
      session = sim.createEntrySession({
        scenarioId: st.entryScenarioId,
        weaponKey: st.entryWeapon,
        rankTierId: st.entryTier,
      });
      evalRendered = false;
      shotFlashMs = 0;
      hitMarkerMs = 0;
      accum = 0;
      // Face straight down the entry corridor using scenario yaw
      realScene = _entryScenesCache ? (_entryScenesCache[session.scenario.id] || null) : null;
      aimYawDeg = realScene ? realScene.yawDeg : (session.scenario.spawn?.yawDeg ?? 0);
      elevZ = realScene ? sampleFloorZ(realScene, 0, 0, 0) : 0;
      aimPitchDeg = 0;

      if (titleEl) titleEl.textContent = session.scenario.shortName;
      if (calloutPill) calloutPill.textContent = session.scenario.callout;
      if (briefEl) briefEl.textContent = `${session.scenario.description} ${session.scenario.entryHint}`;
      if (spotBadge) spotBadge.textContent = "HIDDEN";
      if (rankEvalEl) rankEvalEl.innerHTML = renderRankEvalCardHtml(sim, null, st.entryTier);
      updateHud();
    };

    const updateHud = () => {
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
        if (document.pointerLockElement === canvas) {
          try { document.exitPointerLock(); } catch {}
        }
      }

      // Corner top-down mini-radar (real CS2 mesh footprint when loaded)
      if (radarSvg && realScene) {
        const b = realScene.bounds;
        const bw = Math.max(100, b.maxX - b.minX);
        const bh = Math.max(100, b.maxY - b.minY);
        radarSvg.setAttribute("viewBox", `${b.minX} ${b.minY} ${bw} ${bh}`);
        const rx = (p.x - session.scenario.spawn.x) * 1.45;
        const ry = (p.y - session.scenario.spawn.y) * 1.45;
        const yawRad = (aimYawDeg * Math.PI) / 180;
        const fx = rx + Math.cos(yawRad) * 160;
        const fy = ry + Math.sin(yawRad) * 160;
        const segs = [];
        const step = Math.max(1, Math.floor(realScene.walls.length / 260));
        for (let i = 0; i < realScene.walls.length; i += step) {
          const t = realScene.walls[i];
          segs.push(`<line x1="${t[0]}" y1="${t[1]}" x2="${t[3]}" y2="${t[4]}" stroke="rgba(245,158,11,0.55)" stroke-width="6"/>`);
        }
        const rsSpot = (realScene.enemySpots || []).find((s) => s.id === session.enemy.spotId) || (realScene.enemySpots || [])[0];
        const botHtml = (rsSpot && (session.enemyVisible || session.outcome !== null))
          ? `<circle cx="${rsSpot.x}" cy="${rsSpot.y}" r="28" fill="#EF4444" stroke="#F8FAFC" stroke-width="6"/>`
          : "";
        radarSvg.innerHTML = `<rect x="${b.minX}" y="${b.minY}" width="${bw}" height="${bh}" fill="#0B0E14"/>
          ${segs.join("")}
          <line x1="${rx.toFixed(1)}" y1="${ry.toFixed(1)}" x2="${fx.toFixed(1)}" y2="${fy.toFixed(1)}" stroke="#38BDF8" stroke-width="10"/>
          <circle cx="${rx.toFixed(1)}" cy="${ry.toFixed(1)}" r="24" fill="#38BDF8" stroke="#0B0E14" stroke-width="5"/>
          ${botHtml}`;
      } else if (radarSvg) {
        radarSvg.setAttribute("viewBox", "0 0 800 520");
        const zonesHtml = (session.scenario.siteZones || []).map((z) =>
          `<rect x="${z.x}" y="${z.y}" width="${z.w}" height="${z.h}" fill="rgba(56,189,248,0.08)" stroke="rgba(56,189,248,0.35)" stroke-dasharray="6 4"/>`
        ).join("");
        const wallsHtml = session.scenario.walls.map((b) =>
          `<rect x="${b.x}" y="${b.y}" width="${b.w}" height="${b.h}" fill="#1E2634" stroke="rgba(245,158,11,0.45)" stroke-width="2"/>`
        ).join("");
        const yawRad = (aimYawDeg * Math.PI) / 180;
        const fx = p.x + Math.cos(yawRad) * 72;
        const fy = p.y + Math.sin(yawRad) * 72;
        const showBot = session.enemyVisible || session.outcome !== null;
        const botHtml = showBot
          ? `<circle cx="${session.enemy.x.toFixed(1)}" cy="${session.enemy.y.toFixed(1)}" r="15" fill="${session.enemy.hp <= 0 ? "#475569" : "#EF4444"}" stroke="#F8FAFC" stroke-width="2"/>`
          : "";
        const losHtml = session.outcome !== null
          ? `<line x1="${p.x.toFixed(1)}" y1="${p.y.toFixed(1)}" x2="${session.enemy.x.toFixed(1)}" y2="${session.enemy.y.toFixed(1)}" stroke="rgba(245,158,11,0.75)" stroke-width="2" stroke-dasharray="6 5"/>`
          : "";
        radarSvg.innerHTML = `
          <rect x="0" y="0" width="800" height="520" fill="#0B0E14"/>
          ${zonesHtml}
          ${wallsHtml}
          ${losHtml}
          <line x1="${p.x.toFixed(1)}" y1="${p.y.toFixed(1)}" x2="${fx.toFixed(1)}" y2="${fy.toFixed(1)}" stroke="#38BDF8" stroke-width="3"/>
          <circle cx="${p.x.toFixed(1)}" cy="${p.y.toFixed(1)}" r="14" fill="#38BDF8" stroke="#0B0E14" stroke-width="2"/>
          ${botHtml}`;
      }
    };

    let realScene = null;
    loadEntryScenes().then((all) => {
      if (all && session && all[session.scenario.id]) {
        realScene = all[session.scenario.id];
        aimYawDeg = realScene.yawDeg;
        elevZ = sampleFloorZ(realScene, 0, 0, 0);
      }
    });
    let elevZ = 0;

    const draw25D = () => {
      if (!session) return;
      const w = canvas.clientWidth || 640;
      const h = canvas.clientHeight || 380;
      const p = session.player;
      if (realScene) {
        // Map normalized 800x520 sim coords into real CS2 Hammer coordinates centered on spawn
        const rx = (p.x - session.scenario.spawn.x) * 1.45;
        const ry = (p.y - session.scenario.spawn.y) * 1.45;
        elevZ = sampleFloorZ(realScene, rx, ry, elevZ);
        const eyeZ = elevZ + (p.crouched ? 46 : 64);
        const rsSpot = (realScene.enemySpots || []).find((s) => s.id === session.enemy.spotId) || (realScene.enemySpots || [])[0];
        const ex = rsSpot ? rsSpot.x : (session.enemy.x - session.scenario.spawn.x) * 1.45;
        const ey = rsSpot ? rsSpot.y : (session.enemy.y - session.scenario.spawn.y) * 1.45;
        const ez = rsSpot ? rsSpot.z : sampleFloorZ(realScene, ex, ey, elevZ);
        const eSpec = (session.enemyVisible || session.outcome !== null)
          ? { x: ex, y: ey, z: ez, hp: session.enemy.hp, alpha: session.enemyVisible ? 0.96 : 0.45 }
          : null;
        drawRealCs2Mesh(ctx, w, h, { x: rx, y: ry, z: eyeZ, yawDeg: aimYawDeg, pitchDeg: aimPitchDeg }, realScene, eSpec);
      } else {
        const enemySpec = (session.enemyVisible || session.outcome !== null)
          ? { x: session.enemy.x, y: session.enemy.y, hp: session.enemy.hp, crouched: false, alpha: session.enemyVisible ? 0.96 : 0.45 }
          : null;
        drawPerspectiveWorld(ctx, w, h, { x: p.x, y: p.y, yawDeg: aimYawDeg, pitchDeg: aimPitchDeg, eyeZ: p.crouched ? 28 : 40 }, session.scenario.walls, enemySpec, { map: session.scenario.map });
      }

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
          // Camera-relative Source 2 movement: aimYawDeg=0 faces +x (yawDeg=90 in stepSource2Movement2D)
          sim.stepEntryTick(session, { ...keys, yawDeg: 90 + aimYawDeg }, sim.FIXED_DT);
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

    const onPointerLockChange = () => {
      locked = document.pointerLockElement === canvas;
      overlay?.classList.toggle("hidden", locked);
    };

    const onMouseMove = (e) => {
      if (!locked || !session) return;
      const sens = Math.max(0.05, parseFloat(sensInput?.value || cfg.sensitivity) || 1.0);
      aimYawDeg = aimYawDeg + (e.movementX || 0) * sens * (cfg.m_yaw || 0.022);
      aimPitchDeg = Math.max(-30, Math.min(30, aimPitchDeg + (e.movementY || 0) * sens * (cfg.m_pitch || 0.022)));
    };

    const onMouseDown = (e) => {
      if (e.button !== 0 || !session) return;
      if (typeof isSprayAudioEnabled === "function" && isSprayAudioEnabled() && typeof ensureSprayAudioContext === "function") {
        ensureSprayAudioContext();
      }
      if (!locked) {
        if (session.outcome !== null) startNewEntry();
        try {
          const res = canvas.requestPointerLock({ unadjustedMovement: true });
          if (res && typeof res.catch === "function") res.catch(() => canvas.requestPointerLock());
        } catch {
          try { canvas.requestPointerLock(); } catch {}
        }
        return;
      }
      const p = session.player;
      const yawRad = (aimYawDeg * Math.PI) / 180;
      const aimWorld = { x: p.x + Math.cos(yawRad) * 800, y: p.y + Math.sin(yawRad) * 800 };
      const res = sim.fireEntryShot(session, aimWorld);
      if (res.fired) {
        shotFlashMs = 70;
        if (typeof playSprayShotTick === "function") playSprayShotTick(session.shotsFired, session.weaponKey);
        if (res.hit) {
          hitMarkerMs = 150;
          hitMarkerHead = Math.abs(aimPitchDeg) < 2.2;
        }
        updateHud();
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
    sensInput?.addEventListener("change", (e) => {
      const v = parseFloat(e.target.value);
      if (Number.isFinite(v) && v >= 0.05 && v <= 20) {
        st.cs2MouseCfg = { ...cfg, sensitivity: v };
      }
    });
    wrap.querySelector("#btn-entry-reset")?.addEventListener("click", startNewEntry);

    window.addEventListener("keydown", onKeyDown);
    window.addEventListener("keyup", onKeyUp);
    window.addEventListener("blur", clearKeys);
    document.addEventListener("visibilitychange", onVisibilityChange);
    document.addEventListener("pointerlockchange", onPointerLockChange);
    document.addEventListener("mousemove", onMouseMove);
    canvas.addEventListener("mousedown", onMouseDown);
    window.addEventListener("resize", resize);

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

  global.renderPeekDuelMode = renderPeekDuelMode;
  global.renderEntryScenarioMode = renderEntryScenarioMode;
})(typeof window !== "undefined" ? window : globalThis);
