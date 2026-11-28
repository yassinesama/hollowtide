"""The TARGET suite: checks that are red today on purpose and turn green when the code reaches the clean shape.

Owner: shift-audit. Read only, no Unity, no dotnet, about two seconds.

    python3 -I docs/tools/architecture/target_suite.py            print every target with its count; exit 1 only if a count ROSE
    python3 -I docs/tools/architecture/target_suite.py --strict   exit 1 while any target is still red
    python3 -I docs/tools/architecture/target_suite.py --record [ids]   lower the ceiling to today's counts; name the ids you own
                                                                        (--record B1d T1) so you never record another session's count

The ceiling lives in docs/architecture-target-counts.json. A count may only go down: a commit that raises one
is adding to the mess the refactor is removing (a new kind name typed in drawing code, a new hand parse of a
content file, a second copy of the same lines). That is the guard for the three rules the owner gave:
do not repeat yourself, keep similar things together, refactor instead of patching.

Each target is one function returning (count, examples). Green is count == goal (0 unless said otherwise).
"""
import collections
import sys as _sys; _sys.path.insert(0, __import__("os").path.dirname(__import__("os").path.abspath(__file__)))
import csv
import io
import json
import os
import re
import subprocess
import sys
import tempfile

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
CONTENT = os.path.join(ROOT, "content")
UNITY = os.path.join(ROOT, "unity", "Assets", "Hollowtide")
COUNTS = os.path.join(ROOT, "docs", "architecture-target-counts.json")

# Code that is allowed to name kinds or is not the game: the sim copy inside Unity, stubs, test scenes, proof scenes.
SKIP_DIRS = ("/Bridge/Sim/", "/Stub/", "/Test/", "Check~", "Newcomer~", "Compile~", "/Editor/", "/.build/", "/bin/", "/obj/")   # build output too (20 Nov: sim/.build/obj counted)
# Proof and shot scripts name kinds on purpose (they set scenes up): Parade and the look checks in World, UiShotScript in the UI.
# Opening: the scripted opening scene, started only by LookChecks (-opening); like Parade, a script may name the kinds it places.
PROOF_FILES = ("Parade", "LookChecks", "AdminScript", "PlaytestLog", "KeyPresser", "UiShotScript", "Opening")
# The content's own vocabulary, once, as named constants (section names, shape words, role words from the "kind" field, flag names):
# words of the content's format, not kinds picked in code. One file in unity/, used by the screens and the bridge.
VOCABULARY_FILES = ("ContentWords.cs",)


def rows(name):
    """The kind ids of one content table: its keys whose value is a row."""
    j = json.load(open(os.path.join(CONTENT, name)))
    return [k for k, v in j.items() if isinstance(v, dict) and not k.startswith("_") and k not in SECTIONS]


# Keys of a content table that hold a SECTION of rows, not a kind. "walls" of buildings.json: the bridge writes a results key of the
# same word (live/results.json "walls": damage taken by walls). The wall kinds inside it are not added to the count: three of them
# (stone, plank, gate) are also item and material words. (19 Nov, accepted by shift-game-design.)
SECTIONS = ("walls",)


def cs_files(rel, proof=False):
    """Every C# file under a folder of the repo, the sim copy, stubs and test scenes left out."""
    base = os.path.join(ROOT, rel)
    for d, _, fs in os.walk(base):
        if any(s in d + "/" for s in SKIP_DIRS):
            continue
        for f in sorted(fs):
            if not f.endswith(".cs"):
                continue
            if not proof and (f.startswith(PROOF_FILES) or f in VOCABULARY_FILES):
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


BOT_DECIDES = "tools/headless"
BOT_DECIDES_FILES = re.compile(r"^(PlanBot.*|StyleBase|RulesBot|SenseRules|Sight|WhereNeed|Codex(Bot|Plan|Policy))\.cs$")


def t_enemy_names_bot():
    """23 Nov (audit of the new monsters, shift-game-design): the bot's decision code typed "bone_archer", so the blue archer was
    invisible to its archer logic. The bot asks a word on the row (its target, its class), never a kind by name. Benches and test
    scenes (BotTests, NightBench, BossBench...) name kinds on purpose and are not counted."""
    ids = rows("enemies.json")
    pat = re.compile(r'"(' + "|".join(re.escape(k) for k in sorted(ids, key=len, reverse=True)) + r')"')
    per = collections.Counter()
    base = os.path.join(ROOT, BOT_DECIDES)
    for f in sorted(os.listdir(base)) if os.path.isdir(base) else []:
        if BOT_DECIDES_FILES.match(f):
            n = sum(len(pat.findall(line)) for _, line in code_lines(os.path.join(base, f)))
            if n:
                per[f] += n
    return sum(per.values()), [f"{f}: {n}" for f, n in per.most_common(5)]


def t_monster_colours_typed():
    """23 Nov (audit of the new monsters): content/night_bars.py kept its own colour per monster, so the blue archer and the baby runner
    were drawn grey; the row in content/enemies.json already has "colour". A page or tool reads the row, it never types
    "<monster>": "#rrggbb" again. Counted in the Python and script files of content/, docs/tools/ and tools/."""
    ids = rows("enemies.json")
    pat = re.compile(r'["\'](' + "|".join(re.escape(k) for k in sorted(ids, key=len, reverse=True)) + r')["\']\s*:\s*\(?\s*["\']#[0-9a-fA-F]{6}')
    per = collections.Counter()
    for top in ("content", "docs/tools", "tools"):
        for d, dirs, fs in os.walk(os.path.join(ROOT, top)):
            dirs[:] = [x for x in dirs if x not in ("bin", "obj", "out", "__pycache__", "node_modules")]
            for f in fs:
                if f.endswith((".py", ".js")):
                    n = len(pat.findall(open(os.path.join(d, f), errors="ignore").read()))
                    if n:
                        per[os.path.relpath(os.path.join(d, f), ROOT)] += n
    return sum(per.values()), [f"{f}: {n}" for f, n in per.most_common(5)]


def t_building_names_world():
    return literal_count(WORLD, rows("buildings.json"))


def t_unit_names_world():
    return literal_count(WORLD, rows("units.json"))


def t_kind_names_ui():
    return literal_count(UI, rows("enemies.json") + rows("buildings.json") + rows("units.json"))


def t_kind_names_bridge():
    return literal_count(BRIDGE, rows("enemies.json") + rows("buildings.json") + rows("units.json"))


def t_node_names():
    """Node kinds (content/nodes.json: woods, quarry, the ores) typed in drawing, screen or bridge code. 21 Nov (shift-game-design):
    HeroLook and RockCuts compared node.kind == "woods" and no count saw it; only the push reviewer did. An id that is also an item
    (coal, iron, copper, silver: the deposit and what it gives) is counted by B1g, not twice."""
    items = set(rows("items.json"))
    return literal_count(WORLD + UI + BRIDGE, [k for k in rows("nodes.json") if k not in items])


def item_lookups(path, ids):
    """(line number, text) of the lines of a file that look an item up by its name. Item words are also wall kinds (plank, stone),
    projectile names (arrow), bone and part names (arrow, block, stick), sound materials and words on look rows, so a bare quoted
    word proves nothing (21 Nov, world: of 52 lines, most were those). A line counts when, its end comment left out, it says
    "item" (FeelHooks.Item("wood"), p.Item = "plank", repairItem = "wood", new DebugGive { item = "wood" }) or holds three or more
    different item words (a hand table of items: a set, a colour list, a switch). A word asked of a look row
    (LookTable.Is(row, "arrow")) is the row's own word, the way the rules want it, and is left out."""
    pat = re.compile(r'"(' + "|".join(re.escape(k) for k in sorted(ids, key=len, reverse=True)) + r')"')
    trait = re.compile(r'\bLookTable\.(?:Is|Word|BuildingIs|BuildingWord)\((?:[^()]|\([^()]*\))*\)')
    for n, line in code_lines(path):
        code = trait.sub("", line.split("//")[0])
        words = set(pat.findall(code))
        if words and ("item" in code.lower() or len(words) >= 3):
            yield n, line


# Scripted scenes that hand the hero a pile to film a moment; they name what they give on purpose, like the proof scenes.
ITEM_SCENES = ("SwarmShot",)


def t_item_names():
    """Item ids (content/items.json: wood, stone, plank, the ores and bars) looked up by name in drawing, screen or bridge code
    (21 Nov, shift-game-design: world moved the item looks into the look table's "items" rows; what is left goes there too)."""
    ids = rows("items.json")
    per = collections.Counter()
    for rel in WORLD + UI + BRIDGE:
        for p in cs_files(rel):
            if os.path.basename(p).startswith(ITEM_SCENES):
                continue
            hits = sum(1 for _ in item_lookups(p, ids))
            if hits:
                per[short(p)] += hits
    return sum(per.values()), [f"{f}: {n}" for f, n in per.most_common(5)]


KIND_COMPARED = re.compile(r'(\b[Kk]ind\b|\.Kind\b)\s*(==|!=)\s*"[^"]*"|"[^"]*"\s*(==|!=)\s*[\w.]*\b[Kk]ind\b')


def t_kind_compared_words():
    """A kind field compared with a typed word, whatever the word (site.Kind != "drill"). The name counts B1a to B1g only know the
    ids in content today, so a retired or misspelt kind went past them and only the push reviewer saw it (21 Nov, WorkLayer's
    "drill"). Also counted: other kind words compared this way (wall kinds, alert and shot kinds), which belong in a look row word
    or ContentWords; the ceiling holds today's lines so no new one comes in."""
    per = collections.Counter()
    for rel in WORLD + UI + BRIDGE:
        for p in cs_files(rel):
            for _, line in code_lines(p):
                n = len(KIND_COMPARED.findall(line.split("//")[0]))
                if n:
                    per[short(p)] += n
    return sum(per.values()), [f"{f}: {n}" for f, n in per.most_common(5)]


def projectile_ids():
    """Every projectile the content names: the values of "projectile" in any content table, at any depth."""
    found = set()

    def walk(v):
        if isinstance(v, dict):
            for k, x in v.items():
                if k == "projectile" and isinstance(x, str):
                    found.add(x)
                walk(x)
        elif isinstance(v, list):
            for x in v:
                walk(x)
    for f in os.listdir(CONTENT):
        if f.endswith(".json"):
            walk(json.load(open(os.path.join(CONTENT, f))))
    return found


PROJECTILE_ASK = re.compile(r'(?i)shot|projectile|\bname\s*(==|!=)\s*"|names\[\w+\]\s*(==|!=)\s*"')


def projectile_lookups(path, ids):
    """Lines that look a projectile up by its name. The ids are also everyday words (rock, arrow, bolt, flame, arc), so a line counts
    only when, its end comment and look row questions left out, it says "shot" or "projectile", compares a name with the word
    (name == "bolt", names[k] == "arrow"), or holds three or more different projectile words (a hand table)."""
    pat = re.compile(r'"(' + "|".join(re.escape(k) for k in sorted(ids, key=len, reverse=True)) + r')"')
    trait = re.compile(r'\bLookTable\.(?:Is|Word|BuildingIs|BuildingWord|S)\((?:[^()]|\([^()]*\))*\)')
    for n, line in code_lines(path):
        code = trait.sub("", line.split("//")[0])
        words = set(pat.findall(code))
        if words and (PROJECTILE_ASK.search(code) or len(words) >= 3):
            yield n, line


def t_projectile_names():
    """Lines in drawing, screen or bridge code that look a projectile up by its name (shot == "ironArrow", IndexOf(names, "arrow"));
    B1h misses them, they are compared as a shot or a name, not a kind (21 Nov, asked by world and shift-game-design). Their look
    belongs in a look row."""
    ids = projectile_ids()
    per = collections.Counter()
    for rel in WORLD + UI + BRIDGE:
        for p in cs_files(rel):
            hits = sum(1 for _ in projectile_lookups(p, ids))
            if hits:
                per[short(p)] += hits
    return sum(per.values()), [f"{f}: {n}" for f, n in per.most_common(5)]


BAKE_DOOR = "unity/Assets/Hollowtide/World/Core/EnemyPresence.cs"


def t_bakes_outside_door():
    """Calls of SkinnedMeshRenderer.BakeMesh outside EnemyPresence.BakeDrawn, the one way to read a drawn skinned body back (22 Nov,
    art and world: the baked points come before the renderer's own scale, and readers that placed them without it read the hero
    1.348 times too big about his feet; it took a day of sinking runs to find). The door itself holds one call."""
    pat = re.compile(r"\.BakeMesh\s*\(")
    hits = []
    for p in cs_files("unity/Assets/Hollowtide", proof=True):   # the proof scenes too: they read bodies back to measure them
        for n, line in code_lines(p):
            if pat.search(line):
                hits.append(f"{short(p)}:{n}")
    door = [h for h in hits if h.startswith(BAKE_DOOR + ":")]
    rest = [h for h in hits if h not in door[:1]]
    return len(rest), rest[:5]


def t_timed_tests_beside_others():
    """Rules test files that read a clock (Stopwatch) and are not in the Alone collection, which runs them after the parallel tests
    with nothing beside them (sim-tests/Fixtures.cs). 22 Nov, design: the second time a timed test went red only inside the full
    suite because every core was busy (today the loading time test in SnapshotTests, before it the hounds and road tests, which
    then moved to Alone). A file that times anything carries [Collection(Alone.Name)] on the class that times."""
    hits = []
    for p in cs_files("sim-tests", proof=True):
        text = "".join(line for _, line in code_lines(p))
        if "Stopwatch" in text and "[Collection(Alone.Name)]" not in text:
            hits.append(short(p))
    return len(hits), hits[:5]


# The Unity objects whose constructor calls into the engine (CreateImpl): made while a script is being loaded, they throw.
ENGINE_MADE = r"MaterialPropertyBlock|Material|Mesh|Texture2D|Texture3D|RenderTexture|Cubemap|ComputeBuffer|GraphicsBuffer|GameObject|Sprite|Shader"


def t_engine_objects_in_fields():
    """Unity objects (a MaterialPropertyBlock, Material, Mesh and the like) made in a field's initialiser, static or not (22 Nov,
    design: the same mistake twice, WorldGame.Seasons.cs and the meteor code). Unity runs those initialisers while it loads the
    script, where an engine object may not be made: at scene open it threw "CreateImpl is not allowed to be called from a
    MonoBehaviour constructor" and killed WorldGame's whole type in the editor. Make it lazily or in Awake. A field is a line with
    an access or static/readonly word before its type; a local in a method has none."""
    pat = re.compile(r"^\s*(?:(?:public|private|internal|protected|static|readonly)\s+)+[A-Za-z_][\w<>\[\],. ]*\s+\w+\s*=\s*new\s+(?:"
                     + ENGINE_MADE + r")\s*\(")
    hits = []
    for p in cs_files("unity/Assets/Hollowtide", proof=True):
        for n, line in code_lines(p):
            if pat.search(line):
                hits.append(f"{short(p)}:{n}")
    return len(hits), hits[:5]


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


# The parts and which may use which: references point ONE way, from the rules core up to the screens. The compilers already refuse a
# reference not in these lists (sim/*.csproj for dotnet, the .asmdef files for Unity); this table keeps the lists from being loosened,
# and the text checks catch what the light compile (one project for UI, Bridge and World together) would let through.
LAYERS_SIM = {"Core": [], "Game": ["Core"], "View": ["Core", "Game"]}
LAYERS_UNITY = {
    "UI/Hollowtide.UI.asmdef": [],
    "Bridge/Hollowtide.Bridge.asmdef": ["Hollowtide.Core", "Hollowtide.Game", "Hollowtide.View", "Hollowtide.UI"],
    "World/Hollowtide.World.asmdef": ["Hollowtide.Bridge", "Hollowtide.View", "Hollowtide.Core", "Hollowtide.Game", "Hollowtide.UI",
                                      "UnityEngine.UI", "Unity.RenderPipelines.Universal.Runtime", "Unity.RenderPipelines.Core.Runtime"],
}


def t_wrong_way_references():
    """References that point the wrong way: a part using one it may not (the rules using Unity, the core using the game's layer, the
    screens reaching into the bridge, the drawing or the rules), or a part's list of allowed references loosened."""
    hits = []
    for part, allowed in LAYERS_SIM.items():
        proj = os.path.join(ROOT, "sim", part, f"Hollowtide.{part}.csproj")
        refs = re.findall(r'ProjectReference Include="\.\./(\w+)/', open(proj).read()) if os.path.exists(proj) else []
        hits += [f"sim/{part} may not use sim/{r}" for r in refs if r not in allowed]
    for rel, allowed in LAYERS_UNITY.items():
        path = os.path.join(UNITY, rel)
        if os.path.exists(path):
            hits += [f"{rel} may not use {r}" for r in json.load(open(path)).get("references", []) if r not in allowed]
    for p in cs_files("sim"):
        for n, line in code_lines(p):
            if "UnityEngine" in line:
                hits.append(f"{short(p)}:{n} the rules use Unity")
            if "/sim/Core/" in p and re.search(r"\bHollowtide\.(Game|Bridge|View|World|UI)\b", line) and "InternalsVisibleTo" not in line:
                hits.append(f"{short(p)}:{n} the core uses the game's layer")
    for p in cs_files("unity/Assets/Hollowtide/UI/Scripts"):
        for n, line in code_lines(p):
            if re.search(r"\bHollowtide\.(Bridge|World|Game|Core)\b", line):
                hits.append(f"{short(p)}:{n} the screens reach past their interface")
    return len(hits), hits[:5]


def t_files_without_null_checks():
    """Lines of rules code in files without null checks (#nullable enable at the top). Lines, not files (20 Nov, core's split of
    Content.cs): moving types into a new file must not raise it, new code in such a file does. No goal of zero by the deadline: the
    count must not rise, so new code goes in files that carry it."""
    n = 0
    for p in cs_files("sim"):
        if "#nullable enable" not in open(p, errors="ignore").read(2000):
            n += sum(1 for _ in code_lines(p))
    return n, []


TYPED_DEFAULT = re.compile(r'\b(?:J\.F|J\.I|Len)\(\s*[^,()]+,\s*"[^"]+",\s*(-?[0-9.]+)f?\s*\)')


def t_typed_row_defaults():
    """Numbers the content reader types as what a row field is when the row does not write it (sim/Game/Content*.cs; a 0 or -1, which
    mean off or not written, are not counted). 25 Nov, his "every number with one source of truth": a number the rules need is written on
    its row and read with Need, a missing one is a load error. The count must not rise; moving one into its row lowers it."""
    per = collections.Counter()
    for p in cs_files("sim/Game"):
        if not os.path.basename(p).startswith("Content"):
            continue
        for _, line in code_lines(p):
            n = sum(1 for m in TYPED_DEFAULT.finditer(line) if float(m.group(1)) not in (0.0, -1.0))
            if n:
                per[short(p)] += n
    return sum(per.values()), [f"{f}: {n}" for f, n in per.most_common(5)]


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


# 26 Nov, FTT-106 (rules 124, his "one shared ... automatic for all"): whether a hit reaches across a change of height is ONE question,
# World.Reaches, and the cases behind it live in one file. Calling a case from anywhere else is a second door that drifts from the first.
REACH_DOOR = "sim/Core/World.Reaches.cs"
REACH_CASES = ("Joined", "MeleeReaches", "OurBlowReaches", "ShotClear", "FlightClear", "OurFlightClear", "InSight")
REACH_CALL = re.compile(r"(?:([\w.]+?)\s*\.\s*)?\b(" + "|".join(REACH_CASES) + r")\s*\(")
DECLARED_BEFORE = re.compile(r"\b(?!return\b|await\b|throw\b|else\b)\w+[?>\]]?\s+$")


def reach_case_calls(text):
    """Line numbers of the calls to one of World's reach cases in this C# text. Counted: a call on something named World (sim.World.Joined,
    world.InSight), or a bare call inside the World class itself (partial class World). Not counted: the same names on other things, the tile
    rule Grid.Joined(int, int) that walking code uses, the fog's InSight(point), FeelHooks.InSight (on screen or not), and declarations."""
    in_world = re.search(r"\bpartial\s+class\s+World\b", text) is not None
    hits = []
    for n, line in enumerate(text.splitlines(), 1):
        code = line.split("//")[0]
        if code.strip().startswith(("*", "///")):
            continue
        for m in REACH_CALL.finditer(code):
            receiver = m.group(1)
            if receiver is None:
                if in_world and not DECLARED_BEFORE.search(code[:m.start()]):
                    hits.append(n)
            elif receiver.split(".")[-1].lower() == "world":
                hits.append(n)
    return hits


REACH_SAMPLE = (
    "public sealed partial class World {\n"
    "  bool Joined(Vec2 a, Vec2 b) => Grid.Joined(Grid.CellOf(a), Grid.CellOf(b));\n"   # a declaration and the tile rule: 0
    "  void Hit() { if (Joined(a, b)) Hurt(); }\n"                                       # a bare call inside World: 1
    "  bool Seen(Vec2 p) => Fog.InSight(p) && FeelHooks.InSight(p.x, p.y);\n"           # other things' InSight: 0
    "}\n"
    "class Bot { bool Warm(Vec2 p) => sim.World.Joined(home, p); }\n")                    # a call on the World: 1


def t_reach_case_calls():
    """Calls of World's reach cases (Joined, MeleeReaches, OurBlowReaches, ShotClear, FlightClear, OurFlightClear, InSight) from any file but
    sim/Core/World.Reaches.cs: everything else asks Reaches (26 Nov, FTT-106 and its why note docs/why/Reaches.md). Counted in the rules, their
    tests, the play bots and the Unity code. A self check on a tiny sample runs first: if it miscounts, the count says NOT MEASURED."""
    if reach_case_calls(REACH_SAMPLE) != [3, 6]:
        return -1, [f"self check: the sample gave lines {reach_case_calls(REACH_SAMPLE)}, not [3, 6]"]
    hits = []
    for rel in ("sim", "sim-tests", "tools/headless", "unity/Assets/Hollowtide"):
        for p in cs_files(rel, proof=True):
            if short(p) == REACH_DOOR:
                continue
            hits += [f"{short(p)}:{n}" for n in reach_case_calls(open(p, errors="ignore").read())]
    return len(hits), hits[:5]


# The pose tables are the drawing side's OWN data (how a body is posed and shown), not rules content: its one reader may parse them.
POSE_TABLE_READERS = ("PosedLook.cs", "PosedPresenter.cs", "LookTable.cs")   # LookTable: the look table, the drawing side's own data too


# Bridge files that read and write ONLY the bridge's own file formats, one writer per format; none parses a content file (they hand
# content text to the rules: MapWaves, ContentSource, CommandLog). Targets B5a is about CONTENT read by hand, so they are left out,
# each named with its format. Checked 19 Nov; accepted by shift-game-design. A new file here needs the same look and its line.
BRIDGE_OWN_FORMATS = {
    "Replays.cs": "the replay store: index.json, meta.json, marks.json, keys/<tick>.json",
    "ReplayFile.cs": "reader of the run log (jsonl): the box round the positions, the last line's words",
    "RunLog.cs": "writer of the run log: adds the build stamp to the rules' own header",
    "RefusedLog.cs": "writer of the refused commands side file",
    "ErrorLog.cs": "writer of the error side file",
    "ErrorInbox.cs": "writer of the errors inbox",
    "LiveLink.cs": "the wave designer's link: live/status.json, command.json, results.json",
    "NightTrialsView.cs": "writer of the capped side file, holder of the night's result row",
    "LayoutDump.cs": "writer of the F10 layout file",
}


def json_reads(folders):
    pat = re.compile(r"\b(JObject|JToken|JArray|JsonConvert|JsonUtility)\b")
    per = collections.Counter()
    for rel in folders:
        for p in cs_files(rel):
            if os.path.basename(p) in POSE_TABLE_READERS or (os.path.basename(p) in BRIDGE_OWN_FORMATS and "/Bridge/" in p):
                continue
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


# A content file has ONE reader. The rules count as one place (sim/Game/Content.cs and Catalog.cs both read the files the loader
# was handed). ContentSource.cs only gathers every file's TEXT (Resources/Content on a build, the content folder in the editor) and
# hands it to the rules unread; it is the loader's door, not a reader. A file only the screens read (focus.json) has one reader and
# is fine. (21 Nov, asked by shift-game-design.)
CONTENT_DOOR = ("unity/Assets/Hollowtide/Bridge/ContentSource.cs",)


def content_tables():
    """The content files the rules load: content/*.json, by name without .json."""
    return sorted(f[:-5] for f in os.listdir(CONTENT) if f.endswith(".json"))


def content_reads(path, tables):
    """The content files one code file opens itself: Resources.Load of "Content/<name>", a helper fed "Content/" + name and called
    with a table's name, or a file read of "<name>.json". Comment lines and end of line comments left out."""
    names = "|".join(re.escape(t) for t in sorted(tables, key=len, reverse=True))
    direct = re.compile(r'"Content/(' + names + r')"')
    by_helper = re.compile(r'\w+\(\s*"(' + names + r')"\s*\)')
    by_file = re.compile(r'"(' + names + r')\.json"')
    code = [line.split("//")[0] for _, line in code_lines(path)]
    helper = any('"Content/" +' in c for c in code)
    seen = set()
    for c in code:
        seen.update(direct.findall(c))
        if helper:
            seen.update(by_helper.findall(c))
        if "Read" in c:
            seen.update(by_file.findall(c))
    return seen


def rules_content_reads(tables):
    """The content files the rules read from the files they were handed: Get("items", ...), files.TryGetValue("words", ...),
    Section(files, "words", ...)."""
    names = "|".join(re.escape(t) for t in sorted(tables, key=len, reverse=True))
    pat = re.compile(r'\b(?:Get|TryGetValue|Section)\(\s*(?:files\s*,\s*)?"(' + names + r')"')
    seen = set()
    for p in cs_files("sim/Game"):
        for _, line in code_lines(p):
            seen.update(pat.findall(line.split("//")[0]))
    return seen


def t_second_content_readers():
    """Second readers of a content file: for each content file, the places that read it beyond the first (the rules are one place,
    each other code file one). ContentData reading items.json, which the rules read too, is one. A second reader drifts from the first."""
    tables = content_tables()
    places = collections.defaultdict(list)
    for t in rules_content_reads(tables):
        places[t].append("rules")
    for rel in WORLD + UI + BRIDGE:
        for p in cs_files(rel):
            if short(p) in CONTENT_DOOR:
                continue
            for t in content_reads(p, tables):
                places[t].append(short(p))
    extra = {t: ps for t, ps in places.items() if len(ps) > 1}
    return sum(len(ps) - 1 for ps in extra.values()), [f"{t}.json: {', '.join(ps)}" for t, ps in sorted(extra.items())][:8]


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
    """Monsters, buildings, units and items missing something things.schema.json asks of them (icon, values, look, cast row...)."""
    import things_check
    lines = things_check.problems()
    return len(lines), lines[:6]


def t_pose_copies_differ():
    """Pose tables whose source (docs/art/enemies/poses) and game copy (World/Resources/World/Poses) differ or lack a twin."""
    a = os.path.join(ROOT, "docs", "art", "enemies", "poses")
    b = os.path.join(UNITY, "World", "Resources", "World", "Poses")
    # <kind>.points.json is the model sheet beside the source, never copied to the game: left out.
    # A pose table has "joints" and "poses"; a notes file beside them (exploder.json: the laugh written down in words) is not one.
    def is_table(folder, f):
        try:
            j = json.load(open(os.path.join(folder, f)))
        except ValueError:
            return True
        return isinstance(j, dict) and "poses" in j and "joints" in j
    fa = {f for f in os.listdir(a) if f.endswith(".json") and not f.endswith(".points.json") and is_table(a, f)} if os.path.isdir(a) else set()
    fb = {f for f in os.listdir(b) if f.endswith(".json")} if os.path.isdir(b) else set()
    bad = sorted(fa ^ fb)
    for f in sorted(fa & fb):
        if open(os.path.join(a, f), "rb").read() != open(os.path.join(b, f), "rb").read():
            bad.append(f + " (differs)")
    return len(bad), bad[:6]


CODE_DIRS = ["sim", "unity/Assets/Hollowtide/World", "unity/Assets/Hollowtide/Bridge", "unity/Assets/Hollowtide/UI/Scripts"]


def t_copied_code():
    """Blocks of code written twice (5 lines or more), found by jscpd. Proof scenes and the sim copy left out."""
    out = tempfile.mkdtemp(prefix="ht-jscpd-")
    # --max-size (28 Nov, core): jscpd skips files over 100 KB by default, so copies inside World.Structures.cs and Content.cs were
    # never counted and showed up only when those files were split (T1 0 -> 7). Every file is read now (0 found on 28 Nov).
    cmd = ["npx", "--yes", "jscpd@4", "--min-lines", "5", "--min-tokens", "50", "--max-size", "5mb", "--format", "csharp", "--reporters", "json", "--silent",
           "--output", out, "--ignore", "**/Bridge/Sim/**,**/Parade*.cs,**/bin/**,**/obj/**,**/*~/**"] + [os.path.join(ROOT, d) for d in CODE_DIRS]
    subprocess.run(cmd, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, check=False)
    report = os.path.join(out, "jscpd-report.json")
    if not os.path.exists(report):
        return -1, ["jscpd did not run (needs node and npx)"]
    dups = json.load(open(report)).get("duplicates", [])
    per = collections.Counter(short(d["firstFile"]["name"]) if os.path.isabs(d["firstFile"]["name"]) else d["firstFile"]["name"] for d in dups)
    return len(dups), [f"{f}: {n}" for f, n in per.most_common(5)]


_lizard = None


def lizard_rows():
    """(score, lines, file, function) for every function, by lizard. The score counts the branches: each if, loop and case adds one."""
    global _lizard
    if _lizard is None:
        # Proof scripts are left out, all of them as Parade was from the start (20 Nov: the others were counted by oversight): a proof
        # script is one flat list of steps and checks, long on purpose, and no game code calls into it.
        proof = [x for f in PROOF_FILES for x in ("-x", f"*/{f}*")]
        cmd = ["lizard", "-l", "csharp", "--csv", "-x", "*/Bridge/Sim/*", "-x", "*/bin/*", "-x", "*/obj/*"] + proof + [os.path.join(ROOT, d) for d in CODE_DIRS]
        try:
            text = subprocess.run(cmd, capture_output=True, text=True, check=False).stdout
        except FileNotFoundError:
            text = ""
        found = [r for r in csv.reader(io.StringIO(text)) if len(r) > 10]
        _lizard = [(int(r[1]), int(r[0]), short(r[6]), r[7]) for r in found]
        for r in found:   # where each function starts and ends, for the flat reach count (T5)
            _lizard_spans.setdefault(short(r[6]), []).append((int(r[9]), int(r[10])))
    return _lizard


_lizard_spans = {}


def lizard_spans(paths):
    """(first line, last line) of every function of these files, by lizard; for a sample outside the repo (the self checks)."""
    try:
        text = subprocess.run(["lizard", "-l", "csharp", "--csv"] + list(paths), capture_output=True, text=True, check=False).stdout
    except FileNotFoundError:
        text = ""
    spans = {}
    for r in csv.reader(io.StringIO(text)):
        if len(r) > 10:
            spans.setdefault(r[6], []).append((int(r[9]), int(r[10])))
    return spans


def hard(over):
    f = sorted((x for x in lizard_rows() if x[0] > over), reverse=True)
    if not lizard_rows():
        return -1, ["lizard did not run (pipx install lizard)"]
    # Every one, hardest first (21 Nov): a refusal names the one that is NEW against the last pushed commit (health.py), and the
    # printer shows five. With only the top five here, a refusal named the hardest function instead of the one that rose.
    return len(f), [f"{name} in {file}: score {score}" for score, _, file, name in f]


def t_very_hard_functions():
    """Functions with more than 60 branches: nobody can hold them in their head."""
    return hard(60)


def t_hard_functions():
    """Functions with more than 30 branches. No goal of zero: the count must not rise."""
    return hard(30)


_P = r"\((?:[^()]|\((?:[^()]|\([^()]*\))*\))*\)"   # a bracket, up to three deep: Vec2.Dist(pos, new Vec2(e.x[s], e.y[s]))
_DISTANCE = r"(?:\b(?:Dist|DistSq|DistPointSegment|RectGap)\s*" + _P + r"|\bdx\s*\*\s*dx\s*\+\s*dy\s*\*\s*dy\b)"
_SIDE = r"[^;&|?:,{})=]+"   # one side of the comparison: it ends at a bracket that closes, so "< 9f) near++" is a bare number
DISTANCE_COMPARED = re.compile(_DISTANCE + r"\s*(?:<=|>=|<|>)\s*(" + _SIDE + ")|(" + _SIDE + r")(?<![=<>])(?:<=|>=|<|>)\s*" + _DISTANCE)
RADIUS_WORD = re.compile(r"(?i)\b\w*(radius|reach|range|splash|near|within|leash|aura)\w*\b|\b[rR]2?\b|\bsp2\b")
ASKS_REACH = re.compile(r"\b(Reaches|ThingsAround)\s*\(")
FLAT_FOLDERS = ("sim/Core/", "sim/Game/")


def flat_reach_lines(text, spans):
    """For one C# file: {(first, last) of a function: [line numbers]} of the functions that compare a distance with a radius (Vec2.Dist(a, b) <=
    reach, DistSq(..) > r2, RectGap(..) <= reach, dx * dx + dy * dy <= r * r; the other side a named size, a bare number like 1e-6f is not
    one) and call neither Reaches nor ThingsAround. A line goes to the innermost function holding it (a lambda inside a function is its own)."""
    lines = text.splitlines()
    out = {}
    for n, line in enumerate(lines, 1):
        code = line.split("//")[0]
        hit = False
        for m in DISTANCE_COMPARED.finditer(code):
            other = m.group(1) or m.group(2) or ""
            hit = hit or RADIUS_WORD.search(other) is not None
        if not hit:
            continue
        holding = [s for s in spans if s[0] <= n <= s[1]]
        if not holding:
            continue
        a, b = min(holding, key=lambda s: s[1] - s[0])
        if not ASKS_REACH.search("\n".join(l.split("//")[0] for l in lines[a - 1:b])):
            out.setdefault((a, b), []).append(n)
    return out


FLAT_SAMPLE = (
    "class World {\n"
    "  bool Flat(Vec2 at, float reach) { return Vec2.Dist(at, p) <= reach; }\n"                                       # flat: 1
    "  bool Asks(Vec2 at, float radius) { return Vec2.Dist(at, p) <= radius && Reaches(at, p, ReachWay.Floor); }\n"   # asks Reaches: 0
    "  bool Still(Vec2 at) { return Vec2.Dist(at, p) > 1.5f; }\n"                                                    # a bare number: 0
    "  int Round(float r2) {\n    int n = 0;\n    if (dx * dx + dy * dy <= r2) n++;\n    return n;\n  }\n"              # flat: 1
    "}\n")


def t_flat_reaches():
    """Functions in the rules (sim/Core, sim/Game) that measure a reach flat: they compare a distance with a radius and ask neither World.Reaches
    nor World.ThingsAround, so a change of height does not stop them (26 Nov, FTT-106: the ox's charge flattened a tower on high ground; his "one
    shared ... automatic for all"). No goal of zero yet: most are not hits (a bot's planning, a build radius), so the count must not rise and a
    new hit asks Reaches. A self check on a tiny sample runs first: if it miscounts, the count says NOT MEASURED."""
    sample = os.path.join(tempfile.mkdtemp(prefix="ht-flat-"), "Sample.cs")
    open(sample, "w").write(FLAT_SAMPLE)
    got = sorted(n for ls in flat_reach_lines(FLAT_SAMPLE, lizard_spans([sample]).get(sample, [])).values() for n in ls)
    if got != [2, 7]:
        return -1, [f"self check: the sample gave lines {got}, not [2, 7] (needs lizard: pipx install lizard)"]
    lizard_rows()
    hits = []
    for f, spans in sorted(_lizard_spans.items()):
        if not f.startswith(FLAT_FOLDERS) or "/.build/" in f:
            continue
        found = flat_reach_lines(open(os.path.join(ROOT, f), errors="ignore").read(), spans)
        hits += [f"{f}:{ls[0]}" for _, ls in sorted(found.items())]
    return len(hits), hits


def t_long_functions():
    """Functions over 150 lines."""
    f = sorted((x for x in lizard_rows() if x[1] > 150), key=lambda x: -x[1])
    if not lizard_rows():
        return -1, ["lizard did not run"]
    return len(f), [f"{name} in {file}: {lines} lines" for _, lines, file, name in f[:5]]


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


def t_files_over_max():
    """Hand written files over their max (big_files.py: code and tests 500 lines, Python 600, tables 40 KB; FTT-416)."""
    import big_files
    n, _, examples = big_files.measure(big_files.tracked(ROOT), big_files.exceptions())
    return n, examples   # all of them, biggest first: the commit gate names the ones in the files it stages


def t_size_over_max():
    """How far the files over their max go past it: a file over today is held at its size (warns until the jam is sent)."""
    import big_files
    _, total, examples = big_files.measure(big_files.tracked(ROOT), big_files.exceptions())
    return total, examples


def t_bad_big_file_lines():
    """Lines of the one exception list (big-files.json) with no reason or no day he agreed."""
    import big_files
    bad = big_files.bad_lines(big_files.exceptions())
    return len(bad), bad[:6]


def t_parade_registry():
    """Proof scene registrations that are badly formed, twice, or missing a window word (FTT-461): unity/tools/parade_registry.py check,
    run on the files of the commit being measured (the script reads the folder it sits in)."""
    import subprocess
    out = subprocess.run([sys.executable, "-I", os.path.join(ROOT, "unity", "tools", "parade_registry.py"), "check"], capture_output=True, text=True).stdout
    problems = [l for l in out.splitlines() if l and not l.startswith("parade registry:")]
    return len(problems), problems[:6]


def t_code_name_shown_to_player():
    """The code name "Hollowtide" typed as a text the player reads (menu title, loading screen, corner stamp, content words).
    The game is "Feed the Towers": the title comes from ONE field in content. Folder, namespace and shader names are exempt."""
    pat = re.compile(r'"Hollowtide(\s[^"]*)?"')
    hits = []
    files = list(cs_files("unity/Assets/Hollowtide/UI/Scripts")) + [os.path.join(UNITY, "Bridge", "BuildStamp.cs")]
    for p in files:
        for n, line in code_lines(p):
            if pat.search(line):
                hits.append(f"{short(p)}:{n}")
    for f in ("words.json", "advice.json", "tutorial.json"):
        p = os.path.join(CONTENT, f)
        if os.path.exists(p) and "Hollowtide" in open(p, errors="ignore").read():
            hits.append(f"content/{f}")
    return len(hits), hits[:6]


def t_drop_a_folder():
    """A monster travels as ONE folder and enters the game with no code change: pack.py exports a posed kind and a crowd kind, imports
    each under a new id into a copy of the game's data, and the things check must find the copy complete (but for what a map gives it)."""
    import pack
    try:
        problems = pack.roundtrip(quiet=True) + pack.recipe(quiet=True)   # recipe: a throwaway monster and building, by the checklist
    except (Exception, SystemExit) as e:   # a broken tool is a red target, said in one line
        problems = [f"pack.py failed: {e}"]
    return len(problems), problems[:5]


# (id, plain name, function, goal, when: "jam" = before 1 Dec, "after" = after the jam)
TARGETS = [
    ("B1a", "Monster names typed in drawing code", t_enemy_names_world, 0, "jam"),
    ("B1b", "Building names typed in drawing code", t_building_names_world, 0, "jam"),
    ("B1c", "Soldier names typed in drawing code", t_unit_names_world, 0, "jam"),
    ("B1d", "Kind names typed in screen code", t_kind_names_ui, 0, "jam"),
    ("B1e", "Kind names typed in the bridge", t_kind_names_bridge, 0, "jam"),
    ("B1f", "Node kinds (woods, quarry, ores) typed in drawing, screen or bridge code", t_node_names, 0, "jam"),
    ("B1g", "Lines looking an item up by its name in drawing, screen or bridge code", t_item_names, 0, "jam"),
    ("B1h", "A kind compared with a typed word in drawing, screen or bridge code (any word, retired ones too)", t_kind_compared_words, 0, "jam"),
    ("B1i", "Lines typing a projectile's name in drawing, screen or bridge code", t_projectile_names, 0, "jam"),
    ("B1j", "Drawn skinned bodies read back outside EnemyPresence.BakeDrawn (a BakeMesh call anywhere else)", t_bakes_outside_door, 0, "jam"),
    ("B1k", "Unity objects (MaterialPropertyBlock, Material, Mesh...) made in a field's initialiser, where loading the script throws", t_engine_objects_in_fields, 0, "jam"),
    ("B1m", "Monster names typed in the bot's decision code (tools/headless PlanBot, StyleBase, RulesBot...)", t_enemy_names_bot, 0, "jam"),
    ("B1n", "Monster colours typed in a page or tool instead of read from the monster's row (content/enemies.json \"colour\")", t_monster_colours_typed, 0, "jam"),
    ("B1l", "Rules test files that time something with a clock outside the Alone collection, so a busy machine turns them red", t_timed_tests_beside_others, 0, "jam"),
    ("B2a", "Drawers keeping their own kind number", t_hand_kind_caches, 0, "jam"),
    ("B2b", "Unknown monster silently drawn as a runner", t_silent_default_look, 0, "jam"),
    ("B3", "Building rows with an old upgrade ladder", t_upgrade_ladders, 0, "jam"),
    ("B4", "Ground height worked out outside the rules", t_height_side_door, 0, "jam"),
    ("B4b", "Calls of World's reach cases (Joined, ShotClear, InSight...) outside World.Reaches.cs instead of asking Reaches", t_reach_case_calls, 0, "jam"),
    ("B5a", "JSON parsed by hand in the bridge", t_json_reads_bridge, 0, "jam"),
    ("B5b", "JSON parsed by hand in drawing code", t_json_reads_world, 0, "jam"),
    ("B5c", "Second readers of a content file (rules and screens both reading it)", t_second_content_readers, 0, "jam"),
    ("B6a", "Things missing what the schema asks (icon, values, look, cast)", t_thing_completeness, 0, "jam"),
    ("B6b", "Pose tables whose two copies differ", t_pose_copies_differ, 0, "jam"),
    ("B7", "Add a monster or a building with no code (folder, checklist)", t_drop_a_folder, 0, "jam"),
    ("B8", "Statements in the hand written new run cleanup", t_new_run_hand_list, 3, "jam"),
    ("B9", "This game's words inside the rules core", t_core_game_words, 0, "jam"),
    ("B10", "Rules tests reading the live content folder", t_tests_on_live_content, 0, "jam"),
    ("B11", "Events compared with a bare number", t_raw_event_numbers, 0, "jam"),
    ("B13", "Code files over 1500 lines", t_giant_files, 0, "jam"),
    ("B14", "Code name Hollowtide shown to the player", t_code_name_shown_to_player, 0, "jam"),
    ("B15", "References that point the wrong way (rules, bridge, drawing, screens)", t_wrong_way_references, 0, "jam"),
    ("B16", "Lines of rules code without null checks (#nullable enable; must not rise)", t_files_without_null_checks, None, "hold"),
    ("B17", "Numbers the content reader types as a row field's default (must not rise; a needed number is written on its row)", t_typed_row_defaults, None, "hold"),
    ("B19", "Rules test files that set a shared game setting themselves (fog, or a SimOptions built by hand) outside the one test starter sim-tests/TestGame.cs (test_settings.py)", lambda: __import__("test_settings").count(ROOT), 0, "jam"),
    # FTT-415 (his words 27 Nov: "a max size per file, with exceptions, but they should be deserved and discussed"): big_files.py.
    ("B18a", "Hand written files over their max size (a new one is refused; code 500 lines, Python 600, tables 40 KB)", t_files_over_max, 0, "after"),
    ("B18b", "Lines (KB for tables) past the max in files held at their size (warns until 2 Dec, then refused)", t_size_over_max, 0, "grow"),
    ("B18c", "Big file exceptions with no reason or no day he agreed (docs/tools/architecture/big-files.json)", t_bad_big_file_lines, 0, "jam"),
    ("B20", "Proof scene registrations badly formed or registered twice (unity/tools/parade_registry.py check; docs/why/ParadeRegistry.md)", t_parade_registry, 0, "jam"),
]


def warns_only(when):
    """A count marked "grow" that rose is a warning before big_files.WARN_UNTIL, a refusal from that day (FTT-416)."""
    import datetime
    import big_files
    return when == "grow" and datetime.date.today().isoformat() < big_files.WARN_UNTIL

# Measured by outside tools (jscpd through npx, lizard): a few seconds more, so only with --tools. `make health` runs them.
TOOL_TARGETS = [
    ("T1", "Blocks of code written twice", t_copied_code, 0, "jam"),
    ("T2", "Functions with over 60 branches", t_very_hard_functions, 0, "jam"),
    ("T3", "Functions over 150 lines", t_long_functions, 0, "jam"),
    ("T4", "Functions with over 30 branches (must not rise)", t_hard_functions, None, "hold"),
    ("T5", "Rules functions that measure a reach flat, asking neither Reaches nor ThingsAround (must not rise)", t_flat_reaches, None, "hold"),
]
# Not a tool target, but a ratchet with no goal by the deadline: in TARGETS below.


def measure(tools):
    """Every target as (id, name, count, goal, when, ceiling, examples). goal None: no goal, only the ceiling."""
    ceiling = json.load(open(COUNTS)) if os.path.exists(COUNTS) else {}
    out = []
    # tools="lizard" (23 Nov, the commit gate): the lizard counts only (T2, T3, T4, under two seconds), not T1 through npx. T4 rose
    # 118 to 119 in a screens commit (PlacementTool.cs, Pending::Update) and only the push saw it: the gate measured no tool count.
    extra = TOOL_TARGETS if tools is True else [t for t in TOOL_TARGETS if t[0] != "T1"] if tools == "lizard" else []
    for tid, name, fn, goal, when in TARGETS + extra:
        count, examples = fn()
        out.append((tid, name, count, goal, when, ceiling.get(tid), examples))
    return out


def main():
    strict = "--strict" in sys.argv
    record = "--record" in sys.argv
    verbose = "--why" in sys.argv
    tools = "--tools" in sys.argv
    only = set(sys.argv[sys.argv.index("--record") + 1:]) - {"--tools", "--why", "--strict"} if record else set()
    now = json.load(open(COUNTS)) if os.path.exists(COUNTS) else {}
    rose, red, total = [], 0, 0
    rows = measure(tools)
    if record and not os.environ.get("HEALTH_TREE"):
        # A ceiling is recorded from the last COMMIT, never the shared working tree (20 Nov, twice: a ceiling taken from a tree that
        # held another session's unfinished files refused the next real commit). Commit your work first, then record.
        import health
        rows = health.head_counts(tools)
        print("measured on the last commit (commit first, then record)")
    for tid, name, count, goal, when, top, examples in rows:
        total += 1
        # A ceiling is only ever lowered, and with ids after --record (--record B1d T1) only those are written: several sessions share
        # the tree, and one session must not record another's unfinished count.
        if count >= 0 and (not only or tid in only) and (tid not in now or count < now[tid] or not record):
            now[tid] = count
        green = count >= 0 and (count <= goal if goal is not None else (top is None or count <= top))
        red += 0 if green else 1
        state = "green" if green else "red  "
        note = ""
        if count < 0:
            note = "   NOT MEASURED: " + "; ".join(examples)
        elif top is not None and count > top and warns_only(when):
            note = f"   GREW from {top} (a warning until the jam is sent)"
        elif top is not None and count > top:
            rose.append(f"{tid} {name}: {top} -> {count}")
            note = f"   ROSE from {top}"
        elif top is not None and count < top:
            note = f"   down from {top}"
        print(f"{state} {tid:4} {count:5} (goal {'-' if goal is None else goal}, {when:5})  {name}{note}")
        if verbose or note.startswith(("   ROSE", "   GREW")):
            for ex in examples[:5]:
                print(f"             {ex}")
    print(f"\n{total - red} green, {red} red of {total} targets")
    if record:
        # The file is read AGAIN just before the write and only the lowered ids go into that fresh copy: the measure takes a minute,
        # and another session's commit may have lowered other ceilings meanwhile (20 Nov: a record put four old ceilings back).
        fresh = json.load(open(COUNTS)) if os.path.exists(COUNTS) else {}
        for tid, count in now.items():
            if (not only or tid in only) and (tid not in fresh or count < fresh[tid]):
                fresh[tid] = count
        json.dump(fresh, open(COUNTS, "w"), indent=1)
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
