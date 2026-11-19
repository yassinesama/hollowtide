"""Read only: list C# files per module with line counts, and asmdef references."""
import os, json, sys
R = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide"
SKIP = ("/Bridge/Sim/", "/.build/", "/obj/", "/bin/", "/Library/", "/PackageCache/")
mods = {
    "sim/Core": "sim/Core", "sim/Game": "sim/Game", "sim/View": "sim/View", "sim-tests": "sim-tests",
    "tools/headless": "tools/headless",
    "Bridge": "unity/Assets/Hollowtide/Bridge", "World": "unity/Assets/Hollowtide/World",
    "UI": "unity/Assets/Hollowtide/UI", "Scripts": "unity/Assets/Hollowtide/Scripts",
    "Editor": "unity/Assets/Hollowtide/Editor",
}
top = int(sys.argv[1]) if len(sys.argv) > 1 else 14
for name, rel in mods.items():
    rows = []
    for d, _, fs in os.walk(os.path.join(R, rel)):
        if any(s in d + "/" for s in SKIP):
            continue
        for f in fs:
            if f.endswith(".cs"):
                p = os.path.join(d, f)
                with open(p, errors="ignore") as h:
                    n = sum(1 for _ in h)
                rows.append((n, os.path.relpath(p, os.path.join(R, rel))))
    rows.sort(reverse=True)
    print(f"== {name}: {len(rows)} files, {sum(n for n, _ in rows)} lines")
    # subfolder totals
    sub = {}
    for n, p in rows:
        k = p.split("/")[0] if "/" in p else "."
        a = sub.setdefault(k, [0, 0]); a[0] += 1; a[1] += n
    print("   subfolders:", ", ".join(f"{k}({v[0]}f,{v[1]}l)" for k, v in sorted(sub.items(), key=lambda x: -x[1][1])))
    for n, p in rows[:top]:
        print(f"   {n:6d} {p}")
print("== asmdef references")
for d, _, fs in os.walk(R):
    if any(s in d + "/" for s in ("/Library/", "/PackageCache/", "/Bridge/Sim/", "/Packages/")):
        continue
    for f in fs:
        if f.endswith(".asmdef"):
            j = json.load(open(os.path.join(d, f)))
            print("  ", j.get("name"), "->", j.get("references"), "noEngine=", j.get("noEngineReferences"))
