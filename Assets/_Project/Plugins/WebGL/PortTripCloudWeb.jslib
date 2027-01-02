mergeInto(LibraryManager.library, {
  PortTripCloud_GetOrigin: function () {
    var s = (typeof window !== "undefined" && window.location && window.location.origin) ? window.location.origin : "";
    var len = lengthBytesUTF8(s) + 1;
    var buf = _malloc(len);
    stringToUTF8(s, buf, len);
    return buf;
  },
  PortTripCloud_GetQueryParam: function (namePtr) {
    var s = "";
    try {
      var name = UTF8ToString(namePtr);
      var params = new URLSearchParams(window.location.search || "");
      s = params.get(name) || "";
    } catch (e) {
      s = "";
    }
    var len = lengthBytesUTF8(s) + 1;
    var buf = _malloc(len);
    stringToUTF8(s, buf, len);
    return buf;
  },
  PortTripCloud_NotifySynced: function (sessionCodePtr, netProfit) {
    try {
      var code = UTF8ToString(sessionCodePtr);
      if (typeof window !== "undefined" && window.parent && window.parent !== window) {
        window.parent.postMessage(
          { type: "porttrip:synced", sessionCode: code, netProfit: netProfit },
          window.location.origin
        );
      }
    } catch (e) {}
  },
  PortTripCloud_IsFullscreen: function () {
    try {
      if (document.fullscreenElement || document.webkitFullscreenElement || document.mozFullScreenElement || document.msFullscreenElement) {
        return 1;
      }
      if (typeof window !== "undefined" && window.parent && window.parent !== window) {
        try {
          var pd = window.parent.document;
          if (pd && (pd.fullscreenElement || pd.webkitFullscreenElement)) return 1;
        } catch (e) {}
      }
    } catch (e) {}
    return 0;
  },
  PortTripCloud_ToggleFullscreen: function () {
    try {
      // If hosted inside same-origin ERP portal iframe, delegate fullscreen toggle to outer wrapper
      // so the inner canvas and outer portal never fight over two competing fullscreen elements!
      if (typeof window !== "undefined" && window.parent && window.parent !== window && typeof window.__portTripEmbedded === "boolean" && window.__portTripEmbedded) {
        window.parent.postMessage({ type: "porttrip:toggle-fullscreen" }, window.location.origin);
        return 0;
      }
      var fsEl = document.fullscreenElement || document.webkitFullscreenElement || document.mozFullScreenElement || document.msFullscreenElement;
      if (fsEl) {
        var ex = document.exitFullscreen || document.webkitExitFullscreen || document.mozCancelFullScreen || document.msExitFullscreen;
        if (ex) {
          var pr = ex.call(document);
          if (pr && pr.catch) pr.catch(function () {});
        }
        return 0;
      } else {
        var target = document.getElementById("unity-container") || document.documentElement;
        var req = target.requestFullscreen || target.webkitRequestFullscreen || target.mozRequestFullScreen || target.msRequestFullscreen;
        if (req) {
          var pr2 = req.call(target);
          if (pr2 && pr2.catch) pr2.catch(function () {});
          return 1;
        }
      }
    } catch (e) {}
    return 0;
  },
  PortTripCloud_ExitFullscreen: function () {
    try {
      if (typeof window !== "undefined" && window.parent && window.parent !== window && typeof window.__portTripEmbedded === "boolean" && window.__portTripEmbedded) {
        window.parent.postMessage({ type: "porttrip:exit-fullscreen" }, window.location.origin);
        return;
      }
      var fsEl = document.fullscreenElement || document.webkitFullscreenElement || document.mozFullScreenElement || document.msFullscreenElement;
      if (fsEl) {
        var ex = document.exitFullscreen || document.webkitExitFullscreen || document.mozCancelFullScreen || document.msExitFullscreen;
        if (ex) {
          var pr = ex.call(document);
          if (pr && pr.catch) pr.catch(function () {});
        }
      }
    } catch (e) {}
  }
});
