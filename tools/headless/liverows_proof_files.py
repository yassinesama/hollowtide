"""The three live rows files of the proof scene liverows (card FTT-355), made by content/live_rows.py from a commit.

Usage: python3 -I tools/headless/liverows_proof_files.py <folder> [--commit HEAD]

Writes <folder>/liverows-a.json (the runner's life plus 7), liverows-b.json (plus 13, another good file) and liverows-bad.json (file a with a
rules tree of other rules). The scene is started with -liverows <folder>/liverows-a.json and finds the other two beside it.
"""
import json
import os
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
KIND = "runner"


def made(commit, out):
    run = subprocess.run([sys.executable, "-I", os.path.join(ROOT, "content", "live_rows.py"), "--out", out, "--commit", commit], capture_output=True, text=True)
    if run.returncode != 0:
        sys.exit(f"liverows proof files: live_rows.py failed: {run.stderr.strip() or run.stdout.strip()}")
    with open(out) as f:
        return json.load(f)


def with_life(live, extra):
    enemies = json.loads(live["files"]["enemies"])
    enemies[KIND]["hp"] = enemies[KIND]["hp"] + extra
    changed = dict(live)
    changed["files"] = dict(live["files"])
    changed["files"]["enemies"] = json.dumps(enemies, indent=2)
    return changed


def main():
    args = sys.argv[1:]
    if not args:
        sys.exit(__doc__)
    folder = os.path.abspath(args[0])
    commit = args[args.index("--commit") + 1] if "--commit" in args else "HEAD"
    os.makedirs(folder, exist_ok=True)
    base = made(commit, os.path.join(folder, "liverows-base.json"))
    a, b = with_life(base, 7), with_life(base, 13)
    bad = dict(a)
    bad["rules_tree"] = "000000000000"
    for name, live in (("liverows-a.json", a), ("liverows-b.json", b), ("liverows-bad.json", bad)):
        with open(os.path.join(folder, name), "w") as f:
            json.dump(live, f)
    life = json.loads(base["files"]["enemies"])[KIND]["hp"]
    print(f"liverows proof files in {folder}: {KIND} life built-in {life}, file a {life + 7}, file b {life + 13}, bad: rules tree 000000000000 (commit {commit})")


if __name__ == "__main__":
    main()
