// This function is serialized into MAIN world by chrome.scripting.
// It uses the lounge's existing exported update function; it does not override
// visibility, intercept connections, render WebGL, or read authentication data.
export function tickHiddenLounge() {
  if (!document.hidden) return { hidden: false, advanced: false };
  const lounge = globalThis.__api?.multi;
  if (!lounge || typeof lounge.update !== 'function') return { hidden: true, advanced: false, supported: false };
  if (lounge.status !== 'connected') return { hidden: true, advanced: false, waiting: true };
  try { lounge.update(0);return { hidden: true, advanced: true, supported: true }; }
  catch { return { hidden: true, advanced: false, supported: false }; }
}
