#!/usr/bin/env python3
"""Puts the web build online for the phone: Cloudflare Pages, project "hollowtide".

Steps, each one logged:
1. Copies unity/build/web-main to unity/build/web (the folder that goes online).
2. The game page becomes game.html, with a noindex tag, a "tap to play full screen" cover on phones,
   and a check that sends anyone who did not pass the door back to it.
3. A small door page (index.html) asks for the passphrase and remembers it for the tab
   (localStorage, so a home screen icon opens straight in). A door, not security: the page holds a hash.
4. A _headers file: noindex, and the game files as plain bytes that the game's loader unpacks.
5. wrangler pages deploy, creating the project first if it does not exist.

The passphrase lives outside the repo, in ~/.config/hollowtide/door (one line).
Usage: python3 -I game/tools/web_deploy.py [--no-upload]
"""
import hashlib
import os
import re
import shutil
import subprocess
import sys
import time

REPO = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
SRC = os.path.join(REPO, "unity", "build", "web-main")
OUT = os.path.join(REPO, "unity", "build", "web")
DOOR = os.path.expanduser("~/.config/hollowtide/door")
PROJECT = "hollowtide"


def say(text):
    print(time.strftime("%H:%M:%S") + " web deploy: " + text, flush=True)


def main():
    started = time.time()
    if not os.path.exists(os.path.join(SRC, "index.html")):
        say("no web build at " + SRC + ", run make main-web-build first")
        return 1
    if not os.path.exists(DOOR):
        say("no passphrase file at " + DOOR + " (one line, the word to open the door)")
        return 1
    word = open(DOOR).read().strip()
    digest = hashlib.sha256(word.encode()).hexdigest()

    say("copying the build")
    if os.path.exists(OUT):
        shutil.rmtree(OUT)
    shutil.copytree(SRC, OUT)

    say("turning the game page into game.html")
    page = open(os.path.join(OUT, "index.html"), encoding="utf-8").read()
    head_extra = """<meta name="robots" content="noindex, nofollow">
<meta name="apple-mobile-web-app-capable" content="yes">
<meta name="mobile-web-app-capable" content="yes">
<meta name="apple-mobile-web-app-status-bar-style" content="black-translucent">
<meta name="apple-mobile-web-app-title" content="Hollowtide">
<link rel="manifest" href="manifest.webmanifest">
<script>
  // Back to the door unless this phone already gave the passphrase (remembered on the phone,
  // so the home screen icon opens straight into the game).
  try { if (localStorage.getItem("hollowtide-door") !== "%s") location.replace("index.html"); } catch (e) { location.replace("index.html"); }
</script>
<style>
  html, body { overscroll-behavior: none; touch-action: none; background: #1d1a17; }
  #go-full { position: fixed; inset: 0; z-index: 99; display: none; flex-direction: column; gap: 14px;
    align-items: center; justify-content: center; text-align: center; padding: 24px;
    background: rgba(29, 26, 23, 0.94); color: #f3e6cf; font: 600 22px system-ui, sans-serif; }
  #go-full small { font-weight: 400; font-size: 15px; max-width: 30em; opacity: 0.85; }
  #go-full b { background: #c8892f; color: #1d1a17; padding: 14px 26px; border-radius: 10px; }
</style>
""" % digest
    tap = """<div id="go-full"><b>Tap to play full screen</b><small id="go-tip"></small></div>
<script>
  // Like a video player: the first tap asks for full screen and sideways. iPhone Safari does not
  // allow full screen for a page, so there the tip says how: Share, then Add to Home Screen.
  (function () {
    const el = document.getElementById("go-full"), tip = document.getElementById("go-tip");
    const standalone = matchMedia("(display-mode: fullscreen), (display-mode: standalone)").matches || navigator.standalone;
    const touch = matchMedia("(pointer: coarse)").matches;
    const canFull = !!(document.documentElement.requestFullscreen || document.documentElement.webkitRequestFullscreen);
    const iphone = /iPhone|iPod/.test(navigator.userAgent);
    if (!touch || standalone) return;
    el.style.display = "flex";
    if (iphone) tip.textContent = "For a real full screen on iPhone: tap Share, then Add to Home Screen, and open Hollowtide from its icon.";
    else if (screen.orientation && innerHeight > innerWidth) tip.textContent = "The game turns sideways.";
    el.addEventListener("click", async () => {
      el.style.display = "none";
      try {
        const r = document.documentElement;
        if (canFull) await (r.requestFullscreen ? r.requestFullscreen({ navigationUI: "hide" }) : r.webkitRequestFullscreen());
        if (screen.orientation && screen.orientation.lock) await screen.orientation.lock("landscape");
      } catch (e) { }
    });
  })();
</script>
"""
    page = page.replace("</head>", head_extra + "</head>", 1)
    page = re.sub(r"<body([^>]*)>", lambda m: "<body" + m.group(1) + ">" + tap, page, count=1)
    if 'name="viewport"' not in page:
        page = page.replace("<head>", '<head><meta name="viewport" content="width=device-width, height=device-height, initial-scale=1, user-scalable=no">', 1)
    open(os.path.join(OUT, "game.html"), "w", encoding="utf-8").write(page)

    say("writing the door page")
    door = """<!doctype html>
<html lang="en"><head><meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<meta name="robots" content="noindex, nofollow">
<title>Hollowtide</title>
<style>
  body { margin: 0; min-height: 100vh; display: flex; align-items: center; justify-content: center;
    background: #1d1a17; color: #f3e6cf; font: 18px system-ui, sans-serif; }
  form { display: flex; flex-direction: column; gap: 12px; width: min(320px, 86vw); }
  input, button { font: inherit; padding: 12px; border-radius: 8px; border: 1px solid #6b5a44; }
  input { background: #2a251f; color: inherit; }
  button { background: #c8892f; color: #1d1a17; font-weight: 700; }
  #no { color: #e07a5f; min-height: 1.2em; }
</style></head>
<body><form id="f">
  <div>Hollowtide</div>
  <input id="w" type="password" autocomplete="off" placeholder="Passphrase" autofocus>
  <button>Open</button><div id="no"></div>
  <div id="home" style="display:none; font-size:15px; opacity:.9">For full screen on iPhone: tap
    <svg width="18" height="22" viewBox="0 0 18 22" style="vertical-align:-4px" fill="none" stroke="#f3e6cf" stroke-width="1.8"><path d="M9 14V2M5 6l4-4 4 4"/><path d="M6 9H3v11h12V9h-3"/></svg>
    then <b>Add to Home Screen</b>, and open Hollowtide from its icon.</div>
</form>
<script>
  const want = "%s";
  if (/iPhone|iPod/.test(navigator.userAgent) && !navigator.standalone) document.getElementById("home").style.display = "block";
  // A phone (a finger, not a mouse) gets the touch layout for sure: touch=1 in the address.
  const game = matchMedia("(pointer: coarse)").matches ? "game.html?touch=1" : "game.html";
  try { if (localStorage.getItem("hollowtide-door") === want) location.replace(game); } catch (e) { }
  async function hash(t) {
    const b = await crypto.subtle.digest("SHA-256", new TextEncoder().encode(t));
    return Array.from(new Uint8Array(b)).map(x => x.toString(16).padStart(2, "0")).join("");
  }
  document.getElementById("f").addEventListener("submit", async e => {
    e.preventDefault();
    const h = await hash(document.getElementById("w").value.trim());
    if (h === want) { localStorage.setItem("hollowtide-door", h); location.href = game; }
    else document.getElementById("no").textContent = "Not this one.";
  });
</script></body></html>
""" % digest
    open(os.path.join(OUT, "index.html"), "w", encoding="utf-8").write(door)

    say("writing the home screen manifest (full screen, sideways)")
    open(os.path.join(OUT, "manifest.webmanifest"), "w").write("""{
  "name": "Hollowtide", "short_name": "Hollowtide",
  "start_url": "game.html?touch=1", "display": "fullscreen", "orientation": "landscape",
  "background_color": "#1d1a17", "theme_color": "#1d1a17"
}
""")

    say("writing _headers")
    # No Content-Encoding header: Cloudflare then gzipped the gzip again (measured 2026-11-03).
    # Served as plain bytes, the game's loader unpacks them itself (the build's decompression fallback).
    # No Content-Type either: a rule on /Build/* also caught the loader script and the browser
    # refused to run it. Cloudflare's own guess is right for every file there.
    headers = """/Build/*
  Cache-Control: public, max-age=3600
/*
  X-Robots-Tag: noindex, nofollow
"""
    open(os.path.join(OUT, "_headers"), "w").write(headers)

    size = sum(os.path.getsize(os.path.join(d, f)) for d, _, fs in os.walk(OUT) for f in fs)
    say(f"folder ready: {OUT}, {size / 1e6:.0f} MB")
    if "--no-upload" in sys.argv:
        say(f"done without upload in {time.time() - started:.0f}s")
        return 0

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
    up = subprocess.run(["wrangler", "pages", "deploy", OUT, "--project-name", PROJECT, "--branch", "main", "--commit-dirty=true", "--force"], capture_output=True, text=True)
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
