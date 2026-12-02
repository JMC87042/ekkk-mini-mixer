const token = document.querySelector('#token'), status = document.querySelector('#status');
(async () => {
  const state = await chrome.storage.local.get(['token','enabled']);token.value = state.token || '';
  const session = await chrome.storage.session.get('lastStatus');
  status.textContent = state.enabled ? session.lastStatus || '연결 준비 · 다음 새 채팅부터 전달' : '연결 안 됨';
})();
document.querySelector('#connect').onclick = async () => {
  const key = token.value.replace(/\s|\u200B|\uFEFF/g,'');
  if (!/^[A-Fa-f0-9]{64}$/.test(key)) { status.textContent = '앱에서 복사한 64자리 키를 입력하세요.';return; }
  const [tab] = await chrome.tabs.query({ active: true, currentWindow: true });
  if (!tab?.url || !(/^https:\/\/ekkk\.app\/lounge\//.test(tab.url) || /^http:\/\/127\.0\.0\.1:18764\/fixture$/.test(tab.url))) {
    status.textContent = '라운지 탭 또는 테스트 페이지에서 연결하세요.';return;
  }
  try {
    status.textContent = '앱의 연결 키와 라운지 감지 상태를 확인 중…';
    const result = await chrome.runtime.sendMessage({ type: 'ekkk-connect', token: key.toUpperCase(), tabId: tab.id });
    if (!result?.ok) throw Error(result?.error || '확장 연결 실패. 확장 새로고침 후 다시 연결하세요.');
    const latest = await chrome.storage.session.get('lastStatus');status.textContent = latest.lastStatus || '앱 연결 확인 중';
  } catch(error) { status.textContent = error.message || '앱 연결 실패. 확장 새로고침 후 다시 연결하세요.'; }
};
document.querySelector('#stop').onclick = async () => { await chrome.runtime.sendMessage({ type: 'ekkk-stop' });status.textContent = '연결 중지됨'; };

chrome.storage.onChanged.addListener((changes, area) => { if (area === 'session' && changes.lastStatus) status.textContent = changes.lastStatus.newValue || ''; });
