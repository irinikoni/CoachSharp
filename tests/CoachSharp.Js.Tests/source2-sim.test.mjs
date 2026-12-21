import test from "node:test";
import assert from "node:assert/strict";
import { createRequire } from "node:module";
import fs from "node:fs";
import path from "node:path";
import vm from "node:vm";

const require = createRequire(import.meta.url);
const simPath = path.resolve(
  "C:/dev/CSharpSuite/CoachSharp Prototype/src/CoachSharp.App/wwwroot/js/source2-sim.js"
);
const modesPath = path.resolve(
  "C:/dev/CSharpSuite/CoachSharp Prototype/src/CoachSharp.App/wwwroot/js/practice-modes.js"
);
const sprayPath = path.resolve(
  "C:/dev/CSharpSuite/CoachSharp Prototype/src/CoachSharp.App/wwwroot/js/spray.js"
);

const CoachSim = require(simPath);

test("IIFE isolation: source2-sim.js and practice-modes.js load cleanly alongside spray.js without identifier collision", () => {
  const ctx = vm.createContext({
    window: undefined,
    globalThis: undefined,
    document: { hidden: false, addEventListener() {}, removeEventListener() {} },
    localStorage: { getItem: () => null, setItem() {} },
    performance: { now: () => 0 },
    requestAnimationFrame: () => 1,
    cancelAnimationFrame() {},
    Math,
    Number,
    String,
    Boolean,
    Array,
    Object,
    Map,
    Set,
    console,
  });
  ctx.window = ctx;
  ctx.globalThis = ctx;

  vm.runInContext(fs.readFileSync(simPath, "utf8"), ctx);
  vm.runInContext(fs.readFileSync(modesPath, "utf8"), ctx);
  vm.runInContext(fs.readFileSync(sprayPath, "utf8"), ctx);

  assert.equal(typeof ctx.CoachSim, "object");
  assert.equal(typeof ctx.renderPeekDuelMode, "function");
  assert.equal(typeof ctx.renderEntryScenarioMode, "function");
});

test("Source2 W/A/S/D physics: diagonal normalization, Shift/Ctrl speed caps, friction & counter-strafe stopping", () => {
  const akMax = CoachSim.WEAPON_SPECS.ak47.maxSpeed;
  assert.equal(akMax, 215);

  // Diagonal W+D accelerates to ~akMax, not sqrt(2)*akMax
  const diag = { x: 400, y: 260, vx: 0, vy: 0 };
  for (let i = 0; i < 160; i++) {
    CoachSim.stepSource2Movement2D(diag, { w: true, d: true }, akMax, CoachSim.FIXED_DT);
  }
  assert.ok(Math.abs(diag.speed - akMax) < 0.5, `Expected ~${akMax}, got ${diag.speed}`);
  assert.ok(diag.vx > 0 && diag.vy < 0, "W+D moves right (+x) and up (-y)");

  // Shift walk cap = 0.52 * maxSpeed
  const walk = { x: 400, y: 260, vx: 0, vy: 0 };
  for (let i = 0; i < 160; i++) {
    CoachSim.stepSource2Movement2D(walk, { w: true, shift: true }, akMax, CoachSim.FIXED_DT);
  }
  assert.ok(Math.abs(walk.speed - akMax * 0.52) < 0.5, `Expected walk ~${akMax * 0.52}, got ${walk.speed}`);

  // Ctrl crouch cap = 0.34 * maxSpeed (remains accurate)
  const crouch = { x: 400, y: 260, vx: 0, vy: 0 };
  for (let i = 0; i < 160; i++) {
    CoachSim.stepSource2Movement2D(crouch, { a: true, ctrl: true }, akMax, CoachSim.FIXED_DT);
  }
  assert.ok(Math.abs(crouch.speed - akMax * 0.34) < 0.5, `Expected crouch ~${akMax * 0.34}, got ${crouch.speed}`);
  assert.equal(crouch.accurate, true);

  // Counter-strafe stops significantly faster than coasting
  const coast = { x: 400, y: 260, vx: akMax, vy: 0 };
  const counter = { x: 400, y: 260, vx: akMax, vy: 0 };
  let coastTicks = 0;
  let counterTicks = 0;
  while (Math.abs(coast.vx) > akMax * 0.34 && coastTicks < 100) {
    CoachSim.stepSource2Movement2D(coast, {}, akMax, CoachSim.FIXED_DT);
    coastTicks++;
  }
  while (counter.vx > akMax * 0.34 && counterTicks < 100) {
    CoachSim.stepSource2Movement2D(counter, { a: true }, akMax, CoachSim.FIXED_DT);
    counterTicks++;
  }
  assert.ok(counterTicks < coastTicks, `Counter-strafe (${counterTicks}) should beat coast (${coastTicks})`);
  assert.ok(counterTicks <= 10, `Counter-strafe should settle within ~10 ticks, got ${counterTicks}`);
});

test("Source2 movement wall collision slides along walls cleanly", () => {
  const walls = [{ x: 300, y: 100, w: 60, h: 200 }];
  const ent = { x: 284, y: 200, vx: 215, vy: 0 };
  for (let i = 0; i < 30; i++) {
    CoachSim.stepSource2Movement2D(ent, { d: true, w: true }, 215, CoachSim.FIXED_DT, {
      walls,
      bounds: { minX: 16, minY: 16, maxX: 784, maxY: 504 },
    });
  }
  assert.ok(ent.x <= 300 - CoachSim.PLAYER_RADIUS + 1e-6, "Player must not penetrate wall left face");
  assert.ok(ent.y < 185, "Player must slide upward along wall while holding W+D");
});

test("computeShotSpreadDeg stays at base inaccuracy <= 34% speed and ramps quadratically above", () => {
  const ak = CoachSim.WEAPON_SPECS.ak47;
  const s0 = CoachSim.computeShotSpreadDeg(0, ak.maxSpeed, "ak47", 0);
  const s34 = CoachSim.computeShotSpreadDeg(ak.maxSpeed * 0.34, ak.maxSpeed, "ak47", 0);
  const s70 = CoachSim.computeShotSpreadDeg(ak.maxSpeed * 0.70, ak.maxSpeed, "ak47", 0);
  const s100 = CoachSim.computeShotSpreadDeg(ak.maxSpeed, ak.maxSpeed, "ak47", 0);

  assert.equal(s0, ak.baseInaccDeg);
  assert.ok(Math.abs(s34 - ak.baseInaccDeg) < 1e-9);
  assert.ok(s70 > s34 && s70 < s100);
  assert.ok(Math.abs(s100 - (ak.baseInaccDeg + ak.moveInaccDeg)) < 1e-9);
});

test("Health, armor & helmet damage model across head, chest, stomach, limb", () => {
  // AK-47 vs armored + helmeted head -> 1-tap kill (36 * 4 * 0.775 = 111.6)
  const eHead = { hp: 100, armor: 100, helmet: true };
  const rHead = CoachSim.applyWeaponDamage(eHead, "ak47", "head");
  assert.equal(rHead.killed, true);
  assert.equal(eHead.hp, 0);
  assert.ok(Math.abs(rHead.hpLoss - 111.6) < 1e-6);

  // M4A4 chest vs armor (33 * 1.0 * 0.70 = 23.1 hp, 33 * 0.30 * 0.5 = 4.95 armor)
  const eChest = { hp: 100, armor: 100, helmet: true };
  const rChest = CoachSim.applyWeaponDamage(eChest, "m4a1", "chest");
  assert.equal(rChest.killed, false);
  assert.ok(Math.abs(rChest.hpLoss - 23.1) < 1e-6);
  assert.ok(Math.abs(rChest.armorLoss - 4.95) < 1e-6);

  // Stomach multiplier 1.25x
  const eStomach = { hp: 100, armor: 100, helmet: true };
  const rStomach = CoachSim.applyWeaponDamage(eStomach, "ak47", "stomach");
  assert.ok(Math.abs(rStomach.hpLoss - 36 * 1.25 * 0.775) < 1e-6);

  // Limb skips armor absorption (0.75x full unarmored)
  const eLimb = { hp: 100, armor: 100, helmet: true };
  const rLimb = CoachSim.applyWeaponDamage(eLimb, "ak47", "limb");
  assert.equal(rLimb.armored, false);
  assert.equal(rLimb.armorLoss, 0);
  assert.equal(eLimb.armor, 100);
  assert.ok(Math.abs(rLimb.hpLoss - 36 * 0.75) < 1e-6);

  // Head without helmet takes full 4.0x unarmored damage
  const eNoHelm = { hp: 100, armor: 100, helmet: false };
  const rNoHelm = CoachSim.applyWeaponDamage(eNoHelm, "m4a1", "head");
  assert.equal(rNoHelm.armored, false);
  assert.equal(rNoHelm.hpLoss, 132);
  assert.equal(eNoHelm.hp, 0);
});

test("Moving-target peeking duel: initial occlusion, bot peek reveal, no wallbangs, player & bot outcomes", () => {
  for (const pattern of ["wide", "jiggle", "crouch", "ferrari"]) {
    const duel = CoachSim.createDuelSession({
      weaponKey: "ak47",
      rankTierId: "p18k_f8",
      pattern,
      peekSide: -1,
      rng: () => 0.4,
    });
    assert.equal(duel.enemyVisible, false, `${pattern} duel must start occluded`);
    assert.equal(duel.firstSightMs, null);

    // Step until bot peeks out and clears LOS
    let ticks = 0;
    while (!duel.enemyVisible && ticks < 180) {
      CoachSim.stepDuelTick(duel, {}, CoachSim.FIXED_DT);
      ticks++;
    }
    assert.equal(duel.enemyVisible, true, `${pattern} bot should clear LOS`);
    assert.ok(duel.firstSightMs !== null && duel.firstSightMs > 0);
  }

  // Bot must NEVER deal damage while occluded (step 12 ticks before reveal)
  const preDuel = CoachSim.createDuelSession({
    weaponKey: "ak47",
    rankTierId: "p28k_f10p",
    pattern: "wide",
    peekSide: -1,
    rng: () => 0.1,
  });
  for (let i = 0; i < 12; i++) {
    CoachSim.stepDuelTick(preDuel, {}, CoachSim.FIXED_DT);
  }
  assert.equal(preDuel.enemyVisible, false);
  assert.equal(preDuel.player.hp, 100);

  // Player wins when aiming accurately at revealed bot head
  const winDuel = CoachSim.createDuelSession({
    weaponKey: "ak47",
    rankTierId: "p15k_f6",
    pattern: "wide",
    peekSide: -1,
    rng: () => 0.2,
  });
  while (!winDuel.enemyVisible) {
    CoachSim.stepDuelTick(winDuel, {}, CoachSim.FIXED_DT);
  }
  // Blocked shot test if aiming into center pillar (yaw 0)
  const wallShot = CoachSim.fireDuelPlayerShot(winDuel, {
    aimYawDeg: 0,
    aimPitchDeg: 0,
    spreadScale: 0,
    ignoreCooldown: true,
  });
  assert.equal(wallShot.hit, false);

  // Aim directly at bot center/head
  const exactYaw = (Math.atan2(winDuel.bot.y - winDuel.player.y, winDuel.bot.x - winDuel.player.x) * 180) / Math.PI;
  const headShot = CoachSim.fireDuelPlayerShot(winDuel, {
    aimYawDeg: exactYaw,
    aimPitchDeg: 0,
    spreadScale: 0,
    ignoreCooldown: true,
  });
  assert.equal(headShot.fired, true);
  assert.equal(headShot.hit, true);
  assert.equal(headShot.region, "head");
  assert.equal(winDuel.outcome, "win");
  assert.ok(winDuel.playerTtkMs >= 1);

  // Bot wins when player never shoots
  const loseDuel = CoachSim.createDuelSession({
    weaponKey: "ak47",
    rankTierId: "p28k_f10p",
    pattern: "wide",
    peekSide: -1,
    rng: () => 0.05,
  });
  for (let i = 0; i < 400 && loseDuel.outcome === null; i++) {
    CoachSim.stepDuelTick(loseDuel, {}, CoachSim.FIXED_DT);
  }
  assert.equal(loseDuel.outcome, "loss");
  assert.equal(loseDuel.player.hp, 0);
});

test("All 5 SVG entry scenarios x 3 spots: strict spawn occlusion, LOS reveal, retreat re-occlusion, and shot resolution", () => {
  const scenarioKeys = [
    "mirage_a_ramp",
    "dust2_long_doors",
    "inferno_banana_b",
    "anubis_a_main",
    "nuke_ramp_entry",
  ];

  // Waypoints past each scenario's choke and around site cover where every spot becomes visible
  const revealWaypoints = {
    mirage_a_ramp: [
      { x: 460, y: 140 }, // Stairs
      { x: 470, y: 380 }, // Sandwich
      { x: 470, y: 205 }, // Firebox
    ],
    dust2_long_doors: [
      { x: 430, y: 210 }, // Blue / Car
      { x: 350, y: 290 }, // Long Corner
      { x: 520, y: 445 }, // Pit Ramp
    ],
    inferno_banana_b: [
      { x: 330, y: 250 }, // Sandbags
      { x: 500, y: 370 }, // CT Cross
      { x: 500, y: 205 }, // First Oranges
    ],
    anubis_a_main: [
      { x: 440, y: 195 }, // Behind Pillar
      { x: 480, y: 370 }, // A Plat
      { x: 350, y: 270 }, // Heaven Edge
    ],
    nuke_ramp_entry: [
      { x: 440, y: 165 }, // Headshot Box
      { x: 545, y: 345 }, // Big Box
      { x: 480, y: 365 }, // Hell Corner
    ],
  };

  for (const id of scenarioKeys) {
    const sc = CoachSim.ENTRY_SCENARIOS[id];
    assert.ok(sc, `Missing scenario ${id}`);
    assert.equal(sc.enemySpots.length, 3, `${id} must have 3 optimal spots`);

    for (let spotIdx = 0; spotIdx < 3; spotIdx++) {
      const session = CoachSim.createEntrySession({
        scenarioId: id,
        weaponKey: "ak47",
        rankTierId: "p15k_f6",
        spotIndex: spotIdx,
      });

      // 1. Spawn occlusion must be false for every spot
      assert.equal(session.enemyVisible, false, `${id} spot ${spotIdx} (${session.enemy.spotLabel}) must be occluded at spawn`);
      assert.equal(CoachSim.hasLineOfSight(sc.spawn, sc.enemySpots[spotIdx], sc.walls), false);

      // 2. Stepping while still behind choke stays occluded
      CoachSim.stepEntryTick(session, { d: true }, CoachSim.FIXED_DT);
      assert.equal(session.enemyVisible, false, `${id} spot ${spotIdx} should remain hidden on first tick behind cover`);

      // 3. Shot while occluded is blocked by cover wall
      const blockedRes = CoachSim.fireEntryShot(session, { x: session.enemy.x, y: session.enemy.y }, { spreadScale: 0 });
      assert.equal(blockedRes.blockedByWall, true, `${id} spot ${spotIdx} shot through cover must be blocked`);
      assert.equal(blockedRes.hit, false);
      assert.equal(session.enemy.hp, 100);

      // 4. Move to reveal waypoint and verify LOS flips to true
      const wp = revealWaypoints[id][spotIdx];
      session.player.x = wp.x;
      session.player.y = wp.y;
      session.player.vx = 0;
      session.player.vy = 0;
      CoachSim.stepEntryTick(session, {}, CoachSim.FIXED_DT);
      assert.equal(session.enemyVisible, true, `${id} spot ${spotIdx} (${session.enemy.spotLabel}) must reveal at (${wp.x}, ${wp.y})`);
      assert.ok(session.firstSightMs !== null);

      // 5. Retreat back behind spawn cover -> enemyVisible flips back to false
      session.player.x = sc.spawn.x;
      session.player.y = sc.spawn.y;
      CoachSim.stepEntryTick(session, {}, CoachSim.FIXED_DT);
      assert.equal(session.enemyVisible, false, `${id} spot ${spotIdx} must re-occlude on retreat`);

      // 6. Re-enter LOS and land fatal headshot
      session.player.x = wp.x;
      session.player.y = wp.y;
      CoachSim.stepEntryTick(session, {}, CoachSim.FIXED_DT);
      assert.equal(session.enemyVisible, true);
      const hitRes = CoachSim.fireEntryShot(session, { x: session.enemy.x, y: session.enemy.y }, {
        spreadScale: 0,
        ignoreCooldown: true,
      });
      assert.equal(hitRes.hit, true, `${id} spot ${spotIdx} direct shot must hit`);
      assert.equal(hitRes.region, "head");
      assert.equal(session.outcome, "win");
    }
  }
});

test("Premier Elo & Faceit rank benchmarks: fast win, slow win, moving shot, and loss calibration", () => {
  assert.equal(CoachSim.RANK_TIERS.length, 8);

  // Fast stopped win beats all 8 tiers including Premier 28,000+ / Faceit Lvl 10 (2600+)
  const fastWin = CoachSim.evaluateRankBenchmarks({
    won: true,
    reactionMs: 180,
    ttkMs: 220,
    counterStrafeAccurate: true,
    playerHp: 100,
    moveSpeedPct: 12,
  });
  assert.equal(fastWin.highestBeaten.id, "p28k_f10p");
  assert.equal(fastWin.beats.length, 8);
  assert.equal(fastWin.losesTo.length, 0);
  assert.ok(fastWin.tiers[0].when.includes("stopped shot"));
  assert.ok(fastWin.tiers[0].when.includes("180ms reaction"));

  // Mid-speed win (460ms TTK) beats p5k_f1..p12k_f5 (<= 505ms) and loses to p15k_f6+ (<= 435ms)
  const midWin = CoachSim.evaluateRankBenchmarks({
    won: true,
    reactionMs: 290,
    ttkMs: 460,
    counterStrafeAccurate: true,
    playerHp: 64,
    moveSpeedPct: 22,
  });
  assert.equal(midWin.highestBeaten.id, "p12k_f5");
  assert.deepEqual(midWin.beats, ["p5k_f1", "p8k_f3", "p12k_f5"]);
  assert.equal(midWin.losesTo[0], "p15k_f6");
  assert.ok(midWin.tiers[3].when.includes("Out-timed by Premier 15,000"));

  // Moving shot loss reports movement speed penalty cleanly
  const movingLoss = CoachSim.evaluateRankBenchmarks({
    won: false,
    reactionMs: 310,
    ttkMs: null,
    counterStrafeAccurate: false,
    playerHp: 0,
    moveSpeedPct: 84,
  });
  assert.equal(movingLoss.highestBeaten, null);
  assert.equal(movingLoss.beats.length, 0);
  assert.equal(movingLoss.losesTo.length, 8);
  assert.ok(movingLoss.tiers[0].when.includes("0 HP left"));
  assert.ok(movingLoss.tiers[0].when.includes("84% speed"));

  // Non-fatal moving timeout reports moving shot missed fatal timing
  const movingNoKill = CoachSim.evaluateRankBenchmarks({
    won: false,
    reactionMs: null,
    ttkMs: null,
    counterStrafeAccurate: false,
    playerHp: 100,
    moveSpeedPct: 92,
  });
  assert.ok(movingNoKill.tiers[0].when.includes("92% speed"));
});

test("practice-modes.js UI contract: renders Peek Duel and Entry Scenarios, omits hidden enemy DOM, and cleans up via _cleanupSprayTrainer", () => {
  const makeEl = (id) => {
    const el = {
      id,
      _html: "",
      style: {},
      classList: { toggle() {}, add() {}, remove() {} },
      listeners: {},
      addEventListener(evt, fn) { this.listeners[evt] = fn; },
      removeEventListener(evt) { delete this.listeners[evt]; },
      setAttribute() {},
      getBoundingClientRect: () => ({ left: 0, top: 0, width: 800, height: 520 }),
      getContext: () => ({
        setTransform() {},
        fillRect() {},
        strokeRect() {},
        clearRect() {},
        beginPath() {},
        moveTo() {},
        lineTo() {},
        arc() {},
        fill() {},
        stroke() {},
        save() {},
        restore() {},
      }),
      querySelector(sel) { return el._children.get(sel) || null; },
      querySelectorAll() { return []; },
      _children: new Map(),
      get innerHTML() { return this._html; },
      set innerHTML(v) {
        this._html = String(v);
        if (id === "wrap") {
          for (const cid of [
            "#duel-stage", "#duel-canvas", "#duel-lock-overlay", "#duel-mini-radar",
            "#duel-hp-pill", "#duel-enemy-pill", "#duel-vel-pill", "#duel-sight-pill",
            "#duel-pat-badge", "#duel-stat-outcome", "#duel-stat-rx", "#duel-stat-ttk",
            "#duel-stat-strafe", "#duel-rank-eval", "#inp-duel-sens",
            "#entry-svg", "#entry-hp-pill", "#entry-vel-pill", "#entry-state-pill",
            "#entry-callout-pill", "#entry-title", "#entry-spot-badge", "#entry-brief",
            "#entry-stat-outcome", "#entry-stat-rx", "#entry-stat-ttk",
            "#entry-stat-strafe", "#entry-rank-eval",
          ]) {
            el._children.set(cid, makeEl(cid.slice(1)));
          }
        } else if (id === "entry-svg") {
          for (const cid of [
            "#entry-enemy-layer", "#entry-replay-layer", "#entry-trace-layer",
            "#entry-player-layer", "#entry-reticle-layer",
          ]) {
            el._children.set(cid, makeEl(cid.slice(1)));
          }
        }
      },
    };
    return el;
  };

  let rafId = 1;
  let cancelled = 0;
  const ctx = vm.createContext({
    window: undefined,
    globalThis: undefined,
    document: {
      hidden: false,
      pointerLockElement: null,
      addEventListener() {},
      removeEventListener() {},
      exitPointerLock() {},
    },
    localStorage: { getItem: () => null, setItem() {} },
    performance: { now: () => 0 },
    requestAnimationFrame: () => rafId++,
    cancelAnimationFrame: () => { cancelled++; },
    Math, Number, String, Boolean, Array, Object, Map, Set, console,
  });
  ctx.window = ctx;
  ctx.globalThis = ctx;
  ctx.window.addEventListener = () => {};
  ctx.window.removeEventListener = () => {};

  const simSrc = fs.readFileSync(simPath, "utf8");
  const modesSrc = fs.readFileSync(modesPath, "utf8");
  assert.equal(simSrc.includes("\u2014"), false, "source2-sim.js must contain no prose em dashes");
  assert.equal(modesSrc.includes("\u2014"), false, "practice-modes.js must contain no prose em dashes");

  vm.runInContext(simSrc, ctx);
  vm.runInContext(modesSrc, ctx);

  const wrap = makeEl("wrap");
  ctx.renderEntryScenarioMode(wrap, null);
  assert.ok(wrap.innerHTML.includes("practice-arena-grid"));
  assert.ok(wrap.innerHTML.includes("entry-svg"));
  const svgEl = wrap.querySelector("#entry-svg");
  const enemyLayer = svgEl.querySelector("#entry-enemy-layer");
  assert.equal(enemyLayer.innerHTML, "", "Hidden enemy must be omitted from SVG DOM at spawn");
  assert.equal(typeof ctx._cleanupSprayTrainer, "function");

  ctx.renderPeekDuelMode(wrap, null);
  assert.ok(wrap.innerHTML.includes("practice-mini-radar"));
  assert.ok(wrap.innerHTML.includes("rank-eval-card"));
  assert.equal(typeof ctx._cleanupSprayTrainer, "function");
  ctx._cleanupSprayTrainer();
  assert.ok(cancelled >= 2, "Cleanup must cancel animation frames across mode switches");
});
