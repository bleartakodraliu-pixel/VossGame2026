// Browser helpers for the Voss runtime (WebGL only).
mergeInto(LibraryManager.library, {
  // 1 = phone/tablet browser (touch-first), 0 = desktop. A URL parameter ?mobile=1 / ?mobile=0 overrides.
  VossIsMobileBrowser: function () {
    try {
      var q = new URLSearchParams(window.location.search).get("mobile");
      if (q === "1") return 1;
      if (q === "0") return 0;
      var ua = navigator.userAgent || "";
      if (/Android|iPhone|iPad|iPod|Mobile|Silk|Kindle|Opera Mini|IEMobile/i.test(ua)) return 1;
      // iPadOS reports a desktop Mac user agent; it is the only "Mac" with a touch screen.
      if (/Macintosh/.test(ua) && navigator.maxTouchPoints > 1) return 1;
      if (window.matchMedia && window.matchMedia("(pointer: coarse)").matches && !window.matchMedia("(any-pointer: fine)").matches) return 1;
    } catch (e) {}
    return 0;
  },

  // Asks for landscape where the browser allows it (Android Chrome, in fullscreen). Silently ignored elsewhere.
  VossLockLandscape: function () {
    try {
      if (screen.orientation && screen.orientation.lock) screen.orientation.lock("landscape").catch(function () {});
    } catch (e) {}
  },

  // Releases a pointer lock left over from a desktop session; touch browsers must never hold one.
  VossExitPointerLock: function () {
    try { if (document.exitPointerLock && document.pointerLockElement) document.exitPointerLock(); } catch (e) {}
  }
});
