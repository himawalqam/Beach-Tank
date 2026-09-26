// Isolated host API contract tests. No browser, network, SDK, real ad or live save access.
const fs = require('node:fs');
const vm = require('node:vm');
const assert = require('node:assert/strict');
const source = fs.readFileSync('Assets/Plugins/WebGL/BeachPlatform.jslib', 'utf8');
let checks = 0;
function check(actual, expected) { assert.deepEqual(actual, expected); checks++; }
function host(overrides = {}) {
  const data = new Map(), messages = [];
  const ctx = { LibraryManager: { library: {} }, mergeInto: Object.assign,
    UTF8ToString: x => x, lengthBytesUTF8: x => Buffer.byteLength(x),
    _malloc: () => ({}), stringToUTF8: (s, p) => { p.text = s; },
    SendMessage: (receiver, method, payload) => messages.push(JSON.parse(payload)),
    localStorage: { getItem: k => data.get(k) || null, setItem: (k, v) => data.set(k, v) },
    ...overrides };
  vm.createContext(ctx); vm.runInContext(source, ctx);
  ctx.BeachAds = ctx.LibraryManager.library.$BeachAds;
  return { api: ctx.LibraryManager.library, data, messages };
}
function advertisement(show) {
  let close, error;
  return { onClose: fn => { close = fn; }, onError: fn => { error = fn; },
    offClose: fn => { if (close === fn) close = null; }, offError: fn => { if (error === fn) error = null; },
    show: show || (() => Promise.resolve()),
    close: res => { if (close) close(res); }, error: () => { if (error) error({}); },
    listeners: () => Boolean(close || error) };
}
(async () => {
  let h = host(); check(h.api.BeachStorageRead('new').text, '1');
  check(h.api.BeachStorageWrite('save', '{"coins":160}'), 1);
  check(h.api.BeachStorageRead('save').text, '1{"coins":160}');
  const ttData = new Map();
  h = host({ tt: { getStorageSync: k => ttData.get(k) || '', setStorageSync: (k, v) => ttData.set(k, v) } });
  check(h.api.BeachStorageWrite('save', '抖音存档'), 1); check(h.api.BeachStorageRead('save').text, '1抖音存档');
  check(h.data.size, 0);
  h = host({ tt: { getStorageSync: () => { throw Error('quota'); }, setStorageSync: () => { throw Error('quota'); } } });
  check(h.api.BeachStorageRead('save').text, '0'); check(h.api.BeachStorageWrite('save', 'unsafe fallback'), 0); check(h.data.size, 0);
  h = host({ tt: { getStorageSync: () => ({ invalid: true }) } }); check(h.api.BeachStorageRead('save').text, '0');
  h = host(); h.api.BeachAdShow('unit', 'Loop', 1); check(h.messages, [{ id: 1, watched: false }]);
  let ad = advertisement(); h = host({ tt: { createRewardedVideoAd: () => ad } });
  h.api.BeachAdShow('unit', 'Loop', 2); await Promise.resolve(); check(h.messages.length, 0);
  ad.close({ isEnded: false }); check(h.messages, [{ id: 2, watched: false }]); check(ad.listeners(), false);
  ad.close({ isEnded: true }); check(h.messages.length, 1);
  ad = advertisement(); h = host({ tt: { createRewardedVideoAd: () => ad } });
  h.api.BeachAdShow('unit', 'Loop', 3); ad.close({ isEnded: true }); check(h.messages, [{ id: 3, watched: true }]);
  ad = advertisement(); h = host({ tt: { createRewardedVideoAd: () => ad } });
  h.api.BeachAdShow('unit', 'Loop', 4); ad.close({ count: 0, isEnded: true }); check(h.messages, [{ id: 4, watched: false }]);
  ad = advertisement(); h = host({ tt: { createRewardedVideoAd: () => ad } });
  h.api.BeachAdShow('unit', 'Loop', 5); ad.close({ count: 1, isEnded: false }); check(h.messages, [{ id: 5, watched: true }]);
  ad = advertisement(); h = host({ tt: { createRewardedVideoAd: () => ad } });
  h.api.BeachAdShow('unit', 'Loop', 6); ad.error(); ad.close({ isEnded: true }); check(h.messages, [{ id: 6, watched: false }]);
  ad = advertisement(); h = host({ tt: { createRewardedVideoAd: () => ad } });
  h.api.BeachAdShow('unit', 'Loop', 7); h.api.BeachAdCancel(7); ad.close({ isEnded: true });
  check(h.messages, []); check(ad.listeners(), false); check(h.api.$BeachAds.pending, null);
  ad = advertisement(() => Promise.reject(Error('not loaded'))); h = host({ tt: { createRewardedVideoAd: () => ad } });
  h.api.BeachAdShow('unit', 'Loop', 8); await Promise.resolve(); check(h.messages, [{ id: 8, watched: false }]);
  ad = advertisement(); h = host({ tt: { createRewardedVideoAd: () => ad } });
  h.api.BeachAdShow('unit', 'Loop', 9); h.api.BeachAdShow('unit', 'Loop', 10); check(h.messages, [{ id: 10, watched: false }]);
  ad.close(undefined); check(h.messages[1], { id: 9, watched: false });
  console.log(`Beach platform bridge: ${checks} isolated JS checks passed.`);
})().catch(error => { console.error(error); process.exitCode = 1; });
