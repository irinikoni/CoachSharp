// The Linux host injects bridge.js so the page sees the same window.chrome.webview as under WebView2.
import assert from "node:assert/strict";
import fs from "node:fs";
import test from "node:test";
import vm from "node:vm";

const source = fs.readFileSync(new URL("../../src/CoachSharp.Linux/bridge.js", import.meta.url), "utf8");

test("bridge carries messages both ways", () => {
  const posted = [];
  const window = { webkit: { messageHandlers: { host: { postMessage: (s) => posted.push(s) } } } };
  vm.runInNewContext(source, { window, document: { addEventListener: () => {} } });

  const received = [];
  window.chrome.webview.addEventListener("message", (e) => received.push(e.data));
  window.chrome.webview.postMessage({ id: "1", method: "coach.overview", args: {} });
  window.hostMessage({ type: "res", id: "1", ok: true });

  assert.deepEqual(posted.map((s) => JSON.parse(s).method), ["coach.overview"]);
  assert.equal(received[0].id, "1");
});
