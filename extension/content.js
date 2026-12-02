(() => {
  // Reconnecting after an extension update must replace a stale observer without
  // duplicating messages or requiring the user to reload the lounge.
  try { globalThis.__ekkkMixerObserver?.dispose(); } catch { /* An invalidated extension context may already be gone. */ }
  let root = null, rows = new WeakSet(), observer = null, counter = 0;
  const session = crypto.randomUUID();
  const room = location.origin + location.pathname;
  function consume(row) {
    if (rows.has(row)) return;
    rows.add(row);
    const message = EkkkAdapter.parseRow(row, room, `${session}:${++counter}`);
    if (message) chrome.runtime.sendMessage({ type: 'chat', message }).catch(() => {});
  }
  function attach() {
    const next = document.querySelector(EkkkAdapter.rootSelector);
    if (next === root) return;
    observer?.disconnect(); root = next; rows = new WeakSet();
    if (!root) return;
    // Every existing row is a baseline, including a replacement log after reconnect.
    root.querySelectorAll(EkkkAdapter.rowSelector).forEach(r => rows.add(r));
    observer = new MutationObserver(records => {
      const added = new Set();
      for (const record of records) for (const node of record.addedNodes)
        if (node.nodeType === 1 && node.parentElement === root && node.matches('.ml')) added.add(node);
      added.forEach(consume);
    });
    observer.observe(root, { childList: true });
  }
  const heartbeat = (message, sender, reply) => { if (message.type === 'ekkk-heartbeat') { attach();reply({ ok: true, root: !!root }); } };
  chrome.runtime.onMessage.addListener(heartbeat);
  // A cheap periodic root check tolerates lazy loading, popout return and room transitions.
  attach(); const timer = setInterval(attach, 1500);
  const dispose = () => { clearInterval(timer);observer?.disconnect();chrome.runtime.onMessage.removeListener?.(heartbeat);removeEventListener('pagehide',dispose); };
  globalThis.__ekkkMixerObserver = { dispose };
  addEventListener('pagehide',dispose);
})();
