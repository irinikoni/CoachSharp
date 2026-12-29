import test from "node:test";
import assert from "node:assert/strict";
import fs from "node:fs";
import vm from "node:vm";

const source = fs.readFileSync(new URL("../../src/CoachSharp.App/wwwroot/js/look.js", import.meta.url), "utf8");

function load(saved = {}) {
  const props = new Map(), store = new Map(Object.entries(saved));
  const root = { dataset: {}, style: { setProperty: (k, v) => props.set(k, v), removeProperty: (k) => props.delete(k) } };
  const context = vm.createContext({
    document: { documentElement: root, addEventListener() {}, getElementById: () => null, querySelector: () => null },
    localStorage: { getItem: (k) => store.get(k) ?? null, setItem: (k, v) => store.set(k, v) },
  });
  vm.runInContext(`${source}\nglobalThis.api = { LOOKS, buildPalette, contrast, setLook, currentLook, customLook };`, context);
  return { ...context.api, root, props, store };
}

function assertReadable(bg, accent, { buildPalette, contrast }) {
  const p = buildPalette(bg, accent), at = `${bg} with ${accent}`;
  for (const value of Object.values(p)) assert.match(value, /^#[0-9A-F]{6}$/, at);
  for (const back of ["--bg-page", "--bg-top", "--bg-row", "--bg-hover", "--bg-field"]) {
    for (const ink of ["--head", "--text", "--muted", "--accent"]) assert.ok(contrast(p[ink], p[back]) >= 4.5, `${ink} on ${back}, ${at}: ${contrast(p[ink], p[back]).toFixed(2)}`);
  }
  assert.ok(contrast(p["--head"], p["--bg-btn"]) >= 4.5, `button text, ${at}`);
  assert.ok(contrast(p["--on-accent"], p["--accent"]) >= 4.5, `text on the accent, ${at}`);
  assert.ok(contrast("#FFFFFF", p["--pick"]) >= 4.5, `chosen row, ${at}`);
}

test("every ready-made colourway is readable", () => {
  const app = load();
  for (const look of app.LOOKS) if (look.bg) assertReadable(look.bg, look.accent, app);
});

test("any custom choice stays readable, also white, black and one colour on itself", () => {
  const app = load(), steps = ["00", "40", "80", "C0", "FF"], colours = steps.flatMap((r) => steps.flatMap((g) => steps.map((b) => `#${r}${g}${b}`)));
  colours.forEach((bg, i) => { assertReadable(bg, bg, app); for (const j of [7, 31, 62, 101]) assertReadable(bg, colours[(i + j) % colours.length], app); });
});

test("custom colours start from the current ones, and going back to Library removes them", () => {
  const app = load({ look: "steam" });
  assert.equal(app.root.dataset.look, "plain");
  app.setLook("custom");
  assert.equal(app.customLook().bg, "#1B2838");
  assert.ok(app.props.size > 0);
  app.setLook("library");
  assert.equal(app.root.dataset.look, "library");
  assert.equal(app.props.size, 0);
});

test("saved nonsense falls back to the standard look", () => {
  assert.equal(load({ look: "nope" }).currentLook(), "library");
  assert.equal(load({ look: "custom", lookCustom: '{"bg":"red;}","accent":1}' }).customLook(), null);
});
