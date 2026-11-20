"""The safety net for the parts that only Unity can run: the drawing code, the bridge and the art.

Owner: shift-audit. Read only, no Unity, no dotnet, about two seconds. It writes down, as plain text, every fact about
those parts that a file can tell: which kinds each code file treats by name, which row keys the bridge reads, which
models, icons, pose tables and sound rows exist. The result is compared with docs/tools/architecture/golden/world-facts.txt.

    python3 -I docs/tools/architecture/world_facts.py           compare; exit 1 and print the lines that changed
    python3 -I docs/tools/architecture/world_facts.py --write   write the golden file again, on purpose

How to read a change during the refactor: a line that goes away is a special case that left that file. It must have
gone INTO the shared mechanism (a look row, the presenter), not been dropped. Check each lost line before writing the
golden file again, and say in the commit where each one went.
"""
import collections
import difflib
import json
import os
import re
import sys

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
CONTENT = os.path.join(ROOT, "content")
UNITY = os.path.join(ROOT, "unity", "Assets", "Hollowtide")
GOLDEN = os.path.join(ROOT, "docs", "tools", "architecture", "golden", "world-facts.txt")
SKIP_DIRS = ("/Bridge/Sim/", "/Stub/", "Check~", "Newcomer~", "Compile~")


def rows(name):
    j = json.load(open(os.path.join(CONTENT, name)))
    return [k for k, v in j.items() if isinstance(v, dict) and not k.startswith("_")]


def cs_files(rel):
    for d, _, fs in os.walk(os.path.join(ROOT, rel)):
        if any(s in d + "/" for s in SKIP_DIRS):
            continue
        for f in sorted(fs):
            if f.endswith(".cs"):
                yield os.path.join(d, f)


def code(path):
    return [l for l in open(path, errors="ignore") if l.strip() and not l.strip().startswith("//")]


def short(path):
    return os.path.relpath(path, ROOT)


def names_by_file(title, ids, folders):
    """For each kind: every code file that types its name, with how often. The map of the special cases."""
    out = [f"## {title}"]
    pat = re.compile(r'"(' + "|".join(re.escape(k) for k in sorted(ids, key=len, reverse=True)) + r')"')
    where = collections.defaultdict(collections.Counter)
    for rel in folders:
        for p in cs_files(rel):
            for line in code(p):
                for k in pat.findall(line):
                    where[k][short(p)] += 1
    for k in ids:
        if not where[k]:
            out.append(f"{k}: typed nowhere")
            continue
        for f in sorted(where[k]):
            out.append(f"{k}: {f} x{where[k][f]}")
    return out


def name_lists():
    """The lists and switches that pick how an enemy is drawn, as they are written."""
    out = ["## Lists that pick the drawing path of an enemy"]
    game = os.path.join(UNITY, "World", "Game")

    def quoted(text):
        return sorted(set(re.findall(r'"([a-z_]+)"', text)))

    def source(name):
        """A code file's text, or nothing when the file is gone (its special cases moved into the shared mechanism)."""
        path = os.path.join(game, name)
        return open(path, errors="ignore").read() if os.path.exists(path) else ""

    wg = source("WorldGame.cs")
    a = wg.find("return name switch")
    b = wg.find("};", a)
    arms = [l.strip() for l in wg[a:b].splitlines() if "=>" in l and not l.strip().startswith("//")]
    out.append("crowd switch arms: " + " | ".join(re.split(r"\s*=>", l)[0] for l in arms))
    cl = source("CreatureLook.cs")
    for field in ("Names", "Skinned", "BakedNames"):
        m = re.search(r"\b" + field + r"\s*=\s*\{([^}]*)\}", cl)
        out.append(f"CreatureLook.{field}: " + (", ".join(quoted(m.group(1))) if m else "(not found)"))
    bl = source("BossLook.cs")
    out.append("BossLook names compared: " + ", ".join(sorted(set(re.findall(r'Name\s*[!=]=\s*"([a-z_]+)"', bl)))))
    out.append("BossLook table keys: " + ", ".join(sorted(set(re.findall(r'\["([a-z_]+)"\]\s*=', bl)))))
    dr = source("WorldGame.Drakeling.cs")
    a = dr.find("FlyerSpecs =")
    out.append("FlyerSpecs: " + (", ".join(quoted(dr[a:dr.find("};", a)])) if a >= 0 else "(gone: the flyers are rows of data now)"))
    ul = source("UnitLook.cs")
    out.append("UnitLook arms: " + ", ".join(sorted(set(re.findall(r'"([a-z_]+)"\s*=>', ul)))))
    posed = sorted(f for f in os.listdir(game) if re.match(r"WorldGame\.(Giant|Ram|Catapult|Exploder|Clogger|Drakeling)\.cs$", f))
    out.append("hand made posed drawers: " + ", ".join(posed))
    for f in posed:
        text = "".join(code(os.path.join(game, f)))
        out.append(f"  {f}: kinds {', '.join(k for k in quoted(text) if k in ENEMIES) or 'none typed'}; numbers typed "
                   + str(len(re.findall(r"(?<![\w.])\d+\.\d+f\b", text))))
    return out


def bridge_keys():
    """Every row key the bridge and the drawing code read from JSON by themselves, per file."""
    out = ["## JSON keys read by hand outside the rules loader"]
    pat = re.compile(r'\[\s*"([A-Za-z_][A-Za-z0-9_.]*)"\s*\]')
    for rel in ("unity/Assets/Hollowtide/Bridge", "unity/Assets/Hollowtide/World"):
        for p in cs_files(rel):
            if os.path.basename(p).startswith("Parade"):
                continue
            keys = collections.Counter()
            for line in code(p):
                if re.search(r"\b(JObject|JToken|JArray)\b", line) or pat.search(line):
                    for k in pat.findall(line):
                        keys[k] += 1
            if keys:
                out.append(f"{short(p)}: " + ", ".join(f"{k} x{n}" for k, n in sorted(keys.items())))
    return out


def files_under(title, base, exts, depth_names=True):
    out = [f"## {title}"]
    if not os.path.isdir(base):
        return out + ["(folder missing)"]
    found = []
    for d, _, fs in os.walk(base):
        for f in fs:
            if f.endswith(exts):
                found.append(os.path.relpath(os.path.join(d, f), base))
    return out + sorted(found)


def art_table():
    text = open(os.path.join(UNITY, "World", "Resources", "World", "ArtTable.asset"), errors="ignore").read()
    return ["## Models the game can find (art table)"] + sorted(set(re.findall(r"^  - (\S+)$", text, re.M)))


def pose_tables():
    out = ["## Pose tables (game copy): poses per file"]
    base = os.path.join(UNITY, "World", "Resources", "World", "Poses")
    for f in sorted(os.listdir(base)):
        if not f.endswith(".json"):
            continue
        j = json.load(open(os.path.join(base, f)))
        for k in sorted(j) if isinstance(j, dict) else []:
            v = j[k]
            size = len(v) if isinstance(v, (dict, list)) else v
            names = (": " + ", ".join(sorted(v))) if isinstance(v, dict) and len(v) <= 60 else ""
            out.append(f"{f} {k} = {size}{names}")
    return out


def present_blocks():
    """The posed kinds that are rows of data: the "present" block of each pose table, as the one presenter reads it."""
    out = ["## Posed monsters shown from data (present block of the pose table)"]
    base = os.path.join(UNITY, "World", "Resources", "World", "Poses")
    for f in sorted(os.listdir(base)):
        if f.endswith(".json"):
            p = json.load(open(os.path.join(base, f))).get("present")
            out.append(f"{f[:-5]}: " + (json.dumps(p, sort_keys=True) if p else "no present block (still drawn by its own code)"))
    return out


def sounds():
    out = ["## Sound rows"]
    j = json.load(open(os.path.join(CONTENT, "sounds.json")))
    for group in ("events", "loops", "random"):
        for k in sorted(j.get(group, {})):
            v = j[group][k]
            clip = v.get("clip") if isinstance(v, dict) else v
            clip = ", ".join(clip) if isinstance(clip, list) else clip
            out.append(f"{group} {k}: {clip}")
    return out


ENEMIES = rows("enemies.json")


def facts():
    world = ["unity/Assets/Hollowtide/World", "unity/Assets/Hollowtide/Bridge", "unity/Assets/Hollowtide/UI/Scripts"]
    parts = [
        name_lists(),
        names_by_file("Enemy kinds typed by name, per code file", ENEMIES, world),
        names_by_file("Building kinds typed by name, per code file", rows("buildings.json"), world),
        names_by_file("Soldier kinds typed by name, per code file", rows("units.json"), world),
        bridge_keys(),
        art_table(),
        files_under("Enemy models exported", os.path.join(UNITY, "Art", "Feel", "enemies"), (".glb", ".fbx")),
        files_under("Icons", os.path.join(UNITY, "UI", "Resources", "Icons"), (".png",)),
        pose_tables(),
        present_blocks(),
        sounds(),
    ]
    return "\n\n".join("\n".join(p) for p in parts) + "\n"


def main():
    now = facts()
    if "--write" in sys.argv or not os.path.exists(GOLDEN):
        os.makedirs(os.path.dirname(GOLDEN), exist_ok=True)
        open(GOLDEN, "w").write(now)
        print(f"golden written: {short(GOLDEN)}, {now.count(chr(10))} lines")
        return 0
    was = open(GOLDEN).read()
    if was == now:
        print(f"world facts unchanged ({now.count(chr(10))} lines)")
        return 0
    lines = [l for l in difflib.unified_diff(was.splitlines(), now.splitlines(), "golden", "now", lineterm="", n=0)
             if not l.startswith(("---", "+++", "@@"))]
    print(f"world facts CHANGED: {len(lines)} lines differ. '-' was there before, '+' is new.")
    for l in lines[:80]:
        print("  " + l)
    if len(lines) > 80:
        print(f"  ... and {len(lines) - 80} more")
    return 1


if __name__ == "__main__":
    sys.exit(main())
