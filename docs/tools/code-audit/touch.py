"""Read only: for a keyword, list commits whose subject mentions it and count files touched per owner area."""
import subprocess, sys, re, collections
R = "/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide"
since = sys.argv[1]
def area(p):
    if p.startswith("sim-tests/"): return "sim-tests"
    if p.startswith("sim/"): return "sim"
    if p.startswith("tools/headless"): return "headless"
    if p == "content/sounds.json" or p.startswith("docs/sound") or "/Art/Audio/" in p: return "sound"
    if p.startswith("content/"): return "content"
    if "/World/Feel/" in p or "/Art/Feel/" in p or p.startswith("docs/art"): return "feel(model)"
    if "/World/" in p or "/Bridge/" in p or p.startswith("unity/tools"): return "world"
    if "/UI/" in p: return "ui"
    if p.startswith("docs/") or p in ("CHANGELOG.md",): return "design-docs"
    return "other"
out = subprocess.run(["git", "-C", R, "log", "--since=" + since, "--pretty=format:@@%h|%ad|%s", "--date=format:%d %H:%M", "--name-only"], capture_output=True, text=True).stdout
commits = []
for block in out.split("@@")[1:]:
    lines = block.strip().split("\n")
    h, d, s = lines[0].split("|", 2)
    commits.append((h, d, s, [l for l in lines[1:] if l.strip()]))
print("commits since", since, ":", len(commits))
per_area_commits = collections.Counter()
for h, d, s, fs in commits:
    for a in set(area(f) for f in fs): per_area_commits[a] += 1
print("commits per area:", dict(per_area_commits))
for kw in sys.argv[2:]:
    rx = re.compile(kw, re.I)
    hit = [c for c in commits if rx.search(c[2])]
    files = collections.defaultdict(set); ncom = collections.Counter()
    for h, d, s, fs in hit:
        for f in fs:
            if f.endswith(".meta"): continue
            files[area(f)].add(f)
        for a in set(area(f) for f in fs): ncom[a] += 1
    tot = sum(len(v) for v in files.values())
    print(f"\n== '{kw}': {len(hit)} commits, {tot} distinct files (metas skipped)")
    for a in sorted(files, key=lambda a: -len(files[a])):
        ex = sorted(files[a])
        code = [f for f in ex if f.endswith(".cs")]
        print(f"   {a}: {len(ex)} files in {ncom[a]} commits; {len(code)} C# files; e.g. {', '.join(x.split('/')[-1] for x in ex[:9])}")
    print("   first:", hit[-1][1], hit[-1][2][:110] if hit else "")
    print("   last:", hit[0][1], hit[0][2][:110] if hit else "")
