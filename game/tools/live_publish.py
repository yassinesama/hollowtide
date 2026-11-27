#!/usr/bin/env python3
"""make live-publish (card FTT-356, his yes on FTT-344, 27 Nov): checks the live numbers and puts them online.

He changes a number in content/, tries it on the Mac, commits, then runs make live-publish. Players get the new numbers at their next
page load, with no build and no redeploy. The file lives in its own tiny Cloudflare Pages site, hollowtide-live, so publishing numbers
can never touch the game's files. Its address is the one line of content/live.json.

Steps, each one logged with the time:
1. makes rows.json from the COMMIT of content/ with content/live_rows.py (never from unsaved edits) into tmp/live-site/;
2. writes a "prepared" line in docs/live-rows-published.jsonl (one line per publish, a failed line is never deleted);
3. checks before any upload: content/audit.py green, and the rules load the rows (the sim's own loader, content/headless_tool.py,
   on a copy of the committed content/ with the rows of the file written back in). A red check uploads nothing;
4. writes tmp/live-site/_headers: any site may read the file (the itch.io copy of the game lives elsewhere), never cached, not indexed;
5. wrangler pages deploy of tmp/live-site;
6. reads the address back and compares its stamps with the file just made; the line becomes "published", or "failed" with why.

Usage: python3 -I game/tools/live_publish.py [--no-upload]   (--no-upload stops after step 4, writes no record)
"""
import datetime
import importlib.util
import json
import os
import shutil
import subprocess
import sys
import tarfile
import time
import urllib.request
import uuid

HERE = os.path.dirname(os.path.abspath(__file__))
TOOL_REPO = os.path.dirname(os.path.dirname(HERE))
ROOT = TOOL_REPO
SITE = os.path.join(ROOT, "tmp", "live-site")
RECORD = os.path.join(ROOT, "docs", "live-rows-published.jsonl")
PROJECT = "hollowtide-live"
HEADERS = "/rows.json\n  Access-Control-Allow-Origin: *\n  Cache-Control: no-cache, must-revalidate\n  X-Robots-Tag: noindex\n"
STAMPS = ["content_commit", "content_tree", "rules_tree", "made"]
TRIES = 8
WAIT = 5


def say(text):
    print(time.strftime("%H:%M:%S") + " " + text, flush=True)


def git(*args):
    return subprocess.run(["git", "-C", ROOT, *args], capture_output=True, text=True, check=True).stdout


def write_record(entry):
    """Adds the line of this run, or rewrites it in place when it is already there (same run_id). Other lines are kept as they are."""
    lines = []
    if os.path.exists(RECORD):
        with open(RECORD) as f:
            lines = [json.loads(line) for line in f if line.strip()]
    lines = [entry if line.get("run_id") == entry["run_id"] else line for line in lines]
    if entry not in lines:
        lines.append(entry)
    with open(RECORD, "w") as f:
        f.writelines(json.dumps(line) + "\n" for line in lines)


def checks(rows_path):
    """Problems that stop the upload, one line each: the content audit, then the rules loading the rows."""
    problems = []
    audit = subprocess.run([sys.executable, "-I", os.path.join(ROOT, "content", "audit.py")], cwd=ROOT, capture_output=True, text=True)
    if audit.returncode:
        problems.append("content/audit.py is red: " + " | ".join((audit.stdout + audit.stderr).strip().splitlines()[-5:]))
    with open(rows_path) as f:
        rows = json.load(f)
    folder = os.path.join(ROOT, "tmp", "live-site-check")
    shutil.rmtree(folder, ignore_errors=True)
    os.makedirs(folder)
    archive = os.path.join(folder, "content.tar")
    git("archive", "--format=tar", "-o", archive, rows["content_commit"], "content")
    with tarfile.open(archive) as tar:
        tar.extractall(folder, filter="data")
    content = os.path.join(folder, "content")
    for name, text in rows["files"].items():
        with open(os.path.join(content, name + ".json"), "w") as f:
            f.write(text)
    for key, waves in rows["map_waves"].items():
        path = os.path.join(content, key + ".json")
        with open(path) as f:
            data = json.load(f)
        data["waves"] = waves
        with open(path, "w") as f:
            json.dump(data, f)
    spec = importlib.util.spec_from_file_location("headless_tool", os.path.join(TOOL_REPO, "content", "headless_tool.py"))
    headless = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(headless)
    try:
        problems += ["the rules refuse the rows: " + " ".join(e.split())[:400] for e in headless.load_errors(content)]
    except RuntimeError as e:
        problems.append(str(e).splitlines()[0])
    return problems


def upload():
    """wrangler pages deploy of the site folder; (worked, why not)."""
    up = subprocess.run(["wrangler", "pages", "deploy", SITE, "--project-name", PROJECT, "--branch", "main", "--commit-dirty=true", "--force"],
                        capture_output=True, text=True)
    return up.returncode == 0, (up.stdout + up.stderr).strip()[-600:]


def read_back(address):
    request = urllib.request.Request(address + "?t=" + str(time.time()), headers={"Cache-Control": "no-cache", "User-Agent": "live-publish"})
    with urllib.request.urlopen(request, timeout=30) as response:
        return json.loads(response.read())


def main(argv):
    started = time.time()
    unknown = [a for a in argv if a != "--no-upload"]
    if unknown:
        say("refused: unknown " + " ".join(unknown) + "; the only option is --no-upload; nothing made, nothing online")
        return 2
    no_upload = "--no-upload" in argv
    say("live publish: start" + (" (no upload)" if no_upload else ""))
    address = json.loads(git("show", "HEAD:content/live.json")).get("address", "")
    if not address:
        say("refused: content/live.json has no address (committed), so the game would not read the file; nothing made")
        return 1
    os.makedirs(SITE, exist_ok=True)
    rows_path = os.path.join(SITE, "rows.json")
    say("making rows.json from the committed content/")
    made = subprocess.run([sys.executable, "-I", os.path.join(TOOL_REPO, "content", "live_rows.py"), "--out", rows_path],
                          env={**os.environ, "REPO_DIR": ROOT}, capture_output=True, text=True)
    if made.returncode:
        say("refused: " + (made.stdout + made.stderr).strip())
        return 1
    say(made.stdout.strip())
    with open(rows_path) as f:
        rows = json.load(f)
    entry = {"run_id": str(uuid.uuid4()), "when": datetime.datetime.now(datetime.timezone.utc).strftime("%Y-%m-%dT%H:%M:%SZ"),
             "status": "prepared", **{k: rows[k] for k in STAMPS}, "address": address}
    if not no_upload:
        write_record(entry)
        say("record: prepared, run " + entry["run_id"][:8])

    def fail(why):
        if not no_upload:
            entry.update(status="failed", why=why)
            write_record(entry)
        say("failed, nothing new online: " + why)
        return 1

    say("checking: content audit and the rules loading the rows")
    t = time.time()
    problems = checks(rows_path)
    if problems:
        for p in problems:
            say("  " + p)
        return fail("; ".join(problems))
    say(f"checks green in {time.time() - t:.0f}s")
    with open(os.path.join(SITE, "_headers"), "w") as f:
        f.write(HEADERS)
    say("wrote _headers: any site may read it, never cached, not indexed")
    if no_upload:
        say("stopped before the upload (--no-upload): " + SITE)
        return 0
    say("uploading to the Cloudflare Pages site " + PROJECT)
    t = time.time()
    worked, why = upload()
    if not worked:
        return fail("upload: " + why)
    say(f"uploaded in {time.time() - t:.0f}s, reading the address back")
    online = {}
    for attempt in range(TRIES):
        try:
            online = read_back(address)
        except Exception as e:  # a network hiccup while the site settles: try again
            online = {"error": str(e)}
        if all(online.get(k) == rows[k] for k in STAMPS):
            break
        time.sleep(WAIT)
    else:
        return fail("the address still shows other stamps: " + json.dumps({k: online.get(k) for k in STAMPS + ["error"] if k in online}))
    entry.update(status="published")
    write_record(entry)
    say(f"done in {time.time() - started:.0f}s")
    say(f"online: numbers of commit {rows['content_commit']}, made {rows['made']}, at {address}; players get them at their next page load; "
        f"a game built on other rules than {rows['rules_tree']} ignores them")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
