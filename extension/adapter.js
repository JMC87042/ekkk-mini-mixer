/* DOM evidence: https://ekkk.app/lounge/multi.js, inspected 2026-11-26.
 * Source logLine/fillLog/insertChatRow/whoAttr; no page JS injection or network interception.
 */
(() => {
  const excluded = '.old,.cap,.emo,.exm,.stk,.mdiv,[data-ekkk-mixer]';
  function parseRow(row, room, eventId, now = Date.now()) {
    if (!row.matches('.ml') || row.matches(excluded) || row.closest('[data-ekkk-mixer]')) return null;
    const author = row.querySelector(':scope > b'), body = row.querySelector(':scope > .mtx');
    if (!author || !body) return null;
    const nickname = author.textContent.trim().slice(0, 100);
    const text = (row.dataset.original || row.dataset.src || body.textContent).trim().slice(0, 2000);
    const timestamp = Number(row.dataset.at);
    if (!nickname || !text || !Number.isFinite(timestamp) || timestamp < now - 120000 || timestamp > now + 60000) return null;
    // data-u is an account UID; data-av is only a live avatar/session identifier.
    const userId = author.dataset.u ? `account:${author.dataset.u}` : author.dataset.av ? `session:${author.dataset.av}` : '';
    return { room, messageId: row.dataset.cid || '', userId, nickname, text, timestamp, eventId, isOwn: row.classList.contains('me') };
  }
  globalThis.EkkkAdapter = { parseRow, rootSelector: '#dock > .mlog', rowSelector: ':scope > .ml' };
})();
