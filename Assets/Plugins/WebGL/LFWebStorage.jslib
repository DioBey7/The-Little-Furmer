// Browser localStorage for the itch.io web build (see WebSaveMirror.cs).
// PlayerPrefs live in IndexedDB under a path made from the page URL, and itch.io serves every
// upload from a new URL, so a backup copy is kept in localStorage, which is per site.
mergeInto(LibraryManager.library, {

  LFStorage_Save: function (keyPtr, valuePtr) {
    try {
      window.localStorage.setItem(UTF8ToString(keyPtr), UTF8ToString(valuePtr));
      return 1;
    } catch (e) {
      console.warn("[LFStorage] save failed: " + e);
      return 0;
    }
  },

  LFStorage_Load: function (keyPtr) {
    var value = null;
    try { value = window.localStorage.getItem(UTF8ToString(keyPtr)); } catch (e) { }
    if (value === null || value === undefined) return 0;
    var size = lengthBytesUTF8(value) + 1;
    var buffer = _malloc(size);
    stringToUTF8(value, buffer, size);
    return buffer;
  },

  // Calls back when the tab is hidden or closed: the last reliable moment to save in a browser.
  LFStorage_OnPageHide: function (callback) {
    var fire = function () {
      try { {{{ makeDynCall('v', 'callback') }}}(); } catch (e) { console.warn(e); }
      try { if (typeof FS !== "undefined" && FS.syncfs) FS.syncfs(false, function () { }); } catch (e) { }
    };
    document.addEventListener("visibilitychange", function () {
      if (document.visibilityState === "hidden") fire();
    });
    window.addEventListener("pagehide", fire);
  }
});
