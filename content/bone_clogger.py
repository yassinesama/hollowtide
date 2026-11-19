"""19 Nov night (his pick, the Bone Clogger: "it throws skulls onto the belts as junk that blocks the cargo; a filter turns them
aside"; sim rules 86, 724c74d6). Writes its rows: the item "skull" (junk: nothing takes it, it blocks its line at the first taker
and falls off a belt's open end), the enemy "bone_clogger" (a walker that goes for the fire and throws a skull on the nearest belt
in reach every 6 s), its cast entry and its first-sight advice. Not in any wave yet (design places it). Class "sapper", so the
marksman arrow tower favours it like the exploder. Run once: python3 -I content/bone_clogger.py"""
import json
import os

HERE = os.path.dirname(os.path.abspath(__file__))


def insert_row(name, key, row, after):
    """A new one-line row in a one-row-per-key file, after the row of key `after`."""
    p = os.path.join(HERE, name)
    s = open(p).read()
    if f'"{key}":' in s:
        print(f"{name}: {key} already there")
        return
    lines = s.split("\n")
    at = next(i for i, ln in enumerate(lines) if ln.lstrip().startswith(f'"{after}":'))
    lines.insert(at, f'  "{key}": {json.dumps(row)},')
    s = "\n".join(lines)
    json.loads(s)
    open(p, "w").write(s)
    print(f"{name}: {key} written")


insert_row("items.json", "skull", {"color": "#e8e2d0", "raw": False, "level": 1, "ring": 0, "icon": "Items/skull", "name": "skull",
                                    "plural": "skulls", "junk": True}, "stone_arrow")
CLOGGER = {
    "displayName": "Bone clogger", "plural": "bone cloggers",
    "what": "A hunched skeleton that throws skulls onto your belts as it walks to your fire.",
    "special": "A skull is junk: nothing takes it, so it blocks the belt it lands on. A belt filter set to skulls turns them onto a spur that leads nowhere, where they fall off.",
    "specialName": "Skull throw", "counter": "Arrow towers from afar; a belt filter for the skulls", "beats": "Belts with no filter",
    "behaviour": "walker", "class": "sapper", "colour": "#d9cfb8", "ring": 1,
    "hp": 140, "speed": 2.5, "size": 1.0, "range": 0.25, "damage": 6, "attacksPerSecond": 1.0, "windupSeconds": 0.4,
    "flies": False, "ethereal": False, "armor": 0, "targets": "hearthfire",
    "throwsJunk": {"item": "skull", "everySeconds": 6, "rangeTiles": 8, "count": 1},
}
p = os.path.join(HERE, "enemies.json")
s = open(p).read()
if '"bone_clogger":' not in s:
    lines = s.split("\n")
    at = next(i for i, ln in enumerate(lines) if ln.startswith('  "exploder":'))
    lines.insert(at, '  "bone_clogger": ' + json.dumps(CLOGGER) + ",")
    s = "\n".join(lines)
    json.loads(s)
    open(p, "w").write(s)
    print("enemies.json: bone_clogger written")
# the bone drakeling (sim ae1e51d4: a content row only): a small flyer that spits fire at the nearest building, softer than sim's
# test row (which spat 7 times in 30 s and burnt a wooden arrow tower down): every 6 s, 3 tiles, 10 a second for 3 s
DRAKELING = {
    "displayName": "Bone drakeling", "plural": "bone drakelings",
    "what": "A small bone dragon that flies over your walls and spits fire at the nearest building.",
    "special": "Its fire burns wood; stone barely warms. Arrow towers reach it from afar.",
    "specialName": "Fire spit", "counter": "Arrow towers; stone buildings", "beats": "Wooden buildings left bare",
    "behaviour": "walker", "class": "flyer", "colour": "#c8a27a", "ring": 1,
    "hp": 90, "speed": 4, "size": 0.7, "range": 0.25, "damage": 6, "attacksPerSecond": 1.0, "windupSeconds": 0.4,
    "flies": True, "climbs": True, "ethereal": False, "armor": 0, "targets": "nearest_building",
    "breathEverySeconds": 6, "breathTiles": 3, "breathDegrees": 30, "breathBurnSeconds": 3, "breathBurnPerSecond": 10,
    "breathStoneScale": 0.1,
}
p = os.path.join(HERE, "enemies.json")
s = open(p).read()
if '"bone_drakeling":' not in s:
    lines = s.split("\n")
    at = next(i for i, ln in enumerate(lines) if ln.startswith('  "carrion_kite":'))
    lines.insert(at, '  "bone_drakeling": ' + json.dumps(DRAKELING) + ",")
    s = "\n".join(lines)
    json.loads(s)
    open(p, "w").write(s)
    print("enemies.json: bone_drakeling written")
p = os.path.join(HERE, "cast.json")
s = open(p).read()
if '"bone_clogger"' not in s:
    s = s.replace(' "husk": {},', ' "husk": {},\n "bone_clogger": {},\n "bone_drakeling": {},', 1)
    json.loads(s)
    open(p, "w").write(s)
    print("cast.json: bone_clogger written")
p = os.path.join(HERE, "advice.json")
s = open(p).read()
if "first_bone_drakeling" not in s:
    end = s.rindex("\n  ]")
    s = s[:end] + ",\n    " + json.dumps({"id": "first_bone_drakeling", "when": "first_seen", "enemy": "bone_drakeling",
                                          "line": "Bone drakelings fly over your walls and spit fire at wood. Arrow towers reach them from afar.",
                                          "icon": "Enemies/bone_drakeling"}) + s[end:]
    json.loads(s)
    open(p, "w").write(s)
    print("advice.json: first_bone_drakeling written")
if "first_bone_clogger" not in s:
    end = s.rindex("\n  ]")
    s = s[:end] + ",\n    " + json.dumps({"id": "first_bone_clogger", "when": "first_seen", "enemy": "bone_clogger",
                                          "line": "Bone cloggers throw skulls onto your belts. A belt filter set to skulls turns them off the line.",
                                          "icon": "Enemies/bone_clogger"}) + s[end:]
    json.loads(s)
    open(p, "w").write(s)
    print("advice.json: first_bone_clogger written")
