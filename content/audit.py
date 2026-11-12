"""Content audit: the rules every build must keep. Prints one line per failure and exits 1 when any fails, 0 when all pass.
Run: python3 -I content/audit.py
Plain python, no packages. It only reads: content/*.json, content/maps/*.json, and the Unity folders for icons, models
and the C# that reads content (to know which keys the game uses and how each enemy is drawn).

Checks:
1. hero_hit: no normal (non boss) enemy hit is more than half the hero's health, on any night of any map, with the
   map's nightly strength (each night multiplies enemy damage by nightlyStrength, so night n hits damage x s^(n-1)).
2. climbs: nothing has "climbs": true unless it also has "flies": true (decision 11 Nov: nothing on foot climbs).
3. ammo: every item a tower eats is made by some building (a refiner recipe, or a camp or mine on a node).
4. looks: every enemy and unit has an icon, a model (its own, or a named look in the game code, not the fallback),
   and a death (a death clip in its model, the crowd's death clip, or the parts creatures' built in fall).
5. keys: every key written in enemies, units, buildings and hero is one the game code reads (a typo is silently
   ignored otherwise), required keys are there, and numbers sit in a sane range.
"""
import glob
import json
import os
import re
import struct
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.dirname(HERE)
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
    for path in sorted(glob.glob(os.path.join(HERE, "maps", "*.json"))):
        with open(path) as f:
            m = json.load(f)
        if m.get("dayOnly") or "endless" in m:
            continue
        yield os.path.basename(path), m.get("waves") or base_waves


def night_enemies(waves):
    """{night: set of enemy names} including day runners, roamers and what bosses or enemies spawn."""
    nights = {n["night"]: {e["enemy"] for e in n.get("perRift", [])} | ({n["boss"]} if n.get("boss") else set())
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
            extra |= set(e.get("summons", []))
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
        if e.get("climbs") and not e.get("flies"):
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
world_game = read(os.path.join(WORLD_GAME, "WorldGame.cs"))
crowd_block = world_game[world_game.find("KindLook EnemyLook("):]
crowd_block = crowd_block[:crowd_block.find("\n        }\n")]
crowd_named = set(re.findall(r'"([a-z_]+)"', crowd_block.split("_ =>")[0]))
creature_look = read(os.path.join(WORLD_GAME, "CreatureLook.cs"))
m = re.search(r"Names\s*=\s*\{([^}]*)\}", creature_look)
parts_named = set(re.findall(r'"([a-z_]+)"', m.group(1))) if m else set()
m = re.search(r"Skinned\s*=\s*\{([^}]*)\}", creature_look)
skinned = set(re.findall(r'"([a-z_]+)"', m.group(1))) if m else set()
# A boss whose death is drawn by code instead of a clip: the line just before BossLook plays the Death clip returns early for it.
coded_death = set(re.findall(r'if \(b\.Name == "([a-z_]+)"\) \{[^\n]*return; \}\s*\n\s*Play\(b, Clip\(b\.Anim, "Death"\)',
                             read(os.path.join(WORLD_GAME, "BossLook.cs"))))
unit_look = read(os.path.join(WORLD_GAME, "UnitLook.cs"))
unit_named = set(re.findall(r'"([a-z_]+)" =>', unit_look))
unit_default = re.search(r'_ => \("Characters/(\w+)"', unit_look)

for name, e in enemies.items():
    if not os.path.exists(os.path.join(ICONS, "Enemies", name + ".png")):
        fail("looks", f"enemy {name} has no icon at UI/Resources/Icons/Enemies/{name}.png")
    boss_glb = os.path.join(MODELS, "bosses", name + ".glb")
    own = name in art_names or name in parts_named
    if not own and name not in crowd_named:
        fail("looks", f"enemy {name} has no model: not in the ArtTable, CreatureLook or the crowd looks, so it is drawn as the fallback skeleton")
    if os.path.exists(boss_glb) and name not in parts_named and name not in coded_death:
        clips = glb_clips(boss_glb) or []
        if not any("death" in c.lower() for c in clips):
            fail("looks", f"enemy {name}: its model Art/Models/bosses/{name}.glb has no death clip")
for name in units:
    if not os.path.exists(os.path.join(ICONS, "Units", name + ".png")):
        fail("looks", f"unit {name} has no icon at UI/Resources/Icons/Units/{name}.png")
    if name not in unit_named and not (unit_default and unit_default.group(1).lower() == name):
        fail("looks", f"unit {name} has no look in UnitLook.cs, so it is drawn as the default {unit_default.group(1) if unit_default else '?'}")

# 5. keys -------------------------------------------------------------------------------------------------------
code_words = set()
for path in glob.glob(os.path.join(HOLLOW, "**", "*.cs"), recursive=True):
    code_words |= set(re.findall(r'"([A-Za-z_][A-Za-z0-9_]*)"', read(path)))

DOC_KEYS = {"what", "displayName", "_comment"}


def unread_keys(group, name, row):
    for k in row:
        if k not in code_words and k not in DOC_KEYS:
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
    in_range("enemy", name, e, "range", 0.5, 30)
    if e.get("attacksPerSecond") and e.get("windupSeconds", 0) > 1 / e["attacksPerSecond"]:
        fail("keys", f"enemy {name}: windupSeconds {e['windupSeconds']} is longer than one attack (1 / {e['attacksPerSecond']})")
    if e.get("summons") and not e.get("summonEverySeconds"):
        fail("keys", f"enemy {name}: summons with no summonEverySeconds")
    for other in e.get("summons", []):
        if other not in enemies:
            fail("keys", f"enemy {name}: summons {other}, not an enemy")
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
    in_range("building", name, b, "hp", 1, 100000, True)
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

for line in notes + fails:
    print(line)
print(f"audit: {len(fails)} failure{'s' if len(fails) != 1 else ''}" if fails else "audit: all checks passed")
sys.exit(1 if fails else 0)
