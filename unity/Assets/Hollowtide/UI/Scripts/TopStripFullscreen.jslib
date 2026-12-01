// The top bar's Full button on the web (1 Dec, his report on itch: "From the main menu I can full screen. But once in the game, I
// can't"). Unity's own Screen.fullScreen did nothing inside itch's frame, while the page's own button worked. So the game asks the
// page: window.fttFullscreen and window.fttIsFullscreen are written once in the page by game/tools/web_deploy.py, and both buttons
// share them. A page without them (an old page) falls back to the browser's call on the whole page.
mergeInto(LibraryManager.library, {
  HollowtidePageFullscreen: function () {
    if (typeof window.fttFullscreen === "function") { window.fttFullscreen(); return; }
    var d = document, el = d.documentElement;
    if (d.fullscreenElement || d.webkitFullscreenElement) { (d.exitFullscreen || d.webkitExitFullscreen).call(d); return; }
    (el.requestFullscreen || el.webkitRequestFullscreen).call(el);
  },
  HollowtidePageIsFull: function () {
    if (typeof window.fttIsFullscreen === "function") return window.fttIsFullscreen() ? 1 : 0;
    return (document.fullscreenElement || document.webkitFullscreenElement) ? 1 : 0;
  },
});
