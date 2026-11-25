#!/usr/bin/env python3
"""25 Nov (his "every number with one source of truth"): write into the rows the numbers the rules used to type, with the value the rules
used, so nothing changes in play. Run once on any content folder (the live one, the frozen test copies, an experiment's rows):

    python3 -I content/fill_moved_fields.py <content folder> [<more folders>]

A field the row already writes is left alone. The files keep their hand layout: each field is put in as text at the start of its row
(or the end of a file's top level), never by writing the whole file again. Prints one line per field written.
"""
import json
import os
import sys

# The flight speeds the rules typed per projectile (metres a second; 0 lands at once); any other projectile flew at 18.
OLD_SPEEDS = {"arrow": 24, "stoneArrow": 24, "ironArrow": 24, "fireArrow": 24, "frost": 16, "rock": 12,
              "firePot": 12, "icePot": 12, "flame": 0, "arc": 0, "holyPulse": 0}
OTHER_SPEED = 18

# Top level fields with the value the rules used when the file did not write it, and the one line that says what each does.
LIMITS = [
    ("armorLeavesAtLeast", 0, "the least a physical hit that armour cuts still does (rules 120); 0: armour may bring it to 0, as before 25 Nov"),
    ("nightCapSeconds", 300, "the longest a night lasts in seconds; it ends sooner when cleared"),
    ("enemyCountScale", 1, "every wave row's count times this from the next dusk (bosses not)"),
    ("enemyHpScale", 1, "every enemy's health times this, on top of its row"),
    ("enemyDamageScale", 1, "every enemy's hits times this, on top of its row"),
    ("highGroundReachPct", 10, "a tower on high ground reaches this many percent further down"),
    ("shelterPerRift", 100, "how many of a night's leftovers shelter at dawn per rift; the rest burn"),
    ("portalSpawnSeconds", 2, "seconds a group takes to walk out of a rift's portal"),
    ("towerShotFromMetres", 4, "how high above its ground a tower's arrow leaves"),
    ("unitShotFromMetres", 1.2, "how high above its feet a soldier's arrow leaves"),
    ("shotAimMetres", 1, "how high on a monster a tower's or soldier's arrow lands"),
    ("beltBurnSeconds", 5, "how long a belt piece burns after a fire walker touches it"),
    ("corpseSeconds", 60, "how long a fallen monster's body stays for a necromancer to raise"),
    ("breakerSightTiles", 4, "how far a breaker looks to each side of its road for something to smash"),
    ("repairWaitAfterHitSeconds", 3, "a building hit this recently cannot be mended yet"),
    ("roamSightTiles", 8, "how near a day roamer notices a soldier, a building or a belt and goes for it"),
    ("shelterLeashTiles", 6, "how far a monster sheltering at dawn strays from where dawn found it"),
    ("roamWanderSeconds", 8, "a day roamer or sheltering monster picks a new spot to stroll to this often"),
    ("roamStrollShare", 0.6, "a strolling roamer walks at this share of its speed"),
    ("firstDayCamps", 4, "the first day's checklist asks for this many lumber camps (the rules tick it here; fewer at the first dusk brings the camps advice)"),
    ("firstDayMills", 1, "and this many sawmills"),
]
LIMITS_SEEN_ELSEWHERE = [("burnSecondsWood", 10),("enemyShotFromMetres", 1.2), ("enemyShotAimMetres", 1), ("enemyShotArcPerMetre", 0.06), ("enemyShotArcMaxMetres", 1.5)]
WAVES = [
    ("spawnBatchSeconds", 10, "a swarm that comes at a rate (an endless map, the debug spawn rates) comes in batches this many seconds apart"),
    ("dayTrickleFromShare", 0.25, "a night's day rows start coming at this share of the day"),
    ("dayTrickleEndsBeforeDuskSeconds", 15, "and stop this many seconds before dusk"),
]
HERO = [
    ("recallSeconds", 3, "seconds the Recall takes"),
    ("workReachTiles", 1.2, "how far past a building or a tree he stands to work on it"),
    ("wallReachTiles", 2.6, "how far from a wall he stops to mend it"),
    ("lootReachTiles", 2.5, "how near a ruin he loots it"),
]


# ----- a JSON text scanner that knows where each object starts and ends, so a field goes in as text -----

def scan(text):
    """Every object in the text: path (a tuple of keys and list indexes) to (offset of its '{', offset of its '}')."""
    spans = {}
    i = 0

    def ws(i):
        while i < len(text) and text[i] in " \t\r\n":
            i += 1
        return i

    def string(i):
        j = i + 1
        while text[j] != '"':
            j += 2 if text[j] == "\\" else 1
        return json.loads(text[i:j + 1]), j + 1

    def value(i, path):
        i = ws(i)
        c = text[i]
        if c == "{":
            start = i
            i = ws(i + 1)
            if text[i] == "}":
                spans[path] = (start, i)
                return i + 1
            while True:
                key, i = string(ws(i))
                i = ws(i)
                assert text[i] == ":", (path, i)
                i = value(i + 1, path + (key,))
                i = ws(i)
                if text[i] == ",":
                    i += 1
                    continue
                assert text[i] == "}", (path, i)
                spans[path] = (start, i)
                return i + 1
        if c == "[":
            i = ws(i + 1)
            if text[i] == "]":
                return i + 1
            n = 0
            while True:
                i = value(i, path + (n,))
                n += 1
                i = ws(i)
                if text[i] == ",":
                    i += 1
                    continue
                assert text[i] == "]", (path, i)
                return i + 1
        if c == '"':
            return string(i)[1]
        j = i
        while j < len(text) and text[j] not in ",]} \t\r\n":
            j += 1
        return j

    value(0, ())
    return spans


class File:
    """One content file: its parsed rows and the text insertions to make, applied at the end from the back."""

    def __init__(self, path):
        self.path = path
        self.text = open(path, encoding="utf-8").read()
        self.data = json.loads(self.text)
        self.spans = scan(self.text)
        self.edits = []   # (offset, text to put in, text to take out length)

    def add(self, path, key, value, at_end=False, note=None):
        """Put "key": value into the object at path (at its start, or at its end for a top level with its note)."""
        start, end = self.spans[path]
        empty = self.text[start + 1:end].strip() == ""
        v = json.dumps(value, ensure_ascii=False)
        if at_end:
            lead = "" if empty else ","
            notes = f'\n  "_{key}": {json.dumps(note, ensure_ascii=False)},' if note else ""
            # after the last value, before the closing brace and its blank space
            j = end
            while self.text[j - 1] in " \t\r\n":
                j -= 1
            self.edits.append((j, f'{lead}{notes}\n  "{key}": {v}', 0))
        else:
            self.edits.append((start + 1, f'"{key}": {v}' + ("" if empty else ", "), 0))
        print(f"  {os.path.basename(self.path)} {'.'.join(str(p) for p in path) or '(top)'}: {key} {v}")

    def rename(self, path, old, new):
        """The key old of the object at path becomes new (its value kept)."""
        start, end = self.spans[path]
        needle = f'"{old}"'
        depth, i = 0, start + 1
        while i < end:   # the key at this object's own depth, not one of a nested block
            c = self.text[i]
            if c == '"':
                j = i + 1
                while self.text[j] != '"':
                    j += 2 if self.text[j] == "\\" else 1
                if depth == 0 and self.text[i:j + 1] == needle and self.text[j + 1:].lstrip().startswith(":"):
                    self.edits.append((i, f'"{new}"', len(needle)))
                    print(f"  {os.path.basename(self.path)} {'.'.join(str(p) for p in path)}: {old} is now {new}")
                    return
                i = j + 1
                continue
            if c in "{[":
                depth += 1
            elif c in "}]":
                depth -= 1
            i += 1
        raise SystemExit(f"{self.path} {path}: no key {old}")

    def save(self):
        if not self.edits:
            return
        text = self.text
        order = sorted(range(len(self.edits)), key=lambda i: (self.edits[i][0], i), reverse=True)   # same spot: in the order added
        for at, put, cut in (self.edits[i] for i in order):
            text = text[:at] + put + text[at + cut:]
        json.loads(text)   # still JSON
        open(self.path, "w", encoding="utf-8").write(text)


def need(f, path, row, key, value):
    if key not in row:
        f.add(path, key, value)


def speed_of(proj):
    return OLD_SPEEDS.get(proj, OTHER_SPEED)


def fill_buildings(f):
    for name, row in f.data.items():
        if not isinstance(row, dict):
            continue
        if name == "walls":
            for wname, w in row.items():
                if not isinstance(w, dict):
                    continue
                need(f, ("walls", wname), w, "pileMaxRows", 8)
                if w.get("blocksClimbers"):
                    need(f, ("walls", wname), w, "climbRetrySeconds", 3)
            continue
        path = (name,)
        if name == "belt":
            need(f, path, row, "speed", 1.5)
            need(f, path, row, "spacing", 0.75)
            need(f, path, row, "hp", 30)
            continue
        if name in ("belt_bridge", "splitter"):
            need(f, path, row, "hp", 60)
            continue
        if name == "belt_water":
            continue
        kind = row.get("kind") or ("merge" if name in ("belt_junction", "belt_merge") else None)
        if kind == "trap":
            continue
        need(f, path, row, "repairShare", 0.5)
        if row.get("watcher"):
            need(f, path, row, "emptySeconds", 3)
        if row.get("lever"):
            need(f, path, row, "pullSeconds", 1)
        if kind in ("refiner", "barracks"):
            need(f, path, row, "outputCap", 10)
        if kind == "barracks":
            need(f, path, row, "queueMax", 5)
        if kind == "extractor":
            need(f, path, row, "outputCap", 1)
            need(f, path, row, "fewNodes", 3 if name == "lumber_camp" else 0)
        if kind == "unloader":
            need(f, path, row, "outputCap", 1)
            need(f, path, row, "itemsPerSecond", 1)
        if kind == "hearthfire":
            need(f, path, row, "healRadius", 10)
            need(f, path, row, "heroHealPerSecond", 3)
            need(f, path, row, "unitHealPerSecond", 2)
            for n, lv in enumerate(row.get("levels") or []):   # the heal by day lives on each level; an old level takes the building's
                need(f, path + ("levels", n), lv, "healPerSecondByDay", row.get("healPerSecondByDay", 0))
        for item, feed in (row.get("feeds") or {}).items():
            fp = path + ("feeds", item)
            proj = feed.get("projectile")
            if proj is not None and "projectileSpeed" not in feed:
                if "speed" in feed:
                    f.rename(fp, "speed", "projectileSpeed")
                else:
                    f.add(fp, "projectileSpeed", speed_of(proj))
            if feed.get("pierceCount", 1) > 1 or feed.get("pierceAir", 0) > 0:
                need(f, fp, feed, "pierceReachTiles", 4)
                need(f, fp, feed, "pierceWidthTiles", 0.75)
            if feed.get("fullUpToHp", 0) > 0:
                need(f, fp, feed, "fullUpToFloor", 4)
            if feed.get("chain", 0) > 0:
                need(f, fp, feed, "chainRangeTiles", 3)


def fill_enemies(f):
    for name, row in f.data.items():
        if not isinstance(row, dict):
            continue
        path = (name,)
        if row.get("projectile"):
            need(f, path, row, "projectileSpeed", speed_of(row["projectile"]))
        if row.get("ignitesOnTouch"):
            need(f, path, row, "burnPerSecondOnBuildings", 10)
            need(f, path, row, "touchBurnSeconds", 5)
        if isinstance(row.get("dives"), dict):
            need(f, path + ("dives",), row["dives"], "reachTiles", 1.5)
            need(f, path + ("dives",), row["dives"], "sightTiles", 20)
        if isinstance(row.get("throws"), dict):
            need(f, path + ("throws",), row["throws"], "escortWaitSeconds", 20)
        if row.get("siegeWalls"):
            need(f, path, row, "siegeStepTiles", 6)
            need(f, path, row, "siegeHoldSeconds", 25)
            need(f, path, row, "siegeCloseShare", 0.5)
        if row.get("domeRadiusTiles", 0) > 0:
            need(f, path, row, "domeBesideTiles", 2)
            need(f, path, row, "domeKeepIn", 0.75)
        if row.get("breathTiles", 0) > 0:
            need(f, path, row, "breathUnitBurnSeconds", 3)
        if row.get("fireArrowEverySeconds", 0) > 0:
            need(f, path, row, "fireArrowDrawSeconds", 3)
        # a walker 4 tiles wide or more treads trees down (the rules worked it out from the size)
        if row.get("size", 0.8) >= 4 - 0.01 and not row.get("flies") and not row.get("ethereal") and "tramples" not in row:
            f.add(path, "tramples", True)


def fill_units(f):
    for name, row in f.data.items():
        if isinstance(row, dict) and row.get("projectile"):
            need(f, (name,), row, "projectileSpeed", speed_of(row["projectile"]))


def fill_top(f, fields):
    for key, value, note in fields:
        if key not in f.data:
            f.add((), key, value, at_end=True, note=note)


def fill_waves_block(f, path, block):
    """A map's waves block: the numbers of its afterLastNight and endless parts."""
    al = block.get("afterLastNight")
    if isinstance(al, dict):
        for key, value in (("countGrowth", 1.2), ("strengthGrowth", 1.1), ("bossHpGrowth", 1.25)):
            need(f, path + ("afterLastNight",), al, key, value)


def fill_map(f):
    if isinstance(f.data.get("waves"), dict):
        fill_waves_block(f, ("waves",), f.data["waves"])


def fill_folder(folder):
    print(folder)

    def file(name):
        p = os.path.join(folder, name + ".json")
        return File(p) if os.path.exists(p) else None

    for name, filler in (("buildings", fill_buildings), ("enemies", fill_enemies), ("units", fill_units)):
        f = file(name)
        if f:
            filler(f)
            f.save()
    f = file("limits")
    if f:
        fill_top(f, LIMITS)
        for key, value in LIMITS_SEEN_ELSEWHERE:
            if key not in f.data:
                f.add((), key, value, at_end=True)
        f.save()
    f = file("waves")
    if f:
        fill_top(f, WAVES)
        fill_waves_block(f, (), f.data)
        f.save()
    f = file("seasons")
    if f:
        for key, value in (("daySeconds", 120), ("duskSeconds", 20), ("nightSeconds", 120)):
            if key not in f.data:
                f.add((), key, value, at_end=True)
        f.save()
    f = file("hero")
    if f:
        fill_top(f, HERO)
        if "projectileSpeed" not in f.data:
            f.add((), "projectileSpeed", OLD_SPEEDS["arrow"], at_end=True, note="how fast his bow's arrow flies, metres a second")
        f.save()
    maps = os.path.join(folder, "maps") if os.path.exists(os.path.join(folder, "buildings.json")) else folder   # a folder of maps alone
    if os.path.isdir(maps):
        for m in sorted(os.listdir(maps)):
            if m.endswith(".json"):
                f = File(os.path.join(maps, m))
                fill_map(f)
                f.save()


if __name__ == "__main__":
    if len(sys.argv) < 2:
        raise SystemExit(__doc__)
    for folder in sys.argv[1:]:
        fill_folder(folder)
