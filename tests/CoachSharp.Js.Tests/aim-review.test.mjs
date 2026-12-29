import test from "node:test";
import assert from "node:assert/strict";
import fs from "node:fs";
import vm from "node:vm";

const src = fs.readFileSync(new URL("../../src/CoachSharp.App/wwwroot/js/aim-review.js", import.meta.url), "utf8");
const ctx = { module: { exports: {} }, esc: (s) => String(s).replace(/</g, "&lt;") };
vm.runInNewContext(`${src}\n;module.exports.renderAimReview = renderAimReview; module.exports.aimFightRow = aimFightRow;`, ctx);
const { aimDirection, aimShotText, aimPartOf, renderAimReview, aimFightRow } = ctx.module.exports;

// Same cases as AimReviewTests.Direction_FollowsTheBodyOutline
test("miss direction matches the C# rule", () => {
  for (const [x, y, dir] of [[0, 30, "on"], [13, 30, "on"], [13, 65, "right"], [-30, 50, "left"], [4, 90, "high"], [4, -9, "low"]])
    assert.equal(aimDirection(x, y), dir);
});

test("bullets are described in words", () => {
  assert.equal(aimShotText({ i: 1, h: 1, d: 100, x: 0, y: 66 }), "Head 100");
  assert.equal(aimShotText({ i: 5, h: 0, d: 0, x: 0, y: 95, c: "r" }), "Missed high");
  assert.equal(aimShotText({ i: 1, h: 0, d: 0, x: 0, y: 40, c: "m" }), "On target, but moving");
  assert.equal(aimPartOf(8), "chest");
});

test("old matches ask for a rescan, and enemy names are escaped", () => {
  assert.match(renderAimReview(null), /Read your demos again/);
  const row = aimFightRow({ r: 1, en: "<b>x", w: "ak47", ew: "awp", dm: 20, k: false, x: true, sh: [], ht: [{ h: 1, d: 440 }] }, 0);
  assert.ok(!row.includes("<b>"));
  assert.match(row, /No shot/);
  assert.match(row, /-100 HP/);
});
