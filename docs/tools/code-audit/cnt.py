"""Read only: cnt.py <regex> [show N] : count regex matches per module and top files (C#, comments skipped)."""
import os, re, sys, collections
R = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide"
pat = re.compile(sys.argv[1])
show = int(sys.argv[2]) if len(sys.argv) > 2 else 0
excl = sys.argv[3].split(",") if len(sys.argv) > 3 else []
mods = {
    "sim/Core": "sim/Core", "sim/Game": "sim/Game", "sim/View": "sim/View", "sim-tests": "sim-tests", "headless": "tools/headless",
    "Bridge": "unity/Assets/Hollowtide/Bridge", "World/Core": "unity/Assets/Hollowtide/World/Core",
    "World/Game": "unity/Assets/Hollowtide/World/Game", "World/Feel": "unity/Assets/Hollowtide/World/Feel",
    "World/Editor": "unity/Assets/Hollowtide/World/Editor", "UI/Scripts": "unity/Assets/Hollowtide/UI/Scripts",
}
SKIP = ("/Bridge/Sim/", "/obj/", "/bin/")
for name, rel in mods.items():
    per = collections.Counter(); lines = []
    for d, _, fs in os.walk(os.path.join(R, rel)):
        if any(s in d + "/" for s in SKIP): continue
        for f in fs:
            if not f.endswith(".cs") or f in excl: continue
            for i, line in enumerate(open(os.path.join(d, f), errors="ignore"), 1):
                s = line.strip()
                if s.startswith("//"): continue
                n = len(pat.findall(line))
                if n:
                    per[f] += n
                    if len(lines) < show: lines.append(f"      {f}:{i}: {s[:230]}")
    if per:
        print(f"{name}: {sum(per.values())} in {len(per)} files; top {per.most_common(7)}")
        for l in lines: print(l)
