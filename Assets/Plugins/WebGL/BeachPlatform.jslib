mergeInto(LibraryManager.library, {
  BeachStorageRead: function (keyPtr) {
    var result;
    try {
      var key = UTF8ToString(keyPtr), value;
      if (typeof tt !== 'undefined') {
        // A host API failure is NOT permission to switch to a different save backend.
        if (typeof tt.getStorageSync !== 'function') throw new Error('storage unavailable');
        value = tt.getStorageSync(key);
      } else { value = localStorage.getItem(key); }
      if (value == null || value === '') value = '';
      if (typeof value !== 'string') throw new Error('unexpected save type');
      result = '1' + value;
    } catch (e) { result = '0'; }
    var size = lengthBytesUTF8(result) + 1, buffer = _malloc(size);
    stringToUTF8(result, buffer, size);
    return buffer; // Unity string marshaling releases this allocation.
  },
  BeachStorageWrite: function (keyPtr, valuePtr) {
    try {
      var key = UTF8ToString(keyPtr), value = UTF8ToString(valuePtr);
      if (typeof tt !== 'undefined') {
        if (typeof tt.setStorageSync !== 'function') return 0;
        tt.setStorageSync(key, value);
      } else { localStorage.setItem(key, value); }
      return 1;
    } catch (e) { return 0; }
  },
  $BeachAds: { pending: null },
  BeachAdShow__deps: ['$BeachAds'],
  BeachAdShow: function (unitPtr, receiverPtr, id) {
    var receiver = UTF8ToString(receiverPtr), unit = UTF8ToString(unitPtr);
    var notify = function (watched) {
      SendMessage(receiver, 'OnPlatformRewardedResult', JSON.stringify({ id: id, watched: watched }));
    };
    if (BeachAds.pending || !unit || typeof tt === 'undefined' || typeof tt.createRewardedVideoAd !== 'function') {
      notify(false); return;
    }
    var ad, close, error, finished = false;
    var cleanup = function () {
      if (ad && close) ad.offClose(close);
      if (ad && error) ad.offError(error);
      if (BeachAds.pending && BeachAds.pending.id === id) BeachAds.pending = null;
    };
    var finish = function (watched) {
      if (finished) return;
      finished = true; cleanup(); notify(watched);
    };
    try {
      ad = tt.createRewardedVideoAd({ adUnitId: unit, multiton: false });
      close = function (res) {
        // Platform guidance: use count when supplied, otherwise explicit isEnded.
        finish(!!res && (typeof res.count === 'number' ? res.count > 0 : res.isEnded === true));
      };
      error = function () { finish(false); };
      BeachAds.pending = { id: id, cancel: function () { finished = true; cleanup(); } };
      ad.onClose(close); ad.onError(error);
      var shown = ad.show();
      if (shown && typeof shown.catch === 'function') shown.catch(error);
      // A resolved show promise grants NOTHING. Only onClose confirms a reward.
    } catch (e) { finish(false); }
  },
  BeachAdCancel__deps: ['$BeachAds'],
  BeachAdCancel: function (id) {
    if (BeachAds.pending && BeachAds.pending.id === id) BeachAds.pending.cancel();
  }
});
