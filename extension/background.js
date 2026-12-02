import { tickHiddenLounge } from './pump.js';
const endpoint = 'http://127.0.0.1:18764';
const alarmName = 'ekkk-reconnect';
let socket = null, socketKey = '', pumping = false, lastPump = 0;
let syncChain = Promise.resolve();
function validSource(url) {
  try { const u = new URL(url);return (u.origin === 'https://ekkk.app' && u.pathname.startsWith('/lounge/')) || (u.origin === endpoint && u.pathname === '/fixture'); }
  catch { return false; }
}
const status = text => chrome.storage.session.set({ lastStatus: text, lastAt: Date.now() });
async function ensureObserver(tabId) {
  try { return await chrome.tabs.sendMessage(tabId, { type: 'ekkk-heartbeat' }); }
  catch {
    await chrome.scripting.executeScript({target:{tabId},files:['adapter.js','content.js']});
    return await chrome.tabs.sendMessage(tabId, { type: 'ekkk-heartbeat' });
  }
}
async function checkKey(token) {
  let response;
  try { response=await fetch(endpoint+'/api/status',{headers:{'X-Ekkk-Token':token},signal:AbortSignal.timeout(5000)}); }
  catch { throw Error('앱에 접속할 수 없습니다. 믹서 실행 여부와 브라우저의 로컬 네트워크 허용을 확인하세요.'); }
  if(response.status===401)throw Error('연결 키가 다릅니다. 현재 실행 중인 믹서의 설정에서 키를 다시 복사하세요.');
  if(!response.ok)throw Error(`로컬 앱 응답 ${response.status}. 믹서를 종료 후 다시 실행하세요.`);
  const info=await response.json();
  if(!info.features?.includes('background-pulse-v1'))throw Error('앱이 이전 버전입니다. 새 전체 설치본을 적용하고 믹서를 다시 실행하세요.');
}
function closeSocket() {
  const old = socket;socket = null;socketKey = '';lastPump = 0;
  if (old && old.readyState < WebSocket.CLOSING) old.close();
}
async function restoreTab() {
  const { tabGuard } = await chrome.storage.local.get('tabGuard');
  if (tabGuard) {
    try { await chrome.tabs.update(tabGuard.tabId, { autoDiscardable: tabGuard.previous }); } catch {}
    await chrome.storage.local.remove('tabGuard');
  }
}
async function guardTab(tab) {
  const { tabGuard } = await chrome.storage.local.get('tabGuard');
  if (tabGuard && tabGuard.tabId !== tab.id) await restoreTab();
  if (!tabGuard || tabGuard.tabId !== tab.id)
    await chrome.storage.local.set({ tabGuard: { tabId: tab.id, previous: tab.autoDiscardable !== false } });
  if (tab.autoDiscardable !== false) await chrome.tabs.update(tab.id, { autoDiscardable: false });
}
async function pulse() {
  if (pumping || Date.now() - lastPump < 750) return;
  pumping = true;lastPump = Date.now();
  try {
    const { enabled, tabId } = await chrome.storage.local.get(['enabled', 'tabId']);
    if (!enabled || !Number.isInteger(tabId)) return;
    const tab = await chrome.tabs.get(tabId);
    if (!validSource(tab.url)) return;
    if (tab.discarded || tab.frozen) {
      await status('라운지 탭이 절전 중입니다. 브라우저의 항상 활성 사이트에 ekkk.app을 추가하세요.');return;
    }
    // Reattach a replaced root before the lounge processes queued messages.
    try { await ensureObserver(tabId); } catch { await status('라운지 감지를 다시 연결하지 못했습니다. 라운지 새로고침 후 연결하세요.');return; }
    const results = await chrome.scripting.executeScript({ target: { tabId }, world: 'MAIN', func: tickHiddenLounge });
    const result = results[0]?.result;
    if (result?.advanced) await status('연결됨 · 백그라운드 채팅 처리 중');
    else if (result?.hidden && result.supported === false) await status('백그라운드 어댑터 확인 필요 · 열린 화면의 채팅 감지는 유지');
  } catch { /* Navigation and renderer shutdown are handled by the next pulse. */ }
  finally { pumping = false; }
}
async function syncState() {
  const { enabled, tabId, token } = await chrome.storage.local.get(['enabled', 'tabId', 'token']);
  if (!enabled || !Number.isInteger(tabId) || !/^[A-Fa-f0-9]{64}$/.test(token || '')) {
    closeSocket();await restoreTab();await chrome.alarms.clear(alarmName);return;
  }
  let tab;
  try { tab = await chrome.tabs.get(tabId); } catch { closeSocket();return; }
  if (!validSource(tab.url)) { closeSocket();return; }
  await guardTab(tab);
  await chrome.alarms.create(alarmName, { periodInMinutes: 1 });
  const key = `${tabId}:${token.toUpperCase()}`;
  if (socket && socketKey === key && socket.readyState <= WebSocket.OPEN) return;
  closeSocket();socketKey = key;
  const ws = new WebSocket('ws://127.0.0.1:18764/api/pulse', ['ekkk-v1', token.toUpperCase()]);socket = ws;
  ws.onopen = () => { if (socket === ws) void status('앱 연결됨 · 다른 탭/최소화 중에도 채팅 감지'); };
  ws.onmessage = event => {
    if (socket !== ws || typeof event.data !== 'string' || event.data.length > 128) return;
    try { if (JSON.parse(event.data).type === 'tick') void pulse(); } catch {}
  };
  ws.onclose = () => { if (socket === ws) { socket = null;socketKey = '';void status('앱 연결 끊김 · 앱 실행 후 연결 버튼을 다시 누르세요.'); } };
  ws.onerror = () => { /* close event supplies status; alarm retries after app restart. */ };
}
function scheduleSync() { syncChain = syncChain.then(syncState).catch(() => {});return syncChain; }
async function relay(request, sender) {
  if (!sender.tab || !validSource(sender.url)) return;
  const { token, tabId, enabled } = await chrome.storage.local.get(['token', 'tabId', 'enabled']);
  // The selected source ID stays fixed when the user activates another tab.
  if (!enabled || tabId !== sender.tab.id || !/^[A-Fa-f0-9]{64}$/.test(token || '')) return;
  try {
    const response = await fetch(endpoint + '/api/chat', { method: 'POST',
      headers: { 'Content-Type': 'application/json', 'X-Ekkk-Token': token },
      body: JSON.stringify(request.message), signal: AbortSignal.timeout(2500) });
    await status(response.ok ? '연결됨 · 새 채팅 수신 중' : `앱 응답 ${response.status}`);
  } catch { await status('앱 연결 끊김 · Mini Mixer를 실행해 주세요'); }
}
chrome.runtime.onMessage.addListener((request, sender, reply) => {
  let job;
  const trustedPopup = sender.id === chrome.runtime.id && sender.url === chrome.runtime.getURL('popup.html');
  if (request.type === 'chat' && sender.tab) job = relay(request, sender);
  else if (request.type === 'ekkk-connect' && trustedPopup) {
    job = (async () => {
      const tab = await chrome.tabs.get(request.tabId);
      if (!validSource(tab.url) || !/^[A-Fa-f0-9]{64}$/.test(request.token || '')) throw Error('Invalid source');
      await checkKey(request.token);
      const observer=await ensureObserver(tab.id);
      await chrome.storage.local.set({ token: request.token.toUpperCase(), tabId: tab.id, enabled: true });
      await scheduleSync();
      await status(observer?.root?'앱과 라운지 연결됨 · 다음 새 채팅부터 읽습니다.':'앱 연결됨 · 라운지 채팅창을 열면 새 채팅을 읽습니다.');
    })();
  } else if (request.type === 'ekkk-stop' && trustedPopup) {
    job = chrome.storage.local.set({ enabled: false, tabId: null }).then(scheduleSync);
  } else return;
  job.then(() => reply({ ok: true })).catch(error => reply({ ok: false, error: error.message || '연결 실패. 라운지를 새로고침 후 다시 시도하세요.' }));return true;
});
chrome.storage.onChanged.addListener((changes, area) => {
  if (area === 'local' && ['token', 'tabId', 'enabled'].some(key => key in changes)) void scheduleSync();
});
chrome.alarms.onAlarm.addListener(alarm => { if (alarm.name === alarmName) void scheduleSync(); });
chrome.runtime.onStartup.addListener(() => chrome.storage.local.set({ enabled: false, tabId: null, tabGuard: null }).then(scheduleSync));
chrome.tabs.onRemoved.addListener(async id => {
  const { tabId } = await chrome.storage.local.get('tabId');
  if (id === tabId) await chrome.storage.local.set({ enabled: false, tabId: null, tabGuard: null });
});
chrome.tabs.onUpdated.addListener((id, change) => {
  if (!change.url || validSource(change.url)) return;
  void chrome.storage.local.get('tabId').then(({ tabId }) => { if (id === tabId) return chrome.storage.local.set({ enabled: false, tabId: null }); });
});
void scheduleSync();
