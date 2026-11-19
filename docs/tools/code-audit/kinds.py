"""Read only: count quoted kind ids (from content rows) inside C# code per module."""
import os, json, re, collections
R = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide"
C = R + "/content"
def keys(f):
    try:
        j = json.load(open(os.path.join(C, f)))
    except Exception as e:
        print("cannot read", f, e); return []
    return [k for k, v in j.items() if isinstance(v, dict)] if isinstance(j, dict) else []
enemies = keys("enemies.json"); buildings = keys("buildings.json"); items = keys("items.json"); units = keys("units.json")
print("enemy rows", len(enemies), enemies)
print("building rows", len(buildings), buildings)
print("item rows", len(items), items)
print("unit rows", len(units), units)
mods = {
    "sim/Core": "sim/Core", "sim/Game": "sim/Game", "sim/View": "sim/View",
    "Bridge": "unity/Assets/Hollowtide/Bridge", "World/Core": "unity/Assets/Hollowtide/World/Core",
    "World/Game": "unity/Assets/Hollowtide/World/Game", "World/Feel": "unity/Assets/Hollowtide/World/Feel",
    "World/Editor": "unity/Assets/Hollowtide/World/Editor",
    "UI/Scripts": "unity/Assets/Hollowtide/UI/Scripts",
}
SKIP = ("/Bridge/Sim/", "/Stub/", "/Test/", "Check~", "Newcomer~")
groups = {"enemy": enemies, "building": buildings, "item": items, "unit": units}
for gname, ks in groups.items():
    pats = {k: re.compile(r'"' + re.escape(k) + r'"') for k in ks}
    print(f"\n#### quoted {gname} ids in code (comment lines skipped)")
    for name, rel in mods.items():
        tot = 0; perfile = collections.Counter(); perkind = collections.Counter()
        cmpc = 0
        for d, _, fs in os.walk(os.path.join(R, rel)):
            if any(s in d + "/" for s in SKIP): continue
            for f in fs:
                if not f.endswith(".cs"): continue
                p = os.path.join(d, f)
                for line in open(p, errors="ignore"):
                    s = line.strip()
                    if s.startswith("//") or s.startswith("///"): continue
                    for k, pat in pats.items():
                        n = len(pat.findall(line))
                        if n:
                            tot += n; perfile[f] += n; perkind[k] += n
                            if re.search(r'(==|!=|case)\s*"' + re.escape(k) + r'"', line) or re.search(r'"' + re.escape(k) + r'"\s*(=>|:|==)', line):
                                cmpc += n
        if tot:
            print(f"  {name}: {tot} literals ({cmpc} in ==/case/switch-arm form), {len(perkind)} distinct kinds, {len(perfile)} files")
            print("     top files:", perfile.most_common(6))
            print("     top kinds:", perkind.most_common(8))
