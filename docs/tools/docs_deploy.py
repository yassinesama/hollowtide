#!/usr/bin/env python3
"""Puts the review pages online for Yassine's phone: Cloudflare Pages, project "hollowtide-docs".

What it does, in plain words:
1. Copies the pages listed in PAGES (and the folders in FOLDERS) from docs/ into a clean staging folder.
2. Writes an index.html with one link per page, newest decision first (the ORDER list below).
3. Runs wrangler pages deploy on that folder, creating the project the first time.
4. Prints the address of the site.

Run it with: make docs-deploy  (from the repo root). It only reads docs/ and never touches the game build.
"""
import pathlib
import shutil
import subprocess
import sys
import tempfile
import time

ROOT = pathlib.Path(__file__).resolve().parents[2]
DOCS = ROOT / "docs"
PROJECT = "hollowtide-docs"

# (file under docs/, title on the index, one line under it). Order = review order.
# Folders under docs/ copied whole (model files for the live viewers).
FOLDERS = ["oak", "bosses", "sound/moments"]
# Shared files every page may include: the review kit (tooltips, chips, buttons) and nothing else.
FILES = ["review.css", "review.js"]

ORDER = [
    ("tutorial-steps.html", "Tutorial steps", "FTT-520: the tutorial map, 38 steps in 6 chapters, the words the player reads and 5 questions for you"),
    ("sound/voices.html", "Unit voices", "knight, archer, pyromancer, hero: the Mac speech lines in the game now beside three free voices each; pick one number per unit"),
    ("sound/new-sounds.html", "New sounds", "9 rows: fire arrow, burning shield, necromancer raise and death, a rift waking, the empty tower, saw, forge and fire; pick a number per row"),
    ("maps-croquis.html", "Valley map croquis", "three sketches of the new 200 by 260 map, two rifts, two gates; pick one and four questions"),
    ("sound/second-wave.html", "Second wave sounds", "10 rows: ballista bolt, harpoon, barrel burst, kite screech and snatch, eel bite and splash, bone archer loose, shield husk block, drowned rise; pick a letter per row"),
    ("sound/build-sounds.html", "Build sounds", "8 rows: wall upgrades, building over belts, stone hit and broken, catapult, banner light, pause; today's sound first where one exists, pick a letter per row"),
    ("belt-themes.html", "Stone looks and belt themes", "round five STONE on top: S7 the flame and frost spire sheet, S1 to S6 picked; earlier rounds folded"),
    ("sound/night.html", "Night sounds", "no music at night: two whole nights in 45 s, five beds, five sounds, pick one M or a bed plus sounds"),
    ("sound/boss-breaks.html", "Boss breaks sounds", "26 candidates: dragon fire breath, wood burning, burnt collapse, ox charge, wall burst, bigger crush, today's sound first in each row"),
    ("bosses.html", "Bosses", "the four undead bosses live, walking, biting, special attacks with their reload"),
    ("oak.html", "Oak models", "the golden oak pieces live in 3D, belt running, a chain from camp to storehouse"),
    ("sound/bosses.html", "Boss sounds", "19 candidates: crash, frost hiss, hound thud, one roar per boss, design picks marked"),
    ("building-lights.html", "Building lights", "green, amber, red lantern on every building, six questions"),
    ("swarm.html", "Swarm spacing", "four pictures of the same ten runners, pick a spacing"),
    ("sound/footsteps.html", "Footsteps", "five step sounds, pick one"),
    ("sound/axe.html", "Axe hits", "pick one"),
    ("sound/pick.html", "Pick on rock", "pick one"),
    ("sound/arrow.html", "Arrow tower", "pick one"),
    ("sound/enemy-death.html", "Enemy death", "pick one"),
    ("sound/dawn-dusk.html", "Dawn and dusk", "pick one"),
    ("sound/music.html", "Music round two", "three day and three night cuts, pick one of each"),
    ("sound/towers.html", "Tower loudness", "pick one T"),
    ("economy.html", "Economy chains", "planks and what each level unlocks, five cards"),
    ("balance.html", "Balance", "waves, bot sweep, wall numbers before and now"),
    ("level-design.html", "Level design", "features by level, name cards"),
    ("itch-page.html", "itch.io page draft", "five open questions"),
    ("reviews/code-review-2026-11-05.html", "Code review", "structure findings, seven open"),
    ("reviews/architecture-2026-11-05.html", "Architecture review", "how the parts plug together"),
    ("map/mountain-hold.png", "Mountain hold map", "the Play map from above"),
]


def say(text):
    print(time.strftime("%H:%M:%S") + " " + text, flush=True)


def main():
    out = pathlib.Path(tempfile.mkdtemp(prefix="hollowtide-docs-"))
    for rel, _, _ in ORDER:
        src = DOCS / rel
        if not src.exists():
            say("missing " + str(src))
            return 1
        dst = out / rel
        dst.parent.mkdir(parents=True, exist_ok=True)
        shutil.copy2(src, dst)
    for name in FILES:
        shutil.copy2(DOCS / name, out / name)
    for folder in FOLDERS:
        src = DOCS / folder
        if src.is_dir():
            shutil.copytree(src, out / folder, dirs_exist_ok=True)
    items = "".join(
        '<li><a href="%s">%s</a><span>%s</span></li>\n' % (rel, title, line) for rel, title, line in ORDER
    )
    (out / "index.html").write_text(
        "<!doctype html><html lang=\"en\"><head><meta charset=\"utf-8\">"
        "<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\"><title>Hollowtide reviews</title>"
        "<style>body{margin:0;background:#14171c;color:#e6e8eb;font:17px/1.4 -apple-system,Helvetica,Arial,sans-serif}"
        "main{max-width:720px;margin:0 auto;padding:24px 16px}h1{font-size:26px;margin:0 0 4px}.sub{color:#aab2bc;margin:0 0 18px}"
        "ol{padding-left:28px}li{margin:10px 0}a{color:#8cc4ff;font-weight:700;font-size:19px}li span{display:block;color:#aab2bc;font-size:15px}"
        "</style></head><body><main><h1>Hollowtide reviews</h1><p class=\"sub\">In review order. Updated %s.</p><ol>%s</ol></main></body></html>"
        % (time.strftime("%d %b %H:%M"), items)
    )
    say("staged %d pages in %s" % (len(ORDER), out))
    listed = subprocess.run(["wrangler", "pages", "project", "list", "--force"], capture_output=True, text=True)
    if PROJECT not in listed.stdout:
        say("creating the Cloudflare Pages project " + PROJECT)
        made = subprocess.run(["wrangler", "pages", "project", "create", PROJECT, "--production-branch", "main", "--force"], capture_output=True, text=True)
        if made.returncode != 0 and "already exists" not in made.stdout + made.stderr:
            say("could not create the project:\n" + made.stdout + made.stderr)
            return 1
    say("uploading")
    up = subprocess.run(["wrangler", "pages", "deploy", str(out), "--project-name", PROJECT, "--branch", "main", "--commit-dirty=true", "--force"], capture_output=True, text=True)
    if up.returncode != 0:
        say("upload failed:\n" + up.stdout + up.stderr)
        return 1
    address = [w for w in up.stdout.split() if w.startswith("https://") and "pages.dev" in w]
    say("deploy address " + (address[0] if address else "(not printed)"))
    if address:
        host = address[0].split("//")[1]
        say("site https://" + host.split(".", 1)[1] + "/")
    shutil.rmtree(out)
    return 0


if __name__ == "__main__":
    sys.exit(main())
