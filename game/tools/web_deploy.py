#!/usr/bin/env python3
"""Puts the web build online for the phone: Cloudflare Pages, project "hollowtide".

Steps, each one logged:
1. Copies unity/build/web-main to unity/build/web (the folder that goes online).
2. The game page becomes game.html, with a noindex tag, a "turn your phone" sign in portrait,
   and a check that sends anyone who did not pass the door back to it.
3. A small door page (index.html) asks for the passphrase and remembers it for the tab
   (sessionStorage). It is a door, not security: the page only holds a hash of the word.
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
<script>
  // Back to the door when the passphrase was not given in this tab.
  try { if (sessionStorage.getItem("hollowtide-door") !== "%s") location.replace("index.html"); } catch (e) { location.replace("index.html"); }
</script>
<style>
  #turn-phone { display: none; position: fixed; inset: 0; z-index: 99; background: #1d1a17; color: #f3e6cf;
    font: 600 22px system-ui, sans-serif; align-items: center; justify-content: center; text-align: center; padding: 24px; }
  @media (orientation: portrait) and (max-width: 900px) { #turn-phone { display: flex; } }
  html, body { overscroll-behavior: none; touch-action: none; }
</style>
""" % digest
    page = page.replace("</head>", head_extra + "</head>", 1)
    page = re.sub(r"<body([^>]*)>", r'<body\1><div id="turn-phone">Turn your phone sideways to play Hollowtide</div>', page, count=1)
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
</form>
<script>
  const want = "%s";
  async function hash(t) {
    const b = await crypto.subtle.digest("SHA-256", new TextEncoder().encode(t));
    return Array.from(new Uint8Array(b)).map(x => x.toString(16).padStart(2, "0")).join("");
  }
  document.getElementById("f").addEventListener("submit", async e => {
    e.preventDefault();
    const h = await hash(document.getElementById("w").value.trim());
    if (h === want) { sessionStorage.setItem("hollowtide-door", h); location.href = "game.html"; }
    else document.getElementById("no").textContent = "Not this one.";
  });
</script></body></html>
""" % digest
    open(os.path.join(OUT, "index.html"), "w", encoding="utf-8").write(door)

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
