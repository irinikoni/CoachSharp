function sprayHitClass(pct) {
  return pct >= 35 ? "hit-ok" : pct >= 18 ? "hit-mid" : "hit-err";
}

// Measured CS2 1.41.9.0 patterns (0.06° precision) + community-sourced CS2 patterns (flagged community: true).
// Stored as [wallYawRight, wallPitchUp]; ideal mouse compensation = (pullDown: +wallPitchUp, horiz: -wallYawRight).
const IDEAL_SPRAY_PATTERNS = {
  ak47: {
    label: "AK-47", rpm: 600, community: false,
    meta: "30 bullets · 600 rpm · CS2 1.41.9.0",
    pts: [
      [0.000, 0.000], [-0.048, 1.015], [0.018, 2.636], [0.036, 4.437], [-0.591, 6.065],
      [-1.009, 7.507], [-1.778, 8.706], [-0.895, 9.486], [1.307, 9.288], [2.594, 9.491],
      [1.927, 10.048], [2.737, 10.169], [4.069, 9.874], [4.337, 10.048], [2.350, 10.256],
      [1.152, 10.545], [0.322, 10.919], [-1.044, 10.936], [-2.928, 10.452], [-1.885, 10.464],
      [-2.118, 10.556], [-1.766, 10.879], [-1.313, 11.161], [-2.338, 10.982], [-2.612, 11.046],
      [-1.629, 11.184], [0.209, 11.028], [2.559, 10.135], [3.547, 10.071], [3.547, 10.071],
    ],
  },
  m4a1_silencer: {
    label: "M4A1-S", rpm: 600, community: false,
    meta: "20 bullets · 600 rpm · CS2 1.41.9.0",
    pts: [
      [0.000, 0.000], [-0.006, 0.245], [0.191, 0.901], [-0.072, 1.921], [0.263, 2.928],
      [0.477, 3.939], [-0.281, 4.639], [-0.680, 5.249], [-1.593, 5.297], [-1.229, 5.634],
      [-0.418, 5.941], [0.782, 5.829], [1.796, 5.693], [2.690, 5.498], [2.523, 5.687],
      [2.106, 5.982], [2.588, 5.894], [3.130, 5.717], [3.005, 5.900], [2.981, 5.888],
    ],
  },
  m4a1: {
    label: "M4A4", rpm: 667, community: false,
    meta: "30 bullets · 667 rpm · CS2 1.41.9.0",
    pts: [
      [0.000, 0.000], [0.018, 0.567], [0.215, 1.480], [-0.036, 2.743], [0.310, 3.951],
      [0.656, 5.267], [-0.197, 6.148], [-0.794, 6.931], [-2.016, 7.149], [-1.665, 7.518],
      [-0.800, 7.929], [0.734, 7.888], [2.130, 7.735], [3.434, 7.366], [3.547, 7.618],
      [3.100, 7.958], [3.648, 7.934], [4.372, 7.647], [4.301, 7.929], [2.559, 8.016],
      [1.855, 8.227], [0.507, 8.233], [-0.078, 8.432], [-0.674, 8.624], [-0.203, 8.717],
      [-0.370, 8.811], [-0.573, 8.921], [-0.764, 9.026], [-0.985, 9.108], [-0.991, 9.114],
    ],
  },
  galilar: {
    label: "Galil AR", rpm: 667, community: true,
    meta: "35 bullets · 667 rpm · community-sourced",
    pts: [
      [0.0, 0.0], [0.15, 0.45], [-0.10, 1.15], [0.20, 2.10], [0.55, 3.20],
      [0.95, 4.35], [1.40, 5.30], [1.10, 6.05], [0.35, 6.55], [-0.85, 6.80],
      [-1.95, 7.05], [-2.75, 7.20], [-3.20, 7.45], [-2.95, 7.70], [-2.10, 7.85],
      [-0.90, 7.95], [0.40, 8.05], [1.65, 8.10], [2.70, 8.00], [3.25, 7.95],
      [2.80, 8.15], [1.85, 8.30], [0.85, 8.40], [-0.25, 8.45], [-1.35, 8.50],
      [-2.20, 8.45], [-2.50, 8.55], [-1.90, 8.65], [-0.95, 8.70], [0.10, 8.75],
      [1.10, 8.70], [1.90, 8.60], [2.35, 8.55], [2.10, 8.65], [1.60, 8.70],
    ],
  },
  famas: {
    label: "FAMAS", rpm: 667, community: true,
    meta: "25 bullets · 667 rpm · community-sourced",
    pts: [
      [0.0, 0.0], [-0.15, 0.50], [0.05, 1.25], [-0.25, 2.20], [-0.65, 3.25],
      [-1.05, 4.35], [-0.80, 5.20], [-0.10, 5.85], [0.95, 6.20], [1.85, 6.45],
      [2.35, 6.65], [1.95, 6.85], [1.05, 7.05], [-0.15, 7.15], [-1.35, 7.20],
      [-2.15, 7.15], [-2.40, 7.25], [-1.80, 7.40], [-0.85, 7.50], [0.25, 7.55],
      [1.20, 7.50], [1.85, 7.45], [1.60, 7.55], [0.95, 7.60], [0.40, 7.65],
    ],
  },
  aug: {
    label: "AUG", rpm: 600, community: true,
    meta: "30 bullets · 600 rpm · community-sourced",
    pts: [
      [0.0, 0.0], [0.10, 0.65], [0.20, 1.65], [0.05, 2.85], [-0.30, 4.10],
      [-0.75, 5.25], [-1.30, 6.20], [-0.95, 6.95], [0.15, 7.35], [1.35, 7.55],
      [2.25, 7.75], [2.75, 7.90], [2.30, 8.10], [1.30, 8.25], [0.15, 8.35],
      [-1.10, 8.40], [-2.20, 8.35], [-2.75, 8.30], [-2.35, 8.45], [-1.40, 8.55],
      [-0.35, 8.60], [0.75, 8.65], [1.75, 8.60], [2.40, 8.50], [2.15, 8.60],
      [1.35, 8.70], [0.45, 8.75], [-0.45, 8.80], [-1.05, 8.80], [-1.25, 8.85],
    ],
  },
  sg556: {
    label: "SG 553", rpm: 545, community: true,
    meta: "30 bullets · 545 rpm · community-sourced",
    pts: [
      [0.0, 0.0], [-0.35, 0.75], [-0.85, 1.85], [-1.45, 3.15], [-2.10, 4.50],
      [-2.75, 5.80], [-3.35, 7.05], [-3.85, 8.15], [-4.15, 9.05], [-3.95, 9.75],
      [-3.15, 10.20], [-1.95, 10.45], [-0.55, 10.60], [0.95, 10.65], [2.35, 10.55],
      [3.45, 10.40], [3.90, 10.45], [3.40, 10.60], [2.35, 10.75], [1.10, 10.85],
      [-0.25, 10.90], [-1.50, 10.85], [-2.45, 10.80], [-2.85, 10.85], [-2.35, 10.95],
      [-1.40, 11.00], [-0.30, 11.05], [0.80, 11.00], [1.65, 10.95], [2.05, 10.95],
    ],
  },
  mp9: {
    label: "MP9", rpm: 857, community: true,
    meta: "30 bullets · 857 rpm · community-sourced",
    pts: [
      [0.0, 0.0], [0.05, 0.40], [-0.15, 1.05], [-0.55, 1.90], [-1.05, 2.85],
      [-1.55, 3.85], [-1.90, 4.75], [-1.50, 5.45], [-0.65, 5.95], [0.45, 6.25],
      [1.45, 6.45], [2.15, 6.60], [2.45, 6.75], [2.00, 6.90], [1.15, 7.05],
      [0.10, 7.15], [-0.95, 7.20], [-1.85, 7.15], [-2.25, 7.25], [-1.75, 7.35],
      [-0.90, 7.45], [0.15, 7.50], [1.15, 7.45], [1.90, 7.40], [2.10, 7.45],
      [1.55, 7.55], [0.70, 7.60], [-0.25, 7.65], [-1.05, 7.65], [-1.35, 7.70],
    ],
  },
  mac10: {
    label: "MAC-10", rpm: 800, community: true,
    meta: "30 bullets · 800 rpm · community-sourced",
    pts: [
      [0.0, 0.0], [0.15, 0.50], [0.40, 1.25], [0.75, 2.20], [1.15, 3.25],
      [1.45, 4.30], [1.60, 5.25], [1.15, 6.00], [0.35, 6.50], [-0.65, 6.80],
      [-1.55, 7.00], [-2.20, 7.15], [-2.45, 7.25], [-1.95, 7.40], [-1.05, 7.55],
      [0.05, 7.65], [1.15, 7.65], [2.00, 7.60], [2.40, 7.65], [1.95, 7.75],
      [1.10, 7.85], [0.10, 7.90], [-0.90, 7.90], [-1.70, 7.85], [-2.05, 7.90],
      [-1.55, 7.95], [-0.70, 8.00], [0.25, 8.05], [1.05, 8.00], [1.45, 8.00],
    ],
  },
  mp7: {
    label: "MP7", rpm: 750, community: true,
    meta: "30 bullets · 750 rpm · community-sourced",
    pts: [
      [0.0, 0.0], [0.05, 0.45], [-0.05, 1.15], [-0.20, 2.05], [-0.45, 3.05],
      [-0.75, 4.05], [-0.95, 4.95], [-0.65, 5.65], [0.10, 6.10], [0.95, 6.35],
      [1.65, 6.55], [2.05, 6.70], [1.80, 6.85], [1.05, 7.00], [0.15, 7.10],
      [-0.80, 7.15], [-1.55, 7.15], [-1.90, 7.20], [-1.45, 7.30], [-0.65, 7.40],
      [0.25, 7.45], [1.10, 7.45], [1.65, 7.40], [1.75, 7.45], [1.20, 7.55],
      [0.40, 7.60], [-0.45, 7.65], [-1.15, 7.65], [-1.40, 7.70], [-1.10, 7.75],
    ],
  },
  ump45: {
    label: "UMP-45", rpm: 667, community: true,
    meta: "25 bullets · 667 rpm · community-sourced",
    pts: [
      [0.0, 0.0], [-0.10, 0.55], [-0.25, 1.40], [-0.50, 2.40], [-0.85, 3.45],
      [-1.15, 4.45], [-1.00, 5.25], [-0.35, 5.80], [0.55, 6.15], [1.35, 6.35],
      [1.85, 6.50], [1.65, 6.70], [0.95, 6.85], [0.05, 6.95], [-0.85, 7.00],
      [-1.55, 7.00], [-1.75, 7.10], [-1.25, 7.20], [-0.45, 7.30], [0.40, 7.35],
      [1.15, 7.30], [1.55, 7.25], [1.30, 7.35], [0.65, 7.40], [0.10, 7.45],
    ],
  },
  p90: {
    label: "P90", rpm: 857, community: true,
    meta: "50 bullets · 857 rpm · community-sourced",
    pts: [
      [0.0, 0.0], [0.05, 0.45], [0.10, 1.15], [0.20, 2.00], [0.35, 2.95],
      [0.50, 3.90], [0.60, 4.80], [0.40, 5.55], [-0.15, 6.10], [-0.95, 6.45],
      [-1.75, 6.70], [-2.35, 6.85], [-2.60, 7.00], [-2.25, 7.15], [-1.45, 7.30],
      [-0.45, 7.40], [0.65, 7.45], [1.65, 7.45], [2.40, 7.40], [2.70, 7.45],
      [2.35, 7.55], [1.60, 7.65], [0.65, 7.70], [-0.35, 7.75], [-1.30, 7.75],
      [-2.05, 7.70], [-2.40, 7.75], [-2.00, 7.85], [-1.20, 7.90], [-0.25, 7.95],
      [0.75, 7.95], [1.65, 7.90], [2.25, 7.85], [2.45, 7.90], [2.00, 8.00],
      [1.20, 8.05], [0.25, 8.10], [-0.70, 8.10], [-1.55, 8.05], [-2.10, 8.05],
      [-2.20, 8.10], [-1.70, 8.15], [-0.90, 8.20], [0.05, 8.25], [0.95, 8.25],
      [1.70, 8.20], [2.10, 8.15], [1.85, 8.20], [1.15, 8.25], [0.45, 8.30],
    ],
  },
};

function getIdealCompensation(weapon) {
  const entry = IDEAL_SPRAY_PATTERNS[String(weapon || "").toLowerCase()];
  if (!entry) return null;
  return {
    label: entry.label,
    rpm: entry.rpm || 600,
    community: Boolean(entry.community),
    meta: entry.meta,
    pts: entry.pts.map(([wallYaw, wallPitch], i) => ({
      bullet: i + 1,
      ideal_down: wallPitch,
      ideal_horiz: -wallYaw,
    })),
  };
}

const SPRAY_AUDIO_KEY = "coachsharp.spray.audio";
let _sprayAudioCtx = null;

function isSprayAudioEnabled() {
  if (typeof state !== "undefined" && typeof state.sprayAudioEnabled === "boolean") {
    return state.sprayAudioEnabled;
  }
  let enabled = true;
  try {
    const raw = typeof localStorage !== "undefined" ? localStorage.getItem(SPRAY_AUDIO_KEY) : null;
    if (raw === "0" || raw === "false") enabled = false;
  } catch {}
  if (typeof state !== "undefined") state.sprayAudioEnabled = enabled;
  return enabled;
}

function setSprayAudioEnabled(on) {
  const enabled = Boolean(on);
  if (typeof state !== "undefined") state.sprayAudioEnabled = enabled;
  try {
    if (typeof localStorage !== "undefined") localStorage.setItem(SPRAY_AUDIO_KEY, enabled ? "1" : "0");
  } catch {}
  return enabled;
}

function ensureSprayAudioContext() {
  try {
    const AudioCtor = typeof window !== "undefined" && (window.AudioContext || window.webkitAudioContext);
    if (!AudioCtor) return null;
    if (!_sprayAudioCtx || _sprayAudioCtx.state === "closed") {
      _sprayAudioCtx = new AudioCtor();
    }
    if (_sprayAudioCtx.state === "suspended" && typeof _sprayAudioCtx.resume === "function") {
      const p = _sprayAudioCtx.resume();
      if (p && typeof p.catch === "function") p.catch(() => {});
    }
    return _sprayAudioCtx;
  } catch {
    return null;
  }
}

let _sprayNoiseBuf = null;
let _sprayClipCurve = null;

// Per-weapon procedural CS2-style foley synthesis (compressed, tight tails, zero ripped Valve audio).
const SPRAY_AUDIO_PROFILES = {
  ak47:   { fStart: 180, fEnd: 46,  punchDur: 0.115, punchGain: 0.42, noiseFreq: 780,  noiseQ: 0.70, noiseDur: 0.195, noiseGain: 0.48, crackFreq: 2150, crackGain: 0.28, tailDur: 0.22, drive: 2.8, suppressed: false },
  m4a4:   { fStart: 220, fEnd: 64,  punchDur: 0.095, punchGain: 0.30, noiseFreq: 1220, noiseQ: 0.85, noiseDur: 0.170, noiseGain: 0.44, crackFreq: 2800, crackGain: 0.28, tailDur: 0.18, drive: 2.4, suppressed: false },
  m4a1s:  { fStart: 260, fEnd: 98,  punchDur: 0.068, punchGain: 0.16, noiseFreq: 1180, noiseQ: 1.15, noiseDur: 0.118, noiseGain: 0.32, crackFreq: 2250, crackGain: 0.24, tailDur: 0.12, drive: 1.6, suppressed: true  },
  galilar:{ fStart: 200, fEnd: 56,  punchDur: 0.100, punchGain: 0.34, noiseFreq: 960,  noiseQ: 0.80, noiseDur: 0.175, noiseGain: 0.42, crackFreq: 2400, crackGain: 0.25, tailDur: 0.19, drive: 2.5, suppressed: false },
  famas:  { fStart: 240, fEnd: 72,  punchDur: 0.088, punchGain: 0.25, noiseFreq: 1380, noiseQ: 0.95, noiseDur: 0.155, noiseGain: 0.38, crackFreq: 3100, crackGain: 0.24, tailDur: 0.16, drive: 2.2, suppressed: false },
  aug:    { fStart: 208, fEnd: 60,  punchDur: 0.098, punchGain: 0.32, noiseFreq: 1080, noiseQ: 0.82, noiseDur: 0.178, noiseGain: 0.42, crackFreq: 2600, crackGain: 0.26, tailDur: 0.18, drive: 2.4, suppressed: false },
  sg553:  { fStart: 176, fEnd: 48,  punchDur: 0.110, punchGain: 0.38, noiseFreq: 840,  noiseQ: 0.72, noiseDur: 0.190, noiseGain: 0.45, crackFreq: 2200, crackGain: 0.26, tailDur: 0.20, drive: 2.6, suppressed: false },
  mp9:    { fStart: 360, fEnd: 135, punchDur: 0.056, punchGain: 0.16, noiseFreq: 1850, noiseQ: 1.05, noiseDur: 0.110, noiseGain: 0.36, crackFreq: 3400, crackGain: 0.24, tailDur: 0.11, drive: 2.0, suppressed: false },
  mac10:  { fStart: 320, fEnd: 118, punchDur: 0.062, punchGain: 0.19, noiseFreq: 1620, noiseQ: 1.00, noiseDur: 0.120, noiseGain: 0.37, crackFreq: 3150, crackGain: 0.22, tailDur: 0.12, drive: 2.1, suppressed: false },
  mp7:    { fStart: 310, fEnd: 112, punchDur: 0.064, punchGain: 0.20, noiseFreq: 1520, noiseQ: 0.96, noiseDur: 0.126, noiseGain: 0.36, crackFreq: 3000, crackGain: 0.22, tailDur: 0.13, drive: 2.1, suppressed: false },
  ump45:  { fStart: 210, fEnd: 68,  punchDur: 0.088, punchGain: 0.30, noiseFreq: 860,  noiseQ: 0.88, noiseDur: 0.150, noiseGain: 0.40, crackFreq: 2100, crackGain: 0.20, tailDur: 0.15, drive: 2.3, suppressed: false },
  p90:    { fStart: 340, fEnd: 126, punchDur: 0.054, punchGain: 0.17, noiseFreq: 1700, noiseQ: 1.02, noiseDur: 0.108, noiseGain: 0.34, crackFreq: 3300, crackGain: 0.22, tailDur: 0.11, drive: 2.0, suppressed: false },
  awp:    { fStart: 132, fEnd: 32,  punchDur: 0.220, punchGain: 0.56, noiseFreq: 560,  noiseQ: 0.55, noiseDur: 0.360, noiseGain: 0.58, crackFreq: 1900, crackGain: 0.34, tailDur: 0.40, drive: 3.1, suppressed: false },
  deagle: { fStart: 165, fEnd: 44,  punchDur: 0.135, punchGain: 0.44, noiseFreq: 900,  noiseQ: 0.68, noiseDur: 0.240, noiseGain: 0.50, crackFreq: 2550, crackGain: 0.32, tailDur: 0.25, drive: 2.9, suppressed: false },
};

function getSprayNoiseBuffer(ac) {
  if (_sprayNoiseBuf && _sprayNoiseBuf.sampleRate === ac.sampleRate) return _sprayNoiseBuf;
  const len = Math.floor(ac.sampleRate * 0.45);
  const buf = ac.createBuffer(1, len, ac.sampleRate);
  const data = buf.getChannelData(0);
  for (let i = 0; i < len; i++) data[i] = Math.random() * 2 - 1;
  _sprayNoiseBuf = buf;
  return buf;
}

function getSpraySoftClipCurve() {
  if (_sprayClipCurve) return _sprayClipCurve;
  const n = 256;
  const curve = new Float32Array(n);
  for (let i = 0; i < n; i++) {
    const x = (i * 2) / n - 1;
    curve[i] = Math.tanh(x * 2.4);
  }
  _sprayClipCurve = curve;
  return curve;
}

function playSprayShotTick(bulletNum, weaponKey) {
  if (!isSprayAudioEnabled()) return;
  const ac = ensureSprayAudioContext();
  if (!ac || ac.state === "closed") return;
  try {
    const now = ac.currentTime;
    const rawKey = String(weaponKey || (typeof state !== "undefined" ? state.coachSprayWeapon : "") || "ak47").toLowerCase().replace(/[^a-z0-9]/g, "");
    const prof = SPRAY_AUDIO_PROFILES[rawKey] || SPRAY_AUDIO_PROFILES.ak47;
    const jitter = 0.96 + Math.random() * 0.08;
    const isFirst = bulletNum === 1;
    const amp = isFirst ? 1.0 : 0.9;

    // Shared soft-clipping bus gives that tight, compressed game-foley transient
    const bus = ac.createGain();
    bus.gain.value = (prof.drive || 2.2) * 0.42 * amp;
    const shaper = ac.createWaveShaper();
    shaper.curve = getSpraySoftClipCurve();
    shaper.oversample = "2x";
    const master = ac.createGain();
    master.gain.value = 0.48;
    bus.connect(shaper);
    shaper.connect(master);
    master.connect(ac.destination);

    // 1. Low-end body thump / chamber recoil
    const thump = ac.createOscillator();
    const thumpGain = ac.createGain();
    thump.type = prof.suppressed ? "sine" : "triangle";
    thump.frequency.setValueAtTime(prof.fStart * jitter, now);
    thump.frequency.exponentialRampToValueAtTime(prof.fEnd, now + prof.punchDur);
    thumpGain.gain.setValueAtTime(prof.punchGain, now);
    thumpGain.gain.exponentialRampToValueAtTime(0.0001, now + prof.punchDur + 0.02);
    thump.connect(thumpGain);
    thumpGain.connect(bus);
    thump.start(now);
    thump.stop(now + prof.punchDur + 0.025);

    // 2. Filtered noise blast (main report + tighter game-foley decay)
    const noiseBuf = getSprayNoiseBuffer(ac);
    const blast = ac.createBufferSource();
    blast.buffer = noiseBuf;
    const bp = ac.createBiquadFilter();
    bp.type = "bandpass";
    bp.frequency.setValueAtTime(prof.noiseFreq * jitter, now);
    bp.frequency.exponentialRampToValueAtTime(Math.max(220, prof.noiseFreq * 0.48), now + prof.noiseDur);
    bp.Q.value = prof.noiseQ;
    const blastGain = ac.createGain();
    blastGain.gain.setValueAtTime(prof.noiseGain, now);
    blastGain.gain.exponentialRampToValueAtTime(0.0001, now + prof.noiseDur);
    blast.connect(bp);
    bp.connect(blastGain);
    blastGain.connect(bus);
    blast.start(now);
    blast.stop(now + prof.noiseDur + 0.015);

    // 3. Crisp high-frequency bolt / gas crack (kept present even on suppressed M4A1-S)
    const crack = ac.createBufferSource();
    crack.buffer = noiseBuf;
    const hp = ac.createBiquadFilter();
    hp.type = "highpass";
    hp.frequency.setValueAtTime(prof.crackFreq * jitter, now);
    const crackDur = prof.suppressed ? 0.042 : 0.055;
    const crackGain = ac.createGain();
    crackGain.gain.setValueAtTime(prof.crackGain, now);
    crackGain.gain.exponentialRampToValueAtTime(0.0001, now + crackDur);
    crack.connect(hp);
    hp.connect(crackGain);
    crackGain.connect(bus);
    crack.start(now);
    crack.stop(now + crackDur + 0.01);
  } catch {}
}

function renderSprayModeSwitch(activeMode) {
  const modes = [
    ["analysis", "Match Analysis"],
    ["practice", "2D Practice"],
    ["strafe", "Counter-Strafe"],
    ["duel", "Peek Duel"],
    ["entry", "Entry Scenarios"],
  ];
  return `
    <div class="spray-mode-switch" role="tablist">${modes.map(([id, lbl]) => {
      const on = activeMode === id;
      return `<button class="spray-mode-btn${on ? " active" : ""}" role="tab" aria-selected="${on ? "true" : "false"}" type="button" data-spray-mode="${id}">${lbl}</button>`;
    }).join("")}</div>`;
}

function renderCoachSpray() {
  const wrap = $("coach-spray-wrap");
  const r = state.coachData?.report || null;
  if (!wrap) return;
  if (state.coachShowIdealSpray === undefined) state.coachShowIdealSpray = true;
  if (state.coachSprayFullMag === undefined) state.coachSprayFullMag = false;
  if (!state.coachSprayMode) state.coachSprayMode = "analysis";
  if (typeof _cleanupSprayTrainer === "function") _cleanupSprayTrainer();

  if (state.coachSprayMode === "practice") {
    renderSprayPractice(wrap, r);
    return;
  }
  if (state.coachSprayMode === "strafe") {
    renderCounterStrafe(wrap, r);
    return;
  }
  if (state.coachSprayMode === "duel") {
    if (typeof renderPeekDuelMode === "function") {
      renderPeekDuelMode(wrap, r);
    } else {
      wrap.innerHTML = `<div class="spray-toolbar"><div class="bar-group">${renderSprayModeSwitch("duel")}</div></div><div class="view-empty-hint">Peek Duel mode unavailable.</div>`;
      wrap.querySelectorAll("[data-spray-mode]").forEach((btn) => {
        btn.addEventListener("click", () => {
          state.coachSprayMode = btn.dataset.sprayMode;
          renderCoachSpray();
        });
      });
    }
    return;
  }
  if (state.coachSprayMode === "entry") {
    if (typeof renderEntryScenarioMode === "function") {
      renderEntryScenarioMode(wrap, r);
    } else {
      wrap.innerHTML = `<div class="spray-toolbar"><div class="bar-group">${renderSprayModeSwitch("entry")}</div></div><div class="view-empty-hint">Entry Scenarios mode unavailable.</div>`;
      wrap.querySelectorAll("[data-spray-mode]").forEach((btn) => {
        btn.addEventListener("click", () => {
          state.coachSprayMode = btn.dataset.sprayMode;
          renderCoachSpray();
        });
      });
    }
    return;
  }

  const userWeapons = (r?.weapons || [])
    .filter((w) => Array.isArray(w.spray_pattern) && w.spray_pattern.length > 0)
    .sort((a, b) => {
      const sa = a.spray_pattern.reduce((s, p) => s + (p.samples || 0), 0);
      const sb = b.spray_pattern.reduce((s, p) => s + (p.samples || 0), 0);
      return sb - sa;
    });

  // Always offer measured reference weapons even if not sprayed yet in scanned demos
  const weaponIds = [];
  for (const w of userWeapons) if (!weaponIds.includes(w.weapon)) weaponIds.push(w.weapon);
  for (const refKey of Object.keys(IDEAL_SPRAY_PATTERNS)) if (!weaponIds.includes(refKey)) weaponIds.push(refKey);

  let selId = state.coachSprayWeapon;
  if (!selId || !weaponIds.includes(selId)) {
    selId = weaponIds[0];
    state.coachSprayWeapon = selId;
  }

  const selWpn = userWeapons.find((w) => w.weapon === selId) || null;
  const pts = selWpn ? selWpn.spray_pattern : [];
  const idealRef = getIdealCompensation(selId);
  const maxUserBullet = pts.length ? pts[pts.length - 1].bullet : 15;
  const idealVisible = idealRef
    ? (state.coachSprayFullMag || !pts.length ? idealRef.pts : idealRef.pts.filter((p) => p.bullet <= maxUserBullet))
    : [];
  const showIdeal = Boolean(idealRef && (state.coachShowIdealSpray || !pts.length));
  const idealByBullet = new Map(idealVisible.map((p) => [p.bullet, p]));

  const allDown = [
    4,
    ...pts.map((p) => Math.max(0, p.avg_pull_down_deg)),
    ...(showIdeal ? idealVisible.map((p) => Math.max(0, p.ideal_down)) : []),
  ];
  const allHoriz = [
    2.5,
    ...pts.map((p) => Math.abs(p.avg_horiz_deg)),
    ...(showIdeal ? idealVisible.map((p) => Math.abs(p.ideal_horiz)) : []),
  ];
  const maxDown = Math.max(...allDown);
  const maxHoriz = Math.max(...allHoriz);
  const toX = (h) => Math.max(7, Math.min(93, 50 + (h / maxHoriz) * 40));
  const toY = (d) => Math.max(7, Math.min(93, 14 + (d / maxDown) * 74));

  const mapped = pts.map((p) => ({ ...p, xPct: toX(p.avg_horiz_deg), yPct: toY(p.avg_pull_down_deg) }));
  const idealMapped = showIdeal ? idealVisible.map((p) => ({ ...p, xPct: toX(p.ideal_horiz), yPct: toY(p.ideal_down) })) : [];

  const polyUser = mapped.map((p) => `${p.xPct.toFixed(2)},${p.yPct.toFixed(2)}`).join(" ");
  const polyIdeal = idealMapped.map((p) => `${p.xPct.toFixed(2)},${p.yPct.toFixed(2)}`).join(" ");

  // Compute average pull error for bullets 2..10 when both actual and ideal exist
  let avgErrTxt = "";
  if (pts.length && idealRef) {
    const errs = [];
    for (const p of pts) {
      if (p.bullet < 2 || p.bullet > 10) continue;
      const idp = idealByBullet.get(p.bullet);
      if (!idp) continue;
      const dx = p.avg_horiz_deg - idp.ideal_horiz;
      const dy = p.avg_pull_down_deg - idp.ideal_down;
      errs.push(Math.sqrt(dx * dx + dy * dy));
    }
    if (errs.length) {
      const avg = errs.reduce((a, b) => a + b, 0) / errs.length;
      avgErrTxt = `<span class="spray-err-pill" title="Mean Euclidean angular error across bullets 2–10">Avg err ${avg.toFixed(1)}° (B2–10)</span>`;
    }
  }

  const pills = weaponIds.map((id) => {
    const hasData = userWeapons.some((w) => w.weapon === id);
    const hasRef = Boolean(IDEAL_SPRAY_PATTERNS[id]);
    const label = IDEAL_SPRAY_PATTERNS[id]?.label || (typeof csWeaponName === "function" ? csWeaponName(id) : id);
    const wIco = typeof csWeaponIcon === "function" ? csWeaponIcon(id) : "";
    return `<button class="spray-pill${id === selId ? " active" : ""}" data-spray-wpn="${esc(id)}" title="${hasData ? "Your demo data" : "Ideal reference only"}${hasRef ? " · ideal pattern available" : ""}">${wIco}<span>${esc(label)}${!hasData && hasRef ? " ★" : ""}</span></button>`;
  }).join("");

  const idealNodes = idealMapped.map((p) =>
    `<span class="spray-node-ideal" data-bullet="${p.bullet}" style="left:${p.xPct.toFixed(2)}%;top:${p.yPct.toFixed(2)}%;">${p.bullet}</span>`
  ).join("");
  const userNodes = mapped.map((p) =>
    `<span class="spray-node ${sprayHitClass(p.hit_pct)}${p.bullet === 1 ? " is-origin" : ""}" data-bullet="${p.bullet}" style="left:${p.xPct.toFixed(2)}%;top:${p.yPct.toFixed(2)}%;">${p.bullet}</span>`
  ).join("");

  const bars = pts.length
    ? pts.map((p) => {
        const cls = sprayHitClass(p.hit_pct);
        const idp = idealByBullet.get(p.bullet);
        let errCell = `<span class="meta-text num">—</span>`;
        if (idp && p.bullet >= 2) {
          const dd = p.avg_pull_down_deg - idp.ideal_down;
          const eCls = Math.abs(dd) <= 1.2 ? "spray-delta-ok" : Math.abs(dd) <= 2.6 ? "spray-delta-mid" : "spray-delta-err";
          errCell = `<span class="num ${eCls}" title="Pull-down minus ideal (negative = under-pulling)">${dd >= 0 ? "+" : ""}${dd.toFixed(1)}°</span>`;
        }
        return `<div class="spray-bar-row" data-bullet="${p.bullet}">
          <span class="meta-text">#${p.bullet}</span>
          <div class="spray-bar-track"><div class="spray-bar-fill ${cls}" style="width:${Math.min(100, p.hit_pct).toFixed(1)}%"></div></div>
          <span class="num">${p.hit_pct.toFixed(0)}%</span>
          <span class="meta-text num">${p.hits}/${p.samples}</span>
          <span class="meta-text num">↓${p.avg_pull_down_deg.toFixed(1)}°</span>
          ${errCell}
        </div>`;
      }).join("")
    : idealRef
      ? idealVisible.map((p) => `<div class="spray-bar-row" data-bullet="${p.bullet}">
          <span class="meta-text">#${p.bullet}</span>
          <div class="spray-bar-track"><div class="spray-bar-fill" style="width:${Math.min(100, (Math.max(0, p.ideal_down) / maxDown) * 100).toFixed(1)}%;background:var(--blue);opacity:0.65;"></div></div>
          <span class="meta-text num">ref</span>
          <span class="meta-text num">↓${p.ideal_down.toFixed(1)}°</span>
          <span class="meta-text num">${p.ideal_horiz >= 0 ? "→" : "←"}${Math.abs(p.ideal_horiz).toFixed(1)}°</span>
          <span class="meta-text num">—</span>
        </div>`).join("")
      : `<div class="meta-text" style="padding:8px;">Scan a demo in Demos to see your spray data.</div>`;

  const totalSamples = pts[0]?.samples || 0;
  const displayName = idealRef?.label || (typeof csWeaponName === "function" ? csWeaponName(selId) : selId.toUpperCase());
  const idealToggle = idealRef && pts.length
    ? `<button class="btn btn-sm${showIdeal ? " btn-sib-active" : ""}" id="btn-spray-toggle-ideal" type="button">Ideal</button>` +
      `<button class="btn btn-sm${state.coachSprayFullMag ? " btn-sib-active" : ""}" id="btn-spray-full-mag" type="button" title="Toggle 1–${maxUserBullet} vs full mag (1–${idealRef.pts.length})">${state.coachSprayFullMag ? `1–${idealRef.pts.length}` : `1–${maxUserBullet}`}</button>`
    : "";

  const modeSwitch = renderSprayModeSwitch("analysis");
  const commNote = idealRef?.community
    ? `<div class="spray-community-note">Community-sourced CS2 recoil pattern for <strong>${esc(displayName)}</strong>. Approximate path for muscle-memory practice.</div>`
    : "";

  wrap.innerHTML = `
    <div class="spray-toolbar">
      <div class="bar-group">
        ${modeSwitch}
        <div class="spray-weapon-pills">${pills}</div>
        ${idealToggle}
        ${avgErrTxt}
      </div>
      <div class="spray-legend">
        ${pts.length ? `<span><span class="spray-leg-dot" style="background:var(--accent)"></span>Your pull (${totalSamples} bursts)</span>` : ""}
        ${showIdeal ? `<span><span class="spray-leg-dot ideal"></span>Ideal (${esc(idealRef.meta)})</span>` : ""}
      </div>
    </div>
    ${commNote}
    <div class="spray-grid">
      <div class="spray-panel">
        <div class="spray-panel-head">
          <strong class="spark-label">${esc(displayName)} Mouse Pull-Down Path</strong>
          <span class="meta-text mono">max ↓${maxDown.toFixed(1)}° · ±${maxHoriz.toFixed(1)}°</span>
        </div>
        <div class="spray-canvas" id="spray-canvas">
          <span class="spray-axis-lbl top">0° (#1)</span>
          <span class="spray-axis-lbl bot">↓ ${maxDown.toFixed(1)}°</span>
          <span class="spray-axis-lbl left">← ${maxHoriz.toFixed(1)}°</span>
          <span class="spray-axis-lbl right">→ ${maxHoriz.toFixed(1)}°</span>
          <svg class="spray-svg" viewBox="0 0 100 100" preserveAspectRatio="none">
            ${polyIdeal ? `<polyline fill="none" stroke="rgba(56,189,248,0.75)" stroke-width="1.5" stroke-dasharray="4 3" vector-effect="non-scaling-stroke" stroke-linejoin="round" stroke-linecap="round" points="${polyIdeal}"/>` : ""}
            ${polyUser ? `<polyline fill="none" stroke="rgba(245,158,11,0.8)" stroke-width="1.8" vector-effect="non-scaling-stroke" stroke-linejoin="round" stroke-linecap="round" points="${polyUser}"/>` : ""}
          </svg>
          ${idealNodes}
          ${userNodes}
        </div>
      </div>
      <div class="spray-panel">
        <div class="spray-panel-head">
          <strong class="spark-label">${pts.length ? "Hit Rate & Pull Error by Bullet #" : "Ideal Compensation by Bullet #"}</strong>
          <span class="meta-text mono">${pts.length ? "Δ↓ vs ideal (− = under-pull)" : esc(idealRef?.meta || "")}</span>
        </div>
        <div class="spray-bars">${bars}</div>
      </div>
    </div>`;

  const setActiveBullet = (bNum, evt) => {
    wrap.querySelectorAll(".is-active").forEach((el) => el.classList.remove("is-active"));
    if (!bNum) { $("spark-tooltip")?.classList.add("hidden"); return; }
    wrap.querySelectorAll(`[data-bullet="${bNum}"]`).forEach((el) => el.classList.add("is-active"));
    const n = Number(bNum);
    const p = pts.find((x) => x.bullet === n);
    const idp = idealByBullet.get(n);
    if ((!p && !idp) || !evt) return;
    const tip = $("spark-tooltip");
    if (p) {
      const col = p.hit_pct >= 35 ? "var(--ok)" : p.hit_pct >= 18 ? "var(--accent-hi)" : "var(--err)";
      const errBlock = idp
        ? `<div class="stt-kv"><span class="stt-k">Ideal ↓</span><span class="stt-v" style="color:var(--blue)">${idp.ideal_down.toFixed(2)}°</span></div>
           <div class="stt-kv"><span class="stt-k">Ideal →</span><span class="stt-v" style="color:var(--blue)">${idp.ideal_horiz >= 0 ? "+" : ""}${idp.ideal_horiz.toFixed(2)}°</span></div>
           <div class="stt-kv"><span class="stt-k">Δ↓ err</span><span class="stt-v">${(p.avg_pull_down_deg - idp.ideal_down >= 0 ? "+" : "")}${(p.avg_pull_down_deg - idp.ideal_down).toFixed(2)}°</span></div>
           <div class="stt-kv"><span class="stt-k">Δ→ err</span><span class="stt-v">${(p.avg_horiz_deg - idp.ideal_horiz >= 0 ? "+" : "")}${(p.avg_horiz_deg - idp.ideal_horiz).toFixed(2)}°</span></div>`
        : "";
      tip.innerHTML = `
        <div class="stt-head"><span class="stt-map">${esc(displayName)} · Bullet #${p.bullet}</span><span class="stt-date">${p.samples} shots</span></div>
        <div class="stt-primary"><span class="stt-pri-lbl">Hit Rate</span><span class="stt-pri-val" style="color:${col}">${p.hit_pct.toFixed(1)}%</span></div>
        <div class="stt-grid">
          <div class="stt-kv"><span class="stt-k">Hits</span><span class="stt-v">${p.hits}/${p.samples}</span></div>
          <div class="stt-kv"><span class="stt-k">Phase</span><span class="stt-v">${p.bullet <= 3 ? "Burst" : "Spray"}</span></div>
          <div class="stt-kv"><span class="stt-k">Pull ↓</span><span class="stt-v">${p.avg_pull_down_deg.toFixed(2)}°</span></div>
          <div class="stt-kv"><span class="stt-k">Horiz →</span><span class="stt-v">${p.avg_horiz_deg >= 0 ? "+" : ""}${p.avg_horiz_deg.toFixed(2)}°</span></div>
          ${errBlock}
        </div>`;
    } else {
      tip.innerHTML = `
        <div class="stt-head"><span class="stt-map">${esc(displayName)} · Ideal #${idp.bullet}</span><span class="stt-date">CS2 1.41.9.0</span></div>
        <div class="stt-primary"><span class="stt-pri-lbl">Pull Down</span><span class="stt-pri-val" style="color:var(--blue)">↓ ${idp.ideal_down.toFixed(2)}°</span></div>
        <div class="stt-grid">
          <div class="stt-kv"><span class="stt-k">Horiz →</span><span class="stt-v">${idp.ideal_horiz >= 0 ? "+" : ""}${idp.ideal_horiz.toFixed(2)}°</span></div>
          <div class="stt-kv"><span class="stt-k">Dir</span><span class="stt-v">${idp.ideal_horiz < -0.15 ? "Pull Left" : idp.ideal_horiz > 0.15 ? "Pull Right" : "Straight"}</span></div>
        </div>`;
    }
    tip.classList.remove("hidden");
    const tw = tip.offsetWidth || 220, th = tip.offsetHeight || 130;
    let left = evt.clientX + 14;
    if (left + tw > window.innerWidth - 10) left = evt.clientX - tw - 14;
    tip.style.left = `${Math.max(8, Math.round(left))}px`;
    tip.style.top = `${Math.max(46, Math.min(window.innerHeight - th - 10, Math.round(evt.clientY - th / 2)))}px`;
  };

  wrap.querySelectorAll("[data-spray-mode]").forEach((btn) => {
    btn.addEventListener("click", () => {
      state.coachSprayMode = btn.dataset.sprayMode;
      hideSparkTooltip();
      renderCoachSpray();
    });
  });
  wrap.querySelectorAll("[data-spray-wpn]").forEach((btn) => {
    btn.addEventListener("click", () => {
      state.coachSprayWeapon = btn.dataset.sprayWpn;
      hideSparkTooltip();
      renderCoachSpray();
    });
  });
  $("btn-spray-toggle-ideal")?.addEventListener("click", () => {
    state.coachShowIdealSpray = !state.coachShowIdealSpray;
    hideSparkTooltip();
    renderCoachSpray();
  });
  $("btn-spray-full-mag")?.addEventListener("click", () => {
    state.coachSprayFullMag = !state.coachSprayFullMag;
    hideSparkTooltip();
    renderCoachSpray();
  });
  wrap.onpointermove = (e) => {
    const target = e.target.closest("[data-bullet]");
    setActiveBullet(target ? target.dataset.bullet : null, e);
  };
  wrap.onpointerleave = () => setActiveBullet(null);
}


let _cleanupSprayTrainer = null;

// Compact offline callout anchors (CS2 world X, Y) for classifying common losing sightlines.
const CS2_CALLOUTS = {
  de_dust2: [
    ["A Long", 1250, 2100], ["A Pit", 1500, 1250], ["A Site", 1120, 2500],
    ["Catwalk / Short", 300, 1450], ["Mid", -420, 1500], ["Xbox / Lower", -450, 950],
    ["B Tunnels", -1950, 1150], ["B Site", -1550, 2550], ["CT Spawn", 220, 2250], ["T Spawn", -550, -750],
  ],
  de_mirage: [
    ["A Ramp", 250, -1550], ["Palace", 450, -2100], ["A Site", -350, -1950],
    ["Jungle / Conn", -750, -1100], ["Window", -1050, -550], ["Mid", -450, -500],
    ["Underpass", -950, -150], ["Apps", -1750, 550], ["B Site", -2050, 200], ["CT Spawn", -1150, -1750],
  ],
  de_inferno: [
    ["Banana", 650, 1450], ["B Site", 450, 2550], ["Mid", 350, 450],
    ["Alt Mid", -250, 200], ["Apps", 1350, 150], ["A Long", 1450, 650],
    ["Pit / A Site", 2050, 550], ["Arch / CT", 1350, 1350], ["T Spawn", -1450, 550],
  ],
  de_nuke: [
    ["Outside", 120, -1650], ["Yard / Secret", 1150, -1850], ["Lobby", -650, -750],
    ["Ramp", 450, -250], ["A Site", 650, -850], ["B Site", 550, -1100], ["Heaven", 1150, -650],
  ],
  de_ancient: [
    ["A Main", -950, 350], ["A Site", -1150, 1050], ["Mid", -450, 250],
    ["Donut", -800, 650], ["B Ramp / Cave", 950, 150], ["B Site", 850, 1150],
  ],
  de_anubis: [
    ["A Main", 1250, 450], ["A Site", 1150, 1450], ["Mid", -150, 350],
    ["Connector", -650, 950], ["B Main", -1050, 450], ["B Site", -950, 1650],
  ],
  de_overpass: [
    ["A Long", -3100, 250], ["Bathrooms", -2450, -150], ["A Site", -2250, 750],
    ["Connector", -1950, -950], ["Monster / B", -850, -150], ["B Site", -950, 450],
  ],
  de_vertigo: [
    ["A Ramp", -650, -850], ["A Site", -1250, -1250], ["Mid", -1150, -250],
    ["B Stairs", -2150, -150], ["B Site", -2050, 650],
  ],
};

function resolveCallout(mapName, x, y) {
  const list = CS2_CALLOUTS[String(mapName || "").toLowerCase()];
  if (!list || x == null || y == null) return null;
  let best = null, bestD = Infinity;
  for (const [label, ax, ay] of list) {
    const d = Math.hypot(x - ax, y - ay);
    if (d < bestD) { bestD = d; best = label; }
  }
  return best;
}

function normalizeSprayWpn(w) {
  const k = String(w || "").toLowerCase().replace(/^weapon_/, "");
  if (IDEAL_SPRAY_PATTERNS[k]) return k;
  if (k === "m4a1_s" || k === "m4a1-s") return "m4a1_silencer";
  if (k === "m4a4") return "m4a1";
  return null;
}

function buildSprayPracticeSuggestions(r) {
  const pts = r?.heatmap_points || [];
  if (!pts.length) return [];

  const buckets = new Map();
  for (const p of pts) {
    if ((p.k !== "k" && p.k !== "d") || !p.dm || p.dm < 3 || p.dm > 75) continue;
    const callout = resolveCallout(p.map, p.x, p.y);
    const side = p.s === 3 ? "CT" : p.s === 2 ? "T" : "";
    const mapPretty = String(p.map || "").replace(/^(de|cs)_/, "");
    const zone = callout ? `${mapPretty} · ${callout}` : mapPretty;
    const distBucket = p.dm < 12 ? "close" : p.dm < 24 ? "mid" : "long";
    const key = `${p.map}|${callout || "any"}|${side}|${distBucket}`;
    let b = buckets.get(key);
    if (!b) {
      b = { map: p.map, mapPretty, callout, side, zone, kills: 0, deaths: 0, distSum: 0, wpnCounts: {} };
      buckets.set(key, b);
    }
    if (p.k === "k") b.kills++;
    else b.deaths++;
    b.distSum += p.dm;
    // On deaths, prefer the weapon YOU held (hw) over the killer's weapon (w)
    const rawWpn = p.k === "d" ? (p.hw || p.w) : p.w;
    const wKey = normalizeSprayWpn(rawWpn);
    if (wKey) b.wpnCounts[wKey] = (b.wpnCounts[wKey] || 0) + 1;
    if (p.k === "d" && p.hw) b.hasHeldData = true;
  }

  return [...buckets.values()]
    .filter((b) => b.deaths >= 2 && b.deaths >= b.kills)
    .map((b) => {
      const total = b.kills + b.deaths;
      const avgDist = Math.max(6, Math.min(50, Math.round(b.distSum / Math.max(1, total))));
      const topWpn = Object.entries(b.wpnCounts).sort((a, z) => z[1] - a[1])[0]?.[0]
        || (b.side === "CT" ? "m4a1_silencer" : "ak47");
      const score = (b.deaths - b.kills) * 2 + b.deaths * 0.6;
      return {
        zone: b.zone,
        side: b.side,
        distM: avgDist,
        kills: b.kills,
        deaths: b.deaths,
        weapon: topWpn,
        hasHeldData: Boolean(b.hasHeldData),
        score,
      };
    })
    .sort((a, b) => b.score - a.score)
    .slice(0, 3);
}

function renderSprayPractice(wrap, r) {
  const keys = Object.keys(IDEAL_SPRAY_PATTERNS);
  let selId = state.coachSprayWeapon;
  if (!selId || !IDEAL_SPRAY_PATTERNS[selId]) {
    selId = "ak47";
    state.coachSprayWeapon = selId;
  }
  const pat = IDEAL_SPRAY_PATTERNS[selId];
  const comp = getIdealCompensation(selId);
  if (state.sprayGhostGuide === undefined) state.sprayGhostGuide = true;
  if (state.sprayFollowRecoil === undefined) state.sprayFollowRecoil = false;
  if (!state.sprayBestScores) state.sprayBestScores = {};
  if (!state.sprayDistM) state.sprayDistM = 16;

  const distM = Math.max(6, Math.min(50, Number(state.sprayDistM) || 16));
  // Real angular radius of a standing CS2 enemy torso (~0.28m half-width) at distance distM
  const hitRadiusDeg = Math.max(0.38, Math.min(2.6, Math.atan2(0.28, distM) * (180 / Math.PI)));
  const nearRadiusDeg = hitRadiusDeg * 1.9;
  const distPreset = [
    [8, "8m Close"],
    [16, "16m Mid"],
    [28, "28m Long"],
    [38, "38m A Long"],
  ];

  const suggestions = buildSprayPracticeSuggestions(r);

  const cfg = state.cs2MouseCfg || { found: false, sensitivity: 1.0, m_yaw: 0.022, m_pitch: 0.022, source: "default" };
  if (!state._mouseCfgLoaded && typeof ipc === "function") {
    state._mouseCfgLoaded = true;
    const sid = $("sel-coach-player")?.value || state.coachData?.steamid64 || "";
    ipc("coach.mouse.config", { steamid64: sid }).then((res) => {
      if (res && typeof res.sensitivity === "number") {
        state.cs2MouseCfg = res;
        if (state.coachSprayMode === "practice") renderCoachSpray();
      }
    }).catch(() => {});
  }

  const userWpn = (r?.weapons || []).find((w) => w.weapon === selId);
  const matchSprayPct = userWpn && typeof userWpn.spray_acc_pct === "number" ? `${userWpn.spray_acc_pct.toFixed(1)}%` : "—";
  const bestKey = `${selId}:${distM}`;
  const bestPct = state.sprayBestScores[bestKey] != null ? `${state.sprayBestScores[bestKey].toFixed(0)}%` : "—";

  const modeSwitch = renderSprayModeSwitch("practice");
  const audioOn = isSprayAudioEnabled();

  const pills = keys.map((id) => {
    const p = IDEAL_SPRAY_PATTERNS[id];
    const wIco = typeof csWeaponIcon === "function" ? csWeaponIcon(id) : "";
    return `<button class="spray-pill${id === selId ? " active" : ""}" data-spray-wpn="${esc(id)}" title="${esc(p.meta)}">${wIco}<span>${esc(p.label)}</span></button>`;
  }).join("");

  const rangePills = distPreset.map(([m, lbl]) =>
    `<button class="spray-pill${distM === m ? " active" : ""}" type="button" data-spray-dist="${m}">${lbl}</button>`).join("");

  const commNote = pat.community
    ? `<div class="spray-community-note">Community-sourced CS2 recoil pattern for <strong>${esc(pat.label)}</strong>. Approximate path for muscle-memory practice.</div>`
    : "";

  const ctxNote = state.sprayContextLabel
    ? `<div class="spray-community-note" style="border-color:rgba(245,158,11,0.35);background:rgba(245,158,11,0.08);">Drilling <strong>${esc(state.sprayContextLabel)}</strong> at <strong>${distM}m</strong> (target radius <strong>${hitRadiusDeg.toFixed(2)}°</strong>)</div>`
    : "";

  const sugHtml = suggestions.length
    ? `<div class="spray-suggestions">
        <span class="spray-stat-k">Common Losing Sightlines</span>
        ${suggestions.map((s) => {
          const wLbl = IDEAL_SPRAY_PATTERNS[s.weapon]?.label || s.weapon;
          const label = `${s.zone}${s.side ? ` (${s.side})` : ""}`;
          return `<button class="spray-sug-item" type="button" data-train-sug-wpn="${esc(s.weapon)}" data-train-sug-dist="${s.distM}" data-train-sug-lbl="${esc(label)}">
            <div class="spray-sug-top">
              <span class="spray-sug-loc">${esc(label)}</span>
              <span class="spray-sug-kd mono">${s.kills}K / ${s.deaths}D</span>
            </div>
            <div class="spray-sug-sub">Avg ${s.distM}m · ${s.hasHeldData ? `Held ${esc(wLbl)} · ` : ""}Drill ${esc(wLbl)} @ ${s.distM}m →</div>
          </button>`;
        }).join("")}
      </div>`
    : "";

  wrap.innerHTML = `
    <div class="spray-toolbar">
      <div class="bar-group">
        ${modeSwitch}
        <div class="spray-weapon-pills">${pills}</div>
      </div>
      <div class="bar-group">
        <div class="spray-range-pills">${rangePills}</div>
        <label class="meta-text" title="${cfg.found ? `Auto-loaded from ${cfg.source} (m_yaw ${cfg.m_yaw})` : "Enter your in-game CS2 sensitivity"}">
          Sens <input type="number" id="inp-spray-sens" class="spray-sens-input" step="0.05" min="0.05" max="20" value="${Number(cfg.sensitivity).toFixed(2)}" />
        </label>
        <button class="btn btn-sm${state.sprayGhostGuide ? " btn-sib-active" : ""}" id="btn-spray-ghost" type="button">Ghost</button>
        <button class="btn btn-sm${state.sprayFollowRecoil ? " btn-sib-active" : ""}" id="btn-spray-follow" type="button" title="Mirror CS2 cl_crosshair_recoil">Follow</button>
        <button class="btn btn-sm${audioOn ? " btn-sib-active" : ""}" id="btn-spray-audio" type="button" aria-pressed="${audioOn ? "true" : "false"}" title="Toggle synthesized RPM shot cadence audio">${audioOn ? "Audio: On" : "Audio: Off"}</button>
        <button class="btn btn-sm" id="btn-spray-reset" type="button">Reset</button>
      </div>
    </div>
    ${commNote}
    ${ctxNote}
    <div class="spray-practice-grid">
      <div class="spray-practice-stage" id="spray-practice-stage">
        <canvas class="spray-practice-canvas" id="spray-practice-canvas"></canvas>
        <div class="spray-practice-overlay" id="spray-practice-overlay">
          <strong>Click to Lock Mouse &amp; Practice ${esc(pat.label)} @ ${distM}m</strong>
          <span class="meta-text">Hold Left-Click to spray · Uses raw hardware DPI (${cfg.found ? "CS2 sens synced" : "m_yaw 0.022"}) · Press ESC to unlock</span>
        </div>
      </div>
      <div class="spray-practice-sidebar">
        <div class="coach-section-head" style="margin:0;padding-bottom:6px;">
          <strong class="section-title">${esc(pat.label)} · ${distM}m</strong>
          <span class="meta-text mono">${pat.pts.length} rds · ${pat.rpm} RPM</span>
        </div>
        <div class="spray-stat-grid">
          <div class="spray-stat-box"><span class="spray-stat-k">Spray Hit %</span><span class="spray-stat-v mono" id="sp-hit-pct">—</span></div>
          <div class="spray-stat-box"><span class="spray-stat-k">Bullets Hit</span><span class="spray-stat-v mono" id="sp-hits">0 / ${pat.pts.length}</span></div>
          <div class="spray-stat-box"><span class="spray-stat-k">Avg Error</span><span class="spray-stat-v mono" id="sp-err">—</span></div>
          <div class="spray-stat-box"><span class="spray-stat-k">Best @ ${distM}m</span><span class="spray-stat-v mono" id="sp-best">${esc(bestPct)}</span></div>
        </div>
        <div class="spray-stat-box">
          <span class="spray-stat-k">Your Real Match Spray Acc</span>
          <span class="spray-stat-v mono">${esc(matchSprayPct)}</span>
          <span class="meta-text" style="font-size:11px;">From scanned CS2 demos (bullet 4+)</span>
        </div>
        ${sugHtml}
        <div class="meta-text" style="font-size:11px;line-height:1.4;">
          <strong>Physics:</strong> Target angular radius <code>${hitRadiusDeg.toFixed(2)}°</code> (${distM}m torso). Raw Pointer Lock matches CS2 <code>m_rawinput 1</code> &amp; RawAccel.
        </div>
      </div>
    </div>`;

  const canvas = wrap.querySelector("#spray-practice-canvas");
  const overlay = wrap.querySelector("#spray-practice-overlay");
  const stage = wrap.querySelector("#spray-practice-stage");
  const hitPctEl = wrap.querySelector("#sp-hit-pct");
  const hitsEl = wrap.querySelector("#sp-hits");
  const errEl = wrap.querySelector("#sp-err");
  const bestEl = wrap.querySelector("#sp-best");

  const ctx = canvas.getContext("2d");
  const intervalMs = 60000 / (pat.rpm || 600);

  let locked = false;
  let firing = false;
  let bulletIdx = 0;
  let lastShotTime = 0;
  let aimYaw = 0;   // player mouse pull right (+deg) / left (-deg)
  let aimPitch = 0; // player mouse pull down (+deg) / up (-deg)
  let sprayStartYaw = 0;
  let sprayStartPitch = 0;
  let impacts = []; // { xDeg, yDeg, errDeg, hit, near, headshot }
  let rafId = 0;

  const resize = () => {
    const rect = stage.getBoundingClientRect();
    const dpr = Math.max(1, Math.min(2, window.devicePixelRatio || 1));
    canvas.width = Math.max(300, Math.round(rect.width * dpr));
    canvas.height = Math.max(260, Math.round(rect.height * dpr));
    ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
  };
  resize();

  const updateHud = () => {
    const total = impacts.length;
    const hits = impacts.filter((x) => x.hit).length;
    const pct = total > 0 ? (hits / total) * 100 : null;
    const avgErr = total > 0 ? impacts.reduce((s, x) => s + x.errDeg, 0) / total : null;
    if (hitPctEl) {
      hitPctEl.textContent = pct != null ? `${pct.toFixed(0)}%` : "—";
      hitPctEl.style.color = pct == null ? "" : pct >= 70 ? "#10B981" : pct >= 45 ? "#F59E0B" : "#EF4444";
    }
    if (hitsEl) hitsEl.textContent = `${hits} / ${total || pat.pts.length}`;
    if (errEl) errEl.textContent = avgErr != null ? `${avgErr.toFixed(2)}°` : "—";
    if (!firing && total >= 6 && pct != null) {
      const prev = state.sprayBestScores[bestKey] || 0;
      if (pct > prev) {
        state.sprayBestScores[bestKey] = pct;
        if (bestEl) bestEl.textContent = `${pct.toFixed(0)}%`;
      }
    }
  };

  const resetSpray = () => {
    firing = false;
    bulletIdx = 0;
    aimYaw = 0;
    aimPitch = 0;
    sprayStartYaw = 0;
    sprayStartPitch = 0;
    impacts = [];
    updateHud();
  };

  const fireBullet = () => {
    if (bulletIdx >= pat.pts.length) {
      firing = false;
      updateHud();
      return;
    }
    const [wallYaw, wallPitch] = pat.pts[bulletIdx];
    const xDeg = wallYaw + aimYaw;
    const yDeg = -wallPitch + aimPitch;
    const errTorso = Math.hypot(xDeg, yDeg);
    const headCenterY = -hitRadiusDeg * 1.15;
    const headRad = hitRadiusDeg * 0.45;
    const errHead = Math.hypot(xDeg, yDeg - headCenterY);
    const headshot = errHead <= headRad;
    const hit = headshot || errTorso <= hitRadiusDeg;
    const near = errTorso <= nearRadiusDeg;
    const errDeg = Math.min(errTorso, errHead);
    impacts.push({ xDeg, yDeg, errDeg, hit, near, headshot });
    playSprayShotTick(bulletIdx + 1, state.coachSprayWeapon);
    bulletIdx++;
    updateHud();
  };

  let viewPunchYaw = 0;
  let viewPunchPitch = 0;
  let recoilKick = 0;
  let lastFrameTime = performance.now();

  const draw = (now) => {
    const dt = Math.min(0.05, Math.max(0.001, (now - lastFrameTime) / 1000));
    lastFrameTime = now;

    if (firing && now - lastShotTime >= intervalMs) {
      lastShotTime = now - lastShotTime > intervalMs * 2 ? now : lastShotTime + intervalMs;
      fireBullet();
      recoilKick = 1.0;
    }

    // CS2-style camera viewpunch (~45% of active weapon recoil) + smooth decay on release
    const targetRec = bulletIdx > 0 ? pat.pts[Math.min(bulletIdx - 1, pat.pts.length - 1)] : [0, 0];
    if (firing) {
      const k = Math.min(1, dt * 18);
      viewPunchYaw += (targetRec[0] * 0.45 - viewPunchYaw) * k;
      viewPunchPitch += (targetRec[1] * 0.45 - viewPunchPitch) * k;
      recoilKick = Math.max(0, recoilKick - dt * 9);
    } else {
      const decay = Math.exp(-dt * 8.5);
      viewPunchYaw *= decay;
      viewPunchPitch *= decay;
      recoilKick *= Math.exp(-dt * 12);
    }

    const w = canvas.clientWidth || 600;
    const h = canvas.clientHeight || 380;
    const cx = w * 0.5;
    const cy = h * 0.5;
    const pxPerDeg = Math.min(w, h) / 20;

    // Camera-centered world transform (real CS2 feel):
    // Pulling mouse DOWN rotates camera down -> world/target moves UP.
    // Camera viewpunch kicks the world DOWN slightly when recoil climbs.
    const camYaw = aimYaw + viewPunchYaw;
    const camPitch = aimPitch - viewPunchPitch;
    const wx = (degX) => cx + (degX - camYaw) * pxPerDeg;
    const wy = (degY) => cy + (degY - camPitch) * pxPerDeg;
    // Raw-aim guide transform so placing the centered crosshair on the orange ring
    // gives exact compensation (aimYaw = -wallYaw, aimPitch = +wallPitch) without 1.45x over-pull.
    const gxRaw = (degX) => cx + (degX - aimYaw) * pxPerDeg;
    const gyRaw = (degY) => cy + (degY - aimPitch) * pxPerDeg;

    ctx.clearRect(0, 0, w, h);

    // Subtle range wall grid moving WITH the camera
    ctx.strokeStyle = "rgba(255,255,255,0.045)";
    ctx.lineWidth = 1;
    const step = pxPerDeg * 2;
    const ox0 = wx(0);
    const oy0 = wy(0);
    const startX = ((ox0 % step) + step) % step;
    const startY = ((oy0 % step) + step) % step;
    for (let x = startX; x < w; x += step) {
      ctx.beginPath(); ctx.moveTo(x, 0); ctx.lineTo(x, h); ctx.stroke();
    }
    for (let y = startY; y < h; y += step) {
      ctx.beginPath(); ctx.moveTo(0, y); ctx.lineTo(w, y); ctx.stroke();
    }

    // Anchor Ghost Guide to the player's chosen starting aim point (head, chest, or custom)
    const anchorYaw = (firing || impacts.length > 0) ? sprayStartYaw : (locked ? aimYaw : 0);
    const anchorPitch = (firing || impacts.length > 0) ? sprayStartPitch : (locked ? aimPitch : 0);

    // Ideal compensation guide anchored to starting aim point (faint dashed path)
    if (state.sprayGhostGuide && comp?.pts?.length) {
      ctx.save();
      ctx.strokeStyle = "rgba(56, 189, 248, 0.25)";
      ctx.lineWidth = 1.5;
      ctx.setLineDash([4, 4]);
      ctx.beginPath();
      comp.pts.forEach((p, idx) => {
        const gx = gxRaw(anchorYaw + p.ideal_horiz);
        const gy = gyRaw(anchorPitch + p.ideal_down);
        if (idx === 0) ctx.moveTo(gx, gy);
        else ctx.lineTo(gx, gy);
      });
      ctx.stroke();
      ctx.restore();
    }

    // Scaled enemy torso + head silhouette moving in world space
    const tx = wx(0);
    const ty = wy(0);
    const rNear = nearRadiusDeg * pxPerDeg;
    const rHit = hitRadiusDeg * pxPerDeg;
    ctx.save();
    ctx.fillStyle = "rgba(16, 185, 129, 0.08)";
    ctx.strokeStyle = "rgba(16, 185, 129, 0.38)";
    ctx.lineWidth = 1.2;
    const headR = Math.max(3, rHit * 0.42);
    const torsoW = rHit * 1.9;
    const torsoH = rHit * 3.1;
    ctx.beginPath();
    ctx.arc(tx, ty - rHit * 1.15, headR, 0, Math.PI * 2);
    ctx.fill(); ctx.stroke();
    ctx.beginPath();
    ctx.roundRect(tx - torsoW / 2, ty - rHit * 0.65, torsoW, torsoH, Math.min(8, rHit * 0.4));
    ctx.fill(); ctx.stroke();
    ctx.restore();

    // Target rings around bullseye (world origin)
    ctx.beginPath();
    ctx.arc(tx, ty, rNear, 0, Math.PI * 2);
    ctx.strokeStyle = "rgba(245, 158, 11, 0.25)";
    ctx.lineWidth = 1.2;
    ctx.stroke();

    ctx.beginPath();
    ctx.arc(tx, ty, rHit, 0, Math.PI * 2);
    ctx.fillStyle = "rgba(16, 185, 129, 0.10)";
    ctx.fill();
    ctx.strokeStyle = "rgba(16, 185, 129, 0.6)";
    ctx.lineWidth = 1.5;
    ctx.stroke();

    // Center bullseye dot
    ctx.beginPath();
    ctx.arc(tx, ty, 2.5, 0, Math.PI * 2);
    ctx.fillStyle = "rgba(255,255,255,0.45)";
    ctx.fill();

    // Ghost pull-target dot anchored to the player's starting aim point
    const guideIdx = Math.min(bulletIdx, pat.pts.length - 1);
    if (state.sprayGhostGuide && pat.pts[guideIdx]) {
      const [wyDeg, wpDeg] = pat.pts[guideIdx];
      const gx = gxRaw(anchorYaw - wyDeg);
      const gy = gyRaw(anchorPitch + wpDeg);
      ctx.beginPath();
      ctx.arc(gx, gy, 7.5, 0, Math.PI * 2);
      ctx.fillStyle = "rgba(245, 158, 11, 0.18)";
      ctx.fill();
      ctx.strokeStyle = "#F59E0B";
      ctx.lineWidth = 2;
      ctx.stroke();
    }

    // Bullet impacts anchored to the wall (world space!)
    for (const imp of impacts) {
      const ix = wx(imp.xDeg);
      const iy = wy(imp.yDeg);
      ctx.beginPath();
      ctx.arc(ix, iy, 3.6, 0, Math.PI * 2);
      ctx.fillStyle = imp.headshot ? "#38BDF8" : imp.hit ? "#10B981" : imp.near ? "#F59E0B" : "#EF4444";
      ctx.fill();
    }

    // Real synced CS2 crosshair locked to screen center (or Follow Recoil offset)
    const curRecoil = bulletIdx > 0 ? pat.pts[Math.min(bulletIdx - 1, pat.pts.length - 1)] : [0, 0];
    const chX = cx + (state.sprayFollowRecoil ? (curRecoil[0] - viewPunchYaw) * pxPerDeg : 0);
    const chY = cy + (state.sprayFollowRecoil ? (-curRecoil[1] + viewPunchPitch) * pxPerDeg : 0);
    const chLen = Math.max(4, Math.round((cfg.ch_size ?? 2.5) * 3.0));
    const chGap = Math.max(1, Math.round(4 + (cfg.ch_gap ?? -2.0) * 1.1 + recoilKick * 2.2));
    const chThick = Math.max(1.2, (cfg.ch_thick ?? 1.0) * 1.5);
    const chCol = `rgb(${cfg.ch_r ?? 56},${cfg.ch_g ?? 189},${cfg.ch_b ?? 248})`;

    if (cfg.ch_outline !== false) {
      ctx.strokeStyle = "rgba(0,0,0,0.85)";
      ctx.lineWidth = chThick + 2;
      ctx.beginPath();
      ctx.moveTo(chX - chGap - chLen, chY); ctx.lineTo(chX - chGap, chY);
      ctx.moveTo(chX + chGap, chY); ctx.lineTo(chX + chGap + chLen, chY);
      ctx.moveTo(chX, chY - chGap - chLen); ctx.lineTo(chX, chY - chGap);
      ctx.moveTo(chX, chY + chGap); ctx.lineTo(chX, chY + chGap + chLen);
      ctx.stroke();
    }
    ctx.strokeStyle = chCol;
    ctx.lineWidth = chThick;
    ctx.beginPath();
    ctx.moveTo(chX - chGap - chLen, chY); ctx.lineTo(chX - chGap, chY);
    ctx.moveTo(chX + chGap, chY); ctx.lineTo(chX + chGap + chLen, chY);
    ctx.moveTo(chX, chY - chGap - chLen); ctx.lineTo(chX, chY - chGap);
    ctx.moveTo(chX, chY + chGap); ctx.lineTo(chX, chY + chGap + chLen);
    ctx.stroke();
    if (cfg.ch_dot) {
      ctx.fillStyle = chCol;
      ctx.fillRect(chX - chThick / 2, chY - chThick / 2, chThick, chThick);
    }

    // Subtle muzzle kick vignette flash
    if (recoilKick > 0.35) {
      ctx.fillStyle = `rgba(245, 158, 11, ${(recoilKick - 0.35) * 0.045})`;
      ctx.fillRect(0, 0, w, h);
    }

    // HUD counter inside canvas
    ctx.fillStyle = "rgba(232,236,243,0.75)";
    ctx.font = "600 11px 'JetBrains Mono', monospace";
    ctx.fillText(`AMMO ${Math.max(0, pat.pts.length - bulletIdx)}/${pat.pts.length} · ${distM}m`, 12, 20);
    if (locked) {
      ctx.fillStyle = "rgba(16,185,129,0.85)";
      ctx.fillText("RAW LOCKED · ESC TO EXIT", w - 178, 20);
    }

    rafId = requestAnimationFrame(draw);
  };
  rafId = requestAnimationFrame(draw);

  const onPointerLockChange = () => {
    locked = document.pointerLockElement === canvas;
    overlay?.classList.toggle("hidden", locked);
    if (!locked) firing = false;
  };

  const onMouseMove = (e) => {
    if (!locked) return;
    const sens = Math.max(0.05, parseFloat(wrap.querySelector("#inp-spray-sens")?.value || cfg.sensitivity) || 1.0);
    const yawDeg = (e.movementX || 0) * sens * (cfg.m_yaw || 0.022);
    const pitchDeg = (e.movementY || 0) * sens * (cfg.m_pitch || 0.022);
    aimYaw = Math.max(-18, Math.min(18, aimYaw + yawDeg));
    aimPitch = Math.max(-10, Math.min(20, aimPitch + pitchDeg));
  };

  const onMouseDown = (e) => {
    if (e.button !== 0) return;
    if (isSprayAudioEnabled()) ensureSprayAudioContext();
    if (!locked) {
      try {
        const res = canvas.requestPointerLock({ unadjustedMovement: true });
        if (res && typeof res.catch === "function") res.catch(() => canvas.requestPointerLock());
      } catch {
        try { canvas.requestPointerLock(); } catch {}
      }
      return;
    }
    bulletIdx = 0;
    sprayStartYaw = aimYaw;
    sprayStartPitch = aimPitch;
    impacts = [];
    firing = true;
    lastShotTime = performance.now();
    fireBullet();
  };

  const onMouseUp = (e) => {
    if (e.button === 0 && firing) {
      firing = false;
      updateHud();
    }
  };

  document.addEventListener("pointerlockchange", onPointerLockChange);
  document.addEventListener("mousemove", onMouseMove);
  canvas.addEventListener("mousedown", onMouseDown);
  window.addEventListener("mouseup", onMouseUp);
  window.addEventListener("resize", resize);

  _cleanupSprayTrainer = () => {
    cancelAnimationFrame(rafId);
    document.removeEventListener("pointerlockchange", onPointerLockChange);
    document.removeEventListener("mousemove", onMouseMove);
    window.removeEventListener("mouseup", onMouseUp);
    window.removeEventListener("resize", resize);
    if (document.pointerLockElement === canvas) {
      try { document.exitPointerLock(); } catch {}
    }
    _cleanupSprayTrainer = null;
  };

  wrap.querySelectorAll("[data-spray-mode]").forEach((btn) => {
    btn.addEventListener("click", () => {
      state.coachSprayMode = btn.dataset.sprayMode;
      renderCoachSpray();
    });
  });
  wrap.querySelectorAll("[data-spray-wpn]").forEach((btn) => {
    btn.addEventListener("click", () => {
      state.coachSprayWeapon = btn.dataset.sprayWpn;
      state.sprayContextLabel = null;
      renderCoachSpray();
    });
  });
  wrap.querySelectorAll("[data-spray-dist]").forEach((btn) => {
    btn.addEventListener("click", () => {
      state.sprayDistM = parseInt(btn.dataset.sprayDist, 10) || 16;
      state.sprayContextLabel = null;
      renderCoachSpray();
    });
  });
  wrap.querySelectorAll("[data-train-sug-wpn]").forEach((btn) => {
    btn.addEventListener("click", () => {
      state.coachSprayWeapon = btn.dataset.trainSugWpn;
      state.sprayDistM = parseInt(btn.dataset.trainSugDist, 10) || 16;
      state.sprayContextLabel = btn.dataset.trainSugLbl || null;
      renderCoachSpray();
    });
  });
  wrap.querySelector("#inp-spray-sens")?.addEventListener("change", (e) => {
    const v = parseFloat(e.target.value);
    if (Number.isFinite(v) && v >= 0.05 && v <= 20) {
      state.cs2MouseCfg = { ...cfg, sensitivity: v };
    }
  });
  wrap.querySelector("#btn-spray-ghost")?.addEventListener("click", () => {
    state.sprayGhostGuide = !state.sprayGhostGuide;
    renderCoachSpray();
  });
  wrap.querySelector("#btn-spray-follow")?.addEventListener("click", () => {
    state.sprayFollowRecoil = !state.sprayFollowRecoil;
    renderCoachSpray();
  });
  wrap.querySelector("#btn-spray-audio")?.addEventListener("click", (e) => {
    const next = setSprayAudioEnabled(!isSprayAudioEnabled());
    const btn = e.currentTarget;
    btn.classList.toggle("btn-sib-active", next);
    btn.setAttribute("aria-pressed", next ? "true" : "false");
    btn.textContent = next ? "Audio: On" : "Audio: Off";
    if (next) {
      ensureSprayAudioContext();
      playSprayShotTick(1);
    }
  });
  wrap.querySelector("#btn-spray-reset")?.addEventListener("click", resetSpray);
}

// ==================== COUNTER-STRAFE TRAINER ====================

const SV_FRICTION = 5.2;
const SV_STOPSPEED = 80;
const SV_ACCELERATE = 5.5;
const STRAFE_ACC_THRESHOLD = 0.34;
const STRAFE_FIXED_DT = 1 / 64;

const STRAFE_WEAPON_SPEEDS = {
  ak47: 215,
  m4a1_silencer: 225,
  m4a1: 225,
  galilar: 215,
  famas: 220,
  aug: 220,
  sg556: 210,
  mp9: 240,
  mac10: 240,
  mp7: 220,
  ump45: 230,
  p90: 230,
  knife_250: 250,
};

function getStrafeMaxSpeed(weaponKey) {
  return STRAFE_WEAPON_SPEEDS[String(weaponKey || "").toLowerCase()] || 215;
}

function isStrafeAccurate(velocity, maxSpeed) {
  if (!maxSpeed || maxSpeed <= 0) return true;
  return Math.abs(velocity) <= maxSpeed * STRAFE_ACC_THRESHOLD + 1e-9;
}

function stepCounterStrafe(vel, wishDir, maxSpeed, dt, opts) {
  const friction = opts?.friction ?? SV_FRICTION;
  const stopSpeed = opts?.stopSpeed ?? SV_STOPSPEED;
  const accelerate = opts?.accelerate ?? SV_ACCELERATE;
  const stepDt = Math.max(0, Math.min(0.05, Number(dt) || 0));
  if (stepDt === 0) return vel;

  let v = Number(vel) || 0;
  const speed = Math.abs(v);
  if (speed > 0.1) {
    const control = speed < stopSpeed ? stopSpeed : speed;
    const drop = control * friction * stepDt;
    const newSpeed = Math.max(0, speed - drop);
    v = (v / speed) * newSpeed;
  } else {
    v = 0;
  }

  const dir = wishDir > 0 ? 1 : wishDir < 0 ? -1 : 0;
  if (dir !== 0 && maxSpeed > 0) {
    const currentSpeed = v * dir;
    const addSpeed = maxSpeed - currentSpeed;
    if (addSpeed > 0) {
      const accelSpeed = Math.min(addSpeed, accelerate * stepDt * maxSpeed);
      v += dir * accelSpeed;
    }
  }
  return Math.abs(v) < 0.05 && dir === 0 ? 0 : v;
}

function createStrafeTracker() {
  return {
    left: false,
    right: false,
    vel: 0,
    moveDir: 0,
    releaseTime: null,
    overlapDir: 0,
    overlapTime: null,
    lastCycle: null,
  };
}

function strafeWishDir(t) {
  if (t.left && !t.right) return -1;
  if (t.right && !t.left) return 1;
  return 0;
}

function strafeKeyEvent(t, code, isDown, now) {
  if (code !== "KeyA" && code !== "KeyD") return false;
  const side = code === "KeyA" ? "left" : "right";
  const dir = code === "KeyA" ? -1 : 1;
  if (t[side] === isDown) return false;

  const prevWish = strafeWishDir(t);
  t[side] = isDown;

  if (isDown) {
    if (prevWish === 0) {
      if (t.moveDir !== 0 && dir === -t.moveDir && t.releaseTime != null) {
        const deltaMs = Math.round(now - t.releaseTime);
        t.lastCycle = deltaMs <= 1500 ? { deltaMs, ts: now } : null;
      } else {
        t.lastCycle = null;
      }
      t.moveDir = dir;
      t.releaseTime = null;
      t.overlapDir = 0;
      t.overlapTime = null;
    } else if (dir === -prevWish) {
      // Opposite key pressed while original key is still held (early overlap)
      t.overlapDir = prevWish;
      t.overlapTime = now;
      t.releaseTime = null;
      t.lastCycle = null;
    }
  } else if (t.overlapDir !== 0) {
    if (dir === t.overlapDir) {
      const deltaMs = Math.round(t.overlapTime - now);
      t.lastCycle = Math.abs(deltaMs) <= 1500 ? { deltaMs, ts: now } : null;
      t.moveDir = -dir;
    }
    t.overlapDir = 0;
    t.overlapTime = null;
    t.releaseTime = null;
  } else if (t.moveDir === dir) {
    if (t.lastCycle && now - t.lastCycle.ts > 160) t.lastCycle = null;
    t.releaseTime = now;
  }
  return true;
}

function strafeClearKeys(t, now) {
  const changed = t.left || t.right;
  if (changed && t.moveDir !== 0 && t.releaseTime == null && t.overlapDir === 0) {
    t.releaseTime = now;
  }
  t.left = false;
  t.right = false;
  t.overlapDir = 0;
  t.overlapTime = null;
  return changed;
}

function strafeRecordShot(t, maxSpeed, now) {
  const speed = Math.abs(t.vel);
  const pct = maxSpeed > 0 ? (speed / maxSpeed) * 100 : 0;
  const accurate = isStrafeAccurate(speed, maxSpeed);
  let deltaMs = null;
  let kind = "idle";
  let timingText = "Idle";

  if (t.left && t.right) {
    kind = "simultaneous";
    timingText = "Overlap (A+D)";
  } else if (t.lastCycle && now - t.lastCycle.ts <= 1500) {
    deltaMs = t.lastCycle.deltaMs;
    kind = deltaMs < 0 ? "overlap" : deltaMs === 0 ? "exact" : "counter";
    timingText = deltaMs < 0 ? `${deltaMs} ms (overlap)` : deltaMs === 0 ? "0 ms (exact)" : `${deltaMs} ms`;
  } else if ((t.left || t.right) && speed > 0.1) {
    kind = "no_tap";
    timingText = "No counter-tap";
  } else if (t.releaseTime != null && now - t.releaseTime <= 2000) {
    kind = "no_tap";
    timingText = "Coast (no tap)";
  }

  t.lastCycle = null;
  if (!t.left && !t.right) t.releaseTime = null;

  return { speed, pct, accurate, deltaMs, kind, timingText, maxSpeed, ts: now };
}

function buildStrafeSparklineSvg(shots) {
  const recent = (shots || []).slice(-10);
  const w = 260;
  const h = 72;
  const padX = 10;
  const padTop = 8;
  const padBot = 14;
  const plotH = h - padTop - padBot;
  const threshY = padTop + plotH * (1 - STRAFE_ACC_THRESHOLD);
  const slotW = (w - padX * 2) / 10;
  const barW = Math.max(10, slotW - 6);

  const slots = [];
  for (let i = 0; i < 10; i++) {
    const s = recent[i];
    const x = padX + i * slotW + (slotW - barW) / 2;
    if (!s) {
      slots.push(`<rect x="${x.toFixed(1)}" y="${(padTop + plotH - 3).toFixed(1)}" width="${barW.toFixed(1)}" height="3" rx="1" fill="rgba(255,255,255,0.08)"/>`);
      continue;
    }
    const clampedPct = Math.max(0, Math.min(100, s.pct));
    const bh = Math.max(3, (clampedPct / 100) * plotH);
    const by = padTop + plotH - bh;
    const fill = s.accurate ? "#10B981" : "#EF4444";
    const lbl = `${Math.round(s.speed)} u/s (${s.pct.toFixed(0)}%) · ${s.timingText}`;
    slots.push(
      `<g><title>${esc(lbl)}</title>` +
      `<rect x="${x.toFixed(1)}" y="${by.toFixed(1)}" width="${barW.toFixed(1)}" height="${bh.toFixed(1)}" rx="2" fill="${fill}" fill-opacity="0.88"/>` +
      `<text x="${(x + barW / 2).toFixed(1)}" y="${(h - 2).toFixed(1)}" text-anchor="middle" font-size="8" fill="#8792A4" font-family="JetBrains Mono, monospace">${Math.round(s.pct)}</text></g>`
    );
  }

  return `<svg class="spray-strafe-spark" viewBox="0 0 ${w} ${h}" role="img" aria-label="Last 10 counter-strafe shots as percent of max speed">
    <line x1="${padX}" y1="${threshY.toFixed(1)}" x2="${w - padX}" y2="${threshY.toFixed(1)}" stroke="rgba(16,185,129,0.75)" stroke-width="1" stroke-dasharray="3 3"/>
    <text x="${w - padX}" y="${(threshY - 2.5).toFixed(1)}" text-anchor="end" font-size="7.5" fill="#10B981" font-family="JetBrains Mono, monospace">34%</text>
    ${slots.join("")}
  </svg>`;
}

function renderCounterStrafe(wrap) {
  if (!state.strafeStats) {
    state.strafeStats = { shots: [], currentStreak: 0, bestStreak: 0 };
  }
  const stats = state.strafeStats;
  const speedKey = state.strafeWeaponKey && STRAFE_WEAPON_SPEEDS[state.strafeWeaponKey]
    ? state.strafeWeaponKey
    : (state.coachSprayWeapon && STRAFE_WEAPON_SPEEDS[state.coachSprayWeapon] ? state.coachSprayWeapon : "ak47");
  state.strafeWeaponKey = speedKey;
  const maxSpeed = getStrafeMaxSpeed(speedKey);
  const accSpeed = Math.floor(maxSpeed * STRAFE_ACC_THRESHOLD);
  const audioOn = isSprayAudioEnabled();

  const speedOptions = Object.keys(STRAFE_WEAPON_SPEEDS).map((k) => {
    const lbl = k === "knife_250" ? "Knife / Max (250 u/s)" : `${IDEAL_SPRAY_PATTERNS[k]?.label || k} (${STRAFE_WEAPON_SPEEDS[k]} u/s)`;
    return `<option value="${esc(k)}"${k === speedKey ? " selected" : ""}>${esc(lbl)}</option>`;
  }).join("");

  const displayLabel = speedKey === "knife_250" ? "250 u/s Cap" : (IDEAL_SPRAY_PATTERNS[speedKey]?.label || speedKey);

  wrap.innerHTML = `
    <div class="spray-toolbar">
      <div class="bar-group">
        ${renderSprayModeSwitch("strafe")}
        <label class="meta-text" for="sel-strafe-wpn">Weapon speed
          <select id="sel-strafe-wpn" class="select spray-strafe-select">${speedOptions}</select>
        </label>
      </div>
      <div class="bar-group">
        <button class="btn btn-sm${audioOn ? " btn-sib-active" : ""}" id="btn-spray-audio" type="button" aria-pressed="${audioOn ? "true" : "false"}" title="Toggle synthesized shot click audio">${audioOn ? "Audio: On" : "Audio: Off"}</button>
        <button class="btn btn-sm" id="btn-strafe-reset" type="button">Reset</button>
      </div>
    </div>
    <div class="spray-strafe-grid">
      <div class="spray-strafe-stage" id="spray-strafe-stage" tabindex="0" aria-label="Counter-strafe shot area. Hold A or D, tap opposite key, and left-click to shoot.">
        <div class="spray-strafe-top">
          <div class="spray-strafe-keys">
            <span class="spray-keycap" id="cs-key-a">A</span>
            <span class="spray-keycap" id="cs-key-d">D</span>
          </div>
          <div class="spray-strafe-live">
            <span class="spray-strafe-vel mono" id="cs-live-vel">0 u/s · 0%</span>
            <span class="spray-strafe-badge is-ok" id="cs-live-badge">ACCURATE</span>
          </div>
        </div>
        <div class="spray-vel-meter">
          <div class="spray-vel-track">
            <div class="spray-vel-zone" style="left:33%;width:34%;"></div>
            <div class="spray-vel-center"></div>
            <div class="spray-vel-fill is-ok" id="cs-vel-fill" style="left:50%;width:0%;"></div>
            <div class="spray-vel-needle is-ok" id="cs-vel-needle" style="left:50%;"></div>
          </div>
          <div class="spray-vel-scale mono">
            <span style="left:0%;">-${maxSpeed}</span>
            <span class="spray-vel-ok-lbl" style="left:33%;">-${accSpeed}</span>
            <span style="left:50%;">0</span>
            <span class="spray-vel-ok-lbl" style="left:67%;">+${accSpeed}</span>
            <span style="left:100%;">+${maxSpeed}</span>
          </div>
        </div>
        <div class="spray-strafe-last" id="cs-last-shot">
          <span class="meta-text">Hold <strong>A</strong> or <strong>D</strong>, release &amp; tap opposite key, then Left-Click here to fire.</span>
        </div>
      </div>
      <div class="spray-practice-sidebar">
        <div class="coach-section-head" style="margin:0;padding-bottom:6px;">
          <strong class="section-title">${esc(displayLabel)} · Counter-Strafe</strong>
          <span class="meta-text mono">≤ ${accSpeed} u/s (34%)</span>
        </div>
        <div class="spray-stat-grid">
          <div class="spray-stat-box">
            <span class="spray-stat-k">Residual Speed</span>
            <span class="spray-stat-v mono" id="cs-stat-speed">—</span>
            <span class="meta-text" id="cs-stat-acc" style="font-size:11px;">No shots yet</span>
          </div>
          <div class="spray-stat-box">
            <span class="spray-stat-k">Release → Tap</span>
            <span class="spray-stat-v mono" id="cs-stat-tap">—</span>
            <span class="meta-text" id="cs-stat-kind" style="font-size:11px;">Aim for 0 to 80 ms</span>
          </div>
          <div class="spray-stat-box">
            <span class="spray-stat-k">Rolling Avg (10)</span>
            <span class="spray-stat-v mono" id="cs-stat-avg">—</span>
            <span class="meta-text mono" id="cs-stat-avg-tap" style="font-size:11px;">Tap: —</span>
          </div>
          <div class="spray-stat-box">
            <span class="spray-stat-k">Streak / Best</span>
            <span class="spray-stat-v mono" id="cs-stat-streak">${stats.currentStreak} / ${stats.bestStreak}</span>
            <span class="meta-text" id="cs-stat-total" style="font-size:11px;">${stats.shots.length} shot${stats.shots.length === 1 ? "" : "s"}</span>
          </div>
        </div>
        <div class="spray-stat-box">
          <div class="spray-strafe-spark-head">
            <span class="spray-stat-k">Last 10 Shots (% Max Speed)</span>
            <span class="meta-text mono" style="font-size:10.5px;">green ≤ 34%</span>
          </div>
          <div id="cs-spark-wrap">${buildStrafeSparklineSvg(stats.shots)}</div>
        </div>
        <div class="meta-text" style="font-size:11px;line-height:1.4;">
          <strong>Physics:</strong> <code>sv_friction ${SV_FRICTION}</code>, <code>sv_stopspeed ${SV_STOPSPEED}</code>, <code>sv_accelerate ${SV_ACCELERATE}</code> (64 Hz substeps).
        </div>
      </div>
    </div>`;

  const stage = wrap.querySelector("#spray-strafe-stage");
  const keyAEl = wrap.querySelector("#cs-key-a");
  const keyDEl = wrap.querySelector("#cs-key-d");
  const liveVelEl = wrap.querySelector("#cs-live-vel");
  const liveBadgeEl = wrap.querySelector("#cs-live-badge");
  const fillEl = wrap.querySelector("#cs-vel-fill");
  const needleEl = wrap.querySelector("#cs-vel-needle");
  const lastShotEl = wrap.querySelector("#cs-last-shot");
  const statSpeedEl = wrap.querySelector("#cs-stat-speed");
  const statAccEl = wrap.querySelector("#cs-stat-acc");
  const statTapEl = wrap.querySelector("#cs-stat-tap");
  const statKindEl = wrap.querySelector("#cs-stat-kind");
  const statAvgEl = wrap.querySelector("#cs-stat-avg");
  const statAvgTapEl = wrap.querySelector("#cs-stat-avg-tap");
  const statStreakEl = wrap.querySelector("#cs-stat-streak");
  const statTotalEl = wrap.querySelector("#cs-stat-total");
  const sparkWrapEl = wrap.querySelector("#cs-spark-wrap");

  const tracker = createStrafeTracker();
  let rafId = 0;
  let lastFrame = 0;
  let accum = 0;

  const isModeActive = () =>
    state.coachSprayMode === "strafe" && (state.activeTab === undefined || state.activeTab === "mechanics") && !document.hidden;

  const isEditable = (el) => {
    if (!el) return false;
    const tag = el.tagName;
    return tag === "INPUT" || tag === "TEXTAREA" || tag === "SELECT" || Boolean(el.isContentEditable);
  };

  const renderLive = () => {
    const speed = Math.abs(tracker.vel);
    const pct = maxSpeed > 0 ? Math.min(100, (speed / maxSpeed) * 100) : 0;
    const acc = isStrafeAccurate(speed, maxSpeed);
    const norm = maxSpeed > 0 ? Math.max(-1, Math.min(1, tracker.vel / maxSpeed)) : 0;
    const leftPct = norm < 0 ? 50 + norm * 50 : 50;
    const widthPct = Math.abs(norm) * 50;
    const needlePct = 50 + norm * 50;

    keyAEl?.classList.toggle("active", tracker.left);
    keyDEl?.classList.toggle("active", tracker.right);
    if (liveVelEl) liveVelEl.textContent = `${Math.round(speed)} u/s · ${pct.toFixed(0)}%`;
    if (liveBadgeEl) {
      liveBadgeEl.textContent = acc ? "ACCURATE" : "MOVING";
      liveBadgeEl.classList.toggle("is-ok", acc);
      liveBadgeEl.classList.toggle("is-err", !acc);
    }
    if (fillEl) {
      fillEl.style.left = `${leftPct.toFixed(2)}%`;
      fillEl.style.width = `${widthPct.toFixed(2)}%`;
      fillEl.classList.toggle("is-ok", acc);
      fillEl.classList.toggle("is-err", !acc);
    }
    if (needleEl) {
      needleEl.style.left = `${needlePct.toFixed(2)}%`;
      needleEl.classList.toggle("is-ok", acc);
      needleEl.classList.toggle("is-err", !acc);
    }
  };

  const renderStats = () => {
    const shots = stats.shots;
    const last = shots.length ? shots[shots.length - 1] : null;
    if (statSpeedEl) {
      statSpeedEl.textContent = last ? `${Math.round(last.speed)} u/s` : "—";
      statSpeedEl.style.color = last ? (last.accurate ? "var(--ok)" : "var(--err)") : "";
    }
    if (statAccEl) {
      statAccEl.textContent = last
        ? `${last.pct.toFixed(1)}% · ${last.accurate ? "Accurate" : "Inaccurate"}`
        : "No shots yet";
    }
    if (statTapEl) statTapEl.textContent = last ? last.timingText : "—";
    if (statKindEl) {
      statKindEl.textContent = !last
        ? "Aim for 0 to 80 ms"
        : last.kind === "counter"
          ? "Release to opposite tap"
          : last.kind === "overlap"
            ? "Opposite pressed early"
            : last.kind === "exact"
              ? "Same-frame swap"
              : last.kind === "simultaneous"
                ? "A and D held together"
                : last.kind === "no_tap"
                  ? "Tap opposite key to stop"
                  : "Stationary shot";
    }
    const recent = shots.slice(-10);
    if (recent.length) {
      const avgSpeed = recent.reduce((s, x) => s + x.speed, 0) / recent.length;
      const avgPct = recent.reduce((s, x) => s + x.pct, 0) / recent.length;
      const timed = recent.filter((x) => x.deltaMs != null);
      const avgTap = timed.length ? timed.reduce((s, x) => s + x.deltaMs, 0) / timed.length : null;
      if (statAvgEl) statAvgEl.textContent = `${Math.round(avgSpeed)} u/s`;
      if (statAvgTapEl) statAvgTapEl.textContent = `${avgPct.toFixed(0)}% · Tap: ${avgTap != null ? `${Math.round(avgTap)} ms` : "—"}`;
    } else {
      if (statAvgEl) statAvgEl.textContent = "—";
      if (statAvgTapEl) statAvgTapEl.textContent = "Tap: —";
    }
    if (statStreakEl) statStreakEl.textContent = `${stats.currentStreak} / ${stats.bestStreak}`;
    if (statTotalEl) statTotalEl.textContent = `${shots.length} shot${shots.length === 1 ? "" : "s"}`;
    if (sparkWrapEl) sparkWrapEl.innerHTML = buildStrafeSparklineSvg(shots);
    if (lastShotEl) {
      if (!last) {
        lastShotEl.innerHTML = `<span class="meta-text">Hold <strong>A</strong> or <strong>D</strong>, release &amp; tap opposite key, then Left-Click here to fire.</span>`;
      } else {
        const badgeCls = last.accurate ? "is-ok" : "is-err";
        lastShotEl.innerHTML = `<span class="spray-strafe-badge ${badgeCls}">${last.accurate ? "ACCURATE" : "INACCURATE"}</span>` +
          `<span class="mono"><strong>${Math.round(last.speed)} u/s</strong> (${last.pct.toFixed(1)}%)</span>` +
          `<span class="meta-text mono">${esc(last.timingText)}</span>`;
      }
    }
  };

  const stopLoop = () => {
    if (rafId) {
      cancelAnimationFrame(rafId);
      rafId = 0;
    }
  };

  const tick = (now) => {
    if (!isModeActive()) {
      stopLoop();
      return;
    }
    const dt = lastFrame ? Math.min(0.05, Math.max(0, (now - lastFrame) / 1000)) : STRAFE_FIXED_DT;
    lastFrame = now;
    accum += dt;
    const wish = strafeWishDir(tracker);
    while (accum >= STRAFE_FIXED_DT) {
      tracker.vel = stepCounterStrafe(tracker.vel, wish, maxSpeed, STRAFE_FIXED_DT);
      accum -= STRAFE_FIXED_DT;
    }
    renderLive();
    if (tracker.vel === 0 && wish === 0) {
      accum = 0;
      stopLoop();
      return;
    }
    rafId = requestAnimationFrame(tick);
  };

  const ensureLoop = () => {
    if (rafId || !isModeActive()) return;
    lastFrame = performance.now();
    rafId = requestAnimationFrame(tick);
  };

  const onKeyDown = (e) => {
    if (!isModeActive() || e.repeat || e.ctrlKey || e.metaKey || e.altKey) return;
    if (isEditable(e.target) || isEditable(document.activeElement)) return;
    if (strafeKeyEvent(tracker, e.code, true, performance.now())) {
      renderLive();
      ensureLoop();
    }
  };

  const onKeyUp = (e) => {
    if (!isModeActive()) return;
    if (strafeKeyEvent(tracker, e.code, false, performance.now())) {
      renderLive();
      ensureLoop();
    }
  };

  const releaseAllKeys = () => {
    if (strafeClearKeys(tracker, performance.now())) {
      renderLive();
      if (tracker.vel !== 0) ensureLoop();
    }
  };

  const onVisibilityChange = () => {
    if (document.hidden) {
      stopLoop();
      strafeClearKeys(tracker, performance.now());
      tracker.vel = 0;
      tracker.moveDir = 0;
      tracker.releaseTime = null;
      tracker.lastCycle = null;
      accum = 0;
      renderLive();
    }
  };

  const onStageMouseDown = (e) => {
    if (e.button !== 0 || !isModeActive()) return;
    stage?.focus();
    const rec = strafeRecordShot(tracker, maxSpeed, performance.now());
    stats.shots.push(rec);
    if (stats.shots.length > 200) stats.shots.shift();
    if (rec.accurate) {
      stats.currentStreak++;
      if (stats.currentStreak > stats.bestStreak) stats.bestStreak = stats.currentStreak;
    } else {
      stats.currentStreak = 0;
    }
    playSprayShotTick(1);
    renderStats();
  };

  renderLive();
  renderStats();

  wrap.querySelectorAll("[data-spray-mode]").forEach((btn) => {
    btn.addEventListener("click", () => {
      state.coachSprayMode = btn.dataset.sprayMode;
      renderCoachSpray();
    });
  });
  wrap.querySelector("#sel-strafe-wpn")?.addEventListener("change", (e) => {
    const val = e.target.value;
    state.strafeWeaponKey = val;
    if (IDEAL_SPRAY_PATTERNS[val]) state.coachSprayWeapon = val;
    renderCoachSpray();
  });
  wrap.querySelector("#btn-spray-audio")?.addEventListener("click", (e) => {
    const next = setSprayAudioEnabled(!isSprayAudioEnabled());
    const btn = e.currentTarget;
    btn.classList.toggle("btn-sib-active", next);
    btn.setAttribute("aria-pressed", next ? "true" : "false");
    btn.textContent = next ? "Audio: On" : "Audio: Off";
    if (next) {
      ensureSprayAudioContext();
      playSprayShotTick(1);
    }
  });
  wrap.querySelector("#btn-strafe-reset")?.addEventListener("click", () => {
    stopLoop();
    strafeClearKeys(tracker, performance.now());
    stats.shots = [];
    stats.currentStreak = 0;
    stats.bestStreak = 0;
    tracker.vel = 0;
    tracker.moveDir = 0;
    tracker.releaseTime = null;
    tracker.overlapDir = 0;
    tracker.overlapTime = null;
    tracker.lastCycle = null;
    renderLive();
    renderStats();
  });

  if (state.activeTab === undefined || state.activeTab === "mechanics") {
    window.addEventListener("keydown", onKeyDown);
    window.addEventListener("keyup", onKeyUp);
    window.addEventListener("blur", releaseAllKeys);
    document.addEventListener("visibilitychange", onVisibilityChange);
    stage?.addEventListener("mousedown", onStageMouseDown);

    _cleanupSprayTrainer = () => {
      stopLoop();
      strafeClearKeys(tracker, performance.now());
      window.removeEventListener("keydown", onKeyDown);
      window.removeEventListener("keyup", onKeyUp);
      window.removeEventListener("blur", releaseAllKeys);
      document.removeEventListener("visibilitychange", onVisibilityChange);
      stage?.removeEventListener("mousedown", onStageMouseDown);
      _cleanupSprayTrainer = null;
    };
  }
}
