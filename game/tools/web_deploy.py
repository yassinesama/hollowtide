#!/usr/bin/env python3
"""Puts the web build online: Cloudflare Pages, project "hollowtide". Laptop only since 28 Nov (FTT-446, his call); the iPhone parts
below (touch mode, home screen app and note, phone canvas, iPhone memory check) are kept and come back with --phone.

Steps, each one logged:
1. Copies unity/build/web-main to unity/build/web (the folder that goes online).
2. index.html stays the game page, with a noindex tag, the home screen app tags, touch mode on
   phones, the full visible height, a first-visit note on iPhone for Add to Home Screen, and a
   "tap to play full screen" cover on other phones. No passphrase: the address is not guessable
   and the pages are noindex (Yassine, 2026-11-04).
3. The manifest and its two icons, for the home screen app.
4. The bots' command records named in RECORDS_SHIPPED in records/ (24 Nov), played from their commands. The Mac's films
   (films/, big ones in parts) only with --films: since 24 Nov the web shows records only.
5. A _headers file: noindex, and the game files as plain bytes that the game's loader unpacks.
6. The iPhone memory check (game/tools/phone_memory_check.py): the folder played in WebKit at iPhone size, from the menu
   to a playing replay; a crash or too much memory stops here, nothing goes up.
7. wrangler pages deploy, creating the project first if it does not exist.

Usage: python3 -I game/tools/web_deploy.py [--no-upload] [--phone] [--no-check]
  the laptop check (desktop Chrome, LAPTOP_MAP=abbey by default) runs before an upload; --phone runs the iPhone check instead
"""
import os
import re
import shutil
import subprocess
import sys
import time

REPO = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
SRC = os.path.join(REPO, "unity", "build", "web-main")
OUT = os.path.join(REPO, "unity", "build", "web")
PROJECT = "hollowtide"

# The home screen app (no Safari bars, sideways), its icon and colours.
APP_HEAD = """<meta name="apple-mobile-web-app-capable" content="yes">
<meta name="mobile-web-app-capable" content="yes">
<meta name="apple-mobile-web-app-status-bar-style" content="black-translucent">
<meta name="apple-mobile-web-app-title" content="Hollowtide">
<meta name="theme-color" content="#1d1a17">
<link rel="manifest" href="manifest.webmanifest">
<link rel="apple-touch-icon" sizes="180x180" href="icon-180.png">
<link rel="icon" type="image/png" sizes="512x512" href="icon-512.png">
"""


# The full screen of the whole page (30 Nov): the button toggles it, Chrome keeps Esc for the game while in it. 1 Dec (his words on itch:
# "From the main menu I can full screen ... But once in the game, I can't"): one home, window.fttFullscreen, called by the page's button and by
# the game's own Full button (UI TopStrip.cs through TopStripFullscreen.jslib); Unity's Screen.fullScreen only took the canvas and itch's frame refused it.
FULL_SCREEN_JS = "fttFullscreen();"
FULL_SCREEN_CSS = """<script>
  window.fttFullscreen = function () {
    var d = document, el = d.documentElement;
    if (d.fullscreenElement || d.webkitFullscreenElement) { (d.exitFullscreen || d.webkitExitFullscreen).call(d); return; }
    var p = (el.requestFullscreen || el.webkitRequestFullscreen).call(el);
    if (p && p.then && navigator.keyboard && navigator.keyboard.lock) p.then(function () { return navigator.keyboard.lock(["Escape"]); }).catch(function () {});
  };
  window.fttIsFullscreen = function () { return !!(document.fullscreenElement || document.webkitFullscreenElement); };
</script>
<style>
:fullscreen #unity-container, :-webkit-full-screen #unity-container { position: fixed; left: 0; top: 0; width: 100vw; height: 100vh; transform: none; }
:fullscreen #unity-canvas, :-webkit-full-screen #unity-canvas { width: 100vw !important; height: 100vh !important; }
:fullscreen #unity-footer, :-webkit-full-screen #unity-footer { position: fixed; right: 8px; bottom: 8px; width: auto; height: auto; z-index: 10; }
#unity-fullscreen-button { cursor: pointer; }
</style>
"""


# 1 Dec (his words: "How about the unity loading at the beginning, can we replace by our logo?"): while the game downloads, the page shows
# our title logo over the cover art (the menu's own two pictures) in place of Unity's logo, the bar centred under it.
LOGO_SRC = os.path.join(REPO, "unity", "Assets", "Hollowtide", "UI", "Resources", "Menu", "title_logo.png")
BACKDROP_SRC = os.path.join(REPO, "unity", "Assets", "Hollowtide", "World", "Resources", "World", "menu_backdrop.png")
LOADING_CSS = """<style>
#unity-canvas { background: #1d1a17 url('TemplateData/ftt-backdrop.jpg') center / cover no-repeat; }
#unity-logo { width: min(520px, 80vw); height: min(191px, 29vw); background: url('TemplateData/ftt-logo.png') no-repeat center / contain; }
#unity-progress-bar-empty { margin: 14px auto 0; }
</style>
"""


# 1 Dec (his ask through feed-the-towers-itch): the loading screen says the first visit downloads the game once, and shows how far it is,
# "23 / 72 MB, 4.1 MB/s". Unity's loader gives a share from 0 to 1; the total is the Build folder's size, measured when the page is made.
LOAD_WORDS = """<style>
#ftt-load-words { margin: 12px auto 0; padding: 6px 12px; width: max-content; max-width: 80vw; border-radius: 6px; background: rgba(20, 16, 12, 0.7); text-align: center; font: 14px sans-serif; color: #f0e6d8; }
#ftt-load-words b { font-weight: 600; }
</style>
<script>
  (function () {
    const totalMb = %s, t0 = Date.now();
    window.fttLoad = function (progress) {
      let el = document.getElementById("ftt-load-words");
      const bar = document.getElementById("unity-loading-bar");
      if (!el && bar) { el = document.createElement("div"); el.id = "ftt-load-words"; bar.appendChild(el); }
      if (!el) return;
      const done = Math.min(totalMb, progress * totalMb), secs = Math.max(0.5, (Date.now() - t0) / 1000);
      el.innerHTML = "First visit: the game downloads about " + Math.round(totalMb) + " MB once, then starts fast.<br><b>" +
        Math.round(done) + " / " + Math.round(totalMb) + " MB</b>, " + (done / secs).toFixed(1) + " MB/s";
    };
  })();
</script>
"""


def build_mb():
    """The game's own files as they are downloaded (the Build folder, parts included), in MB."""
    folder = os.path.join(OUT, "Build")
    return round(sum(os.path.getsize(os.path.join(folder, f)) for f in os.listdir(folder)) / (1024 * 1024), 1)


def loading_pictures():
    """Our logo and the cover art into TemplateData, the cover as a lighter JPEG (it shows only while the game downloads)."""
    data = os.path.join(OUT, "TemplateData")
    shutil.copyfile(LOGO_SRC, os.path.join(data, "ftt-logo.png"))
    subprocess.run(["sips", "-s", "format", "jpeg", "-s", "formatOptions", "80", "-Z", "1600", BACKDROP_SRC, "--out",
                    os.path.join(data, "ftt-backdrop.jpg")], check=True, capture_output=True)


# The players' games are recorded for us to replay (1 Dec, GameUpload.cs): said on the page, with a link that turns it off on this browser.
RECORD_NOTE = """<div id="record-note" style="position:fixed;left:8px;top:8px;z-index:11;padding:4px 8px;border-radius:6px;background:#1d1a17;color:#cfc3b2;font:12px sans-serif;opacity:.85">Your games are recorded anonymously to help us improve the game. <a href="#" style="color:#f0e6d8" onclick="try{localStorage.setItem('ftt-no-record','1')}catch(e){};this.parentNode.textContent='Recording off on this browser.';return false;">Don't record</a></div>
<script>try { var rn = document.getElementById("record-note"); if (localStorage.getItem("ftt-no-record") === "1") rn.textContent = "Recording off on this browser."; setTimeout(function () { rn.style.display = "none"; }, 30000); } catch (e) {}</script>
"""


CHROME_NOTE = """<div id="chrome-note" style="display:none;position:fixed;left:8px;bottom:8px;z-index:11;padding:6px 10px;border-radius:6px;background:#1d1a17;color:#f0e6d8;font:13px sans-serif;opacity:.9">Plays best in Chrome: about twice as smooth as here.</div>
<script>if (!/Chrome\//.test(navigator.userAgent)) { var n = document.getElementById("chrome-note"); n.style.display = "block"; setTimeout(function () { n.style.display = "none"; }, 20000); }</script>
"""


FILL_WINDOW_CSS = """<style>
html, body { margin: 0; padding: 0; overflow: hidden; width: 100%; height: 100%; background: #1d1a17; }
#unity-container.unity-desktop { position: fixed; left: 0; top: 0; width: 100vw; height: 100vh; transform: none; }
#unity-container.unity-desktop #unity-canvas { width: 100vw; height: 100vh; display: block; }
#unity-container.unity-desktop #unity-footer { position: fixed; right: 8px; bottom: 8px; width: auto; height: auto; z-index: 10; }
</style>
"""


def draw_icon(path, size):
    """The home screen icon: the Hearthfire, three flame tongues on a dark square."""
    from PIL import Image, ImageDraw
    img = Image.new("RGB", (size, size), (29, 26, 23))
    d = ImageDraw.Draw(img)
    u = size / 100.0
    d.ellipse([22 * u, 74 * u, 78 * u, 86 * u], fill=(70, 58, 45))   # the stones
    for (cx, w, h, col) in [(40, 16, 46, (214, 70, 20)), (60, 16, 46, (214, 70, 20)), (50, 22, 60, (240, 140, 30)), (50, 11, 40, (252, 220, 120))]:
        top, bottom = 78 - h, 80
        d.polygon([(cx * u, top * u), ((cx + w / 2) * u, (bottom - h * 0.35) * u), (cx * u, bottom * u), ((cx - w / 2) * u, (bottom - h * 0.35) * u)], fill=col)
        d.ellipse([(cx - w / 2) * u, (bottom - h * 0.5) * u, (cx + w / 2) * u, bottom * u], fill=col)
    img.save(path)


def say(text):
    print(time.strftime("%H:%M:%S") + " web deploy: " + text, flush=True)


# The films the Mac's Replays lists (unity/tools/install_films.sh puts them there), shipped beside the page in films/ (21 Nov).
# The game reads films/index.json at launch and downloads one film when it is played (ReplayStore.Ready). Cloudflare Pages
# refuses a file over 25 MiB, so a bigger film goes up in parts (<file>.0, .1, ...) and its index row says how many.
FILMS = os.path.expanduser("~/Library/Application Support/hollowtide/Hollowtide/films")
PART = 20 * 1024 * 1024


def write_cut(data, path):
    """Writes data at path, or, over PART, in parts path.0, path.1, ... The number of parts (1 when whole)."""
    if len(data) <= PART:
        open(path, "wb").write(data)
        return 1
    parts = (len(data) + PART - 1) // PART
    for i in range(parts):
        open(path + "." + str(i), "wb").write(data[i * PART:(i + 1) * PART])
    return parts


# The game's own files over Cloudflare's 25 MiB (21 Nov: the data file grew to 52 MB with the art) go up in parts too. A small
# script in the page answers the loader's fetch of such a file by fetching its parts and joining them, so Unity's loader, its
# brotli unpacking and its cache see one whole file. The name carries a hash of the content, so it is its own ETag.
JOIN_PARTS = """<script>
  (function () {
    const parts = %s;
    const realFetch = window.fetch.bind(window);
    window.fetch = function (input, init) {
      const url = typeof input === "string" ? input : input.url;
      const name = Object.keys(parts).find(k => url.split("?")[0].endsWith(k));
      if (!name) return realFetch(input, init);
      const headers = { "Content-Type": "application/octet-stream", "ETag": '"' + name + '"', "Last-Modified": "Sat, 21 Nov 2026 00:00:00 GMT" };
      if (init && init.method === "HEAD") return Promise.resolve(new Response(null, { status: 200, headers }));
      const base = url.split("?")[0];
      return Promise.all(Array.from({ length: parts[name] }, (_, i) => realFetch(base + "." + i).then(r => {
        if (!r.ok) throw new Error("part " + i + " of " + name + ": " + r.status);
        return r.arrayBuffer();
      }))).then(bufs => new Response(new Blob(bufs), { status: 200, headers }));
    };
  })();
</script>
"""


# 24 Nov (the live game showed a black screen on his iPhone; he cannot open a console there): a small box on the page with the last
# console lines, every error, the game's memory (the WebAssembly memory the page instantiates) and the seconds since load. It shows
# itself on the first error or unhandled rejection, or always with ?debug=1, so he can read it out. A tap on it hides it.
DEBUG_BOX = """<script>
(function () {
  const t0 = Date.now(), lines = [], always = /[?&]debug=1/.test(location.search);
  let box = null, mem = null, shown = always;
  const keep = r => { const i = r.instance || r; for (const v of Object.values(i.exports || {})) if (v instanceof WebAssembly.Memory) mem = v; return r; };
  const a = WebAssembly.instantiate, b = WebAssembly.instantiateStreaming;
  WebAssembly.instantiate = function () { return a.apply(this, arguments).then(keep); };
  if (b) WebAssembly.instantiateStreaming = function () { return b.apply(this, arguments).then(keep); };
  function draw() {
    if (!shown) return;
    if (!box) {
      box = document.createElement("div");
      box.style.cssText = "position:fixed;z-index:200;left:4px;bottom:4px;max-width:96vw;max-height:45vh;overflow:auto;padding:6px 8px;" +
        "background:rgba(0,0,0,.82);color:#fdd;font:11px/1.35 ui-monospace,Menlo,monospace;white-space:pre-wrap;border:1px solid #c33;border-radius:6px";
      box.addEventListener("click", () => { box.style.display = "none"; });
      (document.body || document.documentElement).appendChild(box);
    }
    const mb = mem ? Math.round(mem.buffer.byteLength / 1048576) + " MB" : "not yet";
    box.textContent = "memory " + mb + ", " + Math.round((Date.now() - t0) / 1000) + " s, " + innerWidth + "x" + innerHeight + " at " + devicePixelRatio + "x\\n" + lines.slice(-14).join("\\n");
  }
  function add(kind, text, error) {
    lines.push(Math.round((Date.now() - t0) / 1000) + "s " + kind + ": " + String(text).slice(0, 300));
    if (error) shown = true;
    draw();
  }
  for (const k of ["log", "warn", "error"]) {
    const f = console[k].bind(console);
    console[k] = function () { add(k, Array.from(arguments).join(" "), k === "error"); f.apply(null, arguments); };
  }
  addEventListener("error", e => add("ERROR", (e.message || e) + (e.filename ? " at " + e.filename.split("/").pop() + ":" + e.lineno : ""), true));
  addEventListener("unhandledrejection", e => add("REJECTED", e.reason && (e.reason.stack || e.reason.message) || e.reason, true));
  setInterval(draw, 1000);
})();
</script>
"""


def cut_big_build_files():
    """Cuts every file in Build/ over PART into parts; {"Build/<name>": parts} for the page's join script."""
    cut = {}
    build = os.path.join(OUT, "Build")
    for name in os.listdir(build):
        path = os.path.join(build, name)
        if os.path.getsize(path) <= PART:
            continue
        data = open(path, "rb").read()
        os.remove(path)
        cut["Build/" + name] = write_cut(data, path)
        say(f"cut {name} ({len(data) / 1e6:.0f} MB) in {cut['Build/' + name]} parts")
    return cut


def ship_films():
    import json
    index = os.path.join(FILMS, "index.json")
    if not os.path.exists(index):
        say("no films installed on this Mac (" + FILMS + "), Replays on the web will list none")
        return
    out = os.path.join(OUT, "films")
    os.makedirs(out, exist_ok=True)
    rows = json.load(open(index))
    total = 0
    for row in rows:
        data = open(os.path.join(FILMS, row["file"]), "rb").read()
        total += len(data)
        parts = write_cut(data, os.path.join(out, row["file"]))
        if parts > 1:
            row["parts"] = parts
    json.dump(rows, open(os.path.join(out, "index.json"), "w"), indent=1)
    say(f"films: {len(rows)} shipped, {total / 1e6:.0f} MB, {sum(1 for r in rows if r.get('parts'))} cut in parts")


# The bots' command records (24 Nov, his order: "the replay from commands, in the web version, on his phone"; he said yes to
# publishing these). Only the rows named here go up, never every record of the Mac (61 on 24 Nov). Beside the page in records/:
# index.json (those rows, each with "keys", the ticks of its key states, since the web cannot list a folder), and per record its
# log.txt and every keys/<tick>.state. The marks come from the row; marks.json and nights.jsonl stay home. Each file is far under
# Cloudflare's 25 MiB, so none is cut. --records id1,id2 ships other rows instead.
RECORDS = os.path.expanduser("~/Library/Application Support/hollowtide/Hollowtide/records")
RECORDS_SHIPPED = ["iterative-12-91-rounds-full-game-abbey-1",                                   # "Iterative 12 (91 rounds): full game"
                   "blank-none-10-rounds-try-1-full-game-abbey-1",                             # "Blank none, 10 rounds, try 1: full game"
                   "blank-12-10-rounds-try-1-full-game-abbey-1",                                # "Blank 12, 10 rounds, try 1: full game"
                   "blank-24-12-10-rounds-try-1-full-game-abbey-1",                             # "Blank 24-12, 10 rounds, try 1: full game"
                   "blank-12-fewer-inputs-10-rounds-try-1-full-game-abbey-1"]                   # "Blank 12 fewer inputs, 10 rounds, try 1: full game"


def ship_records():
    import json
    wanted = RECORDS_SHIPPED
    if "--records" in sys.argv:
        wanted = sys.argv[sys.argv.index("--records") + 1].split(",")
    index = os.path.join(RECORDS, "index.json")
    if not os.path.exists(index):
        say("no records installed on this Mac (" + RECORDS + "), Replays on the web will list no record")
        return
    rows = [r for r in json.load(open(index)) if r.get("id") in wanted]
    # 24 Nov: a record made on another sim commit than the build's is refused by the game (Replays.cs, an exact match), so it stays home.
    # 24 Nov evening: a row with the rules' fingerprint (rules_tree, content_tree) ships when it equals the build's (SimBuild.RulesTree
    # and ContentTree, filled by sim_stamp.sh), as the game itself checks; an older row without one, when its sim commit is the build's.
    synced = open(os.path.join(REPO, "unity", "Assets", "Hollowtide", "Bridge", "Sim", "SYNCED_FROM")).read().strip()
    stamp = open(os.path.join(REPO, "unity", "Assets", "Hollowtide", "Bridge", "Sim", "Game", "SimBuild.cs")).read()
    tree = {k: (re.search(k + r' = "([^"]*)"', stamp) or [None, None])[1] for k in ("RulesTree", "ContentTree")}

    def fits(r):
        if r.get("rules_tree"):
            return r["rules_tree"] == tree["RulesTree"] and r.get("content_tree") == tree["ContentTree"]
        return r.get("sim") in (None, "dev", synced)
    for r in [r for r in rows if not fits(r)]:
        say(f"record {r['id']}: made on other rules (record {r.get('rules_tree') or r.get('sim')}, build {tree['RulesTree'] or synced}): not shipped")
    found = {r["id"] for r in rows}
    rows = [r for r in rows if fits(r)]
    missing = sorted(set(wanted) - found)
    if missing:
        raise SystemExit("web deploy: records not installed on this Mac: " + ", ".join(missing))
    out = os.path.join(OUT, "records")
    os.makedirs(out, exist_ok=True)
    total = 0
    for row in rows:
        src = os.path.join(RECORDS, row.get("file") or row["id"])
        dst = os.path.join(out, row.get("file") or row["id"])
        os.makedirs(os.path.join(dst, "keys"), exist_ok=True)
        shutil.copyfile(os.path.join(src, "log.txt"), os.path.join(dst, "log.txt"))
        ticks = []
        for name in os.listdir(os.path.join(src, "keys")):
            if name.endswith(".state") and name[:-6].isdigit():
                shutil.copyfile(os.path.join(src, "keys", name), os.path.join(dst, "keys", name))
                ticks.append(int(name[:-6]))
        row["keys"] = sorted(ticks)
        size = sum(os.path.getsize(os.path.join(d, f)) for d, _, fs in os.walk(dst) for f in fs)
        if max(os.path.getsize(os.path.join(d, f)) for d, _, fs in os.walk(dst) for f in fs) > PART:
            raise SystemExit(f"web deploy: a file of record {row['id']} is over {PART} bytes; records are not cut in parts")
        total += size
        say(f"record {row['id']}: {len(ticks)} key states, {size / 1e6:.1f} MB")
    json.dump(rows, open(os.path.join(out, "index.json"), "w"), indent=1)
    say(f"records: {len(rows)} shipped, {total / 1e6:.0f} MB")


# 28 Nov (FTT-446, his call: "laptop only for now ... no need to remove the iPhone part, just turn it off, we might want it working on
# phone too later"): the iPhone parts (touch mode, the home screen app and its note, the phone canvas, the iPhone memory check) are
# all kept and come back with --phone. Without it the page is the laptop page and the laptop check runs before any upload.
PHONE = "--phone" in sys.argv


def page_check():
    """Serves the ready folder on a free local port and plays it (game/tools/phone_memory_check.py): the laptop check in desktop
    Chrome on LAPTOP_MAP (abbey), or with --phone the iPhone memory check in WebKit at iPhone size. Pictures in tmp/web-laptop or
    tmp/web-phone."""
    import functools
    import http.server
    import threading
    sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
    import phone_memory_check
    handler = functools.partial(http.server.SimpleHTTPRequestHandler, directory=OUT)
    handler.log_message = lambda *a: None
    server = http.server.ThreadingHTTPServer(("127.0.0.1", 0), handler)
    threading.Thread(target=server.serve_forever, daemon=True).start()
    url = f"http://127.0.0.1:{server.server_port}/index.html"
    try:
        if PHONE:
            say(f"iPhone memory check: WebKit at iPhone size on {url}, menu to a playing replay")
            return "iPhone memory check", phone_memory_check.check(url, os.path.join(REPO, "tmp", "web-phone"))
        game_map = os.environ.get("LAPTOP_MAP", "abbey")
        say(f"laptop check: desktop Chrome on {url}?map={game_map}, the game started and playing, memory and frame time")
        return "laptop check", phone_memory_check.laptop(url, os.path.join(REPO, "tmp", "web-laptop"), game_map)
    finally:
        server.shutdown()


def main():
    started = time.time()
    if not os.path.exists(os.path.join(SRC, "index.html")):
        say("no web build at " + SRC + ", run make main-web-build first")
        return 1

    names = os.listdir(os.path.join(SRC, "Build"))
    if any(n.startswith("web-main.") for n in names):
        say("the Build files are not named by content hash; rebuild with make main-web-build (nameFilesAsHashes)")
        return 1

    say("copying the build")
    if os.path.exists(OUT):
        shutil.rmtree(OUT)
    shutil.copytree(SRC, OUT)

    say("making index.html the phone-ready game page")
    page = open(os.path.join(OUT, "index.html"), encoding="utf-8").read()
    head_extra = """<meta name="robots" content="noindex, nofollow">
""" + APP_HEAD + DEBUG_BOX + """
<script>
  // A phone (a finger, not a mouse) gets the touch layout for sure: touch=1 in the address.
  try { if (matchMedia("(pointer: coarse)").matches && !/[?&]touch=1/.test(location.search))
    location.replace(location.pathname + (location.search ? location.search + "&" : "?") + "touch=1"); } catch (e) { }
</script>
<style>
  html, body { overscroll-behavior: none; touch-action: none; background: #1d1a17; margin: 0; height: 100dvh; overflow: hidden; }
  /* The whole visible height, also when Safari's bars shrink or go (dvh), clear of the notch. */
  #unity-container.unity-mobile { position: fixed; left: env(safe-area-inset-left); right: env(safe-area-inset-right);
    top: env(safe-area-inset-top); bottom: env(safe-area-inset-bottom); width: auto !important; height: auto !important; }
  .unity-mobile #unity-canvas { width: 100% !important; height: 100% !important; display: block; }
  #go-full { position: fixed; inset: 0; z-index: 99; display: none; flex-direction: column; gap: 14px;
    align-items: center; justify-content: center; text-align: center; padding: 24px;
    background: rgba(29, 26, 23, 0.94); color: #f3e6cf; font: 600 22px system-ui, sans-serif; }
  #go-full b { background: #c8892f; color: #1d1a17; padding: 14px 26px; border-radius: 10px; }
  #home-note { position: fixed; z-index: 98; top: calc(env(safe-area-inset-top) + 8px); left: 50%; transform: translateX(-50%);
    display: none; max-width: min(560px, 92vw); padding: 10px 40px 10px 14px; border-radius: 10px;
    background: #2a251f; border: 1px solid #6b5a44; color: #f3e6cf; font: 15px/1.45 system-ui, sans-serif; }
  /* 24 Nov: the game draws nothing in portrait on iPhone (a black screen, WebGL draw errors; landscape draws), so a phone held
     upright gets this cover until it is turned sideways. */
  #turn-phone { display: none; }
  @media (pointer: coarse) and (orientation: portrait) {
    html:not(.upright-ok) #turn-phone { display: flex; position: fixed; inset: 0; z-index: 150; flex-direction: column; gap: 18px; align-items: center;
      justify-content: center; text-align: center; padding: 28px; background: #1d1a17; color: #f3e6cf; font: 600 22px system-ui, sans-serif; }
  }
  #home-note button { position: absolute; top: 4px; right: 6px; background: none; border: 0; color: #f3e6cf; font-size: 22px; padding: 4px 8px; }
</style>
"""
    # --upright: the game draws upright (screens' fix of its own portrait sign), so the cover is off.
    if "--upright" in sys.argv:
        head_extra += "<script>document.documentElement.classList.add('upright-ok')</script>\n"
    tap = """<div id="turn-phone"><svg width="64" height="64" viewBox="0 0 64 64" fill="none" stroke="#c8892f" stroke-width="3"><rect x="20" y="6" width="24" height="44" rx="4"/><path d="M8 40a24 24 0 0 0 24 18M8 40l-2 7M8 40l7 1"/></svg>Turn your phone sideways to play</div>
<div id="go-full"><b>Tap to play full screen</b></div>
<div id="home-note"><b>Full screen on iPhone, two taps:</b> tap Share
  <svg width="16" height="20" viewBox="0 0 18 22" style="vertical-align:-4px" fill="none" stroke="#f3e6cf" stroke-width="1.8"><path d="M9 14V2M5 6l4-4 4 4"/><path d="M6 9H3v11h12V9h-3"/></svg>
  at the bottom of Safari, then <b>Add to Home Screen</b>, and open Hollowtide from its new icon.
  The icon always opens the latest version; if it ever looks old, close the app and open it again.
  <button aria-label="Close">&times;</button></div>
<script>
  (function () {
    const standalone = matchMedia("(display-mode: fullscreen), (display-mode: standalone)").matches || navigator.standalone;
    const touch = matchMedia("(pointer: coarse)").matches;
    const iphone = /iPhone|iPod/.test(navigator.userAgent);
    if (!touch || standalone) return;
    if (iphone) {
      // iPhone Safari cannot put a page in full screen: a small note on the first visit says how,
      // and closing it is remembered on the phone.
      let seen = false;
      try { seen = localStorage.getItem("hollowtide-home-note") === "closed"; } catch (e) { }
      if (seen) return;
      const note = document.getElementById("home-note");
      note.style.display = "block";
      note.querySelector("button").addEventListener("click", () => {
        note.style.display = "none";
        try { localStorage.setItem("hollowtide-home-note", "closed"); } catch (e) { }
      });
      return;
    }
    // Other phones: like a video player, the first tap goes full screen and sideways.
    const el = document.getElementById("go-full");
    const r = document.documentElement;
    if (!(r.requestFullscreen || r.webkitRequestFullscreen)) return;
    el.style.display = "flex";
    el.addEventListener("click", async () => {
      el.style.display = "none";
      try {
        await (r.requestFullscreen ? r.requestFullscreen({ navigationUI: "hide" }) : r.webkitRequestFullscreen());
        if (screen.orientation && screen.orientation.lock) await screen.orientation.lock("landscape");
      } catch (e) { }
    });
  })();
</script>
"""
    import json
    # The laptop page: noindex only. The phone head, touch mode and covers stay in the code above, and so does the debug box: a phone
    # aid (no console there) that opens on the first console error, and Unity's shader warnings at start opened it over half the
    # game in the laptop check (28 Nov). A laptop has its own console.
    if not PHONE:
        head_extra = """<meta name="robots" content="noindex, nofollow">
"""
    cut = cut_big_build_files()
    if cut:
        head_extra += JOIN_PARTS % json.dumps(cut)
    page = page.replace("</head>", head_extra + "</head>", 1)
    if PHONE:
        # Unity's mobile viewport, plus viewport-fit=cover so the page may use the space round the notch.
        page = page.replace("user-scalable=no, shrink-to-fit=yes'", "user-scalable=no, shrink-to-fit=yes, viewport-fit=cover'")
        page = re.sub(r"<body([^>]*)>", lambda m: "<body" + m.group(1) + ">" + tap, page, count=1)
        # 24 Nov (screens): the page goes phone size (canvas filling the screen) only for an iPhone, iPad, iPod or Android user agent;
        # a touch screen with another one got the desktop canvas (1600 x 900) as a band across an upright screen. A coarse pointer counts too.
        old = "if (/iPhone|iPad|iPod|Android/i.test(navigator.userAgent)) {"
        if old not in page:
            raise SystemExit("web deploy: Unity's phone test line not found in index.html; the page template changed")
        page = page.replace(old, "if (/iPhone|iPad|iPod|Android/i.test(navigator.userAgent) || matchMedia('(pointer: coarse)').matches) {", 1)
    # 30 Nov (his game online at 18 frames a second, 55 ms drawing a picture, the game's own step 0.1 ms): the canvas is drawn at one
    # dot per screen point, not at the Mac screen's double sharpness (four times fewer dots to colour).
    if "createUnityInstance(canvas, config" not in page:
        raise SystemExit("web deploy: createUnityInstance not found in index.html; the page template changed")
    # 30 Nov later: at one dot per point Safari went from 18 to 32 frames a second but he found it fuzzy; the middle, 1.5 dots per point.
    page = page.replace("createUnityInstance(canvas, config", "config.devicePixelRatio = Math.min(window.devicePixelRatio || 1, 1.5);\n        createUnityInstance(canvas, config", 1)
    # 30 Nov (his words: "there is hollowtide still on the bottom left ... Leave the full screen button bottom right of the game to
    # unfullscreen"; "when I type Esc to cancel a construction, it get rids of the full screen"): no title or logo in the bar; the
    # button puts the whole page in full screen (not Unity's canvas only), so it stays at the bottom right to leave it. Chrome then
    # keeps Esc for the game (hold Esc to leave); Safari always leaves full screen on Esc, a right click cancels there.
    for old, new in (('<div id="unity-build-title">Hollowtide</div>', ""), ('<div id="unity-logo-title-footer"></div>', "")):
        if old not in page:
            raise SystemExit("web deploy: " + old + " not found in index.html; the page template changed")
        page = page.replace(old, new, 1)
    if "unityInstance.SetFullscreen(1);" not in page:
        raise SystemExit("web deploy: SetFullscreen not found in index.html; the page template changed")
    page = page.replace("unityInstance.SetFullscreen(1);", FULL_SCREEN_JS, 1)
    page = page.replace("</head>", FULL_SCREEN_CSS + "</head>", 1)
    # 30 Nov (a friend's laptop: the 1600 by 900 game was bigger than his window and he had to scroll): the game fills the window.
    old_size = 'canvas.style.width = "1600px";\n        canvas.style.height = "900px";'
    if old_size not in page:
        raise SystemExit("web deploy: the 1600 by 900 canvas size not found in index.html; the page template changed")
    page = page.replace(old_size, 'canvas.style.width = "100vw";\n        canvas.style.height = "100vh";', 1)
    page = page.replace("</head>", FILL_WINDOW_CSS + "</head>", 1)
    # 30 Nov (his game: 24 frames a second in Safari, 42 in Chrome on the same Mac): a small note to play in Chrome, on other browsers only.
    page = page.replace("</body>", CHROME_NOTE + RECORD_NOTE + "</body>", 1)
    page = page.replace("</head>", LOADING_CSS + "</head>", 1)
    progress_line = 'document.querySelector("#unity-progress-bar-full").style.width = 100 * progress + "%";'
    if progress_line not in page:
        raise SystemExit("web deploy: the progress bar line not found in index.html; the page template changed")
    page = page.replace(progress_line, progress_line + " if (window.fttLoad) fttLoad(progress);", 1)
    page = page.replace("</head>", LOAD_WORDS % build_mb() + "</head>", 1)
    loading_pictures()
    open(os.path.join(OUT, "index.html"), "w", encoding="utf-8").write(page)
    if not PHONE:
        say("laptop page: no touch mode, no home screen app (--phone puts them back)")
    else:
        say("writing the home screen manifest (full screen, sideways)")
        open(os.path.join(OUT, "manifest.webmanifest"), "w").write("""{
  "name": "Hollowtide", "short_name": "Hollowtide",
  "start_url": "index.html?touch=1", "scope": "./",
  "display": "fullscreen", "display_override": ["fullscreen", "standalone"], "orientation": "landscape",
  "background_color": "#1d1a17", "theme_color": "#1d1a17",
  "icons": [
    {"src": "icon-180.png", "sizes": "180x180", "type": "image/png"},
    {"src": "icon-512.png", "sizes": "512x512", "type": "image/png", "purpose": "any maskable"}
  ]
}
""")
        draw_icon(os.path.join(OUT, "icon-180.png"), 180)
        draw_icon(os.path.join(OUT, "icon-512.png"), 512)

    # 24 Nov (his word through design: only records on the web): no films go up unless --films is asked; Replays on the web lists
    # the command records alone.
    if "--films" in sys.argv:
        ship_films()
    else:
        say("films: none shipped (records only on the web; --films ships them)")
    ship_records()

    say("writing _headers")
    # No Content-Encoding header: Cloudflare then gzipped the gzip again (measured 2026-11-03).
    # Served as plain bytes, the game's loader unpacks them itself (the build's decompression fallback).
    # No Content-Type either: a rule on /Build/* also caught the loader script and the browser
    # refused to run it. Cloudflare's own guess is right for every file there.
    # Always the latest game: the pages, the manifest and the icons are checked with the server on
    # every visit (no-cache), and the Build files, whose names carry a hash of their content, are
    # kept for good, because a new build gives them new names. There is no service worker, so iOS
    # holds no offline copy of an old version.
    headers = """/
  Cache-Control: no-cache, must-revalidate
/index.html
  Cache-Control: no-cache, must-revalidate
/manifest.webmanifest
  Cache-Control: no-cache, must-revalidate
/icon-*
  Cache-Control: no-cache
/TemplateData/*
  Cache-Control: no-cache
/films/*
  Cache-Control: no-cache
/records/*
  Cache-Control: no-cache
/Build/*
  Cache-Control: public, max-age=31536000, immutable
/*
  X-Robots-Tag: noindex, nofollow
"""
    open(os.path.join(OUT, "_headers"), "w").write(headers)

    size = sum(os.path.getsize(os.path.join(d, f)) for d, _, fs in os.walk(OUT) for f in fs)
    say(f"folder ready: {OUT}, {size / 1e6:.0f} MB")
    if "--no-upload" in sys.argv:
        say(f"done without upload in {time.time() - started:.0f}s")
        return 0

    # 21 Nov (the live game crashed on his iPhone at each replay load: Safari kills a page that takes too much memory): the
    # folder is served here and played in real WebKit at iPhone size, from the menu to a playing replay, and nothing goes up
    # when the game's memory passes the limit or the page crashes (game/tools/phone_memory_check.py says why).
    # 28 Nov (FTT-446): the laptop check by default, the iPhone check with --phone. --no-check (or the old --no-phone-check) skips it.
    if "--no-check" not in sys.argv and "--no-phone-check" not in sys.argv:
        name, (ok, line) = page_check()
        say((f"{name} passed: " if ok else f"{name} FAILED, nothing uploaded: ") + line)
        if not ok:
            return 1

    # Wrangler now hands Pages commands to Workers unless --force asks for the classic Pages path
    # (its own notice, 2026-11-03). The cf command would do but is not logged in on this Mac.
    listed = subprocess.run(["wrangler", "pages", "project", "list", "--force"], capture_output=True, text=True)
    if PROJECT not in listed.stdout:
        say("creating the Cloudflare Pages project " + PROJECT)
        made = subprocess.run(["wrangler", "pages", "project", "create", PROJECT, "--production-branch", "main", "--force"], capture_output=True, text=True)
        for line in (made.stdout + made.stderr).strip().splitlines()[-4:]:
            say("  " + line[:200])
        if made.returncode != 0:
            say("create failed (it may already exist), uploading anyway")
    say("uploading")
    # 29 Nov (his call: "behind a simple password ok"): wrangler takes the functions/ folder of the folder it runs in, so it runs in
    # web_gate, whose functions/_middleware.js asks for the Pages secret GAME_PASSWORD.
    gate = os.path.join(os.path.dirname(os.path.abspath(__file__)), "web_gate")
    up = subprocess.run(["wrangler", "pages", "deploy", OUT, "--project-name", PROJECT, "--branch", "main", "--commit-dirty=true", "--force"],
                        capture_output=True, text=True, cwd=gate)
    text = up.stdout + up.stderr
    urls = re.findall(r"https://[\w.-]+\.pages\.dev", text)
    for line in text.strip().splitlines()[-4:]:
        say("  " + line[:200])
    if up.returncode != 0:
        say("upload failed")
        return up.returncode
    # The project's own address is the deploy address without its first label (hollowtide-4n8.pages.dev).
    site = re.sub(r"^https://[0-9a-f]+\.", "https://", urls[-1]) if urls else "(address not found in the output)"
    say(f"online in {time.time() - started:.0f}s: {site} (this deploy: {urls[-1] if urls else '?'})")
    return 0


if __name__ == "__main__":
    sys.exit(main())
