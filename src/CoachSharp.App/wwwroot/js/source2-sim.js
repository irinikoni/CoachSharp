(function (global) {
  "use strict";

  const SV_FRICTION = 5.2;
  const SV_STOPSPEED = 80;
  const SV_ACCELERATE = 5.5;
  const STRAFE_ACC_THRESHOLD = 0.34;
  const PLAYER_RADIUS = 16;
  const FIXED_DT = 1 / 64;
  const PX_PER_METER = 24;

  const WEAPON_SPECS = Object.freeze({
    ak47: Object.freeze({
      key: "ak47",
      label: "AK-47",
      maxSpeed: 215,
      rpm: 600,
      damage: 36,
      armorPen: 0.775,
      baseInaccDeg: 0.11,
      moveInaccDeg: 3.80,
      magSize: 30,
    }),
    m4a1_silencer: Object.freeze({
      key: "m4a1_silencer",
      label: "M4A1-S",
      maxSpeed: 225,
      rpm: 600,
      damage: 38,
      armorPen: 0.70,
      baseInaccDeg: 0.09,
      moveInaccDeg: 3.00,
      magSize: 20,
    }),
    m4a1: Object.freeze({
      key: "m4a1",
      label: "M4A4",
      maxSpeed: 225,
      rpm: 667,
      damage: 33,
      armorPen: 0.70,
      baseInaccDeg: 0.10,
      moveInaccDeg: 3.20,
      magSize: 30,
    }),
    deagle: Object.freeze({
      key: "deagle",
      label: "Desert Eagle",
      maxSpeed: 230,
      rpm: 267,
      damage: 53,
      armorPen: 0.932,
      baseInaccDeg: 0.14,
      moveInaccDeg: 4.20,
      magSize: 7,
    }),
    awp: Object.freeze({
      key: "awp",
      label: "AWP",
      maxSpeed: 200,
      rpm: 41,
      damage: 115,
      armorPen: 0.975,
      baseInaccDeg: 0.03,
      moveInaccDeg: 6.50,
      magSize: 5,
    }),
    mp9: Object.freeze({
      key: "mp9",
      label: "MP9",
      maxSpeed: 240,
      rpm: 857,
      damage: 26,
      armorPen: 0.60,
      baseInaccDeg: 0.28,
      moveInaccDeg: 1.15,
      magSize: 30,
    }),
  });

  const REGION_MULTIPLIERS = Object.freeze({
    head: 4.0,
    stomach: 1.25,
    chest: 1.0,
    limb: 0.75,
  });

  const RANK_TIERS = Object.freeze([
    Object.freeze({
      id: "p5k_f1",
      premierLabel: "Premier 5,000",
      faceitLabel: "Faceit Lvl 1-2",
      reactionMs: 390,
      aimSettleMs: 145,
      firstShotSpreadDeg: 2.2,
      expectedTtkMs: 680,
    }),
    Object.freeze({
      id: "p8k_f3",
      premierLabel: "Premier 8,500",
      faceitLabel: "Faceit Lvl 3",
      reactionMs: 340,
      aimSettleMs: 120,
      firstShotSpreadDeg: 1.7,
      expectedTtkMs: 590,
    }),
    Object.freeze({
      id: "p12k_f5",
      premierLabel: "Premier 12,000",
      faceitLabel: "Faceit Lvl 4-5",
      reactionMs: 295,
      aimSettleMs: 95,
      firstShotSpreadDeg: 1.25,
      expectedTtkMs: 505,
    }),
    Object.freeze({
      id: "p15k_f6",
      premierLabel: "Premier 15,000",
      faceitLabel: "Faceit Lvl 6",
      reactionMs: 260,
      aimSettleMs: 75,
      firstShotSpreadDeg: 0.90,
      expectedTtkMs: 435,
    }),
    Object.freeze({
      id: "p18k_f8",
      premierLabel: "Premier 18,500",
      faceitLabel: "Faceit Lvl 7-8",
      reactionMs: 230,
      aimSettleMs: 60,
      firstShotSpreadDeg: 0.65,
      expectedTtkMs: 375,
    }),
    Object.freeze({
      id: "p21k_f9",
      premierLabel: "Premier 21,500",
      faceitLabel: "Faceit Lvl 9",
      reactionMs: 205,
      aimSettleMs: 48,
      firstShotSpreadDeg: 0.45,
      expectedTtkMs: 325,
    }),
    Object.freeze({
      id: "p25k_f10",
      premierLabel: "Premier 25,000",
      faceitLabel: "Faceit Lvl 10",
      reactionMs: 185,
      aimSettleMs: 38,
      firstShotSpreadDeg: 0.30,
      expectedTtkMs: 280,
    }),
    Object.freeze({
      id: "p28k_f10p",
      premierLabel: "Premier 28,000+",
      faceitLabel: "Faceit Lvl 10 (2600+)",
      reactionMs: 165,
      aimSettleMs: 28,
      firstShotSpreadDeg: 0.20,
      expectedTtkMs: 240,
    }),
  ]);

  const ENTRY_SCENARIOS = Object.freeze({
    mirage_a_ramp: Object.freeze({
      id: "mirage_a_ramp",
      name: "Mirage: A Ramp -> Stairs / Tetris / Default",
      shortName: "Mirage A Ramp",
      map: "de_mirage",
      callout: "A Ramp -> A Site",
      description: "Exit A Ramp choke cleanly. Tetris is immediately left, Stairs/Sandwich ahead-left, Triple/Default and Firebox to your right.",
      bounds: Object.freeze({ minX: 16, minY: 16, maxX: 784, maxY: 504 }),
      spawn: Object.freeze({ x: 88, y: 280, yawDeg: 0 }),
      entryHint: "Swing past Ramp lip, clear Tetris/Stairs left, then isolate Triple and Firebox.",
      walls: Object.freeze([
        Object.freeze({ x: 0, y: 0, w: 235, h: 195, height: 118, kind: "wall", label: "PALACE WALL" }),
        Object.freeze({ x: 0, y: 365, w: 235, h: 155, height: 112, kind: "wall", label: "RAMP RIGHT" }),
        Object.freeze({ x: 235, y: 0, w: 565, h: 28, height: 120, kind: "wall", label: "JUNGLE" }),
        Object.freeze({ x: 772, y: 28, w: 28, h: 492, height: 120, kind: "wall", label: "A BACK WALL" }),
        Object.freeze({ x: 262, y: 128, w: 56, h: 58, height: 48, kind: "crate", label: "TETRIS" }),
        Object.freeze({ x: 318, y: 146, w: 30, h: 40, height: 30, kind: "crate", label: "" }),
        Object.freeze({ x: 382, y: 28, w: 46, h: 112, height: 76, kind: "wall", label: "SANDWICH" }),
        Object.freeze({ x: 428, y: 66, w: 72, h: 48, height: 22, kind: "step", label: "STAIRS" }),
        Object.freeze({ x: 235, y: 195, w: 24, h: 30, height: 118, kind: "pillar", label: "" }),
        Object.freeze({ x: 496, y: 295, w: 68, h: 86, height: 68, kind: "crate", label: "TRIPLE" }),
        Object.freeze({ x: 564, y: 332, w: 42, h: 49, height: 42, kind: "crate", label: "" }),
        Object.freeze({ x: 636, y: 252, w: 58, h: 58, height: 48, kind: "crate", label: "DEFAULT" }),
        Object.freeze({ x: 690, y: 392, w: 82, h: 128, height: 96, kind: "wall", label: "CT / TICKET" }),
        Object.freeze({ x: 650, y: 404, w: 40, h: 40, height: 44, kind: "crate", label: "FIREBOX" }),
      ]),
      siteZones: Object.freeze([
        Object.freeze({ x: 420, y: 36, w: 155, h: 105, label: "Stairs / Jungle" }),
        Object.freeze({ x: 580, y: 165, w: 145, h: 155, label: "A Site Default" }),
        Object.freeze({ x: 645, y: 330, w: 115, h: 72, label: "Firebox" }),
      ]),
      enemySpots: Object.freeze([
        Object.freeze({ id: "stairs", label: "Stairs", x: 488, y: 92, peekAngleDeg: 155 }),
        Object.freeze({ id: "sandwich", label: "Sandwich", x: 356, y: 94, peekAngleDeg: 175 }),
        Object.freeze({ id: "firebox", label: "Firebox", x: 722, y: 326, peekAngleDeg: 175 }),
      ]),
    }),
    dust2_long_doors: Object.freeze({
      id: "dust2_long_doors",
      name: "Dust2: Long Doors -> Car / Pit / Corner",
      shortName: "Dust2 Long Doors",
      map: "de_dust2",
      callout: "Long Doors -> A Long",
      description: "Break through Long Double Doors onto A Long. Long Corner cuts hard left; Blue/Car sits mid-right; Pit drops deep right.",
      bounds: Object.freeze({ minX: 16, minY: 16, maxX: 784, maxY: 504 }),
      spawn: Object.freeze({ x: 86, y: 262, yawDeg: 0 }),
      entryHint: "Exit Double Doors lip, counter-strafe cleanly, and snap onto Corner, Blue, or Pit.",
      walls: Object.freeze([
        Object.freeze({ x: 0, y: 0, w: 195, h: 190, height: 118, kind: "wall", label: "DOORS LEFT" }),
        Object.freeze({ x: 0, y: 330, w: 195, h: 190, height: 118, kind: "wall", label: "DOORS RIGHT" }),
        Object.freeze({ x: 198, y: 172, w: 28, h: 52, height: 96, kind: "wood", label: "DOOR" }),
        Object.freeze({ x: 405, y: 0, w: 395, h: 68, height: 116, kind: "wall", label: "LONG WALL" }),
        Object.freeze({ x: 772, y: 68, w: 28, h: 452, height: 112, kind: "wall", label: "PIT BACK" }),
        Object.freeze({ x: 482, y: 252, w: 66, h: 88, height: 54, kind: "blue", label: "BLUE BOX" }),
        Object.freeze({ x: 562, y: 182, w: 58, h: 36, height: 34, kind: "crate", label: "CAR" }),
        Object.freeze({ x: 602, y: 378, w: 158, h: 32, height: 42, kind: "wall", label: "PIT LIP" }),
        Object.freeze({ x: 265, y: 0, w: 140, h: 32, height: 108, kind: "wall", label: "A RAMP" }),
      ]),
      siteZones: Object.freeze([
        Object.freeze({ x: 455, y: 76, w: 175, h: 86, label: "Long Corner" }),
        Object.freeze({ x: 558, y: 205, w: 130, h: 120, label: "Blue / Car" }),
        Object.freeze({ x: 615, y: 416, w: 150, h: 80, label: "Pit Ramp" }),
      ]),
      enemySpots: Object.freeze([
        Object.freeze({ id: "car", label: "Blue / Car", x: 618, y: 256, peekAngleDeg: 175 }),
        Object.freeze({ id: "long_corner", label: "Long Corner", x: 548, y: 118, peekAngleDeg: 155 }),
        Object.freeze({ id: "pit_ramp", label: "Pit Ramp", x: 690, y: 448, peekAngleDeg: 190 }),
      ]),
    }),
    inferno_banana_b: Object.freeze({
      id: "inferno_banana_b",
      name: "Inferno: Banana -> Half-Wall / CT / First Oranges",
      shortName: "Inferno Banana",
      map: "de_inferno",
      callout: "Banana -> B Site",
      description: "Push up the narrow Banana lane past waist-high Half-Wall into B Site. Sandbags is left, Coffins back-left, First Oranges ahead.",
      bounds: Object.freeze({ minX: 16, minY: 16, maxX: 784, maxY: 504 }),
      spawn: Object.freeze({ x: 82, y: 262, yawDeg: 0 }),
      entryHint: "Scale Banana wall, use Half-Wall head-angle cover, and pre-aim Sandbags and Oranges.",
      walls: Object.freeze([
        Object.freeze({ x: 0, y: 0, w: 300, h: 165, height: 112, kind: "wall", label: "LOGS / CAR" }),
        Object.freeze({ x: 0, y: 355, w: 340, h: 165, height: 112, kind: "wall", label: "BANANA WALL" }),
        Object.freeze({ x: 300, y: 0, w: 500, h: 28, height: 118, kind: "wall", label: "RUINS" }),
        Object.freeze({ x: 772, y: 28, w: 28, h: 492, height: 118, kind: "wall", label: "B BACK" }),
        Object.freeze({ x: 355, y: 242, w: 86, h: 34, height: 42, kind: "step", label: "HALF-WALL" }),
        Object.freeze({ x: 318, y: 112, w: 68, h: 40, height: 38, kind: "wood", label: "SANDBAGS" }),
        Object.freeze({ x: 558, y: 30, w: 120, h: 72, height: 84, kind: "wood", label: "COFFINS" }),
        Object.freeze({ x: 585, y: 290, w: 72, h: 86, height: 60, kind: "crate", label: "ORANGES" }),
        Object.freeze({ x: 668, y: 170, w: 52, h: 52, height: 52, kind: "crate", label: "NEWBOX" }),
      ]),
      siteZones: Object.freeze([
        Object.freeze({ x: 395, y: 78, w: 135, h: 82, label: "Sandbags" }),
        Object.freeze({ x: 640, y: 238, w: 122, h: 132, label: "B Site Oranges" }),
        Object.freeze({ x: 580, y: 400, w: 155, h: 90, label: "CT Cross" }),
      ]),
      enemySpots: Object.freeze([
        Object.freeze({ id: "sandbags", label: "Sandbags", x: 425, y: 120, peekAngleDeg: 145 }),
        Object.freeze({ id: "ct_cross", label: "CT Cross", x: 660, y: 438, peekAngleDeg: 190 }),
        Object.freeze({ id: "first_oranges", label: "First Oranges", x: 688, y: 280, peekAngleDeg: 175 }),
      ]),
    }),
    anubis_a_main: Object.freeze({
      id: "anubis_a_main",
      name: "Anubis: A Main -> Pillar / Plat / Heaven",
      shortName: "Anubis A Main",
      map: "de_anubis",
      callout: "A Main -> A Site",
      description: "Step out of A Main toward the tall central A Pillar. Heaven watches from high left; A Plat opens on the right.",
      bounds: Object.freeze({ minX: 16, minY: 16, maxX: 784, maxY: 504 }),
      spawn: Object.freeze({ x: 88, y: 264, yawDeg: 0 }),
      entryHint: "Clear A Main steps, check Heaven high-left and A Plat right before wrapping Pillar.",
      walls: Object.freeze([
        Object.freeze({ x: 0, y: 0, w: 225, h: 185, height: 118, kind: "wall", label: "A MAIN LEFT" }),
        Object.freeze({ x: 0, y: 345, w: 225, h: 175, height: 114, kind: "wall", label: "CONNECTOR" }),
        Object.freeze({ x: 772, y: 0, w: 28, h: 520, height: 120, kind: "wall", label: "A BACK" }),
        Object.freeze({ x: 225, y: 0, w: 547, h: 28, height: 118, kind: "wall", label: "HEAVEN" }),
        Object.freeze({ x: 465, y: 215, w: 72, h: 78, height: 122, kind: "pillar", label: "A PILLAR" }),
        Object.freeze({ x: 478, y: 28, w: 192, h: 42, height: 112, kind: "wall", label: "HEAVEN EDGE" }),
        Object.freeze({ x: 525, y: 392, w: 150, h: 52, height: 46, kind: "step", label: "A PLAT" }),
        Object.freeze({ x: 350, y: 348, w: 54, h: 42, height: 34, kind: "crate", label: "FOUNTAIN" }),
      ]),
      siteZones: Object.freeze([
        Object.freeze({ x: 470, y: 74, w: 170, h: 82, label: "Heaven Edge" }),
        Object.freeze({ x: 555, y: 195, w: 155, h: 115, label: "Behind Pillar" }),
        Object.freeze({ x: 525, y: 325, w: 150, h: 65, label: "A Plat" }),
      ]),
      enemySpots: Object.freeze([
        Object.freeze({ id: "behind_pillar", label: "Behind Pillar", x: 635, y: 245, peekAngleDeg: 175 }),
        Object.freeze({ id: "a_plat", label: "A Plat", x: 595, y: 365, peekAngleDeg: 185 }),
        Object.freeze({ id: "heaven_edge", label: "Heaven Edge", x: 550, y: 108, peekAngleDeg: 145 }),
      ]),
    }),
    nuke_ramp_entry: Object.freeze({
      id: "nuke_ramp_entry",
      name: "Nuke: Trophy -> Ramp / Headshot / Hell",
      shortName: "Nuke Ramp",
      map: "de_nuke",
      callout: "Trophy -> Ramp Room",
      description: "Exit Trophy doorway into Ramp Room. Big Box dominates center, Headshot Box sits low left, Hell Corner opens right.",
      bounds: Object.freeze({ minX: 16, minY: 16, maxX: 784, maxY: 504 }),
      spawn: Object.freeze({ x: 88, y: 260, yawDeg: 0 }),
      entryHint: "Swing past Trophy doorway, check Hell Corner right and Big Box center, then snap Headshot.",
      walls: Object.freeze([
        Object.freeze({ x: 0, y: 0, w: 220, h: 185, height: 118, kind: "wall", label: "TROPHY LEFT" }),
        Object.freeze({ x: 0, y: 335, w: 220, h: 185, height: 118, kind: "wall", label: "RADIO RIGHT" }),
        Object.freeze({ x: 220, y: 0, w: 580, h: 28, height: 120, kind: "wall", label: "RAMP NORTH" }),
        Object.freeze({ x: 772, y: 28, w: 28, h: 492, height: 120, kind: "wall", label: "RAMP BACK" }),
        Object.freeze({ x: 432, y: 215, w: 84, h: 86, height: 74, kind: "blue", label: "BIG BOX" }),
        Object.freeze({ x: 398, y: 264, w: 34, h: 36, height: 34, kind: "crate", label: "" }),
        Object.freeze({ x: 590, y: 116, w: 62, h: 52, height: 44, kind: "crate", label: "HEADSHOT" }),
        Object.freeze({ x: 642, y: 350, w: 130, h: 170, height: 102, kind: "wall", label: "HELL WALL" }),
      ]),
      siteZones: Object.freeze([
        Object.freeze({ x: 625, y: 78, w: 135, h: 95, label: "Headshot" }),
        Object.freeze({ x: 530, y: 205, w: 120, h: 105, label: "Big Box" }),
        Object.freeze({ x: 500, y: 365, w: 140, h: 115, label: "Hell Corner" }),
      ]),
      enemySpots: Object.freeze([
        Object.freeze({ id: "headshot_box", label: "Headshot Box", x: 695, y: 138, peekAngleDeg: 165 }),
        Object.freeze({ id: "big_box", label: "Big Box", x: 575, y: 255, peekAngleDeg: 175 }),
        Object.freeze({ id: "hell_corner", label: "Hell Corner", x: 575, y: 420, peekAngleDeg: 190 }),
      ]),
    }),
  });

  function clamp(v, min, max) {
    return v < min ? min : v > max ? max : v;
  }

  function normalizeAngleDeg(deg) {
    let a = ((deg % 360) + 540) % 360 - 180;
    return a;
  }

  function getWeaponSpec(weaponKey) {
    const k = String(weaponKey || "ak47").toLowerCase();
    return WEAPON_SPECS[k] || WEAPON_SPECS.ak47;
  }

  function getRankTier(rankTierId) {
    const id = String(rankTierId || "p15k_f6");
    return RANK_TIERS.find((t) => t.id === id) || RANK_TIERS[3];
  }

  function resolveWallCollisions(ent, walls, bounds, radius) {
    const r = Number.isFinite(radius) ? radius : PLAYER_RADIUS;
    if (bounds) {
      const minX = (bounds.minX ?? bounds.x ?? 0) + r;
      const minY = (bounds.minY ?? bounds.y ?? 0) + r;
      const maxX = (bounds.maxX ?? ((bounds.x ?? 0) + (bounds.w ?? 800))) - r;
      const maxY = (bounds.maxY ?? ((bounds.y ?? 0) + (bounds.h ?? 520))) - r;
      if (ent.x < minX) {
        ent.x = minX;
        if (ent.vx < 0) ent.vx = 0;
      } else if (ent.x > maxX) {
        ent.x = maxX;
        if (ent.vx > 0) ent.vx = 0;
      }
      if (ent.y < minY) {
        ent.y = minY;
        if (ent.vy < 0) ent.vy = 0;
      } else if (ent.y > maxY) {
        ent.y = maxY;
        if (ent.vy > 0) ent.vy = 0;
      }
    }

    const wallList = Array.isArray(walls) ? walls : [];
    for (let pass = 0; pass < 2; pass++) {
      for (let i = 0; i < wallList.length; i++) {
        const box = wallList[i];
        const cx = clamp(ent.x, box.x, box.x + box.w);
        const cy = clamp(ent.y, box.y, box.y + box.h);
        const dx = ent.x - cx;
        const dy = ent.y - cy;
        const distSq = dx * dx + dy * dy;
        if (distSq >= r * r) continue;

        if (distSq > 1e-12) {
          const dist = Math.sqrt(distSq);
          const nx = dx / dist;
          const ny = dy / dist;
          const pen = r - dist;
          ent.x += nx * pen;
          ent.y += ny * pen;
          const vn = ent.vx * nx + ent.vy * ny;
          if (vn < 0) {
            ent.vx -= vn * nx;
            ent.vy -= vn * ny;
          }
        } else {
          // Center inside AABB: push out along nearest edge
          const dLeft = Math.abs(ent.x - box.x);
          const dRight = Math.abs(box.x + box.w - ent.x);
          const dTop = Math.abs(ent.y - box.y);
          const dBot = Math.abs(box.y + box.h - ent.y);
          const minD = Math.min(dLeft, dRight, dTop, dBot);
          if (minD === dLeft) {
            ent.x = box.x - r;
            if (ent.vx > 0) ent.vx = 0;
          } else if (minD === dRight) {
            ent.x = box.x + box.w + r;
            if (ent.vx < 0) ent.vx = 0;
          } else if (minD === dTop) {
            ent.y = box.y - r;
            if (ent.vy > 0) ent.vy = 0;
          } else {
            ent.y = box.y + box.h + r;
            if (ent.vy < 0) ent.vy = 0;
          }
        }
      }
    }

    if (bounds) {
      const minX = (bounds.minX ?? bounds.x ?? 0) + r;
      const minY = (bounds.minY ?? bounds.y ?? 0) + r;
      const maxX = (bounds.maxX ?? ((bounds.x ?? 0) + (bounds.w ?? 800))) - r;
      const maxY = (bounds.maxY ?? ((bounds.y ?? 0) + (bounds.h ?? 520))) - r;
      ent.x = clamp(ent.x, minX, maxX);
      ent.y = clamp(ent.y, minY, maxY);
    }
    return ent;
  }

  function stepSource2Movement2D(ent, input, maxSpeed, dt, opts) {
    const inp = input || {};
    const stepDt = Math.max(0, Math.min(0.05, dt === undefined ? FIXED_DT : Number(dt) || 0));
    const baseMax = Number(maxSpeed) > 0 ? Number(maxSpeed) : 215;

    ent.x = Number(ent.x) || 0;
    ent.y = Number(ent.y) || 0;
    ent.vx = Number(ent.vx) || 0;
    ent.vy = Number(ent.vy) || 0;

    if (stepDt === 0) {
      ent.speed = Math.hypot(ent.vx, ent.vy);
      ent.accurate = ent.speed <= baseMax * STRAFE_ACC_THRESHOLD + 1e-9;
      ent.crouched = Boolean(inp.ctrl);
      return ent;
    }

    const fwd = (inp.w ? 1 : 0) - (inp.s ? 1 : 0);
    const side = (inp.d ? 1 : 0) - (inp.a ? 1 : 0);
    const wishLen = Math.hypot(fwd, side);
    const hasWish = wishLen > 1e-9;
    const nf = hasWish ? fwd / wishLen : 0;
    const ns = hasWish ? side / wishLen : 0;

    const yawDeg = Number(inp.yawDeg) || 0;
    const rad = (yawDeg * Math.PI) / 180;
    const fwdX = Math.sin(rad);
    const fwdY = -Math.cos(rad);
    const rightX = Math.cos(rad);
    const rightY = Math.sin(rad);

    const wishDirX = hasWish ? nf * fwdX + ns * rightX : 0;
    const wishDirY = hasWish ? nf * fwdY + ns * rightY : 0;

    const capMult = inp.ctrl ? 0.34 : inp.shift ? 0.52 : 1.0;
    const wishSpeed = hasWish ? baseMax * capMult : 0;

    const friction = opts?.friction ?? SV_FRICTION;
    const stopSpeed = opts?.stopSpeed ?? SV_STOPSPEED;
    const accelerate = opts?.accelerate ?? SV_ACCELERATE;

    // 1. Source2 Friction
    const speed = Math.hypot(ent.vx, ent.vy);
    if (speed > 0.1) {
      const control = speed < stopSpeed ? stopSpeed : speed;
      const drop = control * friction * stepDt;
      const newSpeed = Math.max(0, speed - drop);
      const scale = newSpeed / speed;
      ent.vx *= scale;
      ent.vy *= scale;
    } else {
      ent.vx = 0;
      ent.vy = 0;
    }

    // 2. Source2 Accelerate
    if (hasWish && wishSpeed > 0) {
      const currentSpeed = ent.vx * wishDirX + ent.vy * wishDirY;
      const addSpeed = wishSpeed - currentSpeed;
      if (addSpeed > 0) {
        const accelRefSpeed = Math.max(wishSpeed, baseMax * 0.65);
        const accelSpeed = Math.min(addSpeed, accelerate * stepDt * accelRefSpeed);
        ent.vx += wishDirX * accelSpeed;
        ent.vy += wishDirY * accelSpeed;
      }
    }

    // Snap near-zero residual drift when keys are released
    if (!hasWish && Math.hypot(ent.vx, ent.vy) < 0.05) {
      ent.vx = 0;
      ent.vy = 0;
    }

    // 3. Position integrate & wall resolution
    ent.x += ent.vx * stepDt;
    ent.y += ent.vy * stepDt;
    if (opts?.walls || opts?.bounds) {
      resolveWallCollisions(ent, opts.walls, opts.bounds, opts.radius ?? PLAYER_RADIUS);
    }

    ent.speed = Math.hypot(ent.vx, ent.vy);
    ent.accurate = ent.speed <= baseMax * STRAFE_ACC_THRESHOLD + 1e-9;
    ent.crouched = Boolean(inp.ctrl);
    return ent;
  }

  function computeShotSpreadDeg(speed, maxSpeed, weaponKey, bulletIdx) {
    const spec = getWeaponSpec(weaponKey);
    const ms = Number(maxSpeed) > 0 ? Number(maxSpeed) : spec.maxSpeed;
    const spd = Math.max(0, Number(speed) || 0);
    const threshold = ms * STRAFE_ACC_THRESHOLD;
    let movePenalty = 0;
    if (spd > threshold + 1e-9) {
      const frac = clamp((spd - threshold) / Math.max(1, ms - threshold), 0, 1);
      movePenalty = spec.moveInaccDeg * (frac * frac);
    }
    const b = Math.max(0, Math.floor(Number(bulletIdx) || 0));
    const recoilSpread = b === 0 ? 0 : Math.min(2.4, b * 0.22);
    return spec.baseInaccDeg + movePenalty + recoilSpread;
  }

  function applyWeaponDamage(entity, weaponKey, region) {
    const spec = getWeaponSpec(weaponKey);
    const hitRegion = REGION_MULTIPLIERS[region] !== undefined ? region : "chest";
    const mult = REGION_MULTIPLIERS[hitRegion];
    const raw = spec.damage * mult;

    const curHp = Math.max(0, Number(entity.hp) || 0);
    const curArmor = Math.max(0, Number(entity.armor) || 0);
    const helmet = entity.helmet !== undefined ? Boolean(entity.helmet) : true;
    const armored = hitRegion !== "limb" && curArmor > 0 && (hitRegion !== "head" || helmet);

    let hpLoss;
    let armorLoss;
    if (armored) {
      hpLoss = raw * spec.armorPen;
      armorLoss = Math.min(curArmor, raw * (1 - spec.armorPen) * 0.5);
    } else {
      hpLoss = raw;
      armorLoss = 0;
    }

    entity.hp = Math.max(0, curHp - hpLoss);
    entity.armor = Math.max(0, curArmor - armorLoss);

    return {
      region: hitRegion,
      hpLoss,
      armorLoss,
      hp: entity.hp,
      armor: entity.armor,
      killed: entity.hp <= 0,
      armored,
    };
  }

  function slabIntersectSegment(ox, oy, dx, dy, box) {
    let tmin = 0;
    let tmax = 1;

    if (Math.abs(dx) < 1e-12) {
      if (ox < box.x || ox > box.x + box.w) return null;
    } else {
      const invX = 1 / dx;
      let t1 = (box.x - ox) * invX;
      let t2 = (box.x + box.w - ox) * invX;
      if (t1 > t2) { const tmp = t1; t1 = t2; t2 = tmp; }
      tmin = Math.max(tmin, t1);
      tmax = Math.min(tmax, t2);
      if (tmin > tmax) return null;
    }

    if (Math.abs(dy) < 1e-12) {
      if (oy < box.y || oy > box.y + box.h) return null;
    } else {
      const invY = 1 / dy;
      let t1 = (box.y - oy) * invY;
      let t2 = (box.y + box.h - oy) * invY;
      if (t1 > t2) { const tmp = t1; t1 = t2; t2 = tmp; }
      tmin = Math.max(tmin, t1);
      tmax = Math.min(tmax, t2);
      if (tmin > tmax) return null;
    }

    if (tmax > 1e-6 && tmin < 1 - 1e-6) {
      return Math.max(0, tmin);
    }
    return null;
  }

  function hasLineOfSight(p1, p2, walls) {
    if (!p1 || !p2) return false;
    const dx = p2.x - p1.x;
    const dy = p2.y - p1.y;
    if (Math.hypot(dx, dy) < 1e-6) return true;
    const list = Array.isArray(walls) ? walls : [];
    for (let i = 0; i < list.length; i++) {
      if (slabIntersectSegment(p1.x, p1.y, dx, dy, list[i]) !== null) {
        return false;
      }
    }
    return true;
  }

  function raycastWalls(origin, dirX, dirY, maxDist, walls) {
    const len = Math.hypot(dirX, dirY);
    const distCap = Number(maxDist) > 0 ? Number(maxDist) : 1000;
    if (len < 1e-9) return { hit: false, dist: distCap, x: origin.x, y: origin.y };
    const ux = dirX / len;
    const uy = dirY / len;
    const dx = ux * distCap;
    const dy = uy * distCap;
    let bestT = 1;
    let hitWall = null;
    const list = Array.isArray(walls) ? walls : [];
    for (let i = 0; i < list.length; i++) {
      const t = slabIntersectSegment(origin.x, origin.y, dx, dy, list[i]);
      if (t !== null && t < bestT) {
        bestT = t;
        hitWall = list[i];
      }
    }
    return {
      hit: hitWall !== null,
      dist: bestT * distCap,
      x: origin.x + dx * bestT,
      y: origin.y + dy * bestT,
      wall: hitWall,
    };
  }

  // ==================== MOVING-TARGET PEEKING DUEL ====================

  const DUEL_PATTERNS = ["wide", "jiggle", "crouch", "ferrari"];

  function createDuelSession(opts) {
    const o = opts || {};
    const weaponKey = WEAPON_SPECS[o.weaponKey] ? o.weaponKey : "ak47";
    const tier = getRankTier(o.rankTierId);
    const rawPattern = String(o.pattern || "wide").toLowerCase();
    const rng = typeof o.rng === "function" ? o.rng : Math.random;
    const pattern = rawPattern === "random"
      ? DUEL_PATTERNS[Math.floor(rng() * DUEL_PATTERNS.length) % DUEL_PATTERNS.length]
      : (DUEL_PATTERNS.includes(rawPattern) ? rawPattern : "wide");
    const peekSide = o.peekSide === 1 || o.peekSide === -1 ? o.peekSide : (rng() < 0.5 ? -1 : 1);

    const bounds = { minX: 20, minY: 20, maxX: 780, maxY: 500 };
    const walls = [
      { x: 365, y: 195, w: 70, h: 130, label: "Mid Cover Pillar" },
      { x: 240, y: 20, w: 28, h: 60, label: "Top Side Wing" },
      { x: 532, y: 440, w: 28, h: 60, label: "Bot Side Wing" },
    ];

    const player = {
      x: 160,
      y: 260,
      vx: 0,
      vy: 0,
      speed: 0,
      accurate: true,
      crouched: false,
      aimYawDeg: 0,
      aimPitchDeg: 0,
      hp: 100,
      armor: 100,
      helmet: true,
    };

    const bot = {
      x: 640,
      y: 260,
      vx: 0,
      vy: 0,
      speed: 0,
      accurate: true,
      crouched: false,
      hp: 100,
      armor: 100,
      helmet: true,
    };

    const enemyVisible = hasLineOfSight(player, bot, walls);

    return {
      mode: "duel",
      weaponKey,
      rankTierId: tier.id,
      tier,
      pattern,
      peekSide,
      bounds,
      walls,
      player,
      bot,
      enemyVisible,
      elapsedMs: 0,
      firstSightMs: enemyVisible ? 0 : null,
      botVisibleMs: 0,
      botBurstCount: 0,
      botLastShotMs: -1e9,
      botNextActionAtMs: 0,
      botPhase: 0,
      playerLastShotMs: -1e9,
      shotsFired: 0,
      shotsHit: 0,
      headshots: 0,
      playerReactionMs: null,
      playerTtkMs: null,
      botTtkMs: null,
      counterStrafeOnFirstShot: null,
      firstShotSpeedPct: null,
      accuracyPct: 0,
      outcome: null,
      rng,
      events: [],
    };
  }

  function computeDuelBotInput(session) {
    const { bot, pattern, peekSide, elapsedMs } = session;
    const spec = getWeaponSpec(session.weaponKey);
    const side = peekSide;
    const inp = { w: false, a: false, s: false, d: false, shift: false, ctrl: false, yawDeg: 0 };

    if (pattern === "wide") {
      const targetY = 260 + side * 145;
      const targetX = 545;
      const dy = targetY - bot.y;
      const dx = targetX - bot.x;
      if (Math.abs(dy) > 10) {
        if (dy < 0) inp.w = true;
        else inp.s = true;
      }
      if (Math.abs(dx) > 12) {
        if (dx < 0) inp.a = true;
        else inp.d = true;
      }
      // Counter-strafe smoothly once past cover
      if (Math.abs(dy) <= 10 && Math.abs(bot.vy) > spec.maxSpeed * STRAFE_ACC_THRESHOLD) {
        inp.w = bot.vy > 0;
        inp.s = bot.vy < 0;
      }
    } else if (pattern === "jiggle") {
      // Phase 0: peek out to edge -> Phase 1: snap back to cover -> Phase 2: re-peek & commit
      const outY = 260 + side * 116;
      const hideY = 260 + side * 24;
      const commitY = 260 + side * 134;
      if (session.botPhase === 0) {
        const dy = outY - bot.y;
        if (Math.abs(dy) > 8) { inp.w = dy < 0; inp.s = dy > 0; }
        if (bot.x > 555) inp.a = true;
        if (Math.abs(dy) <= 10 && elapsedMs > 520) session.botPhase = 1;
      } else if (session.botPhase === 1) {
        const dy = hideY - bot.y;
        if (Math.abs(dy) > 8) { inp.w = dy < 0; inp.s = dy > 0; }
        if (bot.x < 615) inp.d = true;
        if (Math.abs(dy) <= 10 && elapsedMs > 1020) session.botPhase = 2;
      } else {
        const dy = commitY - bot.y;
        if (Math.abs(dy) > 8) { inp.w = dy < 0; inp.s = dy > 0; }
        if (bot.x > 545) inp.a = true;
      }
    } else if (pattern === "crouch") {
      const targetY = 260 + side * 124;
      const targetX = 550;
      const dy = targetY - bot.y;
      const dx = targetX - bot.x;
      if (Math.abs(dy) > 8) { inp.w = dy < 0; inp.s = dy > 0; }
      if (Math.abs(dx) > 10) { inp.a = dx < 0; inp.d = dx > 0; }
      if (Math.abs(bot.y - 260) > 75) inp.ctrl = true;
    } else {
      // ferrari: max speed wide swing into crouch counter-strafe
      const targetY = 260 + side * 158;
      const targetX = 525;
      const dy = targetY - bot.y;
      const dx = targetX - bot.x;
      if (Math.abs(dy) > 12) {
        inp.w = dy < 0;
        inp.s = dy > 0;
      } else {
        inp.ctrl = true;
        if (Math.abs(bot.vy) > spec.maxSpeed * STRAFE_ACC_THRESHOLD) {
          inp.w = bot.vy > 0;
          inp.s = bot.vy < 0;
        }
      }
      if (Math.abs(dx) > 12) {
        inp.a = dx < 0;
        inp.d = dx > 0;
      }
    }
    return inp;
  }

  function stepBotCombatTick(session, dtMs, hasLos, targetEntity, botEntity) {
    if (!hasLos || session.outcome !== null) {
      if (!hasLos) session.botVisibleMs = 0;
      return null;
    }
    session.botVisibleMs += dtMs;
    const tier = session.tier;
    const spec = getWeaponSpec(session.weaponKey);
    const settleTotal = tier.reactionMs + tier.aimSettleMs;
    if (session.botVisibleMs < settleTotal) return null;

    const shotIntervalMs = 60000 / spec.rpm;
    if (session.elapsedMs - session.botLastShotMs < shotIntervalMs - 1e-6) return null;

    // Double-check strict LOS per shot (never shoot through walls)
    if (!hasLineOfSight(botEntity, targetEntity, session.walls)) return null;

    session.botLastShotMs = session.elapsedMs;
    const burstIdx = session.botBurstCount++;
    const moveSpread = computeShotSpreadDeg(botEntity.speed, spec.maxSpeed, session.weaponKey, 0) - spec.baseInaccDeg;
    const spreadDeg = tier.firstShotSpreadDeg + moveSpread + Math.min(2.0, burstIdx * 0.25);

    const rng = session.rng || Math.random;
    const rErr = Math.abs((rng() + rng()) * 0.5 - 0.5) * 2 * spreadDeg + rng() * 0.35 * spreadDeg;

    let region = "miss";
    if (rErr <= 0.42) region = "head";
    else if (rErr <= 1.10) region = "chest";
    else if (rErr <= 1.65) region = "stomach";
    else if (rErr <= 2.05) region = "limb";

    let dmgRes = null;
    if (region !== "miss") {
      dmgRes = applyWeaponDamage(targetEntity, session.weaponKey, region);
      if (targetEntity.hp <= 0) {
        session.outcome = "loss";
        session.botTtkMs = session.firstSightMs != null
          ? Math.max(1, Math.round(session.elapsedMs - session.firstSightMs))
          : Math.round(session.elapsedMs);
      }
    }

    return { shooter: "bot", region, dmgRes, spreadDeg };
  }

  function stepDuelTick(session, playerInput, dt) {
    if (!session || session.outcome !== null) return session;
    const stepDt = Math.max(0, Math.min(0.05, dt === undefined ? FIXED_DT : Number(dt) || 0));
    const dtMs = stepDt * 1000;
    const spec = getWeaponSpec(session.weaponKey);

    const pInp = playerInput || {};
    if (Number.isFinite(pInp.aimYawDeg)) session.player.aimYawDeg = clamp(pInp.aimYawDeg, -70, 70);
    if (Number.isFinite(pInp.aimPitchDeg)) session.player.aimPitchDeg = clamp(pInp.aimPitchDeg, -30, 30);

    // Player faces +x (yawDeg = 90 + aimYawDeg)
    const moveYaw = Number.isFinite(pInp.yawDeg) ? pInp.yawDeg : (90 + session.player.aimYawDeg);
    stepSource2Movement2D(session.player, {
      w: pInp.w,
      a: pInp.a,
      s: pInp.s,
      d: pInp.d,
      shift: pInp.shift,
      ctrl: pInp.ctrl,
      yawDeg: moveYaw,
    }, spec.maxSpeed, stepDt, { walls: session.walls, bounds: session.bounds });

    const botInp = computeDuelBotInput(session);
    stepSource2Movement2D(session.bot, botInp, spec.maxSpeed, stepDt, {
      walls: session.walls,
      bounds: session.bounds,
    });

    session.elapsedMs += dtMs;
    const hasLos = hasLineOfSight(session.player, session.bot, session.walls);
    session.enemyVisible = hasLos;
    if (hasLos && session.firstSightMs === null) {
      session.firstSightMs = session.elapsedMs;
    }

    const botShot = stepBotCombatTick(session, dtMs, hasLos, session.player, session.bot);
    if (botShot) session.events.push({ tMs: session.elapsedMs, ...botShot });
    return session;
  }

  function fireDuelPlayerShot(session, aimInput) {
    if (!session || session.outcome !== null) {
      return { fired: false, hit: false, region: "ended", blockedByWall: false };
    }
    const spec = getWeaponSpec(session.weaponKey);
    const shotIntervalMs = 60000 / spec.rpm;
    const ignoreCooldown = Boolean(aimInput?.ignoreCooldown);
    if (!ignoreCooldown && session.elapsedMs - session.playerLastShotMs < shotIntervalMs - 1e-6) {
      return { fired: false, hit: false, region: "cooldown", blockedByWall: false };
    }
    session.playerLastShotMs = session.elapsedMs;

    const aimYaw = Number.isFinite(aimInput?.aimYawDeg) ? aimInput.aimYawDeg : session.player.aimYawDeg;
    const aimPitch = Number.isFinite(aimInput?.aimPitchDeg) ? aimInput.aimPitchDeg : session.player.aimPitchDeg;

    const shotIdx = session.shotsFired;
    session.shotsFired++;
    const speedPct = spec.maxSpeed > 0 ? (session.player.speed / spec.maxSpeed) * 100 : 0;
    const accurate = session.player.speed <= spec.maxSpeed * STRAFE_ACC_THRESHOLD + 1e-9;

    if (shotIdx === 0) {
      session.counterStrafeOnFirstShot = accurate;
      session.firstShotSpeedPct = speedPct;
      if (session.firstSightMs !== null) {
        session.playerReactionMs = Math.max(1, Math.round(session.elapsedMs - session.firstSightMs));
      }
    }

    const dx = session.bot.x - session.player.x;
    const dy = session.bot.y - session.player.y;
    const distPx = Math.max(1, Math.hypot(dx, dy));
    const distM = Math.max(1, distPx / PX_PER_METER);

    // Check LOS along exact shot ray
    const spreadDeg = computeShotSpreadDeg(session.player.speed, spec.maxSpeed, session.weaponKey, shotIdx);
    const spreadScale = aimInput?.spreadScale !== undefined ? Number(aimInput.spreadScale) : 1.0;
    const rng = aimInput?.rng || session.rng || Math.random;
    const jitterAngle = rng() * Math.PI * 2;
    const jitterMag = rng() * spreadDeg * spreadScale;
    const effYaw = aimYaw + Math.cos(jitterAngle) * jitterMag;
    const effPitch = aimPitch + Math.sin(jitterAngle) * jitterMag;

    const rayRad = (effYaw * Math.PI) / 180;
    const wallHit = raycastWalls(session.player, Math.cos(rayRad), Math.sin(rayRad), distPx + 200, session.walls);

    const trueYawDeg = (Math.atan2(dy, dx) * 180) / Math.PI;
    const yawErr = normalizeAngleDeg(effYaw - trueYawDeg);

    // 0 deg pitch = standing head level (+pitch looks down, matching spray.js)
    const crouchDropM = session.bot.crouched ? 0.52 : 0;
    const headPitchDeg = (Math.atan2(crouchDropM, distM) * 180) / Math.PI;
    const chestPitchDeg = (Math.atan2(0.34 + crouchDropM * 0.7, distM) * 180) / Math.PI;
    const stomachPitchDeg = (Math.atan2(0.62 + crouchDropM * 0.5, distM) * 180) / Math.PI;

    const headRadDeg = clamp((Math.atan2(0.15, distM) * 180) / Math.PI, 0.35, 3.2);
    const torsoHalfW = clamp((Math.atan2(0.28, distM) * 180) / Math.PI, 0.65, 5.5);

    // Check wall occlusion before bot
    if (wallHit.hit && wallHit.dist < distPx - PLAYER_RADIUS * 0.5) {
      session.accuracyPct = (session.shotsHit / session.shotsFired) * 100;
      return {
        fired: true,
        hit: false,
        blockedByWall: true,
        region: "blocked",
        spreadDeg,
        accurate,
        speedPct,
      };
    }

    // Also require LOS if aiming near target
    const hasLos = hasLineOfSight(session.player, session.bot, session.walls);
    if (!hasLos) {
      session.accuracyPct = (session.shotsHit / session.shotsFired) * 100;
      return {
        fired: true,
        hit: false,
        blockedByWall: true,
        region: "blocked",
        spreadDeg,
        accurate,
        speedPct,
      };
    }

    let region = "miss";
    const errHead = Math.hypot(yawErr, effPitch - headPitchDeg);
    const errChest = Math.hypot(yawErr / 1.25, (effPitch - chestPitchDeg) / 1.45);
    const errStomach = Math.hypot(yawErr / 1.25, (effPitch - stomachPitchDeg) / 1.35);

    if (errHead <= headRadDeg) region = "head";
    else if (errChest <= torsoHalfW) region = "chest";
    else if (errStomach <= torsoHalfW) region = "stomach";

    let dmgRes = null;
    if (region !== "miss") {
      session.shotsHit++;
      if (region === "head") session.headshots++;
      dmgRes = applyWeaponDamage(session.bot, session.weaponKey, region);
      if (session.bot.hp <= 0) {
        session.outcome = "win";
        session.playerTtkMs = session.firstSightMs !== null
          ? Math.max(1, Math.round(session.elapsedMs - session.firstSightMs))
          : Math.max(1, Math.round(session.elapsedMs));
      }
    }

    session.accuracyPct = (session.shotsHit / session.shotsFired) * 100;
    const res = {
      fired: true,
      hit: region !== "miss",
      blockedByWall: false,
      region,
      dmgRes,
      spreadDeg,
      accurate,
      speedPct,
      yawErr,
    };
    session.events.push({ tMs: session.elapsedMs, shooter: "player", ...res });
    return res;
  }

  // ==================== SVG ENTRY SCENARIO MODE ====================

  function createEntrySession(opts) {
    const o = opts || {};
    const scenario = ENTRY_SCENARIOS[o.scenarioId] || ENTRY_SCENARIOS.mirage_a_ramp;
    const weaponKey = WEAPON_SPECS[o.weaponKey] ? o.weaponKey : "ak47";
    const tier = getRankTier(o.rankTierId);
    const rng = typeof o.rng === "function" ? o.rng : Math.random;
    const spots = scenario.enemySpots;
    const spotIndex = Number.isInteger(o.spotIndex) && o.spotIndex >= 0 && o.spotIndex < spots.length
      ? o.spotIndex
      : Math.floor(rng() * spots.length) % spots.length;
    const spot = spots[spotIndex];

    const player = {
      x: scenario.spawn.x,
      y: scenario.spawn.y,
      vx: 0,
      vy: 0,
      speed: 0,
      accurate: true,
      crouched: false,
      hp: 100,
      armor: 100,
      helmet: true,
    };

    const enemy = {
      x: spot.x,
      y: spot.y,
      vx: 0,
      vy: 0,
      speed: 0,
      accurate: true,
      crouched: false,
      hp: 100,
      armor: 100,
      helmet: true,
      spotId: spot.id,
      spotLabel: spot.label,
    };

    const enemyVisible = hasLineOfSight(player, enemy, scenario.walls);

    return {
      mode: "entry",
      scenarioId: scenario.id,
      scenario,
      weaponKey,
      rankTierId: tier.id,
      tier,
      spotIndex,
      spot,
      bounds: scenario.bounds,
      walls: scenario.walls,
      player,
      enemy,
      enemyVisible,
      elapsedMs: 0,
      firstSightMs: enemyVisible ? 0 : null,
      botVisibleMs: 0,
      botBurstCount: 0,
      botLastShotMs: -1e9,
      playerLastShotMs: -1e9,
      shotsFired: 0,
      shotsHit: 0,
      headshots: 0,
      playerReactionMs: null,
      playerTtkMs: null,
      botTtkMs: null,
      counterStrafeOnFirstShot: null,
      firstShotSpeedPct: null,
      accuracyPct: 0,
      outcome: null,
      rng,
      lastShotTrace: null,
    };
  }

  function stepEntryTick(session, playerInput, dt) {
    if (!session || session.outcome !== null) return session;
    const stepDt = Math.max(0, Math.min(0.05, dt === undefined ? FIXED_DT : Number(dt) || 0));
    const dtMs = stepDt * 1000;
    const spec = getWeaponSpec(session.weaponKey);

    stepSource2Movement2D(session.player, playerInput || {}, spec.maxSpeed, stepDt, {
      walls: session.walls,
      bounds: session.bounds,
    });

    session.elapsedMs += dtMs;
    const hasLos = hasLineOfSight(session.player, session.enemy, session.walls);
    session.enemyVisible = hasLos;
    if (hasLos && session.firstSightMs === null) {
      session.firstSightMs = session.elapsedMs;
    }

    stepBotCombatTick(session, dtMs, hasLos, session.player, session.enemy);
    return session;
  }

  function fireEntryShot(session, aimPoint, opts) {
    if (!session || session.outcome !== null) {
      return { fired: false, hit: false, blockedByWall: false, region: "ended" };
    }
    const spec = getWeaponSpec(session.weaponKey);
    const o = opts || {};
    const shotIntervalMs = 60000 / spec.rpm;
    if (!o.ignoreCooldown && session.elapsedMs - session.playerLastShotMs < shotIntervalMs - 1e-6) {
      return { fired: false, hit: false, blockedByWall: false, region: "cooldown" };
    }
    session.playerLastShotMs = session.elapsedMs;

    const pt = aimPoint || { x: session.enemy.x, y: session.enemy.y };
    const shotIdx = session.shotsFired;
    session.shotsFired++;

    const speedPct = spec.maxSpeed > 0 ? (session.player.speed / spec.maxSpeed) * 100 : 0;
    const accurate = session.player.speed <= spec.maxSpeed * STRAFE_ACC_THRESHOLD + 1e-9;
    if (shotIdx === 0) {
      session.counterStrafeOnFirstShot = accurate;
      session.firstShotSpeedPct = speedPct;
      if (session.firstSightMs !== null) {
        session.playerReactionMs = Math.max(1, Math.round(session.elapsedMs - session.firstSightMs));
      }
    }

    const dxAim = pt.x - session.player.x;
    const dyAim = pt.y - session.player.y;
    const aimAngle = Math.atan2(dyAim, dxAim);

    const spreadDeg = computeShotSpreadDeg(session.player.speed, spec.maxSpeed, session.weaponKey, shotIdx);
    const spreadScale = o.spreadScale !== undefined ? Number(o.spreadScale) : 1.0;
    const rng = o.rng || session.rng || Math.random;
    const spreadRad = (((rng() * 2 - 1) * spreadDeg * spreadScale) * Math.PI) / 180;
    const shotAngle = aimAngle + spreadRad;
    const dirX = Math.cos(shotAngle);
    const dirY = Math.sin(shotAngle);

    const wallHit = raycastWalls(session.player, dirX, dirY, 1100, session.walls);

    const toEnemyX = session.enemy.x - session.player.x;
    const toEnemyY = session.enemy.y - session.player.y;
    const enemyDist = Math.hypot(toEnemyX, toEnemyY);
    const projAlong = toEnemyX * dirX + toEnemyY * dirY;

    // Wall blocks shot before reaching enemy
    if (projAlong <= 0 || wallHit.dist < enemyDist - PLAYER_RADIUS * 0.4) {
      session.accuracyPct = (session.shotsHit / session.shotsFired) * 100;
      session.lastShotTrace = {
        x1: session.player.x,
        y1: session.player.y,
        x2: wallHit.x,
        y2: wallHit.y,
        hit: false,
        blockedByWall: true,
        region: "blocked",
      };
      return {
        fired: true,
        hit: false,
        blockedByWall: true,
        region: "blocked",
        spreadDeg,
        accurate,
        speedPct,
        trace: session.lastShotTrace,
      };
    }

    // Distance from ray to enemy center (and angular error)
    const closestX = session.player.x + dirX * projAlong;
    const closestY = session.player.y + dirY * projAlong;
    const perpPx = Math.hypot(session.enemy.x - closestX, session.enemy.y - closestY);
    const angErrDeg = Math.abs(normalizeAngleDeg(((shotAngle - Math.atan2(toEnemyY, toEnemyX)) * 180) / Math.PI));

    // Also measure click point accuracy relative to enemy silhouette in top-down SVG
    const aimDistToEnemy = Math.hypot(pt.x - session.enemy.x, pt.y - session.enemy.y);

    let region = "miss";
    if (perpPx <= 6.5 && (aimDistToEnemy <= 7.5 || spreadScale === 0)) {
      region = "head";
    } else if (perpPx <= 12.5 && aimDistToEnemy <= 16) {
      region = "chest";
    } else if (perpPx <= 17.5 && aimDistToEnemy <= 22) {
      region = "stomach";
    } else if (angErrDeg <= 1.25 && perpPx <= 10) {
      region = "head";
    } else if (angErrDeg <= 2.6 && perpPx <= 16) {
      region = "chest";
    }

    let dmgRes = null;
    if (region !== "miss") {
      session.shotsHit++;
      if (region === "head") session.headshots++;
      dmgRes = applyWeaponDamage(session.enemy, session.weaponKey, region);
      if (session.enemy.hp <= 0) {
        session.outcome = "win";
        session.playerTtkMs = session.firstSightMs !== null
          ? Math.max(1, Math.round(session.elapsedMs - session.firstSightMs))
          : Math.max(1, Math.round(session.elapsedMs));
      }
    }

    session.accuracyPct = (session.shotsHit / session.shotsFired) * 100;
    const endDist = region !== "miss" ? enemyDist : wallHit.dist;
    session.lastShotTrace = {
      x1: session.player.x,
      y1: session.player.y,
      x2: session.player.x + dirX * endDist,
      y2: session.player.y + dirY * endDist,
      hit: region !== "miss",
      blockedByWall: false,
      region,
    };

    return {
      fired: true,
      hit: region !== "miss",
      blockedByWall: false,
      region,
      dmgRes,
      spreadDeg,
      accurate,
      speedPct,
      trace: session.lastShotTrace,
    };
  }

  // ==================== PREMIER / FACEIT RANK EVALUATION ====================

  function evaluateRankBenchmarks(input) {
    const inp = input || {};
    const won = Boolean(inp.won);
    const ttkMs = inp.ttkMs != null && Number.isFinite(Number(inp.ttkMs)) ? Number(inp.ttkMs) : null;
    const reactionMs = inp.reactionMs != null && Number.isFinite(Number(inp.reactionMs)) ? Number(inp.reactionMs) : null;
    const counterStrafeAccurate = Boolean(inp.counterStrafeAccurate);
    const playerHp = inp.playerHp != null && Number.isFinite(Number(inp.playerHp)) ? Number(inp.playerHp) : null;
    const moveSpeedPct = inp.moveSpeedPct != null && Number.isFinite(Number(inp.moveSpeedPct)) ? Number(inp.moveSpeedPct) : null;

    if (!won || ttkMs === null) {
      let failureWhen = "Failed to eliminate target inside tier window";
      if (playerHp !== null && playerHp <= 0) {
        failureWhen = moveSpeedPct !== null && moveSpeedPct > 34
          ? `Lost duel (0 HP left, moving shot at ${Math.round(moveSpeedPct)}% speed)`
          : "Lost duel (0 HP left)";
      } else if (moveSpeedPct !== null && moveSpeedPct > 34) {
        failureWhen = `Moving shot (${Math.round(moveSpeedPct)}% speed) missed fatal timing`;
      }

      return {
        highestBeaten: null,
        beats: [],
        losesTo: RANK_TIERS.map((t) => t.id),
        tiers: RANK_TIERS.map((t) => ({
          id: t.id,
          premierLabel: t.premierLabel,
          faceitLabel: t.faceitLabel,
          beaten: false,
          playerTtkMs: ttkMs !== null ? Math.round(ttkMs) : null,
          tierTtkMs: t.expectedTtkMs,
          deltaMs: null,
          playerReactionMs: reactionMs !== null ? Math.round(reactionMs) : null,
          tierReactionMs: t.reactionMs,
          when: failureWhen,
        })),
      };
    }

    const beats = [];
    const losesTo = [];
    let highest = null;
    const shotLabel = counterStrafeAccurate
      ? "stopped shot"
      : `moving shot (${Math.round(moveSpeedPct ?? 0)}% speed)`;
    const rxPrefix = reactionMs !== null ? `${Math.round(reactionMs)}ms reaction + ` : "";

    const tiers = RANK_TIERS.map((t) => {
      const beaten = ttkMs <= t.expectedTtkMs;
      const deltaMs = Math.round(ttkMs - t.expectedTtkMs);
      if (beaten) {
        beats.push(t.id);
        highest = t;
      } else {
        losesTo.push(t.id);
      }
      const when = beaten
        ? `Beat via ${rxPrefix}${shotLabel} (${Math.abs(deltaMs)}ms faster)`
        : `Out-timed by ${t.premierLabel} (${deltaMs}ms slower TTK)`;

      return {
        id: t.id,
        premierLabel: t.premierLabel,
        faceitLabel: t.faceitLabel,
        beaten,
        playerTtkMs: Math.round(ttkMs),
        tierTtkMs: t.expectedTtkMs,
        deltaMs,
        playerReactionMs: reactionMs !== null ? Math.round(reactionMs) : null,
        tierReactionMs: t.reactionMs,
        when,
      };
    });

    return {
      highestBeaten: highest
        ? { id: highest.id, premierLabel: highest.premierLabel, faceitLabel: highest.faceitLabel }
        : null,
      beats,
      losesTo,
      tiers,
    };
  }

  const CoachSim = {
    SV_FRICTION,
    SV_STOPSPEED,
    SV_ACCELERATE,
    STRAFE_ACC_THRESHOLD,
    PLAYER_RADIUS,
    FIXED_DT,
    WEAPON_SPECS,
    REGION_MULTIPLIERS,
    RANK_TIERS,
    ENTRY_SCENARIOS,
    getWeaponSpec,
    getRankTier,
    stepSource2Movement2D,
    resolveWallCollisions,
    computeShotSpreadDeg,
    applyWeaponDamage,
    raycastWalls,
    hasLineOfSight,
    createDuelSession,
    stepDuelTick,
    fireDuelPlayerShot,
    createEntrySession,
    stepEntryTick,
    fireEntryShot,
    evaluateRankBenchmarks,
  };

  global.CoachSim = CoachSim;
  if (typeof module !== "undefined" && module.exports) {
    module.exports = CoachSim;
  }
})(typeof window !== "undefined" ? window : globalThis);
