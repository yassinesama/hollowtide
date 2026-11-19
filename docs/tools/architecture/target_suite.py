"""The TARGET suite: checks that are red today on purpose and turn green when the code reaches the clean shape.

Owner: shift-audit. Read only, no Unity, no dotnet, about two seconds.

    python3 -I docs/tools/architecture/target_suite.py            print every target with its count; exit 1 only if a count ROSE
    python3 -I docs/tools/architecture/target_suite.py --strict   exit 1 while any target is still red
    python3 -I docs/tools/architecture/target_suite.py --record   write today's counts as the new ceiling (only after a count went down)

The ceiling lives in docs/architecture-target-counts.json. A count may only go down: a commit that raises one
is adding to the mess the refactor is removing (a new kind name typed in drawing code, a new hand parse of a
content file, a second copy of the same lines). That is the guard for the three rules the owner gave:
do not repeat yourself, keep similar things together, refactor instead of patching.

Each target is one function returning (count, examples). Green is count == goal (0 unless said otherwise).
"""
import collections
import json
import os
import re
import sys

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
CONTENT = os.path.join(ROOT, "content")
UNITY = os.path.join(ROOT, "unity", "Assets", "Hollowtide")
COUNTS = os.path.join(ROOT, "docs", "architecture-target-counts.json")

# Code that is allowed to name kinds or is not the game: the sim copy inside Unity, stubs, test scenes, proof scenes.
SKIP_DIRS = ("/Bridge/Sim/", "/Stub/", "/Test/", "Check~", "Newcomer~", "Compile~", "/Editor/")
PROOF_FILES = ("Parade", "LookChecks", "AdminScript", "PlaytestLog", "KeyPresser")


def rows(name):
    """The kind ids of one content table: its keys whose value is a row."""
    j = json.load(open(os.path.join(CONTENT, name)))
    return [k for k, v in j.items() if isinstance(v, dict) and not k.startswith("_")]


def cs_files(rel, proof=False):
    """Every C# file under a folder of the repo, the sim copy, stubs and test scenes left out."""
    base = os.path.join(ROOT, rel)
    for d, _, fs in os.walk(base):
        if any(s in d + "/" for s in SKIP_DIRS):
            continue
        for f in sorted(fs):
            if not f.endswith(".cs"):
                continue
            if not proof and f.startswith(PROOF_FILES):
                continue
            yield os.path.join(d, f)


def code_lines(path):
    """(line number, text) of the lines that are code, comment lines left out."""
    for n, line in enumerate(open(path, errors="ignore"), 1):
        s = line.strip()
        if s and not s.startswith("//"):
            yield n, line


def short(path):
    return os.path.relpath(path, ROOT)


def literal_count(folders, ids):
    """How many times a kind id is typed as a quoted word in code."""
    pat = re.compile(r'"(' + "|".join(re.escape(k) for k in sorted(ids, key=len, reverse=True)) + r')"')
    per = collections.Counter()
    for rel in folders:
        for p in cs_files(rel):
            for _, line in code_lines(p):
                n = len(pat.findall(line))
                if n:
                    per[short(p)] += n
    return sum(per.values()), [f"{f}: {n}" for f, n in per.most_common(5)]


WORLD = ["unity/Assets/Hollowtide/World"]
UI = ["unity/Assets/Hollowtide/UI/Scripts"]
BRIDGE = ["unity/Assets/Hollowtide/Bridge"]


def t_enemy_names_world():
    return literal_count(WORLD, rows("enemies.json"))


def t_building_names_world():
    return literal_count(WORLD, rows("buildings.json"))


def t_unit_names_world():
    return literal_count(WORLD, rows("units.json"))


def t_kind_names_ui():
    return literal_count(UI, rows("enemies.json") + rows("buildings.json") + rows("units.json"))


def t_kind_names_bridge():
    return literal_count(BRIDGE, rows("enemies.json") + rows("buildings.json") + rows("units.json"))


def t_hand_kind_caches():
    """A drawer that keeps its own copy of a kind number (int giantKind = -2). One per hand made drawer."""
    pat = re.compile(r"\bint\s+(\w+Kind(?:\s*=\s*-2)?(?:\s*,\s*\w+\s*=\s*-2)*)\s*=\s*-2\s*;|\bint\s+\w*[kK]ind\w*\s*=\s*-2\b")
    hits = []
    for p in cs_files("unity/Assets/Hollowtide/World"):
        for n, line in code_lines(p):
            if pat.search(line):
                hits.append(f"{short(p)}:{n}")
    return len(hits), hits[:5]


def t_silent_default_look():
    """An unknown enemy silently drawn as a runner (the `_ =>` arm of the crowd look)."""
    hits = []
    for p in cs_files("unity/Assets/Hollowtide/World"):
        for n, line in code_lines(p):
            if re.search(r"^\s*_\s*=>\s*CrowdRenderer\.Bake\(", line):
                hits.append(f"{short(p)}:{n}")
    return len(hits), hits


def t_upgrade_ladders():
    """Building rows that still carry an old upgrade ladder (material costs or level arrays) instead of tiers only."""
    old = ("stoneUpgradeCost", "ironUpgradeCost", "levelDamage", "levelRange", "levelRate")
    j = json.load(open(os.path.join(CONTENT, "buildings.json")))
    bad = [k for k, v in j.items() if isinstance(v, dict) and any(o in v for o in old)]
    return len(bad), bad[:6]


def t_height_side_door():
    """The drawing side working out ground height from plateau numbers handed round the snapshot."""
    hits = []
    for rel in WORLD + UI + BRIDGE:
        for p in cs_files(rel):
            for n, line in code_lines(p):
                if re.search(r"\bPlateau(Heights|Runs)\b", line):
                    hits.append(f"{short(p)}:{n}")
    return len(hits), hits[:5]


def json_reads(folders):
    pat = re.compile(r"\b(JObject|JToken|JArray|JsonConvert|JsonUtility)\b")
    per = collections.Counter()
    for rel in folders:
        for p in cs_files(rel):
            for _, line in code_lines(p):
                if pat.search(line):
                    per[short(p)] += 1
    return sum(per.values()), [f"{f}: {n}" for f, n in per.most_common(5)]


def t_json_reads_bridge():
    """Lines in the bridge that parse JSON themselves instead of asking the sim's loader."""
    return json_reads(BRIDGE)


def t_json_reads_world():
    """Lines in the drawing code that parse JSON themselves."""
    return json_reads(WORLD)


def t_new_run_hand_list():
    """Statements in the hand written 'new run' cleanup of WorldGame.cs. Goal: 3 (drop the models, reset the run scope, not ready)."""
    text = open(os.path.join(UNITY, "World", "Game", "WorldGame.cs"), errors="ignore").read()
    a = text.find("// A new run (Play again)")
    b = text.find("ready = false;", a)
    if a < 0 or b < 0:
        return 0, ["the block was not found: the cleanup moved, point this check at its new place"]
    block = "\n".join(l for l in text[a:b].splitlines() if not l.strip().startswith("//"))
    n = block.count(";") + 1
    return n, [f"unity/Assets/Hollowtide/World/Game/WorldGame.cs: {n} statements"]


def t_core_game_words():
    """Words this game invented, inside the rules core that should hold none."""
    words = r"dome|junk|skull|boss|dragon|colossus|hound|clogger|drakeling|golem|hearth|rift|necromancer|catapult|ram_carrier|exploder|siege"
    pat = re.compile(r"(?i)(" + words + r")")
    per = collections.Counter()
    for p in cs_files("sim/Core"):
        for _, line in code_lines(p):
            n = len(pat.findall(line))
            if n:
                per[short(p)] += n
    return sum(per.values()), [f"{f}: {n}" for f, n in per.most_common(5)]


def t_tests_on_live_content():
    """The rules tests read the live content folder by default (1) instead of a frozen copy (0)."""
    text = open(os.path.join(ROOT, "sim-tests", "Fixtures.cs"), errors="ignore").read()
    m = re.search(r"public static string ContentDir\s*=>[^\n]*", text)
    live = bool(m and re.search(r'Path\.Combine\(RepoRoot,\s*"content"\)', m.group(0)))
    return (1 if live else 0), ["sim-tests/Fixtures.cs ContentDir"] if live else []


def t_raw_event_numbers():
    """An event compared with a bare number (e.Type == 83) instead of its name."""
    pat = re.compile(r"\.Type\s*(==|!=)\s*\d+\b")
    hits = []
    for rel in WORLD + UI + BRIDGE:
        for p in cs_files(rel):
            for n, line in code_lines(p):
                if pat.search(line):
                    hits.append(f"{short(p)}:{n}")
    return len(hits), hits[:5]


def t_thing_completeness():
    """Enemy kinds missing one of: a words line, a cast row, an icon, a model. One id should yield all of them."""
    j = json.load(open(os.path.join(CONTENT, "enemies.json")))
    cast = json.load(open(os.path.join(CONTENT, "cast.json")))
    art = open(os.path.join(UNITY, "World", "Resources", "World", "ArtTable.asset"), errors="ignore").read()
    art_names = set(re.findall(r"^  - (\S+)$", art, re.M))
    icons = os.path.join(UNITY, "UI", "Resources", "Icons", "Enemies")
    crowd = open(os.path.join(UNITY, "World", "Game", "WorldGame.cs"), errors="ignore").read()
    missing = []
    for k, v in j.items():
        if not isinstance(v, dict) or k.startswith("_") or v.get("retired"):
            continue
        gaps = []
        if not v.get("displayName") or not v.get("what"):
            gaps.append("words")
        if k not in cast:
            gaps.append("cast")
        if not os.path.exists(os.path.join(icons, k + ".png")):
            gaps.append("icon")
        if k not in art_names and f'"{k}"' not in crowd:
            gaps.append("model")
        if gaps:
            missing.append(f"{k}: {', '.join(gaps)}")
    return len(missing), missing[:6]


def t_pose_copies_differ():
    """Pose tables whose source (docs/art/enemies/poses) and game copy (World/Resources/World/Poses) differ or lack a twin."""
    a = os.path.join(ROOT, "docs", "art", "enemies", "poses")
    b = os.path.join(UNITY, "World", "Resources", "World", "Poses")
    # <kind>.points.json is the model sheet beside the source, never copied to the game: left out.
    fa = {f for f in os.listdir(a) if f.endswith(".json") and not f.endswith(".points.json")} if os.path.isdir(a) else set()
    fb = {f for f in os.listdir(b) if f.endswith(".json")} if os.path.isdir(b) else set()
    bad = sorted(fa ^ fb)
    for f in sorted(fa & fb):
        if open(os.path.join(a, f), "rb").read() != open(os.path.join(b, f), "rb").read():
            bad.append(f + " (differs)")
    return len(bad), bad[:6]


def t_copied_code():
    """Runs of 8 identical code lines that appear in two places in the drawing, bridge or screen code (the same thing written twice)."""
    win = 8
    seen = {}
    dup = collections.Counter()
    for rel in WORLD + UI + BRIDGE:
        for p in cs_files(rel):
            lines = [re.sub(r"\s+", " ", l.strip()) for _, l in code_lines(p)]
            lines = [l for l in lines if len(l) > 12]
            last = -win
            for i in range(len(lines) - win + 1):
                key = hash("\n".join(lines[i:i + win]))
                if key in seen and seen[key] != (p, i):
                    if i - last >= win:
                        dup[short(p)] += 1
                        last = i
                else:
                    seen[key] = (p, i)
    return sum(dup.values()), [f"{f}: {n}" for f, n in dup.most_common(5)]


def t_giant_files():
    """Code files over 1500 lines: several jobs in one file. Proof scenes left out."""
    big = []
    for rel in ["sim", "unity/Assets/Hollowtide/World", "unity/Assets/Hollowtide/UI/Scripts", "unity/Assets/Hollowtide/Bridge"]:
        for p in cs_files(rel):
            n = sum(1 for _ in open(p, errors="ignore"))
            if n > 1500:
                big.append((n, short(p)))
    big.sort(reverse=True)
    return len(big), [f"{f}: {n} lines" for n, f in big[:6]]


def t_drop_a_folder():
    """A new monster added by dropping one folder (packs/<game>/things/enemies/<id>/thing.json) with no code change. 1 until the pack loader exists."""
    packs = os.path.join(ROOT, "packs")
    ok = os.path.isdir(packs) and any("thing.json" in fs for _, _, fs in os.walk(packs))
    return (0 if ok else 1), [] if ok else ["no packs folder with a thing.json yet"]


# (id, plain name, function, goal, when: "jam" = before 1 Dec, "after" = after the jam)
TARGETS = [
    ("B1a", "Monster names typed in drawing code", t_enemy_names_world, 0, "after"),
    ("B1b", "Building names typed in drawing code", t_building_names_world, 0, "after"),
    ("B1c", "Soldier names typed in drawing code", t_unit_names_world, 0, "after"),
    ("B1d", "Kind names typed in screen code", t_kind_names_ui, 0, "after"),
    ("B1e", "Kind names typed in the bridge", t_kind_names_bridge, 0, "after"),
    ("B2a", "Drawers keeping their own kind number", t_hand_kind_caches, 0, "jam"),
    ("B2b", "Unknown monster silently drawn as a runner", t_silent_default_look, 0, "jam"),
    ("B3", "Building rows with an old upgrade ladder", t_upgrade_ladders, 0, "jam"),
    ("B4", "Ground height worked out outside the rules", t_height_side_door, 0, "after"),
    ("B5a", "JSON parsed by hand in the bridge", t_json_reads_bridge, 0, "jam"),
    ("B5b", "JSON parsed by hand in drawing code", t_json_reads_world, 0, "after"),
    ("B6a", "Monsters missing words, cast, icon or model", t_thing_completeness, 0, "jam"),
    ("B6b", "Pose tables whose two copies differ", t_pose_copies_differ, 0, "jam"),
    ("B7", "Add a monster by dropping one folder", t_drop_a_folder, 0, "after"),
    ("B8", "Statements in the hand written new run cleanup", t_new_run_hand_list, 3, "jam"),
    ("B9", "This game's words inside the rules core", t_core_game_words, 0, "after"),
    ("B10", "Rules tests reading the live content folder", t_tests_on_live_content, 0, "jam"),
    ("B11", "Events compared with a bare number", t_raw_event_numbers, 0, "jam"),
    ("B12", "Same 8 lines written in two places", t_copied_code, 0, "after"),
    ("B13", "Code files over 1500 lines", t_giant_files, 0, "after"),
]


def main():
    strict = "--strict" in sys.argv
    record = "--record" in sys.argv
    verbose = "--why" in sys.argv
    ceiling = json.load(open(COUNTS)) if os.path.exists(COUNTS) else {}
    now, rose, red = {}, [], 0
    for tid, name, fn, goal, when in TARGETS:
        count, examples = fn()
        now[tid] = count
        top = ceiling.get(tid)
        green = count <= goal
        red += 0 if green else 1
        state = "green" if green else "red  "
        note = ""
        if top is not None and count > top:
            rose.append(f"{tid} {name}: {top} -> {count}")
            note = f"   ROSE from {top}"
        elif top is not None and count < top:
            note = f"   down from {top}"
        print(f"{state} {tid:4} {count:5} (goal {goal}, {when:5})  {name}{note}")
        if verbose or note.startswith("   ROSE"):
            for ex in examples:
                print(f"             {ex}")
    print(f"\n{len(TARGETS) - red} green, {red} red of {len(TARGETS)} targets")
    if record:
        json.dump(now, open(COUNTS, "w"), indent=1)
        open(COUNTS, "a").write("\n")
        print("ceiling written to", short(COUNTS))
        return 0
    if rose:
        print("\nA count ROSE. The rule: these numbers only go down. Move the new case into the shared mechanism instead.")
        for r in rose:
            print("  " + r)
        return 1
    return 1 if (strict and red) else 0


if __name__ == "__main__":
    sys.exit(main())
