// The browser side of GameUpload.cs (1 Dec, his ask: record the players' games to replay them). The game hands over the whole game
// so far every few seconds (Keep); this side sends it: when asked (Send: a night began, the game ended, back to the menu), every
// 60 seconds when it changed, and when the tab is hidden or closed (navigator.sendBeacon, the one send a closing page is allowed).
// The server keeps the longest copy, so sending the same game twice is harmless. The page's "do not record" link sets
// localStorage "ftt-no-record" and nothing is sent.
mergeInto(LibraryManager.library, {
  HollowtideGameKeep: function (urlPtr, textPtr) {
    var g = window.fttGame || (window.fttGame = { url: "", text: "", sent: "" });
    g.url = UTF8ToString(urlPtr);
    g.text = UTF8ToString(textPtr);
    if (g.hooked) return;
    g.hooked = true;
    g.off = function () { try { return localStorage.getItem("ftt-no-record") === "1"; } catch (e) { return false; } };
    g.send = function (why, closing) {
      if (!g.url || !g.text || g.off()) return;
      if (why === "minute" && g.text === g.sent) return;
      var url = g.url + "&why=" + why;
      var blob = new Blob([g.text], { type: "text/plain" });
      g.sent = g.text;
      try {
        if (closing && navigator.sendBeacon && navigator.sendBeacon(url, blob)) return;
        fetch(url, { method: "POST", body: blob, keepalive: g.text.length < 60000 }).catch(function () { g.sent = ""; });
      } catch (e) { g.sent = ""; }
    };
    setInterval(function () { g.send("minute", false); }, 60000);
    document.addEventListener("visibilitychange", function () { if (document.visibilityState === "hidden") g.send("close", true); });
    window.addEventListener("pagehide", function () { g.send("close", true); });
  },
  HollowtideGameSend: function (whyPtr) {
    var g = window.fttGame;
    if (g && g.send) g.send(UTF8ToString(whyPtr), false);
  }
});
