"""Content audit: the rules every build must keep. Prints one line per failure and exits 1 when any fails, 0 when all pass.
Run: python3 -I content/audit.py
Plain python, no packages. It only reads: content/*.json, content/maps/*.json, and the Unity folders for icons, models
and the C# that reads content (to know which keys the game uses and how each enemy is drawn).

Checks:
1. hero_hit: no normal (non boss) enemy hit is more than half the hero's health, on any night of any map, with the
   map's nightly strength (each night multiplies enemy damage by nightlyStrength, so night n hits damage x s^(n-1)).
2. climbs: nothing has "climbs": true unless it also has "flies": true (decision 11 Nov: nothing on foot climbs), except a monster
   with "eats" (26 Nov, his hoard rat climbs walls and cliffs on foot to reach the stocks).
3. ammo: every item a tower eats is made by some building (a refiner recipe, or a camp or mine on a node).
4. looks: every enemy and unit has an icon, a model (its own, or a named look in the game code, not the fallback),
   and a death (a death clip in its model, the crowd's death clip, or the parts creatures' built in fall).
5. keys: every key written in enemies, units, buildings and hero is one the game code reads (a typo is silently
   ignored otherwise), required keys are there, and numbers sit in a sane range.
6. unit_hits: every unit against every normal enemy on nights 1, 7 and 12 at the strongest nightly strength of any
   map: no single hit kills a unit at full health. The worst three hits of each night are printed either way.
7. towers: every tower is good (1.5 times or more) against at least one enemy, and no enemy is untouchable by every
   tower open at its ring (immune, or out of reach: a flyer needs hitsAir, a water only tower hits only swimmers).
8. waves: a table per map (and the ring 0 nights) of each night's enemy count, strength and the two multiplied, with
   "jump" where it more than doubles. Fails when a night is more than 1.6 times the night before.
9. costs: every building, wall and Hearthfire step can be paid with items some building of that core level or below
   makes (camps and mines on nodes, refiners whose inputs are themselves makeable).
10. files: every icon content names, every sound clip in sounds.json, every model in the ArtTable, every literal
    Resources path in the code, and every animation clip a look plays on a character model exist on disk.
11 to 14. claims, names, guided_pay, reasons: what the player reads matches the game (numbers, names, keys), every
    guided step can be paid for, and every refusal code has words on screen. See content/words_audit.py.
15. thin_ground: on every map, no strip of raised building ground under 3 tiles wide that a tower still fits on (a tower is
    2 wide, the belt that feeds it 1). The rule is content/terrain.py thin_strips.
"""
import glob
import hashlib
import importlib.util
import json
import os
import re
import struct
import sys

# CONTENT_DIR lets a copy of this script run from elsewhere against the repo's content folder.
HERE = os.environ.get("CONTENT_DIR") or os.path.dirname(os.path.abspath(__file__))
REPO = os.environ.get("REPO_DIR") or os.path.dirname(HERE)
_spec = importlib.util.spec_from_file_location("summons", os.path.join(HERE, "summons.py"))   # the one reader of a "summons" list
SUMMONS = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(SUMMONS)
HOLLOW = os.path.join(REPO, "unity", "Assets", "Hollowtide")
ICONS = os.path.join(HOLLOW, "UI", "Resources", "Icons")
MODELS = os.path.join(HOLLOW, "Art", "Models")
WORLD_GAME = os.path.join(HOLLOW, "World", "Game")
ART_TABLE = os.path.join(HOLLOW, "World", "Resources", "World", "ArtTable.asset")

HERO_HIT_SHARE = 0.5
DAMAGE_KINDS = {"physical", "pierce", "fire", "frost", "lightning", "holy", "rock"}

fails = []
notes = []

# Known leftovers: printed as a note, not a failure, until a decision removes or revives them.
KNOWN_LEFTOVERS = {
    ("arrow_tower", "arrow"): "the plain arrow item lost its maker on 4 Nov (160e236, towers eat wood instead); only the "
                              "testbed start pile still holds some. Waiting on Yassine: drop it or bring a maker back.",
}


def fail(check, what):
    fails.append(f"{check}: {what}")


def load(name):
    with open(os.path.join(HERE, name)) as f:
        return json.load(f)


def read(path):
    try:
        with open(path) as f:
            return f.read()
    except OSError:
        return ""


enemies = load("enemies.json")
units = load("units.json")
buildings = load("buildings.json")
hero = load("hero.json")
nodes = load("nodes.json")
base_waves = load("waves.json")


# 1. hero_hit ---------------------------------------------------------------------------------------------------
def wave_sets():
    """(map name, waves) for every map; a map with no waves of its own plays the base waves.json."""
    for path in sorted(p for p in glob.glob(os.path.join(HERE, "maps", "*.json")) if "-design" not in os.path.basename(p)):   # the wave page's save file is not a map
        with open(path) as f:
            m = json.load(f)
        if m.get("dayOnly") or "endless" in m:
            continue
        yield os.path.basename(path), m.get("waves") or base_waves


def night_enemies(waves):
    """{night: set of enemy names} including day runners, roamers and what bosses or enemies spawn."""
    nights = {n["night"]: {e["enemy"] for e in n.get("perRift", []) + n.get("total", []) + [r for rs in n.get("byRift", {}).values() for r in rs]}
              | ({n["boss"]} if n.get("boss") else set()) | {b["enemy"] for b in n.get("bosses", [])}
              for n in waves.get("nights", [])}
    last = max(nights) if nights else 1
    for r in waves.get("roamers", []):
        for n in nights:
            nights[n].add(r["enemy"])
    day = waves.get("day")
    if day:
        for n in nights:
            if n >= day.get("fromNight", 1):
                nights[n].add(day["enemy"])
    for n, names in nights.items():
        extra = set()
        for name in names:
            e = enemies.get(name, {})
            extra |= set(SUMMONS.names(e))
            for key in ("spawns", "onDeath"):
                if isinstance(e.get(key), dict) and e[key].get("enemy"):
                    extra.add(e[key]["enemy"])
        names |= extra
    return nights, last


hero_hp = hero.get("hp", 0)
worst = {}
for map_name, waves in wave_sets():
    s = waves.get("nightlyStrength", base_waves.get("nightlyStrength", 1.0))
    nights, _ = night_enemies(waves)
    for n, names in sorted(nights.items()):
        for name in sorted(names):
            e = enemies.get(name)
            if e is None:
                fail("hero_hit", f"{map_name} night {n}: enemy {name} is not in enemies.json")
                continue
            if e.get("boss"):
                continue
            hit = e.get("damage", 0) * s ** (n - 1)
            if hit > HERO_HIT_SHARE * hero_hp and (name not in worst or hit > worst[name][0]):
                worst[name] = (hit, map_name, n, e.get("damage", 0), s)
for name, (hit, map_name, n, dmg, s) in sorted(worst.items()):
    fail("hero_hit", f"{name} hits the hero for {hit:.0f} of {hero_hp} ({hit / hero_hp:.0%}) on {map_name} night {n}"
                     f" (damage {dmg} x {s}^{n - 1}); the most allowed is {HERO_HIT_SHARE * hero_hp:.0f}")

# 2. climbs -----------------------------------------------------------------------------------------------------
for group, table in (("enemies", enemies), ("units", units)):
    for name, e in table.items():
        if e.get("climbs") and not e.get("flies") and not e.get("eats"):   # 26 Nov (FTT-213): his hoard rat climbs walls and cliffs on foot to reach the stocks, the one walker that may
            fail("climbs", f"{group} {name} has climbs true but does not fly")

# 3. ammo -------------------------------------------------------------------------------------------------------
made = {n["item"] for n in nodes.values() if n.get("item")}
for name, b in buildings.items():
    if not isinstance(b, dict):
        continue
    for r in b.get("recipes", []) or []:
        made |= set((r.get("out") or {}).keys())
for name, b in buildings.items():
    if isinstance(b, dict) and b.get("kind") == "tower":
        for item in (b.get("feeds") or {}):
            if (name, item) in KNOWN_LEFTOVERS:
                notes.append(f"known leftover: {name} eats {item}: {KNOWN_LEFTOVERS[(name, item)]}")
            elif item not in made:
                fail("ammo", f"{name} eats {item}, but no building or node makes {item}")
        for item in b.get("feedPriority", []):
            if item not in (b.get("feeds") or {}):
                fail("ammo", f"{name} lists {item} in feedPriority but has no feeds entry for it")

# 4. looks ------------------------------------------------------------------------------------------------------
def glb_clips(path):
    try:
        with open(path, "rb") as f:
            b = f.read()
        n = struct.unpack("<I", b[12:16])[0]
        return [a.get("name", "") for a in json.loads(b[20:20 + n]).get("animations", [])]
    except (OSError, ValueError, struct.error):
        return None


art_names = set(re.findall(r"^  - (\S+)$", read(ART_TABLE), re.M))


# 28 Nov (FTT-372: dropping the *_lanes_* name rows without their refs left every name after them one row off at a deleted file): in the ArtTable each name list and its ref list
# (ModelNames and Models, TextureNames and Textures, ClipNames and Clips) hold the same number of rows, or every name after the odd one points at the wrong asset.
def art_table_mismatches(text):
    lines = text.split("\n")
    heads = ["ModelNames", "Models", "TextureNames", "Textures", "ClipNames", "Clips"]
    at = {h: next((i for i, l in enumerate(lines) if l == "  " + h + ":"), -1) for h in heads}
    ends = sorted(i for i in at.values() if i >= 0) + [len(lines)]
    def rows(h):
        a = at[h]
        b = next(e for e in ends if e > a)
        return sum(1 for l in lines[a + 1:b] if l.startswith("  - "))
    return [f"{n} has {rows(n)} rows but {r} has {rows(r)}" for n, r in (("ModelNames", "Models"), ("TextureNames", "Textures"), ("ClipNames", "Clips")) if at[n] >= 0 and at[r] >= 0 and rows(n) != rows(r)]


for what in art_table_mismatches(read(ART_TABLE)):
    fail("arttable", what)
# 19 Nov (shift-audit): which code draws each enemy is DATA now, the look table, not names typed in C# (this check used to read the
# C# files with regular expressions). A posed kind is not in the table: its pose table's present block is its look.
LOOKS = os.path.join(os.path.dirname(WORLD_GAME), "Resources", "World", "Looks.json")
look_rows = json.load(open(LOOKS)).get("enemies", {}) if os.path.exists(LOOKS) else {}


def look_base(kind):
    """The kind whose row a "like" kind copies (LookTable.cs does the same: a row saying "like" is that kind's row, word by word)."""
    for _ in range(8):
        like = look_rows.get(kind, {}).get("like")
        if not like:
            break
        kind = like
    return kind


look_rows = {k: ({**look_rows[look_base(k)], **{w: x for w, x in v.items() if w != "like"}} if v.get("like") and look_base(k) in look_rows else v) for k, v in look_rows.items()}
POSES = os.path.join(os.path.dirname(WORLD_GAME), "Resources", "World", "Poses")
posed_named = {f[:-5] for f in os.listdir(POSES) if f.endswith(".json") and "present" in json.load(open(os.path.join(POSES, f)))} if os.path.isdir(POSES) else set()
crowd_named = {k for k, v in look_rows.items() if v.get("by") == "crowd"} | posed_named | {k for k, v in look_rows.items() if v.get("by") == "boss"}
parts_named = {k for k, v in look_rows.items() if v.get("by") == "creature"}
skinned = {k for k, v in look_rows.items() if "skinned" in v}
# A boss whose death is drawn by code instead of a clip: the line just before BossLook plays the Death clip returns early for it.
coded_death = {k for k, v in look_rows.items() if v.get("motion") == "procedural"}   # moved part by part, no Death clip by design
unit_rows = json.load(open(LOOKS)).get("units", {}) if os.path.exists(LOOKS) else {}

# A new enemy whose looks are asked for and on their way: a note, not a failure, until the owner lands them. Empty again once they do.
LOOKS_OWED = {"ember_drake": "the jam map's small fire breather (15 Nov): model from shift-world"}

for name, e in enemies.items():
    owed = LOOKS_OWED.get(name)
    if not os.path.exists(os.path.join(ICONS, "Enemies", name + ".png")):
        (notes.append if owed else lambda t: fail("looks", t))(f"enemy {name} has no icon at UI/Resources/Icons/Enemies/{name}.png" + (f", owed: {owed}" if owed else ""))
    boss_glb = os.path.join(MODELS, "bosses", name + ".glb")
    own = name in art_names or name in parts_named or look_base(name) in art_names
    if not own and name not in crowd_named and owed:
        notes.append(f"enemy {name} has no model yet, owed: {owed}")
    elif not own and name not in crowd_named:
        fail("looks", f"enemy {name} has no model: not in the ArtTable, CreatureLook or the crowd looks, so it is drawn as the fallback skeleton")
    if os.path.exists(boss_glb) and name not in parts_named and name not in coded_death:
        clips = glb_clips(boss_glb) or []
        if not any("death" in c.lower() for c in clips):
            fail("looks", f"enemy {name}: its model Art/Models/bosses/{name}.glb has no death clip")
for name in units:
    if not os.path.exists(os.path.join(ICONS, "Units", name + ".png")):
        fail("looks", f"unit {name} has no icon at UI/Resources/Icons/Units/{name}.png")
    if name not in unit_rows:
        fail("looks", f"unit {name} has no row in Looks.json units, so it is not drawn")

# 5. keys -------------------------------------------------------------------------------------------------------
code_words = set()
# The sim's own folder too: a key sim just wired is read there before it is synced into Unity's Bridge/Sim (13 Nov).
for path in glob.glob(os.path.join(HOLLOW, "**", "*.cs"), recursive=True) + glob.glob(os.path.join(REPO, "sim", "**", "*.cs"), recursive=True):
    code_words |= set(re.findall(r'"([A-Za-z_][A-Za-z0-9_]*)"', read(path)))

DOC_KEYS = {"what", "displayName", "plural", "_comment"}
# Keys on a row that the content tools read and the game does not (the map sheet tool counts a lumber camp's trees): not a typo.
TOOL_KEYS = {"treesPerCamp"}   # words for the screen, checked by the names rule instead


def unread_keys(group, name, row):
    for k in row:
        # A key starting with an underscore whose value is text is a note about the key beside it (hero.json), not a setting.
        if k.startswith("_") and isinstance(row[k], str):
            continue
        if k not in code_words and k not in DOC_KEYS and k not in TOOL_KEYS:
            fail("keys", f"{group} {name}: key {k} is never read by the game code (a typo, or the sim lacks it)")


def in_range(group, name, row, key, lo, hi, required=False):
    if key not in row:
        if required:
            fail("keys", f"{group} {name}: required key {key} is missing")
        return
    v = row[key]
    if not isinstance(v, (int, float)) or isinstance(v, bool) or not lo <= v <= hi:
        fail("keys", f"{group} {name}: {key} = {v} is outside {lo} to {hi}")


def kinds_ok(group, name, row):
    for k in ("resist", "weakTo"):
        for kind, v in (row.get(k) or {}).items():
            if kind not in DAMAGE_KINDS:
                fail("keys", f"{group} {name}: {k} names {kind}, not a damage kind")
            elif k == "resist" and not 0 <= v < 1:
                fail("keys", f"{group} {name}: resist {kind} = {v}, must be 0 or more and below 1 (the share taken off)")
            elif k == "weakTo" and not 0 < v <= 5:
                fail("keys", f"{group} {name}: weakTo {kind} = {v}, must be above 0 and at most 5")
    for kind in row.get("immune", []) or []:
        if kind not in DAMAGE_KINDS:
            fail("keys", f"{group} {name}: immune names {kind}, not a damage kind")
    if row.get("damageKind") is not None and row["damageKind"] not in DAMAGE_KINDS:
        fail("keys", f"{group} {name}: damageKind {row['damageKind']} is not a damage kind")


for name, e in enemies.items():
    unread_keys("enemy", name, e)
    kinds_ok("enemy", name, e)
    in_range("enemy", name, e, "hp", 1, 100000, True)
    in_range("enemy", name, e, "speed", 0.1, 20, True)
    in_range("enemy", name, e, "size", 0.1, 10, True)
    in_range("enemy", name, e, "damage", 0, 2000, True)
    in_range("enemy", name, e, "attacksPerSecond", 0.05, 5, True)
    in_range("enemy", name, e, "windupSeconds", 0, 3)
    in_range("enemy", name, e, "ring", 0, 3, True)
    in_range("enemy", name, e, "range", 0.1, 30)   # a melee reach is about 0.25 m beyond the body (13 Nov)
    if e.get("attacksPerSecond") and e.get("windupSeconds", 0) > 1 / e["attacksPerSecond"]:
        fail("keys", f"enemy {name}: windupSeconds {e['windupSeconds']} is longer than one attack (1 / {e['attacksPerSecond']})")
    for problem in SUMMONS.problems(name, e, enemies):
        fail("keys", f"enemy {problem}")
for name, u in units.items():
    unread_keys("unit", name, u)
    kinds_ok("unit", name, u)
    in_range("unit", name, u, "hp", 1, 10000, True)
    in_range("unit", name, u, "speed", 0.1, 20, True)
    in_range("unit", name, u, "damage", 0, 1000, True)
    in_range("unit", name, u, "attacksPerSecond", 0.05, 5, True)
    in_range("unit", name, u, "range", 0.5, 30, True)
unread_keys("hero", "hero", hero)
for key, lo, hi in (("hp", 1, 10000), ("speed", 0.1, 30), ("bowDamage", 0, 1000), ("bowRange", 1, 40),
                    ("bowShotsPerSecond", 0.1, 10), ("swordDamage", 0, 1000), ("swordHitsPerSecond", 0.1, 10)):
    in_range("hero", "hero", hero, key, lo, hi, True)
for key in ("bowDamageKind", "swordDamageKind"):
    if hero.get(key) not in DAMAGE_KINDS:
        fail("keys", f"hero: {key} {hero.get(key)} is not a damage kind")
for name, b in buildings.items():
    if not isinstance(b, dict) or name == "walls":
        continue
    unread_keys("building", name, b)
    in_range("building", name, b, "hp", 1, 100000, b.get("kind") != "trap")   # 17 Nov: a trap is never hit, so it has no hp
    in_range("building", name, b, "buildSeconds", 0, 120)
    if b.get("kind") == "tower":
        in_range("building", name, b, "range", 1, 60, True)
        for item, feed in (b.get("feeds") or {}).items():
            where = f"{name} feed {item}"
            unread_keys("building", where, feed)
            kinds_ok("building", where, feed)
            in_range("building", where, feed, "damage", 0, 5000, True)
            in_range("building", where, feed, "shotsPerSecond", 0.05, 20, True)
            in_range("building", where, feed, "shotsPerItem", 1, 1000)
            in_range("building", where, feed, "storeMax", 1, 10000)

# Names: the UI reads names only from content, so every enemy and unit has displayName (one) and plural (many,
# for "Tonight: 40 runners"), and every wall a displayName.
for group, table in (("enemy", enemies), ("unit", units)):
    for name, row in table.items():
        for key in ("displayName", "plural"):
            if not isinstance(row.get(key), str) or not row[key].strip():
                fail("names", f"{group} {name} has no {key}")
for name, w in (buildings.get("walls") or {}).items():
    if not isinstance(w.get("displayName"), str) or not w["displayName"].strip():
        fail("names", f"wall {name} has no displayName")

# 6. unit_hits --------------------------------------------------------------------------------------------------
def multiplier(row, kind):
    """What one point of `kind` damage does to `row`: 0 when immune, else (1 - resist) x weakTo."""
    if kind in (row.get("immune") or []):
        return 0.0
    return (1 - (row.get("resist") or {}).get(kind, 0)) * (row.get("weakTo") or {}).get(kind, 1)


MELEE = 2.0   # an enemy reaching further than this shoots (pierce); closer, a blow (physical), as the sim's HurtUnitBy
max_s = max([(w.get("nightlyStrength", base_waves.get("nightlyStrength", 1.0))) for _, w in wave_sets()] or [1.0])
for n in (1, 7, 12):
    rows = []
    for uname, u in units.items():
        for ename, e in enemies.items():
            if e.get("boss") or not e.get("damage"):
                continue
            kind = "pierce" if e.get("range", 0) > MELEE else "physical"
            hit = e["damage"] * max_s ** (n - 1) * multiplier(u, kind)
            rows.append((hit / u["hp"], hit, uname, ename, kind))
            if hit >= u["hp"]:
                fail("unit_hits", f"night {n}: one {ename} hit kills a full health {uname} ({hit:.0f} {kind} against {u['hp']} hp)")
    rows.sort(reverse=True)
    worst = ", ".join(f"{e} on {u} {h:.0f} ({s:.0%})" for s, h, u, e, _ in rows[:3])
    notes.append(f"unit_hits night {n} worst (strength {max_s ** (n - 1):.2f}): {worst}")

# 7. towers -----------------------------------------------------------------------------------------------------
towers = {k: b for k, b in buildings.items() if isinstance(b, dict) and b.get("kind") == "tower"}


def reaches(tower, e):
    if tower.get("hitsWaterOnly"):
        return bool(e.get("swims"))
    if e.get("flies"):
        return bool(tower.get("hitsAir"))
    return tower.get("hitsGround", True)


def best(tower, e):
    """The tower's best multiplier on enemy e over everything it can eat, 0 if out of reach."""
    if not reaches(tower, e):
        return 0.0
    # 19 Nov (sim rules 60): a monster takes the tower's vs (its feed's vs on top) at the monster's class; units keep resist and weakTo
    return max([float(dict(tower.get("vs") or {}, **(f.get("vs") or {})).get(e.get("class"), 1.0)) for f in (tower.get("feeds") or {}).values()] or [0.0])


for tname, t in towers.items():
    good = [ename for ename, e in enemies.items() if best(t, e) >= 1.5]
    if not good:
        fail("towers", f"{tname} is not good (1.5 times or more) against any enemy")
for ename, e in enemies.items():
    open_towers = [tname for tname, t in towers.items() if t.get("ring", 0) <= e.get("ring", 0)]
    if not any(best(towers[t], e) > 0 for t in open_towers):
        fail("towers", f"{ename} (ring {e.get('ring', 0)}) cannot be hurt by any tower open at its ring: {', '.join(open_towers)}")

# 8. waves ------------------------------------------------------------------------------------------------------
WAVE_STEP_MAX = 1.6   # 12 Nov (Yassine): no night more than about 1.5 times the night before; smooth_waves.py aims at 1.5
# Steps above that a decision set on purpose: a note, not a failure.
# Keyed (map, night); map None means every table.
DECIDED_STEPS = {
    (None, 2): "night 2 is the first real test (valley and hold: 160 runners, Yassine 11 Nov, 480 since runners x3 on 14 Nov, 360 since a quarter fewer on 15 Nov, so the bow alone no longer carries it)",
    # 21 Nov (Yassine, night6-jump: "reduce so it grows slowly"): the abbey's decided steps of 19 Nov are gone; its nights
    # follow content/slow_nights.py and must pass the plain rule like every other map.
    # 26 Nov (map, FTT-101 follow up): the abbey's nights 5 and 8 were raised or filled on purpose after the 21 Nov rule above.
    # 29 Nov (his call, FTT-517): the abbey nights are three big groups each; nights 3, 4 and 7 step up more than 1.6 on purpose.
    ("abbey.json", 3): "his 29 Nov call (FTT-517): 'bigger waves of monsters but all at once ... 3 per night', sized by the balance calculator so an optimised base holds",
    ("abbey.json", 4): "his 29 Nov call (FTT-517): 'bigger waves of monsters but all at once ... 3 per night', sized by the balance calculator so an optimised base holds",
    ("abbey.json", 7): "his 29 Nov call (FTT-517): 'bigger waves of monsters but all at once ... 3 per night', sized by the balance calculator so an optimised base holds",
    ("abbey.json", 5): "his 25 Nov call after playing: 'from night 5 or 6 you can start scaling the game a little more'; FTT-066 raised nights 5 to 8, and night 5 brings the drakelings with the exploders (his 23 Nov nights 5 and 6 design, the breaches and flyers begin there)",
    ("abbey.json", 8): "the sky night as he set it on 22 Nov (bats and kites together, with the rift mother and the ember drake), raised by FTT-066 after his 25 Nov 'scale a little more'",
    # 26 Nov (his decision on FTT-163, night10-question): nights 10 to 12 stay as he tuned them; the smoother climb would have cut the runners of those nights by 40 to 60 percent against his words that monsters die too fast.
    ("abbey.json", 10): "his 26 Nov decision on FTT-163: nights 10 to 12 stay as he tuned them (night 10 is about 2.3 times night 9 in count and in monster life); the smoother climb cut the runners by 40 to 60 percent, against his words that monsters die too fast",
    # 26 Nov (content, FTT-213): his picks on FTT-158, the war drummer and the wraith, both come on the abbey's night 12, the one night with no new kind of its own.
    ("abbey.json", 12): "his 26 Nov picks on FTT-158 (FTT-213): the war drummer, who walks in the shield giants' pack, and the wraith both arrive on the last night, the only night with no other new kind",
    # 30 Nov: the hard abbey keeps the nights as they were on 29 Nov, with the same decided steps
    ("abbey-hard.json", 3): "his 29 Nov call (FTT-517): 'bigger waves of monsters but all at once ... 3 per night', sized by the balance calculator so an optimised base holds",
    ("abbey-hard.json", 4): "his 29 Nov call (FTT-517): 'bigger waves of monsters but all at once ... 3 per night', sized by the balance calculator so an optimised base holds",
    ("abbey-hard.json", 7): "his 29 Nov call (FTT-517): 'bigger waves of monsters but all at once ... 3 per night', sized by the balance calculator so an optimised base holds",
    ("abbey-hard.json", 5): "his 25 Nov call after playing: 'from night 5 or 6 you can start scaling the game a little more'; FTT-066 raised nights 5 to 8, and night 5 brings the drakelings with the exploders (his 23 Nov nights 5 and 6 design, the breaches and flyers begin there)",
    ("abbey-hard.json", 8): "the sky night as he set it on 22 Nov (bats and kites together, with the rift mother and the ember drake), raised by FTT-066 after his 25 Nov 'scale a little more'",
    ("abbey-hard.json", 10): "his 26 Nov decision on FTT-163: nights 10 to 12 stay as he tuned them (night 10 is about 2.3 times night 9 in count and in monster life); the smoother climb cut the runners by 40 to 60 percent, against his words that monsters die too fast",
    ("abbey-hard.json", 12): "his 26 Nov picks on FTT-158 (FTT-213): the war drummer, who walks in the shield giants' pack, and the wraith both arrive on the last night, the only night with no other new kind",
    # 26 Nov (map, FTT-147): the two gates map shares the abbey's nights between its two sides by the sheet's schedule.
    ("two-gates.json", 5): "two-gates: the sides' shares are tuned so each side, each night, keeps its kill and deliver answers within 0.8 to 1.2 times the abbey's own that night (design call on FTT-147, make map-sheet-calc); the abbey's own steps on nights 5, 8 and 10 carry over, and one side takes the night alone on some nights",
    ("two-gates.json", 6): "two-gates: the sides' shares are tuned so each side, each night, keeps its kill and deliver answers within 0.8 to 1.2 times the abbey's own that night (design call on FTT-147, make map-sheet-calc); the abbey's own steps on nights 5, 8 and 10 carry over, and one side takes the night alone on some nights",
    ("two-gates.json", 8): "two-gates: the sides' shares are tuned so each side, each night, keeps its kill and deliver answers within 0.8 to 1.2 times the abbey's own that night (design call on FTT-147, make map-sheet-calc); the abbey's own steps on nights 5, 8 and 10 carry over, and one side takes the night alone on some nights",
    ("two-gates.json", 10): "two-gates: the sides' shares are tuned so each side, each night, keeps its kill and deliver answers within 0.8 to 1.2 times the abbey's own that night (design call on FTT-147, make map-sheet-calc); the abbey's own steps on nights 5, 8 and 10 carry over, and one side takes the night alone on some nights",
    ("two-gates.json", 11): "two-gates: the sides' shares are tuned so each side, each night, keeps its kill and deliver answers within 0.8 to 1.2 times the abbey's own that night (design call on FTT-147, make map-sheet-calc); the abbey's own steps on nights 5, 8 and 10 carry over, and one side takes the night alone on some nights",
    ("valley.json", 3): "nights 3 and 4 as written 11 Nov (HOLD_EARLY, one new threat a night), kept 12 Nov",
    ("mountain-hold.json", 3): "nights 3 and 4 as written 11 Nov (HOLD_EARLY, one new threat a night), kept 12 Nov",
    # 21 Nov: valley and hold are not the jam's map (the abbey is); their night 5 brings the water kinds together as written
    # 11 Nov. Spread them one a night if these maps come back into play.
    ("valley.json", 5): "the water kinds (eels, drowned, kites, domes) come together on night 5 as written 11 Nov; not the jam's map",
    ("mountain-hold.json", 5): "the water kinds (eels, drowned, kites, domes) come together on night 5 as written 11 Nov; not the jam's map",
}
rings_waves = (load("rings.json").get("0") or {}).get("waves")
ring0 = [("rings.json ring 0", rings_waves)] if rings_waves else []
for map_name, waves in list(wave_sets()) + ring0:
    path = os.path.join(HERE, "maps", map_name)
    if not os.path.exists(path):
        rifts = 2   # ring 0 nights play on the two rift maps (first and the generated ones)
    else:
        with open(path) as f:
            rifts = 1 if (waves.get("oneRiftPerNight")) else max(1, len(json.load(f).get("rifts", [])))
    s = waves.get("nightlyStrength", base_waves.get("nightlyStrength", 1.0))
    cells, last, last_life, seen = [], None, None, set()
    for night in waves.get("nights", []):
        n = night["night"]
        # perRift rows come from each rift; total rows are the whole night, shared out between rifts; byRift: each rift's own whole night
        rows = ([(r["enemy"], r.get("count", 0) * rifts) for r in night.get("perRift", [])] + [(r["enemy"], r.get("count", 0)) for r in night.get("total", [])]
                + [(r["enemy"], r.get("count", 0)) for rs in night.get("byRift", {}).values() for r in rs])
        rows = [(e, c) for e, c in rows if c > 0 and not enemies.get(e, {}).get("boss")]
        count = sum(c for _, c in rows)
        power = count * s ** (n - 1)
        # 21 Nov (Yassine, night6-jump: "grows slowly in difficulty and combination"): the weight is the life of the night's
        # monsters (a husk weighs 5 runners, so a night of a few big ones cannot hide a jump), and one new kind a night.
        life = sum(enemies[e]["hp"] * c for e, c in rows) * s ** (n - 1)
        new = sorted({e for e, _ in rows} - seen)
        jump = " jump" if last and power > 2 * last else ""
        why = DECIDED_STEPS.get((map_name, n)) or DECIDED_STEPS.get((None, n))
        if last and power > WAVE_STEP_MAX * last and why:
            notes.append(f"decided: {map_name} night {n} is {power / last:.2f} times night {n - 1}: {why}")
        elif last and power > WAVE_STEP_MAX * last:
            fail("waves", f"{map_name} night {n} is {power / last:.2f} times night {n - 1} (count x strength {last:.0f} to {power:.0f}); the most allowed is {WAVE_STEP_MAX}")
        if last_life and life > WAVE_STEP_MAX * last_life and not why:
            fail("waves", f"{map_name} night {n} weighs {life / last_life:.2f} times night {n - 1} (monster life {last_life:.0f} to {life:.0f}); the most allowed is {WAVE_STEP_MAX}")
        if seen and len(new) > 1 and not why:
            fail("waves", f"{map_name} night {n} brings {len(new)} new kinds ({', '.join(new)}); one new kind a night")
        seen |= {e for e, _ in rows}
        last_life = life
        boss = f" +{night['boss']}" if night.get("boss") else "".join(f" +{b['enemy']}" for b in night.get("bosses", []))
        cells.append(f"n{n} {count} x{s ** (n - 1):.2f}={power:.0f}{boss}{jump}")
        last = power
    notes.append(f"waves {map_name} ({rifts} rift{'s' if rifts > 1 else ''}): " + " | ".join(cells))

# 9. costs ------------------------------------------------------------------------------------------------------
def makeable(level):
    """Items some building of core level `level` or below makes, refiners only when their inputs are makeable."""
    extractors = {k: b for k, b in buildings.items() if isinstance(b, dict) and b.get("kind") == "extractor"}
    got = set()
    for b in extractors.values():
        if b.get("level", 1) <= level:
            got |= {nodes[n]["item"] for n in b.get("nodeKinds", []) if n in nodes}
    grew = True
    while grew:
        grew = False
        for b in buildings.values():
            if not isinstance(b, dict) or b.get("level", 1) > level:
                continue
            for r in b.get("recipes", []) or []:
                outs = set((r.get("out") or {}).keys())
                if outs - got and set((r.get("in") or {}).keys()) <= got:
                    got |= outs
                    grew = True
    return got


def payable(what, level, cost):
    missing = [i for i in (cost or {}) if i not in makeable(level)]
    if missing:
        fail("costs", f"{what} (level {level}) costs {', '.join(missing)}, which nothing at level {level} or below makes")


for name, b in buildings.items():
    if name == "walls" or not isinstance(b, dict):
        continue
    payable(name, b.get("level", 1), b.get("cost") or b.get("costPerTile"))
    for r in b.get("recipes", []) or []:
        if r.get("unit"):
            payable(f"{name} making {r['unit']}", b.get("level", 1), r.get("in"))
for name, w in (buildings.get("walls") or {}).items():
    payable(f"wall {name}", w.get("level", 1), w.get("cost") or w.get("costPerTile"))
for step in buildings.get("hearthfire", {}).get("levels", []):
    payable(f"Hearthfire step {step['level']} to {step['level'] + 1}", step["level"], {x["item"]: x["count"] for x in step.get("toNext", [])})

# 10. files -----------------------------------------------------------------------------------------------------
ASSETS = os.path.join(REPO, "unity", "Assets")


def icon_fields(node, where):
    if isinstance(node, dict):
        for k, v in node.items():
            if k == "icon" and isinstance(v, str):
                yield where, v
            else:
                yield from icon_fields(v, f"{where}.{k}")
    elif isinstance(node, list):
        for i, v in enumerate(node):
            yield from icon_fields(v, f"{where}[{i}]")


for fname in sorted(glob.glob(os.path.join(HERE, "*.json"))):
    with open(fname) as f:
        data = json.load(f)
    for where, icon in icon_fields(data, os.path.basename(fname)):
        if not os.path.exists(os.path.join(ICONS, icon + ".png")):
            fail("files", f"{where} names icon {icon}, but UI/Resources/Icons/{icon}.png is missing")
# 19 Nov (feel: the ram pair came out in wrong colours): feel's enemy exports read the creature palette; reexport_all.sh stamps the
# palette's sha1 it exported against. A palette that changed since fails until feel exports again.
_pal = os.path.join(REPO, "unity", "Assets", "Hollowtide", "Art", "Models", "creatures", "creature_palette.png")
_stamp = os.path.join(REPO, "unity", "Assets", "Hollowtide", "Art", "Feel", "enemies", "palette.sha1")
if os.path.exists(_pal) and os.path.exists(_stamp):
    _now = hashlib.sha1(open(_pal, "rb").read()).hexdigest()
    if open(_stamp).read().strip() != _now:
        fail("files", f"creature_palette.png changed since feel's enemies were exported against it (stamp {open(_stamp).read().strip()[:8]}, now {_now[:8]}): run docs/art/enemies/reexport_all.sh")
# Icons world's icon pass owes (12 Nov): a note, not a failure, while missing. Once the file exists the entry must go,
# so the build fails until this list is cleaned and the rule is strict again for that icon.
OWED_ICONS = set()   # world delivered the plank and ironbound wall and gate icons (eeb0953e, 18 Nov)
building_icons = [n for n, b in buildings.items() if n != "walls" and isinstance(b, dict)]   # the Hearthfire too (13 Nov)
# The hero shows in the multi selection panel like any unit (13 Nov), so he needs Icons/Units/hero.png too.
hero_icon = os.path.exists(os.path.join(ICONS, "Units", "hero.png"))
if "hero" in OWED_ICONS and hero_icon:
    fail("files", "icon hero now exists: take it out of OWED_ICONS in content/audit.py")
elif not hero_icon:
    if "hero" in OWED_ICONS:
        notes.append("known, owed by world's icon pass: no icon at UI/Resources/Icons/Units/hero.png")
    else:
        fail("files", "the hero has no icon at UI/Resources/Icons/Units/hero.png")
for name in building_icons + list(buildings.get("walls") or {}):
    there = os.path.exists(os.path.join(ICONS, "Buildings", name + ".png"))
    if name in OWED_ICONS:
        if there:
            fail("files", f"icon {name} now exists: take it out of OWED_ICONS in content/audit.py")
        else:
            notes.append(f"known, owed by world's icon pass: no icon at UI/Resources/Icons/Buildings/{name}.png")
    elif not there:
        fail("files", f"{'wall' if name in (buildings.get('walls') or {}) else 'building'} {name} has no icon at UI/Resources/Icons/Buildings/{name}.png")

# 27 Nov (FTT-354): live.json is the one home of the address the web game fetches its live rows from (empty means off); content/live_rows.py makes the file it points to.
_live = load("live.json")
if set(_live) != {"address"} or not isinstance(_live["address"], str):
    fail("files", 'live.json must be exactly {"address": "<text, empty means off>"}')
sounds = load("sounds.json")
sound_dir = os.path.join(REPO, "unity", sounds.get("folder", "Assets/Hollowtide/Art/Audio"))


def clip_names(node):
    if isinstance(node, dict):
        for k, v in node.items():
            if k == "clip":
                yield from ([v] if isinstance(v, str) else v)
            else:
                yield from clip_names(v)
    elif isinstance(node, list):
        for v in node:
            yield from clip_names(v)


for clip in sorted(set(clip_names(sounds))):
    if not glob.glob(os.path.join(sound_dir, "**", clip), recursive=True):
        fail("files", f"sounds.json plays {clip}, missing under {sounds.get('folder')}")

# The ArtTable holds each model by its file id (guid); a guid with no .meta anywhere is a file that is gone.
guids = set()
for meta in glob.glob(os.path.join(ASSETS, "**", "*.meta"), recursive=True):
    m = re.search(r"^guid: (\w+)", read(meta), re.M)
    if m:
        guids.add(m.group(1))
art = read(ART_TABLE)
for field, names_field in (("Models", "ModelNames"), ("Textures", "TextureNames"), ("Clips", "ClipNames")):
    names = re.search(rf"^  {names_field}:\n((?:  - .*\n)*)", art, re.M)
    refs = re.search(rf"^  {field}:\n((?:  - .*\n)*)", art, re.M)
    names = re.findall(r"  - (.*)", names.group(1)) if names else []
    refs = re.findall(r"guid: (\w+)", refs.group(1)) if refs else []
    for n, g in zip(names, refs):
        if g not in guids:
            fail("files", f"ArtTable {field[:-1].lower()} {n} points at a file that is not in the project (guid {g})")

resource_dirs = glob.glob(os.path.join(ASSETS, "**", "Resources"), recursive=True)
resource_files = set()
for d in resource_dirs:
    for p in glob.glob(os.path.join(d, "**", "*"), recursive=True):
        if not p.endswith(".meta") and os.path.isfile(p):
            resource_files.add(os.path.splitext(os.path.relpath(p, d))[0])
code = {p: read(p) for p in glob.glob(os.path.join(HOLLOW, "**", "*.cs"), recursive=True)}
for p, text in sorted(code.items()):
    for path in sorted(set(re.findall(r'Resources\.Load(?:<\w+>)?\("([^"]+)"\)', text) + re.findall(r'"(Characters/\w+)"', text))):
        if path not in resource_files:
            fail("files", f"{os.path.relpath(p, HOLLOW)} loads {path}, not in any Resources folder")

# Animation clips: the names each look plays, checked inside the character model they play on.
clip_const = dict(re.findall(r'(\w+) = "([^"]+)"', read(os.path.join(HOLLOW, "World", "Core", "Clips.cs"))))
# Resources folders merge at load, so a model may sit in Resources/Characters or in feel's Art/Feel/Resources/Characters (Heavy_Runner).
char_dirs = [os.path.join(HOLLOW, "Resources", "Characters"), os.path.join(HOLLOW, "Art", "Feel", "Resources", "Characters")]
fbx_clips = {}


def has_clip(model, clip):
    if model not in fbx_clips:
        b = b""
        for d in char_dirs:
            try:
                with open(os.path.join(d, model + ".fbx"), "rb") as f:
                    b = f.read()
                break
            except OSError:
                pass
        fbx_clips[model] = {m.decode() for m in re.findall(rb"([A-Za-z0-9_]+)\x00\x01AnimStack", b)}
    return clip in fbx_clips[model]


plays = []   # (who, model, clip name)
# The crowd's bodies and the clips they play, from the look table (walk, attack and die fall back to WalkA, Chop1H, DeathA as the code does).
for who, row in look_rows.items():
    if row.get("by") == "crowd" and str(row.get("model", "")).startswith("Characters/"):
        for c in (row.get("walk", "WalkA"), row.get("attack", "Chop1H"), row.get("die", "DeathA")):
            plays.append((who, row["model"].split("/", 1)[1], clip_const.get(c, c)))
unit_common = [clip_const[c] for c in ("WalkA", "Idle", "DeathA")]
for who, row in unit_rows.items():   # the soldiers' bodies and clips, from the look table
    body = str(row.get("model", "")).split("/")[-1]
    a = row.get("attack", "Chop1H")
    for c in unit_common + [clip_const.get(a, a)] + ([clip_const[c] for c in ("Shoot2H", "Reload2H", "Aim2H")] if row.get("bow") else []):
        plays.append((who, body, c))
hero_clips = re.search(r"Hero = \{([^}]*)\}", read(os.path.join(HOLLOW, "World", "Core", "Clips.cs")))
for c in re.findall(r"\w+", hero_clips.group(1)) if hero_clips else []:
    plays.append(("hero", "Barbarian", clip_const.get(c, c)))
skinned_const = re.search(r'const string ([^;]*);', read(os.path.join(HOLLOW, "World", "Feel", "SkinnedMotion.cs")))
skinned_clips = re.findall(r'= "([^"]+)"', skinned_const.group(1)) if skinned_const else []
for who, row in look_rows.items():   # the skinned creatures' bodies, from the look table
    model = str((row.get("skinned") or {}).get("model", ""))
    if model.startswith("Characters/"):
        for c in skinned_clips:
            plays.append((who, model.split("/", 1)[1], c))
for who, model, clip in plays:
    if not has_clip(model, clip):
        fail("files", f"{who} plays clip {clip}, which Characters/{model}.fbx does not hold")
notes.append(f"files checked: {len(plays)} clip uses on {len(fbx_clips)} models, {len(resource_files)} Resources files, "
             f"{len(set(clip_names(sounds)))} sound clips, {len(guids)} project files by id")

# Maps whose start walls are not meant to close the fire off, with why.
OPEN_ON_PURPOSE = {"equilibrium.json": "a bench map: four stone wall pieces either side of a gap in the middle of each lane",
                   "range.json": "the Range: its walls hold the volley lanes; the fire sits in a sealed home pocket with nothing to defend"}

# 11. wall_holes ------------------------------------------------------------------------------------------------
# A map with walls built at the start must close the Hearthfire off: walking from any rift, a walker meets a wall or a
# gate before the fire. A flood fill on a 1 tile grid from each rift: cells inside a mountain, thick forest or water
# (fords excepted) are solid, plateau and low ground only meet on a ramp (nothing on foot climbs), and a step may not cross a wall.
def inside(poly, x, y):
    hit = False
    for (ax, ay), (bx, by) in zip(poly, poly[1:] + poly[:1]):
        if (ay > y) != (by > y) and x < ax + (y - ay) * (bx - ax) / (by - ay):
            hit = not hit
    return hit


def crosses(p, q, a, b):
    """Whether step p to q touches wall a to b (ends count, so a wall end cannot be slipped past on a grid line)."""
    def side(o, s, t):
        v = (s[0] - o[0]) * (t[1] - o[1]) - (s[1] - o[1]) * (t[0] - o[0])
        return (v > 1e-9) - (v < -1e-9)
    d1, d2, d3, d4 = side(a, b, p), side(a, b, q), side(p, q, a), side(p, q, b)
    if d1 != d2 and d3 != d4:
        return True
    def on(o, s, t):
        return min(o[0], s[0]) - 1e-9 <= t[0] <= max(o[0], s[0]) + 1e-9 and min(o[1], s[1]) - 1e-9 <= t[1] <= max(o[1], s[1]) + 1e-9
    return any(d == 0 and on(*pts) for d, pts in ((d1, (a, b, p)), (d2, (a, b, q)), (d3, (p, q, a)), (d4, (p, q, b))))


def leak(m):
    """The first rift a walker can walk from to the Hearthfire without crossing a wall, with the wall-free cell it
    reaches next to the fire's wall ring, or None when every way in meets a wall."""
    w, h = int(m["width"]), int(m["height"])
    x0, y0 = (-w / 2, -h / 2) if m.get("origin") == "centre" else (0, 0)
    solid_polys = [p["polygon"] for p in m.get("mountains", []) if not p.get("passable", False)]
    solid_polys += [p["polygon"] for p in m.get("forest", [])]   # thick woods are solid like rock for walking (sim Grid.Forest)
    water = [p["polygon"] for p in m.get("water", [])]
    fords = [f for p in m.get("water", []) for f in p.get("fords", [])]
    highs = [p["polygon"] for p in m.get("plateaus", [])]
    ramps = [r for p in m.get("plateaus", []) for r in p.get("ramps", [])]
    ramp_lines = [(tuple(r[0]), tuple(r[1])) for r in ramps if len(r) == 2]   # a ramp written as a stretch of cliff edge
    ramps = [r for r in ramps if len(r) > 2]                                  # or as an area
    walls = [(tuple(s["from"]), tuple(s["to"])) for s in (m.get("prebuilt") or {}).get("walls", [])]
    cells = {}
    for i in range(w):
        for j in range(h):
            x, y = x0 + i + 0.5, y0 + j + 0.5
            if any(inside(p, x, y) for p in solid_polys):
                continue
            if any(inside(p, x, y) for p in water) and not any(abs(x - fx) < 1.5 and abs(y - fy) < 1.5 for fx, fy in fords):
                continue
            cells[(i, j)] = (any(inside(p, x, y) for p in highs), any(inside(p, x, y) for p in ramps))
    fx, fy = m["hearthfire"]["pos"]
    goal = (int(fx - x0), int(fy - y0))
    near = {(goal[0] + a, goal[1] + b) for a in range(-2, 3) for b in range(-2, 3)}
    for rift in m.get("rifts", []):
        start = (int(rift["pos"][0] - x0), int(rift["pos"][1] - y0))
        seen, todo, came = {start}, [start], {}
        while todo:
            c = todo.pop(0)
            if c in near:
                path, k = [], c
                while k in came:   # the cells where the walk turns from low to high ground or back, as map points
                    k0 = came[k]
                    if cells[k0][0] != cells[k][0]:
                        path.append((x0 + k[0] + 0.5, y0 + k[1] + 0.5))
                    k = k0
                last_turn = path[0] if path else None
                return f"{rift.get('id', rift['pos'])} (last climb at {last_turn})"
            for d in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                n = (c[0] + d[0], c[1] + d[1])
                if n in seen or n not in cells or c not in cells:
                    continue
                (hc, rc), (hn, rn) = cells[c], cells[n]
                p = (x0 + c[0] + 0.5, y0 + c[1] + 0.5)
                q = (x0 + n[0] + 0.5, y0 + n[1] + 0.5)
                if hc != hn and not (rc or rn) and not any(crosses(p, q, a, b) for a, b in ramp_lines):
                    continue
                if any(crosses(p, q, a, b) for a, b in walls):
                    continue
                seen.add(n)
                came[n] = c
                todo.append(n)
    return None


for path in sorted(p for p in glob.glob(os.path.join(HERE, "maps", "*.json")) if "-design" not in os.path.basename(p)):   # the wave page's save file is not a map
    with open(path) as f:
        m = json.load(f)
    if not (m.get("prebuilt") or {}).get("walls") or m.get("lengthsIn") != "tiles":
        continue
    # A gate has one width (buildings.json walls, "width"): a prebuilt gate drawn longer leaves the rest of its length open,
    # which is how test-walled-ring's 4 long gate let walkers through at its east end (sim WallSiegeTests, 12 Nov).
    for w in m["prebuilt"]["walls"]:
        width = buildings["walls"].get(w.get("kind"), {}).get("width")
        length = abs(w["to"][0] - w["from"][0]) + abs(w["to"][1] - w["from"][1])
        if width and length != width:
            fail("wall_holes", f"{os.path.basename(path)}: prebuilt {w['kind']} from {w['from']} to {w['to']} is {length:g} long, a gate is {width} wide")
    hole = leak(m)
    if hole is not None and os.path.basename(path) in OPEN_ON_PURPOSE:
        notes.append(f"wall_holes: {os.path.basename(path)} walls do not close the fire (on purpose: {OPEN_ON_PURPOSE[os.path.basename(path)]})")
    elif hole is not None:
        fail("wall_holes", f"{os.path.basename(path)}: a walker from rift {hole} reaches the Hearthfire without crossing a wall or gate")

# 15. thin_ground -----------------------------------------------------------------------------------------------
# 19 Nov late (Yassine, on the abbey: beside a ramp "you left space to build ... too small to have tower + belt to feed them (3
# meshes, it has only 2). It shouldn't build smtg like that"): on every map, no strip of raised building ground narrower than 3
# tiles that a tower still fits on. The rule has one home, content/terrain.py thin_strips; the map maker and check.py use it too.
_spec = importlib.util.spec_from_file_location("terrain", os.path.join(os.path.dirname(os.path.abspath(__file__)), "terrain.py"))
terrain = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(terrain)
for path in sorted(p for p in glob.glob(os.path.join(HERE, "maps", "*.json")) if "-design" not in os.path.basename(p)):
    with open(path) as f:
        m = json.load(f)
    if m.get("lengthsIn") != "tiles":
        continue
    for pid, group in terrain.thin_strips(m):
        fail("thin_ground", f"{os.path.basename(path)}: plateau {pid} has a strip of building ground under {terrain.USABLE_WIDTH} tiles wide "
                            f"(a tower and its belt do not fit): {terrain.say_tiles(group)}")

# 11 to 14. What the player reads matches the game: content/words_audit.py (12 Nov).
_spec = importlib.util.spec_from_file_location("words_audit", os.path.join(os.path.dirname(os.path.abspath(__file__)), "words_audit.py"))
words_audit = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(words_audit)
words_audit.run(fail, notes.append)

# 15. balance_page: the balance page (make balance) still builds from the content as it is: 26 Nov, a removed recipe had broken it
# unseen for days. Reads the numbers only, writes nothing.
_spec = importlib.util.spec_from_file_location("balance_page", os.path.join(os.path.dirname(os.path.abspath(__file__)), "balance_page.py"))
balance_page = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(balance_page)
balance_page.CONTENT = HERE  # the folder this audit reads, never the one next to balance_page.py
try:
    if not balance_page.content_numbers()["pipes"]:
        fail("balance_page", "the balance page finds no ammo the content can make")
except Exception as err:  # any break in reading the content is the finding
    fail("balance_page", f"make balance cannot read the content: {type(err).__name__}: {err}")

# 16. boss_life: every boss lives about 20 s under the reference stone base (FTT-139), on the base files and on every ring's merged
# view (a ring can patch the nights or the enemies). 26 Nov: it used to run only from check.py, which make content-check does not run.
# The real seconds of every boss row of the base nights, with the row's hpScale and the night's strength, are printed as notes: the
# multipliers are design, shown, never hidden.
_spec = importlib.util.spec_from_file_location("boss_life", os.path.join(os.path.dirname(os.path.abspath(__file__)), "boss_life.py"))
boss_life = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(boss_life)
for line in boss_life.problems(HERE):
    fail("boss_life", line[len("boss life: "):])
notes.extend(boss_life.report(HERE))
_spec = importlib.util.spec_from_file_location("ring_view", os.path.join(os.path.dirname(os.path.abspath(__file__)), "ring_view.py"))
ring_view = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(ring_view)
if os.path.exists(os.path.join(HERE, "rings.json")):
    import tempfile
    for ring in sorted(load("rings.json")):
        with tempfile.TemporaryDirectory() as view:
            ring_view.write_view(HERE, ring, view, say=lambda s: None)
            for line in boss_life.problems(view):
                fail("boss_life", f"ring {ring}: " + line[len("boss life: "):])

for line in notes + fails:
    print(line)
print(f"audit: {len(fails)} failure{'s' if len(fails) != 1 else ''}" if fails else "audit: all checks passed")
sys.exit(1 if fails else 0)
