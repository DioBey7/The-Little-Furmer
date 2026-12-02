// Opens links in a new tab from inside the browser's own click, so popup blockers allow it.
// Used by WebLink.cs: the button press arms the listener, the release opens the tab.
mergeInto(LibraryManager.library, {
  LF_OpenUrlOnRelease: function (urlPtr) {
    var url = UTF8ToString(urlPtr);
    var st = window.LFOpenUrl || (window.LFOpenUrl = {});
    if (st.cancel) st.cancel();
    var events = ['pointerup', 'touchend', 'mouseup'];
    var open = function () {
      st.cancel();
      var w = window.open(url, '_blank');
      if (w) { try { w.opener = null; } catch (e) {} }
    };
    st.url = url;
    st.pending = true;
    st.cancel = function () {
      st.pending = false;
      for (var i = 0; i < events.length; i++) document.removeEventListener(events[i], open, true);
    };
    for (var i = 0; i < events.length; i++) document.addEventListener(events[i], open, true);
    // Never leave a stale listener behind (it would open the page on some later click).
    setTimeout(function () { if (st.pending && st.url === url) st.cancel(); }, 1500);
  },

  // Called from the Unity click. Returns 1 if it had to open the tab itself.
  LF_OpenUrlFallback: function () {
    var st = window.LFOpenUrl;
    if (!st || !st.pending) return 0;
    st.cancel();
    var w = window.open(st.url, '_blank');
    if (w) { try { w.opener = null; } catch (e) {} }
    return 1;
  }
});
