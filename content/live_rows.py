"""The live rows file (card FTT-354, his yes on FTT-344, 27 Nov): one small file of all the tuning rows, made from a COMMIT of content/,
so the web game can take new numbers with no new build while the repository stays the one home of the numbers.

Usage: python3 -I content/live_rows.py --out <file> [--commit HEAD] [--rules-tree <12 hex>]

It reads the committed text (git show), never the working tree, and refuses, naming the files, when a file it takes has uncommitted
changes. The file (version 1) is read by the rules in card live-rows-rules:
{"version": 1, "rules_tree", "content_commit", "content_tree", "made", "files": {name: whole committed text}, "map_waves": {"maps/<name>": waves}, "map_nodes": {"maps/<name>": its "nodeKinds"}}
Environment: REPO_DIR points at another repository (the tests use a throwaway one)."""
import datetime
import json
import os
import re
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.environ.get("REPO_DIR") or os.path.dirname(HERE)
SIM_BUILD = os.path.join("unity", "Assets", "Hollowtide", "Bridge", "Sim", "Game", "SimBuild.cs")
# The tuning files, typed once here. Never words, bar, advice, tutorial, cast, counters, sounds, focus or live.
TAKEN = ["enemies", "buildings", "units", "items", "waves", "limits", "hero", "seasons", "tech", "nodes", "rings"]


def git(*args):
    run = subprocess.run(["git", "-C", ROOT, *args], capture_output=True, text=True)
    if run.returncode != 0:
        sys.exit(f"live rows: git {' '.join(args)} failed: {run.stderr.strip()}")
    return run.stdout


def committed_maps(commit):
    """The maps of content/maps/ (not designs/, not a *-design.json) at the commit, name to committed text."""
    names = git("ls-tree", "--name-only", commit, "content/maps/").split()
    return {os.path.basename(n)[:-5]: git("show", f"{commit}:{n}") for n in names if n.endswith(".json") and "-design" not in os.path.basename(n)}


def main():
    args = sys.argv[1:]
    out = args[args.index("--out") + 1] if "--out" in args else sys.exit("usage: live_rows.py --out <file> [--commit HEAD] [--rules-tree <12 hex>]")
    commit = args[args.index("--commit") + 1] if "--commit" in args else "HEAD"
    full = git("rev-parse", commit).strip()
    files = {name: git("show", f"{full}:content/{name}.json") for name in TAKEN}
    # a map's own parts the game lays live (sim Catalog.Live.cs MapFields): its waves, and (1 Dec) its own tree and rock numbers
    map_waves, map_nodes = {}, {}
    for name, text in committed_maps(full).items():
        m = json.loads(text)
        if m.get("waves") is not None:
            map_waves[f"maps/{name}"] = m["waves"]
        if m.get("nodeKinds") is not None:
            map_nodes[f"maps/{name}"] = m["nodeKinds"]
    taken_paths = [f"content/{n}.json" for n in TAKEN] + [f"content/maps/{n[5:]}.json" for n in {**map_waves, **map_nodes}]
    dirty = [line[3:] for line in git("status", "--porcelain", "--", *taken_paths).splitlines()]
    if dirty:
        sys.exit("live rows: refused, uncommitted changes in " + ", ".join(dirty) + ": commit them first, the file is made from a commit")
    rules = args[args.index("--rules-tree") + 1] if "--rules-tree" in args else None
    if rules is None:
        found = re.search(r'RulesTree = "([0-9a-f]+)"', open(os.path.join(ROOT, SIM_BUILD)).read())
        rules = found.group(1) if found else sys.exit(f"live rows: no RulesTree in {SIM_BUILD}")
    data = {"version": 1, "rules_tree": rules, "content_commit": full[:8], "content_tree": git("rev-parse", f"{full}:content").strip()[:12],
            "made": datetime.datetime.now(datetime.timezone.utc).strftime("%Y-%m-%dT%H:%M:%SZ"), "files": files, "map_waves": map_waves, "map_nodes": map_nodes}
    with open(out, "w") as f:
        json.dump(data, f, separators=(",", ":"))
    size = os.path.getsize(out)
    maps = len(map_waves)
    print(f"live rows: content {data['content_commit']} tree {data['content_tree']}, rules tree {rules} (a game built on other rules ignores the file), "
          f"{size} bytes, {len(files)} files, {maps} map{'' if maps == 1 else 's'} -> {out}")


if __name__ == "__main__":
    main()
