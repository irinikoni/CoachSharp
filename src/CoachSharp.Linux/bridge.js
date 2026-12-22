// Runs before the page: gives it the window.chrome.webview it has under WebView2.
(() => {
  const listeners = [];
  window.chrome = window.chrome || {};
  window.chrome.webview = {
    postMessage: (message) => window.webkit.messageHandlers.host.postMessage(JSON.stringify(message)),
    addEventListener: (type, listener) => { if (type === "message") listeners.push(listener); },
  };
  window.hostMessage = (data) => listeners.forEach((listener) => listener({ data }));

  // The window has the system title bar, and there is no in-game overlay or tray on Linux.
  document.addEventListener("DOMContentLoaded", () => {
    const style = document.createElement("style");
    style.textContent = `
      #btn-win-tray, #btn-win-min, #btn-win-max, #btn-win-close,
      .live-controls-pane .settings-card:has(#btn-overlay-toggle),
      .setting-row:has(#ov-display-detail),
      .setting-row:has(#ov-hotkey-detail) { display: none !important; }`;
    document.head.appendChild(style);
  });
})();
