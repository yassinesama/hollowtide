"""Check the Hollowtide content files for broken references and for the counter matrix in DESIGN.md section 4.

Usage: python3 -I check.py <content folder>

This is shift-content's own quick check, run before every commit. It does not replace the schema test
that shift-sim keeps in sim-tests (dotnet test); it checks the game rules the schema cannot see:
every item named anywhere exists, every enemy in a wave exists, every recipe makes a known thing,
and for each enemy the towers DESIGN.md says it "dies to" really hurt it, and the ones it "shrugs off"
really do nothing (immune or cannot reach it). It also prints the clean rates per minute.

It runs twice over: once on the base files, then on every ring's merged view (content/ring_view.py lays the
ring's patch from rings.json on top, the way the sim does), so a ring 0 number is held to the same rules.
"""

import glob
import importlib.util
import json
import subprocess
import math
import re
import os
import sys
import tempfile

_spec = importlib.util.spec_from_file_location("terrain", os.path.join(os.path.dirname(os.path.abspath(__file__)), "terrain.py"))
TERRAIN = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(TERRAIN)
_spec = importlib.util.spec_from_file_location("clusters", os.path.join(os.path.dirname(os.path.abspath(__file__)), "clusters.py"))
CLUSTERS = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(CLUSTERS)
_spec = importlib.util.spec_from_file_location("ring_view", os.path.join(os.path.dirname(os.path.abspath(__file__)), "ring_view.py"))
RING_VIEW = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(RING_VIEW)
_spec = importlib.util.spec_from_file_location("summons", os.path.join(os.path.dirname(os.path.abspath(__file__)), "summons.py"))
SUMMONS = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(SUMMONS)
_spec = importlib.util.spec_from_file_location("maker_doors", os.path.join(os.path.dirname(os.path.abspath(__file__)), "maker_doors.py"))
MAKER_DOORS = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(MAKER_DOORS)

DAMAGE_KINDS = {"physical", "pierce", "fire", "frost", "lightning", "holy", "rock"}

# The headless scene test's small maps (content/test_maps.py, 12 Nov): bare on purpose, so the player map rules on wood
# in sight and quarry rocks at the start do not apply to them. Every other check still does.
TEST_MAP_PREFIX = "test-"

# DESIGN.md section 4, written as (tower, feed item) pairs. "dies" must do at least 1.5x damage
# (a weakness), "shrugs" must do nothing (immune, or the tower cannot hit it at all), "blunted" must hurt a little, at most
# half (the golem's arrows do a quarter, Yassine 14 Nov).
MATRIX = {
    # 19 Nov evening (Yassine: the arrow tower is the marksman, the volley the crowd tower): runners die to volleys; the arrow
    # tower kills archers, exploders (class sapper) and flyers before they act
    "runner": {
        "dies": [("volley_tower", "wood")],
        "shrugs": [],
    },
    "exploder": {
        "dies": [("arrow_tower", "wood"), ("volley_tower", "wood")],
        "shrugs": [],
    },
    "bat": {
        "dies": [("arrow_tower", "wood"), ("tesla_tower", "copper")],
        "shrugs": [("catapult", "stone")],
    },
    "husk": {
        "dies": [("catapult", "stone"), ("arrow_tower", "iron_arrow")],
        "shrugs": [],
        "blunted": [("tesla_tower", "copper")],   # 17 Nov (Yassine): very tanky, never immune; 19 Nov: lightning is poor on armour (vs); 23 Nov (his "have it full"): arrows hit it in full
    },
    "golem": {
        "dies": [("catapult", "stone")],
        "shrugs": [],
        "blunted": [("tesla_tower", "copper")],   # 23 Nov: the arrow tower's armoured penalty is gone for the whole class; whether the golem keeps one of its own is his call
    },
    "rift_mother": {
        "dies": [("catapult", "stone")],
        "shrugs": [],
    },
    # Second wave (8 Nov evening). The shield husk's shield is directional, so arrows from the front are not in this table.
    "carrion_kite": {
        "dies": [("ballista_mast", "wood"), ("arrow_tower", "wood"), ("tesla_tower", "copper")],
        "shrugs": [("catapult", "stone")],
    },
    "mire_eel": {
        "dies": [("tesla_tower", "copper")],
        "shrugs": [],  # the ballista hits ground too since 18 Nov late (Yassine)
    },
    "drowned": {
        "dies": [("volley_tower", "iron_arrow")],
        "shrugs": [],  # the ballista hits ground too since 18 Nov late (Yassine)
    },
    "bone_archer": {
        "dies": [("catapult", "stone"), ("arrow_tower", "wood")],
        "shrugs": [],  # the ballista hits ground too since 18 Nov late (Yassine)
    },
    "shield_husk": {
        "dies": [("tesla_tower", "copper")],
        "shrugs": [],
    },
}


# Ring view exceptions to "dies means a weakness": here full damage is enough, on purpose.
DIES_AT_FULL_DAMAGE = {
    # Yassine's ring 0 runner: 16 hp and no weakness, so a wood arrow (8) kills it in exactly two hits (NOTES.md).
    ("ring 0 view", "runner", "arrow_tower"),
}




def belt_lines(pre):
    """The points of every prebuilt belt line in a prebuilt block: a line is a list of points, or since FTT-419 a water belt
    {"points": [...], "kind": "belt_water"} (sim/Game/MapData.cs reads both)."""
    return [b["points"] if isinstance(b, dict) else b for b in (pre or {}).get("belts", [])]


def sides_of(row, key):
    """A refiner's "in" or "out" sides as a list: one side word ("north", the one-line refiners of FTT-396) or a list of them, the two
    forms the rules read (sim/Game/Content.Buildings.cs SideBits). None when the row has none."""
    got = row.get(key)
    return [got] if isinstance(got, str) else got


def load(folder, name):
    with open(os.path.join(folder, name)) as f:
        return json.load(f)


def multiplier(enemy, tower, feed):
    """Damage taken per point dealt (sim rules 60): the tower's vs table, with its feed's vs on top, read at the monster's class; missing is 1."""
    vs = dict(tower.get("vs") or {}, **(feed.get("vs") or {}))
    return float(vs.get(enemy.get("class"), 1.0))


RIFT_EARTH_TILES = 3
DESIGN_SUFFIX = "-design.json"   # 16 Nov: the wave page's save file sits in maps/ but is not a map (hand_maps.py builds the map from it)

def snaps(pos, side, depth=None, rotation=0):
    """A building's middle as the sim snaps it: an odd side on a tile centre (a number and a half), an even side on a
    tile corner (whole numbers). A kind with a "depth" is side wide (east to west at rotation 0) and depth long (north to south);
    a quarter turn swaps them (the rules' World.FootHalf), so each axis has its own side."""
    across, along = side, depth or side
    sx, sy = (along, across) if rotation % 180 == 90 else (across, along)
    wants = (0.5 if round(sx) % 2 else 0.0, 0.5 if round(sy) % 2 else 0.0)
    return all(abs((v - math.floor(v)) - w) < 1e-6 for v, w in zip(pos, wants))


def check_footprint(what, kind, pos, buildings, errors, rotation=0):
    row = buildings.get(kind, {})
    side, depth = row.get("tiles", 1), row.get("depth")
    if not snaps(pos, side, depth, rotation):
        errors.append(f"{what} {kind} at {pos}: a {side} by {depth or side} building (turned {rotation}) must have its middle on a tile centre "
                      f"where its side is odd and on a tile corner where it is even, in each direction")


def check_tutorial_footprints(tut, buildings, errors):
    for b in tut.get("prebuilt", {}).get("buildings", []):
        check_footprint("tutorial prebuilt", b["kind"], b["pos"], buildings, errors, b.get("rotation", 0))
    for belt in belt_lines(tut.get("prebuilt")):
        for p in belt:
            if not snaps(p, 1):
                errors.append(f"tutorial prebuilt belt point {p} is not on a tile centre")


def check_props(m, mname, errors):
    """Map detail (detail.py, 10 Nov): every prop kind has its model, every item names a kind and lies on the map; a node's
    "look" is only "dead", on a tree."""
    props = m.get("props")
    if props:
        models = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "unity", "Assets", "Hollowtide", "Art", "Models", "props")
        decor = os.path.join(os.path.dirname(models), "..", "..", "Resources", "Decor")
        for kind in props["kinds"]:
            # 16 Nov: decor_<file> kinds are KayKit models in Resources/Decor (shift-world 8cdc81e), as .glb or .gltf.
            # A few decor kinds are baked by the game at load from another model (shift-world, 16 Nov): the stone saint is made
            # from Characters/Skeleton_Mage; the source model must exist.
            baked = {"decor_saint": os.path.join(os.path.dirname(models), "..", "..", "Resources", "Characters", "Skeleton_Mage.fbx")}
            if kind in baked:
                if not os.path.exists(baked[kind]):
                    errors.append(f"{mname}: prop {kind} is baked from a model that is gone ({os.path.basename(baked[kind])})")
                continue
            if kind.startswith("decor_"):
                name = kind[len("decor_"):]
                if not any(os.path.exists(os.path.join(decor, name + ext)) for ext in (".glb", ".gltf")):
                    errors.append(f"{mname}: prop {kind} has no model at Resources/Decor/{name}.glb or .gltf")
                continue
            if not os.path.exists(os.path.join(models, f"prop_{kind}.glb")):
                errors.append(f"{mname}: prop {kind} has no model at Art/Models/props/prop_{kind}.glb")
        hw, hh = m["width"] / 2, m["height"] / 2
        bad = [it for it in props["items"] if not (0 <= it[0] < len(props["kinds"]) and abs(it[1]) <= hw and abs(it[2]) <= hh)]
        if bad:
            errors.append(f"{mname}: {len(bad)} props name no kind or lie off the map, for example {bad[0]}")
        # A prop must never look like a resource (11 Nov): rock-like props stay 4 m from every rock and ore node.
        rocky = {"boulder_small", "pebbles", "sand_boulders", "sand_slab", "sand_stack", "sand_stack_tall", "sand_arch", "scree"}
        ores = [n for n in m["nodes"] if n["kind"] != "woods"]
        near = [it for it in props["items"] if 0 <= it[0] < len(props["kinds"]) and props["kinds"][it[0]] in rocky
                and any(math.dist((it[1], it[2]), n["pos"]) - n["radius"] < 4.0 for n in ores)]
        if near:
            errors.append(f"{mname}: {len(near)} rock-like props stand within 4 m of a rock or ore node, for example {near[0]}")
    for n in m["nodes"]:
        if "look" in n and (n["look"] != "dead" or n["kind"] != "woods"):
            errors.append(f"{mname}: node {n['id']} look {n['look']}: only a tree may look dead")


def check_terrain(m, mname, errors, buildings=None):
    """Mountains, dense forest, plateaus and water, walked tile by tile with content/terrain.py (the same walk mapgen.py
    uses). Lengths are tiles. Every node, rift, ruin and prebuilt piece stands on a tile, the fire on a tile corner.
    Rock and forest stay 15 tiles or more from the fire; nothing is placed inside rock, forest or water; every rift
    reaches the fire in summer (water solid) and in winter (lakes frozen); every node and ruin can be reached on foot.
    Trees are solid too (terrain.py), so a dense cluster is a wall; a tree inside a cluster counts as reached when any
    tree of its cluster or grove is (you cut your way in from the edge)."""
    if m.get("lengthsIn") != "tiles":
        errors.append(f'{mname}: a map says "lengthsIn": "tiles"')
        return
    k = TERRAIN.scale(m)  # tiles per old two metre tile: the distances below were tuned in old tiles
    check_on_tiles(m, mname, errors, buildings or {})
    check_prebuilt_belts(m, mname, errors, buildings)
    if "range" not in m:   # the Range's towers stand on his raised strips on purpose; it has no belts to keep level
        check_flat_start(m, mname, m.get("prebuilt", {}), {}, buildings, errors)
    check_road_flat(m, mname, errors)
    check_no_decor_rock(m, mname, errors)
    check_ramps_outside(m, mname, errors)
    check_thin_ground(m, mname, errors)
    check_tracks_centred(m, mname, errors)
    check_bare_rock(m, mname, errors)
    check_groves(m, mname, errors)
    check_props(m, mname, errors)
    if not (m.get("mountains") or m.get("forest") or m.get("plateaus") or any(n["kind"] == "woods" for n in m["nodes"])):
        return
    t = TERRAIN.Terrain(m)
    for r in m.get("mountains", []):
        if r.get("passable", False):
            errors.append(f"{mname} mountain {r['id']}: passable must be false")
    for p in m.get("plateaus", []):
        if not p.get("ramps"):
            errors.append(f"{mname} plateau {p['id']}: no ramp, nobody could get up")
        for a, b in p.get("ramps", []):
            if math.dist(a, b) < 2 * k:
                errors.append(f"{mname} plateau {p['id']}: a ramp shorter than {2 * k} tiles")
            if min(TERRAIN.seg_dist(a[0], a[1], q, r) for q, r in zip(p["polygon"], p["polygon"][1:] + p["polygon"][:1])) > 0.1:
                errors.append(f"{mname} plateau {p['id']}: a ramp does not lie on the edge")
    fx, fy = m["hearthfire"]["pos"]
    clear = m.get("fireClearTiles", 15 * k)  # a map may hold its fire closer to rock: Mountain hold sits in a neck on purpose
    for c in t.rock:
        if (c[0] - fx) ** 2 + (c[1] - fy) ** 2 < clear ** 2:
            errors.append(f"{mname}: rock or forest at {c}, closer than {clear} tiles to the fire")
            break
    solid = t.rock | t.water
    things = [(f"node {n['id']}", n["pos"]) for n in m["nodes"]] + [(f"rift {r['id']}", r["pos"]) for r in m["rifts"]]
    things += [(f"ruin {r['id']}", r["pos"]) for r in m.get("ruins", [])]
    # On a map in one metre tiles a node sits on a tile corner, its old tile's middle, so the test is that middle point
    # itself: a polygon edge may cut through the four small tiles round it, as it cut through the old tile.
    solid_polys = [r["polygon"] for key in ("mountains", "forest", "water") for r in m.get(key, [])]
    for what, (x, y) in things:
        inside = any(TERRAIN.inside(poly, x, y) for poly in solid_polys) if k == 2 else TERRAIN.on_tile(x, y) in solid
        if inside:
            errors.append(f"{mname}: {what} is inside rock, forest or water")
    # Rock groups (2026-11-04): a mine on the middle boulder of every quarry group has at least 3 more boulders inside its
    # work circle (reach is to a node's edge), so the 3 ring rocks' regrowth keeps it running. Loose boulders are single,
    # and an endless rock (equilibrium) needs no ring.
    mine = (buildings or {}).get("mine", {})
    reach = mine.get("workRadius", 3.0)
    quarries = [n for n in m["nodes"] if n["kind"] == "quarry"]
    heads = [n for n in quarries if "_loose_" not in n["id"] and not re.search(r"_\d+$", n["id"]) and n["amount"] < 100000]
    for h in heads:
        ring = [n for n in quarries if n is not h and math.dist(n["pos"], h["pos"]) <= reach + n["radius"]]
        if len(ring) < 3:
            errors.append(f"{mname}: a mine on rock {h['id']} has {len(ring)} other rocks in reach, 3 needed")
    # No tree overlaps a stone, ore or crystal node: a mine there would sit in a tree.
    rocks = [n for n in m["nodes"] if n["kind"] != "woods"]
    for n in m["nodes"]:
        if n["kind"] == "woods":
            for o in rocks:
                if math.dist(n["pos"], o["pos"]) < n["radius"] + o["radius"]:
                    errors.append(f"{mname}: tree {n['id']} overlaps node {o['id']}")
    # The world draws bare earth round every rift (6 Nov), so no tree stands in it.
    for r in m["rifts"]:
        for n in m["nodes"]:
            if n["kind"] == "woods" and math.dist(n["pos"], r["pos"]) <= RIFT_EARTH_TILES * k:
                errors.append(f"{mname}: tree {n['id']} stands in the bare earth round rift {r['id']}")
    for season in ("summer", "winter"):
        seen = t.flood((fx, fy), season)
        for r in m["rifts"]:
            if not t.reaches(seen, r["pos"]):
                errors.append(f"{mname}: rift {r['id']} has no way to the fire in {season}")
        if season == "summer":
            reached = {n["id"] for n in m["nodes"] if t.reaches(seen, n["pos"], slack=n["radius"] + 0.75 * k)}
            group_ok = {re.sub(r"_\d+$", "", i) for i in reached}
            for n in m["nodes"]:
                if n["id"] in reached:
                    continue
                if n["kind"] == "woods" and re.sub(r"_\d+$", "", n["id"]) in group_ok:
                    continue
                if n["kind"] == "woods" and ("_wood_" in n["id"] or "_loose_" in n["id"]):
                    continue  # the woods that fill the map (clusters.py) may stand behind other woods: cut your way in
                errors.append(f"{mname}: node {n['id']} cannot be reached on foot")
            for r in m.get("ruins", []):
                if not t.reaches(seen, r["pos"]):
                    errors.append(f"{mname}: ruin {r['id']} cannot be reached on foot")
    # Wood in sight everywhere (Yassine, 2026-11-04): every open point outside the fire's and the rifts' clearings has a
    # tree in sight (clusters.py NEAR, the same rule the generator fills to).
    far = [] if mname.startswith(TEST_MAP_PREFIX) or "range" in m else CLUSTERS.far_from_trees(m, t)   # the Range: an endless pile, no wood to cut
    if far:
        errors.append(f"{mname}: {len(far)} open tiles have no tree within {CLUSTERS.NEAR * k:g} tiles, for example {far[0]}")


def main():
    """Check the base files, then every ring's merged view (rings.json laid on top, as the sim sees it)."""
    folder = sys.argv[1] if len(sys.argv) > 1 else os.path.dirname(os.path.abspath(__file__))
    errors = check_view(folder, "base files", walk_maps=None)
    # 19 Nov (one source rule): counters.json and counters-page.json are made from the numbers; stale copies fail.
    stale = subprocess.run([sys.executable, "-I", os.path.join(folder, "counters.py"), "--check"], capture_output=True, text=True)
    if stale.returncode:
        errors.append("counters: " + (stale.stdout.strip().splitlines() or ["counters.py --check failed"])[-1])
    # 26 Nov (FTT-139, his "they should last even longer than 8 s, like 20"): every boss and the shield giant lives about 20 s under the
    # reference stone base and the hound has no more life than the ox, worked out from the rows (boss_life.py).
    spec = importlib.util.spec_from_file_location("boss_life", os.path.join(os.path.dirname(os.path.abspath(__file__)), "boss_life.py"))
    bl = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(bl)
    errors += bl.problems(folder)
    # 19 Nov (a map the sim refused sat in his folder): every map must load in the sim, with tools/headless built from the sim as it
    # is now (headless_tool.py); if it cannot be built the check fails (CHECK_NO_SIM=1 skips it, for a machine with no dotnet)
    if os.environ.get("CHECK_NO_SIM") != "1":
        spec = importlib.util.spec_from_file_location("headless_tool", os.path.join(os.path.dirname(os.path.abspath(__file__)), "headless_tool.py"))
        ht = importlib.util.module_from_spec(spec)
        spec.loader.exec_module(ht)
        try:
            errors += ["sim load: " + e for e in ht.load_errors(folder)]
        except RuntimeError as e:
            errors.append("sim load: " + str(e).splitlines()[0])
    with open(os.path.join(folder, "rings.json")) as f:
        rings = sorted(json.load(f))
    for ring in rings:
        with tempfile.TemporaryDirectory() as view:
            patched = RING_VIEW.write_view(folder, ring, view, say=lambda s: None)
            # The terrain walk is slow; in a ring view only the maps that ring patches are walked again.
            maps = [p[len("maps/"):] + ".json" for p in patched if p.startswith("maps/")]
            errors += check_view(view, f"ring {ring} view", walk_maps=maps)
    if errors:
        print(f"\n{len(errors)} problem(s):")
        for e in errors:
            print("  " + e)
        sys.exit(1)
    print("\nall content checks passed (base files and ring views " + ", ".join(rings) + ")")


def check_on_tiles(m, mname, errors, buildings):
    """Things stand on tiles (a tile's centre is a number and a half), one node a tile; the fire and wall ends on tile
    corners (whole numbers); a belt runs north, south, east or west."""
    def off(p):
        return TERRAIN.on_tile(*p) != tuple(p)

    # A map in one metre tiles (8 Nov) has every node, rift and ruin on a tile corner: its old tile's middle, times two.
    off_place = (lambda p: not snaps(p, 2)) if TERRAIN.scale(m) == 2 else off

    def off_corner(p):
        return any(v != int(v) for v in p)

    if off_corner(m["hearthfire"]["pos"]):
        errors.append(f"{mname}: the fire stands on a tile corner, whole numbers")
    pre = m.get("prebuilt", {})
    things = [(f"node {n['id']}", n["pos"]) for n in m["nodes"]] + [(f"rift {r['id']}", r["pos"]) for r in m["rifts"]]
    things += [(f"ruin {r['id']}", r["pos"]) for r in m.get("ruins", [])]
    for b in pre.get("buildings", []):
        check_footprint(f"{mname}: prebuilt", b["kind"], b["pos"], buildings, errors, b.get("rotation", 0))
    things += [("prebuilt fork", s["pos"]) for s in pre.get("splitters", [])]
    for what, p in things:
        if what.startswith("prebuilt fork") and off(p) or not what.startswith("prebuilt fork") and off_place(p):
            errors.append(f"{mname}: {what} at {p} is not on a tile {'corner' if off_place is not off and not what.startswith('prebuilt fork') else 'centre'}")
    seen = {}
    for n in m["nodes"]:
        key = tuple(n["pos"])
        if key in seen:
            errors.append(f"{mname}: nodes {seen[key]} and {n['id']} share a tile")
        seen[key] = n["id"]
    for belt in belt_lines(pre):
        for a, b in zip(belt, belt[1:]):
            if off(a) or off(b) or (a[0] != b[0] and a[1] != b[1]):
                errors.append(f"{mname}: prebuilt belt leg {a} to {b} must run tile to tile, north, south, east or west")
    for w in pre.get("walls", []):
        a, b = w["from"], w["to"]
        if off_corner(a) or off_corner(b) or (a[0] != b[0] and a[1] != b[1]):
            errors.append(f"{mname}: prebuilt wall {a} to {b} must run corner to corner, north, south, east or west")
        if "unbreakable" in w:
            errors.append(f"{mname}: prebuilt wall {a} to {b}: no wall is unbreakable, give it more hp")


def check_nights(nights, enemies, rifts, where, errors, rift_ids=()):
    """A list of nights, from waves.json or a map: known enemies, whole counts of at least 1, each night once, a boss
    that exists on a rift that exists."""
    seen = set()
    for night in nights:
        n = night["night"]
        if n in seen:
            errors.append(f"{where}night {n}: listed twice")
        seen.add(n)
        # "perRift": each rift sends the rows. "total" (8 Nov evening, night 1 on maps with several rifts): the counts are
        # for the whole night, split across the rifts as evenly as it goes. A night has one of the two.
        # "byRift" (16 Nov, the abbey, sim 2a6e1c4): rows per rift id, each count that rift's whole night.
        if sum(k in night for k in ("perRift", "total", "byRift")) != 1:
            errors.append(f"{where}night {n}: give one of perRift, total or byRift")
            continue
        if "byRift" in night:
            for rid in night["byRift"]:
                if rift_ids and rid not in rift_ids:
                    errors.append(f"{where}night {n}: byRift names {rid}, not a rift of this map")
            rows = [r for rs in night["byRift"].values() for r in rs]
        else:
            rows = night.get("perRift", night.get("total"))
        for b in night.get("bosses", []):
            if b.get("enemy") not in enemies or not enemies[b["enemy"]].get("boss"):
                errors.append(f"{where}night {n}: bosses names {b.get('enemy')}, not a boss")
            if rift_ids and b.get("rift") not in rift_ids:
                errors.append(f"{where}night {n}: boss {b.get('enemy')} on {b.get('rift')}, not a rift of this map")
            if not 0 < b.get("hpScale", 1.0) <= 5:
                errors.append(f"{where}night {n}: boss {b.get('enemy')} hpScale must be above 0 and at most 5")
        for row in rows:
            if row["enemy"] not in enemies:
                errors.append(f"{where}night {n}: unknown enemy {row['enemy']}")
            if not (isinstance(row["count"], int) and row["count"] >= 1):
                errors.append(f"{where}night {n} {row['enemy']}: count must be a whole number of at least 1")
                continue
            check_swarm(row, f"{where}night {n} {row['enemy']}", errors)
        if "boss" in night and night["boss"] not in enemies:
            errors.append(f"{where}night {n}: unknown boss")
        if "bossRift" in night and not 0 <= night["bossRift"] < rifts:
            errors.append(f"{where}night {n}: bossRift out of range")


TUTORIAL_TRIGGERS = {"heroNear": ["place"], "heroCarrying": ["item", "count"], "handedToCore": ["item", "count"], "buildingPlaced": ["kind"],
                     "towerFed": ["kind", "count"], "enemiesDead": [], "wallEdges": ["kind", "count"], "wallMended": [], "buttonPressed": ["button"],
                     # the guided start (12 Nov, agreed with shift-sim)
                     "buildingStalled": ["kind", "stall"], "itemsArrived": ["kind", "item", "count"], "itemsMade": ["kind", "item", "count"],
                     "towerHolding": ["kind", "item", "count"], "coreLevel": ["count"], "nightOver": [], "itemsOut": ["kind", "place", "count"], "buildingLight": ["kind", "light"], "selected": ["kind"],
                     # the hero tutorial (16 Nov, asked of shift-sim)
                     "heroWeapon": ["weapon"], "heroRecalled": [], "unitsCalled": [], "unitsReleased": [], "focusSet": ["focus"],
                     # the mage step (17 Nov, sim 1e69c97): a unit of that kind stands in the place
                     "unitNear": ["kind", "place"],
                     # the guided opening (19 Nov midday, sim 2f27839e): the pile holds enough, a tower covers the road, a belt feeds a tower
                     "nothingHurt": [], "pileReached": ["items"], "towerCovers": ["kind", "count"], "towerLinked": ["kind", "count"],
                     # the plain abbey's first day (19 Nov, asked of shift-sim): camps of a kind with a belt reaching the base
                     "buildingsLinked": ["kind", "count"], "beltBridge": ["count"],
                     # the Tutorial (19 Nov evening, sim): a junction giving onto two carrying belts; a tower now on another ammo
                     "junctionSplit": [], "ammoChanged": ["kind"]}
TUTORIAL_THEN = {"next": [], "night": ["enemy", "count", "groups", "secondsApart", "from", "text"], "dawn": ["text"], "openRealGame": [],
                 "freePlay": ["count"],   # 30 Nov (FTT-520): the same base plays on as a plain game from the night named by count
                 "wave": ["enemy", "count", "from", "text"], "nextGame": []}
# A guided game's step sentence: one short sentence, what to do and why (Yassine's guided start, 12 Nov). First Night's
# old steps keep their 45 letter line.
GUIDED_TEXT_MAX = 100
# The quest line's title (ui, 12 Nov): every guided step has a "mission"; a run of steps with the same one is one mission,
# its "missionCounts" steps make the count shown beside it ("Build 3 towers 1/3"). The docked line is narrow.
MISSION_MAX = 40
# A guided step that only waits for goods (pileReached) passes once this many arrived: the rest follow while he plays on.
WAIT_STEP_MAX = 3
LIGHTS = {"green", "amber", "red"}
GUIDED_ALLOW = re.compile(r"^(bar:\w+|place:\w+|wall:\w+|belt|select:\w+|card:(pause|reinforce|target|makegate|repair|turn|unload)|core:grow|hero:(gather|unload|load|move|weapon|recall)|units:(call|release)|unit:move|focus|none)$")
TUTORIAL_HELPERS = {"arrowToHurt", "coverRoad", "arrowToPlace", "arrowToCore", "arrowToBar", "greenRoad", "arrowToEnemy", "arrowToWall",
                    "arrowToBuilding", "keycap", "arrowToUi", "sizes", "arrowToUnit", "goldSpots"}   # 19 Nov: goldSpots {places} lights several spots in gold (asked of ui)   # 17 Nov (ui a453475): sizes {unit} shows an enemy by day beside its night size; arrowToUnit {unit, place} for the mage step   # 16 Nov: keycap {key} shows a key to press; arrowToUi {ui} points at a panel (focus)   # 16 Nov: points at a placed building of helper.building on the map (the step's look), not its bar button


def check_swarm(row, where, errors):
    """Waves are swarms (5 Nov 15:40): a row's count splits into "groups" equal groups, "secondsApart" between them.
    Left out, it is one group. The tutorial's nights use the same two keys."""
    groups, apart = row.get("groups", 1), row.get("secondsApart", 0)
    if not (isinstance(groups, int) and 1 <= groups <= row["count"]):
        errors.append(f"{where}: groups must be a whole number from 1 to its count")
    if not apart >= 0:
        errors.append(f"{where}: secondsApart cannot be negative")
    if groups == 1 and apart > 0:
        errors.append(f"{where}: secondsApart means nothing with one group")


def check_groves(m, mname, errors):
    """A grove is the trees whose ids differ only by the last number (woods_n, woods_n_2, woods_n_3). The sim reads that at load:
    a new tree sprouts on a free tile touching a standing tree of its grove (6 Nov), so a grove must be one connected piece,
    tree to tree in steps of one tile, diagonals included (two tiles on a map in one metre tiles, where a tree is two by
    two)."""
    k = TERRAIN.scale(m)
    groves = {}
    for n in m["nodes"]:
        if n["kind"] == "woods":
            if not n["id"].startswith("woods_"):
                errors.append(f"{mname}: tree {n['id']} carries no grove name")
            groves.setdefault(re.sub(r"_\d+$", "", n["id"]), set()).add(tuple(n["pos"]))
    for gid, tiles in groves.items():
        start = next(iter(tiles))
        seen, todo = {start}, [start]
        while todo:
            x, y = todo.pop()
            for dx in (-k, 0, k):
                for dy in (-k, 0, k):
                    p = (x + dx, y + dy)
                    if p in tiles and p not in seen:
                        seen.add(p)
                        todo.append(p)
        if len(seen) != len(tiles):
            errors.append(f"{mname}: grove {gid} is in pieces, {len(seen)} of its {len(tiles)} trees join up")


FLAT_ROAD_MAPS = {"The abbey"}   # the valley sends its monsters up its ramps on purpose


slope_tiles = TERRAIN.slope_tiles   # one home: content/terrain.py (rebase_bases.py reads it from here)


def check_ramps_outside(m, mname, errors):
    """19 Nov late (Yassine: "the slope is inside the plateau which I don't like. It doesn't look natural"): a ramp's long slope runs
    OUT from the rim over low open ground. No slope tile lies inside raised ground, in rock or water, or under a tree, stone or ore."""
    if not any(p.get("slope") for p in m.get("plateaus", [])):
        return
    T = TERRAIN.Terrain(m)
    nodes = {TERRAIN.on_tile(*n["pos"]) for n in m.get("nodes", []) if n.get("kind") != "woods"}
    for p in m.get("plateaus", []):
        if not p.get("slope"):
            continue
        tiles = sorted(TERRAIN.slope_tiles(dict(m, plateaus=[p])))
        for what, bad in (("inside raised ground (a ramp cut into a plateau)", [c for c in tiles if c in T.plateau_of]),
                          ("in rock or water", [c for c in tiles if c in T.rock or c in T.water]),
                          ("under a tree, a stone or an ore", [c for c in tiles if c in T.trees or c in nodes])):
            if bad:
                errors.append(f"{mname}: plateau {p['id']}'s slope has {TERRAIN.say_tiles(bad)} {what}: run it out over open low ground")


def check_bare_rock(m, mname, errors):
    """22 Nov, card grey-floor (his shot: where the rocks were taken off the ground was "a flat grey floor"; he wants green field
    to build on). 26 Nov, card no-grey-floor (his words: never use that grey tile, on any map): no map keeps one cell of rock the
    world draws as bare grey floor (under no peak, content/bare_rock.py), the thin rims and the border included. The makers settle
    it (hand_maps.abbey_open_bare on the abbey's rows, bare_rock.open_map on the others). Only the cells bare_rock.KEPT_BARE lists
    stand (his yes, 26 Nov: the abbey's ramp strip and wall plugs). The Range and the headless test maps are left out as they were."""
    if "range" in m or mname.startswith(TEST_MAP_PREFIX):
        return
    spec = importlib.util.spec_from_file_location("bare_rock", os.path.join(os.path.dirname(os.path.abspath(__file__)), "bare_rock.py"))
    bare_rock = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(bare_rock)
    left, w, h = bare_rock.bare_unlisted(m, mname)
    left = sorted(left)
    if left:
        i, j = left[0]
        errors.append(f"{mname}: {len(left)} cells of bare grey rock floor, for example ({i - w / 2 + 0.5}, {j - h / 2 + 0.5}): the maker must open them as field or let a peak cover them")


def check_tracks_centred(m, mname, errors):
    """19 Nov (Yassine: "the trace of the path should be right in the middle of the path"): every road's dirt band (the map's
    "tracks") runs down the middle of its corridor, measured as world's groundmatch proof measures it (terrain.track_verdict): at
    most one metre in ten between walls is more than 1.5 m off the middle, and no zigzag (20 Nov)."""
    T = TERRAIN.Terrain(m)
    for tr in m.get("tracks", []):
        n, bad, worst, ok = TERRAIN.track_verdict(m, tr["points"], T)
        if not ok:
            d = TERRAIN.dense(tr["points"])
            where = ", ".join(f"({d[i][0]:.1f}, {d[i][1]:.1f}) {o:.1f} m" for i, o in TERRAIN.off_middle(m, d, T) if o > TERRAIN.MIDDLE_OFF)
            errors.append(f"{mname}: track {tr['id']} is off its corridor's middle: {bad} of {n} points between walls are more than "
                          f"{TERRAIN.MIDDLE_OFF} m off, worst {worst:.1f} m: {where}: build the map again (detail.py centres it)")
        # 20 Nov (his words: "the dirt road" off centre; the abbey's west road made a W after the gate that the middle measure missed)
        zz = TERRAIN.zigzags(tr["points"])
        if zz:
            errors.append(f"{mname}: track {tr['id']} zigzags (turns sharply back within {TERRAIN.ZIG_SPAN:g} m) at "
                          + ", ".join(f"({x:.1f}, {y:.1f})" for x, y in zz) + ": a road runs one smooth line down the middle of its path")


def check_thin_ground(m, mname, errors):
    """19 Nov late (Yassine: space beside the ramp "too small to have tower + belt to feed them (3 meshes, it has only 2). It
    shouldn't build smtg like that"): every map, every plateau: no piece of raised building ground narrower than 3 tiles that a
    tower still fits on. Widen it to 3, or take it away (move the rim). The rule itself lives in terrain.thin_strips."""
    for pid, group in TERRAIN.thin_strips(m):
        errors.append(f"{mname}: plateau {pid} has a strip of building ground under {TERRAIN.USABLE_WIDTH} tiles wide (a tower and its belt "
                      f"do not fit): {TERRAIN.say_tiles(group)}: make it {TERRAIN.USABLE_WIDTH} wide or move the rim")


DECOR_GONE = {"pebbles", "boulder_small", "scree", "sand_boulders", "sand_slab", "sand_stack", "sand_stack_tall", "sand_arch"}


def check_no_decor_rock(m, mname, errors):
    """19 Nov night (Yassine: the decorative firs and the small rocks "just take them off"): no map lists a decor rock or pine."""
    p = m.get("props") or {}
    kinds = p.get("kinds", [])
    left = sorted({kinds[it[0]] for it in p.get("items", []) if kinds[it[0]] in DECOR_GONE or "pine" in kinds[it[0]]})
    if left:
        errors.append(f"{mname}: decor that should be gone: {', '.join(left)} (content/drop_decor.py)")


def check_road_flat(m, mname, errors):
    """19 Nov (Yassine: "why isn't it plane anymore? Seems like the path of the monsters is curved"): the monsters' roads run on
    flat ground, so no slope cell (a ramp and its run, as the sim marks them) lies on a rift's road to the fire."""
    if m.get("name") not in FLAT_ROAD_MAPS:
        return
    slope = slope_tiles(m)
    if not slope:
        return
    T = TERRAIN.Terrain(m)
    for season in ("summer", "winter"):
        seen = T.flood(m["hearthfire"]["pos"], season)
        for r in m.get("rifts", []):
            on = sorted(set(T.path(seen, r["pos"]) or []) & slope)
            if on:
                errors.append(f"{mname}: {len(on)} slope cells lie on {r['id']}'s {season} road, for example {list(on[0])}: keep ramps off the road")
    # 20 Nov (rules 0fa094d9, limits trackStepPct): monsters keep to the dirt roads, so their road is the one the rules pick with
    # that price, and no dirt road crosses a slope either
    pct = load(os.path.dirname(os.path.abspath(__file__)), "limits.json").get("trackStepPct", 100)
    cheap = TERRAIN.on_track(m)
    for r in m.get("rifts", []):
        on = sorted(set(TERRAIN.monster_road(m, r["pos"], pct, T, cheap)) & slope)
        if on:
            errors.append(f"{mname}: {len(on)} slope cells lie on {r['id']}'s road along its dirt road, for example {list(on[0])}: keep ramps off the road")
    on = sorted(cheap & slope)
    if on:
        errors.append(f"{mname}: a dirt road crosses {len(on)} slope cells, for example {list(on[0])}: keep ramps off the road")


def without_cleared(m, pre):
    """1 Dec: the map as a start set leaves it: the trees its "cleared" places take away (his cut trees) are gone, as the sim does
    (World.LeaveOutNodeAt, half a tile)."""
    cleared = pre.get("cleared") or []
    if not cleared:
        return m
    return dict(m, nodes=[n for n in m["nodes"] if not any(abs(n["pos"][0] - c[0]) <= 0.5 and abs(n["pos"][1] - c[1]) <= 0.5 for c in cleared)])


def check_flat_start(m, mname, pre, places, buildings, errors):
    """A start set never crosses a cliff (19 Nov, Yassine: "A belt can't teleport resources. It can't handle more than a certain
    height"). 20 Nov (his words: belts on ramps "worked fine"; on west-ramp: "Install on the plateau near the wall"): the fire and
    every guided spot stand on flat ground at the fire's level; a prebuilt building or fork stands off any slope on ONE level (low or
    raised); a prebuilt belt may climb a ramp, but no step of it goes over a cliff.
    1 Dec: the trees a start set takes away ("cleared", his cut trees) are not there to hide or block anything."""
    m = without_cleared(m, pre)
    T = TERRAIN.Terrain(m)
    slope = slope_tiles(m)
    sides = {k: b.get("tiles", 1) for k, b in (buildings or {}).items() if isinstance(b, dict)}

    def tile(p):
        return (math.floor(p[0]) + 0.5, math.floor(p[1]) + 0.5)

    fire = m["hearthfire"]["pos"]
    fire_tiles = {(fire[0] + dx + 0.5, fire[1] + dy + 0.5) for dx in range(-3, 3) for dy in range(-3, 3)}
    level = T.plateau_of.get(tile(fire), -1)

    def flat(tiles, what):
        bad = sorted(c for c in tiles if c in slope or T.plateau_of.get(c, -1) != level)
        if bad:
            errors.append(f"{mname}: {what} is not on flat ground at the fire's level (a slope or a height step at {list(bad[0])}): move it, or keep the ground flat there")

    flat(fire_tiles, "the fire")
    # 19 Nov (Yassine: the start camp "is hidden by a tree"): no tree within 2 tiles in front of a start building, on the camera's
    # side (the camera looks north, so south of it)
    for b in pre.get("buildings", []):
        h = sides.get(b["kind"], 1) / 2
        x, y = b["pos"]
        hid = [n["id"] for n in m["nodes"] if n["kind"] == "woods" and x - h - 1 <= n["pos"][0] <= x + h + 1 and y - h - 2 <= n["pos"][1] < y - h]
        if hid and "camera" not in b.get("exempt", []):   # 1 Dec: a start set may name the one rule a piece of his breaks on purpose
            errors.append(f"{mname}: prebuilt {b['kind']} at {b['pos']} is hidden from the camera by tree {hid[0]} in front of it (south): move it behind")
    def one_level(tiles, what):
        bad = sorted(c for c in tiles if c in slope)
        if bad or len({T.plateau_of.get(c, -1) for c in tiles}) > 1:
            errors.append(f"{mname}: {what} is not on one level off any slope (at {list((bad or sorted(tiles))[0])}): move it onto flat ground")

    for b in pre.get("buildings", []):
        if "slope" in b.get("exempt", []):
            continue   # 1 Dec: his tower on the ramp, on purpose (content/abbey_start.py EXEMPT)
        s = sides.get(b["kind"], 1)
        h = (s - 1) / 2
        one_level({tile((b["pos"][0] - h + i, b["pos"][1] - h + j)) for i in range(s) for j in range(s)}, f"prebuilt {b['kind']} at {b['pos']}")
    for s in pre.get("splitters", []):
        one_level({tile(s["pos"])}, f"prebuilt fork at {s['pos']}")
    # FTT-382 (the belt elevator): the rules lay an elevator where a belt meets a cliff no taller than the row's maxRiseTiles, so such a step is
    # allowed. Both heights must be written on their plateaus ("height", 0 for the ground), so a plateau with no height written is still refused.
    rise_max = ((buildings or {}).get("belt_elevator") or {}).get("maxRiseTiles")
    plateaus = m.get("plateaus", [])

    def height_at(c):
        i = T.plateau_of.get(c, -1)
        return 0 if i < 0 else plateaus[i].get("height")

    def elevator_climbs(c, n):
        ha, hb = height_at(c), height_at(n)
        return rise_max is not None and ha is not None and hb is not None and abs(ha - hb) / m.get("tileMetres", 1) <= rise_max

    for line in belt_lines(pre):
        cells = []
        for a, b in zip(line, line[1:]):
            steps = max(1, int(max(abs(a[0] - b[0]), abs(a[1] - b[1]))))
            cells += [tile((a[0] + (b[0] - a[0]) * k / steps, a[1] + (b[1] - a[1]) * k / steps)) for k in range(steps + 1)]
        over = [(c, n) for c, n in zip(cells, cells[1:]) if c != n and not T.step_ok(c, n) and c not in slope and n not in slope and not elevator_climbs(c, n)]
        if over:
            errors.append(f"{mname}: prebuilt belt from {line[0]} to {line[-1]} goes over a cliff between {list(over[0][0])} and {list(over[0][1])}: run it up a ramp, or keep the step within the belt elevator's maxRiseTiles")
    for name, p in (places or {}).items():
        if "pos" in p and not name.startswith("spawn") and not any(w in name.lower() for w in ("volley", "ballista", "tower")):   # a tower spot may stand high
            flat({tile(p["pos"])}, f"guided place {name}")


def check_prebuilt_belts(m, mname, errors, buildings=None):
    """No tree on a tile of a map's prebuilt belts: the sim refuses to load such a map (6 Nov 20:05). The one exception is a
    belt's first tile when a building stands there: that is the building's socket, and a camp clears the tree under it."""
    m = without_cleared(m, m.get("prebuilt", {}))
    trees = {c: n["id"] for n in m["nodes"] if n["kind"] == "woods" for c in TERRAIN.tree_cells(n)}
    pre = m.get("prebuilt", {})
    sides = {k: b.get("tiles", 1) for k, b in (buildings or {}).items() if isinstance(b, dict)}
    built = set()
    for b in pre.get("buildings", []):
        side = sides.get(b["kind"], 1)
        h = (side - 1) / 2
        square = {(b["pos"][0] - h + i, b["pos"][1] - h + j) for i in range(side) for j in range(side)}
        if square & built:
            errors.append(f"{mname}: prebuilt {b['kind']} at {b['pos']} overlaps another building")
        built |= square
        # The sim refuses a building on a tree ("blocked", the valley's tower, 10 Nov); a camp alone clears the tree under it.
        if b["kind"] != "lumber_camp" and square & set(trees):
            errors.append(f"{mname}: prebuilt {b['kind']} at {b['pos']} stands on tree {trees[sorted(square & set(trees))[0]]}")
    # Maker axis (8 Nov): a belt ends in a refiner only through one of its "in" sides and leaves only by an "out" side, the
    # sides turned clockwise with the building's rotation.
    names = {"north": (0, 1), "east": (1, 0), "south": (0, -1), "west": (-1, 0)}

    def turned(v, rotation):
        for _ in range(int(rotation) // 90 % 4):
            v = (v[1], -v[0])
        return v

    def sign(v):
        return (v > 0) - (v < 0)

    makers = {}
    for b in pre.get("buildings", []):
        if (buildings or {}).get(b["kind"], {}).get("kind") == "refiner":
            h = (sides.get(b["kind"], 1) - 1) / 2
            for i in range(sides.get(b["kind"], 1)):
                for j in range(sides.get(b["kind"], 1)):
                    makers[(b["pos"][0] - h + i, b["pos"][1] - h + j)] = b
    for line in belt_lines(pre):
        for end, near, key in ((line[-1], line[-2], "in"), (line[0], line[1], "out")):
            b = makers.get(tuple(end))
            if b is None:
                continue
            way = (sign(near[0] - end[0]), sign(near[1] - end[1]))   # the side the belt crosses: toward its next corner
            allowed = {turned(names[s], b.get("rotation", 0)) for s in sides_of(buildings[b["kind"]], key) or []}
            if way not in allowed:
                errors.append(f"{mname}: prebuilt belt {line[0]} to {line[-1]} meets the {b['kind']} at {b['pos']} on a side that is not one of its \"{key}\" sides")
    for line in belt_lines(pre):
        for a, b in zip(line, line[1:]):
            steps = max(1, int(max(abs(a[0] - b[0]), abs(a[1] - b[1]))))
            for s in range(steps + 1):
                p = (a[0] + (b[0] - a[0]) * s / steps, a[1] + (b[1] - a[1]) * s / steps)
                if p in (tuple(line[0]), tuple(line[-1])) and p in built:
                    continue
                if p in built:
                    errors.append(f"{mname}: prebuilt belt from {line[0]} runs through a building at {list(p)}")
                if p in trees:
                    errors.append(f"{mname}: prebuilt belt from {line[0]} crosses tree {trees[p]} at {list(p)}")


# The ember tree (18 Nov, docs/tech-tree.md), effect keys agreed with sim. Four branches, each a root, then forks whose sides lock
# each other; a finisher needs every boost of its side (requires, or requiresSideOf a fork when it belongs to whichever side).
TECH_EFFECTS = {"heroSpeedPct", "nightBuildRadius", "heroBowRange", "heroBowArrows", "heroAxeReach", "heroAxeArcDegrees",
                "heroAxeStunSeconds", "markAndCleave", "towerRangeAdd", "towerDamagePct", "towerReloadPct", "volleyRadius",
                "arrowsIgnite", "catapultLeadShot", "ballistaBoltsPerShot", "blastRadius", "rockSplits", "chainJumps",
                "chainJumpsSilver", "boltStunSeconds", "flyersFirst", "treeRegrowMul", "mineSpeedPct", "buildCostPct",
                "refinerSpeedPct", "beltSpeedPct", "ammoDayMul", "ammoNightMul", "boneworks", "repairPct", "wallHpPct",
                "gateHpPct", "wallAttackers", "trapCharges", "trapStopSeconds", "trapPushDamage", "blueprintDawn"}
TECH_BRANCHES = ("hero", "towers", "economy", "fortress")
TECH_FAMILIES = ("arrows", "siege", "lightning")


def check_tech(tech, errors):
    """Known branches and effects, a positive amount and cost, requires naming earlier rows, one root per branch, every fork
    with at least two sides, every requiresSideOf naming a fork, an icon in UI/Resources/Icons/Tech."""
    for key in ("embersFromLevel", "embersPerLevel", "embersPerNight", "embersFirstBoss"):
        if not (isinstance(tech.get(key), int) and tech[key] >= 0):
            errors.append(f"tech.json: {key} must be a whole number")
    rows = tech.get("techs", [])
    seen, roots, forks = set(), {}, {}
    icons = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "unity", "Assets", "Hollowtide", "UI", "Resources", "Icons")
    for t in rows:
        where = f"tech {t.get('id')}"
        if t["id"] in seen:
            errors.append(f"{where}: listed twice")
        if t.get("branch") not in TECH_BRANCHES:
            errors.append(f"{where}: branch must be one of {TECH_BRANCHES}")
        if t["effect"] not in TECH_EFFECTS:
            errors.append(f"{where}: unknown effect {t['effect']}")
        if t.get("family") and t["family"] not in TECH_FAMILIES:
            errors.append(f"{where}: family must be one of {TECH_FAMILIES}")
        if not (isinstance(t["amount"], (int, float)) and t["amount"] > 0):
            errors.append(f"{where}: amount must be above 0")
        if not (isinstance(t.get("cost", 1), int) and t.get("cost", 1) >= 1):
            errors.append(f"{where}: cost must be a whole number of embers")
        for r in t.get("requires", []):
            if r not in seen:
                errors.append(f"{where}: requires {r}, which is not an earlier row")
        if not t.get("requires") and not t.get("requiresSideOf"):
            roots.setdefault(t.get("branch"), []).append(t["id"])
        if ("fork" in t) != ("side" in t):
            errors.append(f"{where}: fork and side go together")
        if "fork" in t:
            forks.setdefault(t["fork"], set()).add(t["side"])
        for key in ("name", "line"):
            if not t.get(key):
                errors.append(f"{where}: no {key}")
        if not os.path.exists(os.path.join(icons, t["icon"] + ".png")):
            errors.append(f"{where}: no icon at UI/Resources/Icons/{t['icon']}.png")
        seen.add(t["id"])
    for b in TECH_BRANCHES:
        if len(roots.get(b, [])) != 1:
            errors.append(f"tech.json branch {b}: needs exactly one root (no requires), found {roots.get(b, [])}")
    for f, sides in forks.items():
        if len(sides) < 2:
            errors.append(f"tech.json fork {f}: needs at least two sides, found {sorted(sides)}")
    for t in rows:
        if t.get("requiresSideOf") and t["requiresSideOf"] not in forks:
            errors.append(f"tech {t['id']}: requiresSideOf {t['requiresSideOf']} is not a fork")


# Raw and refined (8 Nov night, DESIGN.md "Raw and refined"): stone buys only the day one kit; the rest costs blocks.
# Wood is no longer in the rule: plank merged into wood on 15 Nov (Yassine: "merge wood and plank to wood only").
RAW = {"stone"}
RAW_KIT = {"belt", "belt_junction", "belt_overflow", "lumber_camp", "mine", "sawmill", "mason", "palisade", "gate", "arrow_tower"}


def check_raw_costs(buildings, errors):
    rows = dict(buildings)
    rows.update({k: v for k, v in buildings.get("walls", {}).items() if isinstance(v, dict)})
    for name, row in rows.items():
        if not isinstance(row, dict) or name in RAW_KIT:
            continue
        prices = [(key, row.get(key, {})) for key in ("cost", "costPerTile")] + [(f"tier {t.get('name')}", t.get("price", {})) for t in row.get("tiers", [])]
        for key, price in prices:   # 20 Nov: the stone and iron steps are tiers of the one ladder
            raw = RAW & set(price)
            if raw:
                errors.append(f"{name}: {key} takes {sorted(raw)}; only the day one kit is bought with stone, pay in blocks")


def step_lives(row, limits):
    """A tower's life after each step of its ladder, as the sim works it out (Content.cs 595, Sim.Commands.cs 387): a step with "hp" sets
    it, a step with "hpScale" multiplies what it had, a step with neither takes limits stoneHpScale (stone) or ironHpScale (anything else)."""
    life = float(row.get("hp", 0))
    out = []
    for t in row.get("tiers", []):
        if t.get("hp", 0) > 0:
            life = float(t["hp"])
        else:
            scale = t.get("hpScale", 0) or (limits.get("stoneHpScale", 2.0) if t.get("material") == "stone" else limits.get("ironHpScale", 1.5))
            life *= scale
        out.append((t.get("name", "?"), life))
    return out


def check_step_lives(buildings, limits, errors):
    """FTT-101 (his "do we have proper test for it?"): on every tower each step's life is more than the step before it, so iron is
    more than stone. No life number is typed here: it is read from the rows the way the sim reads them. The plain tower counts as the
    step before the first (FTT-137, Codex): a one-step tower whose step halves its life is caught too."""
    for name, row in buildings.items():
        if not isinstance(row, dict) or row.get("kind") != "tower":
            continue
        lives = [("plain", float(row.get("hp", 0)))] + step_lives(row, limits)
        for (prev, a), (cur, b) in zip(lives, lives[1:]):
            if not b > a:
                errors.append(f"{name}: the {cur} step has {b:g} life, not more than the {prev} step's {a:g}: each step must be sturdier")


def step_store_items(storeMax, shotsPerItem, stockScale):
    """The whole items a tower's ammo store holds under a step, as the sim works it out: World.TierStock.cs ScaledStore (the shots times the
    step's stockScale, rounded down; 0 or none means the plain store), then World.Belts.cs Accepts (an item comes in only when all its
    shots fit, so whole items only)."""
    shots = int(storeMax * stockScale + 1e-4) if stockScale and stockScale > 0 else storeMax
    return shots // max(1, shotsPerItem)


def check_step_stores(buildings, errors):
    """Card ladder-tests (FTT-080 review): a step that writes a bigger stockScale than the step before must hold at least one more whole
    item of every ammo it stores. The volley tower's plank step said x1.2 and still held 4 items (8 shots x 1.2 = 9, two shots an item).
    The same rule runs in the game on the shipped rows: sim-tests/Game/LiveLadderTests.cs."""
    for name, row in buildings.items():
        if not isinstance(row, dict) or row.get("kind") != "tower":
            continue
        scales = [("plain", 0)] + [(t.get("name", "?"), t.get("stockScale", 0)) for t in row.get("tiers", [])]
        for ammo, feed in (row.get("feeds") or {}).items():
            if not isinstance(feed, dict) or not feed.get("storeMax"):
                continue
            held = [(step, scale, step_store_items(feed["storeMax"], feed.get("shotsPerItem", 1), scale)) for step, scale in scales]
            for (prev, a_scale, a), (cur, b_scale, b) in zip(held, held[1:]):
                if (b_scale or 1) > (a_scale or 1) and not b > a:
                    errors.append(f"{name}: the {cur} step's store (x{b_scale:g}) holds {b} {ammo}, no more than the {prev} step's {a}: "
                                  f"raise its stockScale until it holds a whole item more")


def wood_per_arrow(buildings, arrow):
    """The least wood one arrow of this item takes, over every recipe that makes it (None when none does)."""
    best = None
    for row in buildings.values():
        if not isinstance(row, dict):
            continue
        for r in row.get("recipes", []):
            made = (r.get("out") or {}).get(arrow, 0)
            if made > 0:
                each = r.get("in", {}).get("wood", 0) / made
                best = each if best is None else min(best, each)
    return best


def check_iron_wood(buildings, errors):
    """FTT-099 (his call: iron arrows were cheaper in wood than stone arrows, and they must not be): an iron arrow takes at least as much
    wood as a stone arrow, recipe for recipe at their cheapest."""
    stone, iron = wood_per_arrow(buildings, "stone_arrow"), wood_per_arrow(buildings, "iron_arrow")
    if stone is not None and iron is not None and iron < stone - 1e-6:
        errors.append(f"iron_arrow takes {iron:g} wood an arrow, less than stone_arrow's {stone:g}: he decided an iron arrow never costs less "
                      f"wood than a stone one (FTT-099)")


def check_ballista_wood(buildings, errors):
    """FTT-064 (his words: 1 wood is 1 ballista bolt): the ballista's wood feed gives exactly one shot per wood."""
    feed = ((buildings.get("ballista_mast") or {}).get("feeds") or {}).get("wood")
    if isinstance(feed, dict) and feed.get("shotsPerItem", 1) != 1:
        errors.append(f"ballista_mast: its wood gives {feed['shotsPerItem']} bolts, he decided 1 wood is 1 ballista bolt (FTT-064)")


def check_arrows_count_like_wood(buildings, errors):
    """FTT-068 (his call: stone and iron arrows count like wood): on a tower that takes wood, a stone or iron arrow gives as many shots per
    item as its wood."""
    for name, row in buildings.items():
        feeds = (row.get("feeds") or {}) if isinstance(row, dict) else {}
        wood = feeds.get("wood")
        if not isinstance(wood, dict):
            continue
        for arrow in ("stone_arrow", "iron_arrow"):
            f = feeds.get(arrow)
            if isinstance(f, dict) and f.get("shotsPerItem", 1) != wood.get("shotsPerItem", 1):
                errors.append(f"{name}: one {arrow} gives {f.get('shotsPerItem', 1)} shots, its wood {wood.get('shotsPerItem', 1)}: "
                              f"he decided stone and iron arrows count like wood (FTT-068)")


def expected_hit(enemy, tower, feed, limits):
    """One shot's damage on this monster, burn included, as the sim's World.ExpectedDamage works it out (rules now): the vs table, then
    World.AfterArmor (a physical hit that does not pierce loses the armour but keeps at least armorLeavesAtLeast, never more than it was)."""
    mult = multiplier(enemy, tower, feed)
    hit = float(feed.get("damage", 1)) * mult
    if feed.get("damageKind", "physical") == "physical" and feed.get("effect") != "pierce":
        hit = max(max(0.0, hit - float(enemy.get("armor", 0))), min(hit, float(limits.get("armorLeavesAtLeast", 0))))
    if feed.get("effect") == "burn" and mult > 0:
        hit += (feed.get("effectAmount") or float(feed.get("damage", 1)) * 0.5) * float(feed.get("effectSeconds", 2)) * mult
    return hit


def check_armour_hurt(buildings, enemies, limits, errors):
    """His armour decision (husk, golem and ram carrier at armour 3, with every tower still able to hurt them): no tower ammo does nothing
    at all to an armoured monster."""
    for ename, e in enemies.items():
        if not isinstance(e, dict) or not e.get("armor", 0) > 0:
            continue
        for tname, row in buildings.items():
            if not isinstance(row, dict) or row.get("kind") != "tower":
                continue
            for ammo, feed in (row.get("feeds") or {}).items():
                if isinstance(feed, dict) and not expected_hit(e, row, feed, limits) > 0:
                    errors.append(f"{tname} with {ammo} cannot hurt {ename} (armour {e['armor']:g}) at all: he decided every tower can still "
                                  f"hurt an armoured monster")


def check_his_relations(buildings, enemies, limits, errors):
    """Card his-numbers-relations (FTT-080 review): his balance decisions as relations between rows, so the numbers stay free."""
    check_iron_wood(buildings, errors)
    check_ballista_wood(buildings, errors)
    check_arrows_count_like_wood(buildings, errors)
    check_armour_hurt(buildings, enemies, limits, errors)


# FTT-101 asked for a second guard: an iron step costs no more iron than its tower's ceiling in limits.json. No such key exists in
# limits.json (checked 26 Nov: only stoneHpScale and ironHpScale name iron), so that half is skipped until the key is written.
IRON_STEP_CEILING_KEY = "ironStepCeiling"


def check_iron_step_ceiling(buildings, limits, errors):
    ceilings = limits.get(IRON_STEP_CEILING_KEY)
    if not ceilings:
        return False
    for name, row in buildings.items():
        if not isinstance(row, dict) or name not in ceilings:
            continue
        for t in row.get("tiers", []):
            if t.get("material") == "iron" and t.get("price", {}).get("iron", 0) > ceilings[name]:
                errors.append(f"{name}: the iron step costs {t['price']['iron']} iron, over its ceiling of {ceilings[name]} (limits.json {IRON_STEP_CEILING_KEY})")
    return True


def check_tutorial(folder, items, buildings, enemies, errors):
    """tutorial.json holds its games under "games" (12 Nov: the two guided games, then First Night); a file with no
    "games" is one game. "start" names the game a new player gets."""
    t = load(folder, "tutorial.json")
    games = t.get("games", [t])
    ids = [g.get("id", "tutorial") for g in games]
    if len(set(ids)) != len(ids):
        errors.append("tutorial: two games share an id")
    for f in glob.glob(os.path.join(folder, "maps", "*.json")):
        op = json.load(open(f)).get("opening") if not f.endswith("-waves-design.json") else None
        if op and op not in ids:
            errors.append(f"{os.path.basename(f)}: its opening {op} is not a tutorial game")
    if "games" in t and t.get("start") not in ids:
        errors.append(f"tutorial: start {t.get('start')} is not a game id")
    openings = {json.load(open(f)).get("opening") for f in glob.glob(os.path.join(folder, "maps", "*.json")) if not f.endswith("-waves-design.json")}
    for k, g in enumerate(games):
        gm = load(folder, os.path.join("maps", g["map"] + ".json"))
        # 20 Nov: a place only a wave comes from (a step's then.from) is where monsters appear, not where he builds or walks
        spawns = {(s.get("then") or {}).get("from") for s in g.get("steps", [])}
        walked = {n: p for n, p in g.get("places", {}).items() if n not in spawns or any(n in json.dumps(s.get("pass", {})) + json.dumps(s.get("helper", {})) for s in g.get("steps", []))}
        check_flat_start(gm, f"tutorial {ids[k]}", g.get("prebuilt", {}), walked, buildings, errors)
        if ids[k] in openings:
            check_opening(folder, g, ids[k], items, buildings, errors)
        elif "allow" in g["steps"][0]:
            next_guided = k + 1 < len(games) and "allow" in games[k + 1]["steps"][0]
            check_guided(folder, g, ids[k], next_guided, items, buildings, enemies, errors)
        else:
            check_first_night(folder, g, items, buildings, enemies, errors)
        check_ammo_words(g, ids[k], buildings, errors)


def check_ammo_words(game, gid, buildings, errors):
    """24 Nov (his "stone three times wood"; design: no ratio is typed anywhere): a step that waits for a tower's ammo change and
    writes "{item} N" says the damage that tower's feed row for that item has in buildings.json, so a change of the rows that
    leaves the words behind is refused."""
    for s in game.get("steps", []):
        p = s.get("pass") or {}
        if p.get("trigger") != "ammoChanged" or p.get("kind") not in buildings:
            continue
        feeds = buildings[p["kind"]].get("feeds", {})
        for item, n in re.findall(r"\{(\w+)\} (\d+(?:\.\d+)?)", s.get("text", "")):
            dmg = feeds.get(item, {}).get("damage")
            if dmg is None or float(n) != float(dmg):
                errors.append(f"tutorial {gid} step {s.get('id')}: says {item} {n} a shot, {p['kind']}'s feed row says {dmg}")


def check_opening(folder, g, gid, items, buildings, errors):
    """A plain map's first day, one step at a time (19 Nov, Yassine: "go one by one"): it runs on the real map, so it locks nothing
    ("allow" is wrong here); each step has one line of at most 90 letters whose {id} tokens are items or buildings (ui draws the
    icon), a trigger the sim knows with its fields, a helper ui knows on places the game names, and a map names it as its "opening" (sim 2eda74b2: day 1 holds until its last
    step passes, then night 1 comes at the day end)."""
    m = load(folder, os.path.join("maps", g["map"] + ".json"))
    T = TERRAIN.Terrain(m)
    places = g.get("places", {})
    for name, p in places.items():
        c = (math.floor(p["pos"][0]) + 0.5, math.floor(p["pos"][1]) + 0.5)
        if c in T.rock or c in T.trees:
            errors.append(f"tutorial {gid}: place {name} at {p['pos']} is on rock or a tree")
    ids = [s["id"] for s in g["steps"]]
    if len(set(ids)) != len(ids):
        errors.append(f"tutorial {gid}: two steps share an id")
    for s in g["steps"]:
        where = f"tutorial {gid} step {s['id']}"
        if "allow" in s:
            errors.append(f"{where}: an opening locks nothing, drop \"allow\"")
        # 1 Dec: an opening that teaches (the tour over his base) gives its own "textMax", as the abbey tutorial does
        if not 0 < len(re.sub(r"\{(\w+)\}", "x", s["text"])) <= g.get("textMax", 90):
            errors.append(f"{where}: one short line, {g.get('textMax', 90)} letters at most")
        for tok in re.findall(r"\{(\w+)\}", s["text"] + s.get("helper", {}).get("text", "")):
            if tok not in items and tok not in buildings and tok not in buildings.get("walls", {}):
                errors.append(f"{where}: {{{tok}}} is not an item or a building")
        tr = s["pass"]["trigger"]
        if tr not in TUTORIAL_TRIGGERS:
            errors.append(f"{where}: trigger {tr} is not one the sim knows")
        else:
            for f in TUTORIAL_TRIGGERS[tr]:
                if f not in s["pass"]:
                    errors.append(f"{where}: trigger {tr} needs \"{f}\"")
        h = s.get("helper", {})
        if h.get("kind") not in TUTORIAL_HELPERS:
            errors.append(f"{where}: helper {h.get('kind')} is not one ui knows")
        for pl in ([h["place"]] if "place" in h else []) + h.get("places", []) + ([h["to"]] if "to" in h else []):
            if pl not in places:
                errors.append(f"{where}: helper names place {pl}, which the game has not")
    for s in g["steps"]:
        if "spots" in s and s["spots"] not in buildings:
            errors.append(f"tutorial {gid} step {s['id']}: spots {s['spots']} is not a building")


def check_guided(folder, g, gid, next_guided, items, buildings, enemies, errors):
    """A guided game (DESIGN.md "12 Nov 2026: the guided start"): every step says one short sentence, allows only known
    controls, has a trigger the sim checks and what happens next; places stand on the map; a step the player acts on
    has a helper; the game ends on nightOver, then nextGame or openRealGame."""
    m = load(folder, os.path.join("maps", g["map"] + ".json"))
    hw, hh = m["width"] / 2, m["height"] / 2
    places = g["places"]
    for name, p in places.items():
        for pt in ([p["pos"]] if "pos" in p else [p["from"], p["to"]]):
            if not (-hw <= pt[0] <= hw and -hh <= pt[1] <= hh):
                errors.append(f"tutorial {gid}: place {name} at {pt} is off the map")
    # Free building (Yassine, 12 Nov, after playing): a step names a kind of action and the result that ends it, never a
    # spot or a fixed belt line, and stays on screen a few seconds after its result.
    if not isinstance(g.get("stepShowSeconds"), (int, float)) or g["stepShowSeconds"] <= 0:
        errors.append(f"tutorial {gid}: needs stepShowSeconds, the seconds a step stays after its result")
    # The pile floor (sim d264560, 12 Nov): the sim keeps the pile at least this full, so it must cover the costliest
    # single thing a step allows: a building, a 24 tile belt, or growing the core.
    floor = g.get("pileFloor")
    if not isinstance(floor, dict):
        errors.append(f"tutorial {gid}: needs a pileFloor, so no step leaves the player unable to pay for its action")
    else:
        need = {}
        allowed = {a for s in g["steps"] for a in s["allow"]} | set(g.get("alwaysAllow", []))
        costs = [buildings[a[6:]].get("cost") or {} for a in allowed if a.startswith("place:") and a[6:] in buildings]
        if "belt" in allowed:
            costs.append({k: v * 24 for k, v in buildings["belt"]["costPerTile"].items()})
        if "core:grow" in allowed:
            costs += [{x["item"]: x["count"] for x in lv.get("toNext", [])} for lv in buildings["hearthfire"]["levels"]
                      if lv["level"] < max([s["pass"]["count"] for s in g["steps"] if s["pass"]["trigger"] == "coreLevel"] or [1])]
        for c in costs:
            for item, n in c.items():
                need[item] = max(need.get(item, 0), n)
        for item, n in floor.items():
            if item not in items:
                errors.append(f"tutorial {gid}: pileFloor names {item}, not an item")
        # 19 Nov night: an item a step waits for (pileReached) is earned in the game, not floored (the wood chapter's planks)
        earned = {i for st in g["steps"] if st["pass"]["trigger"] == "pileReached" for i in st["pass"]["items"]}
        # 20 Nov: or a step waits for it to arrive at the fire (the wood chapter's planks: "3 planks passing, the rest will follow")
        earned |= {st["pass"]["item"] for st in g["steps"] if st["pass"]["trigger"] == "itemsArrived" and st["pass"].get("kind") == "hearthfire"}
        for item, n in need.items():
            if floor.get(item, 0) < n and item not in earned:
                errors.append(f"tutorial {gid}: pileFloor {item} {floor.get(item, 0)} is below the costliest allowed action ({n:g})")
    sids = [s["id"] for s in g["steps"]]
    if len(set(sids)) != len(sids):
        errors.append(f"tutorial {gid}: two steps share an id")
    for s in g["steps"]:
        where = f"tutorial {gid} step {s['id']}"
        # 30 Nov (FTT-520, his words: "So they can read and you teach them everything about each thing"): a game may allow longer words
        # with its own "textMax" (the abbey tutorial); the guided chapters keep the short line.
        text_max = g.get("textMax", GUIDED_TEXT_MAX)
        if not 0 < len(re.sub(r"\{[\w:]+\}", "x", s["text"])) <= text_max:   # an {id} shows as one small icon
            errors.append(f"{where}: the sentence must be short, {text_max} letters at most")
        if not 0 < len(s.get("mission", "")) <= MISSION_MAX:
            errors.append(f"{where}: needs a mission title, {MISSION_MAX} letters at most")
        # 20 Nov (his words: "If the player has nothing else to do than waiting for planks, then it should only have 3 planks
        # passing, cause the rest will follow"): a step whose only ask is to wait for goods passes at WAIT_STEP_MAX items
        if s["pass"]["trigger"] == "pileReached":
            for item, n in s["pass"]["items"].items():
                if n > WAIT_STEP_MAX:
                    errors.append(f"{where}: a wait step passes at {WAIT_STEP_MAX} {item} at most, not {n}")
        if "missionCounts" in s and s["missionCounts"] is not True:
            errors.append(f"{where}: missionCounts is true or left out")
        if s["pass"]["trigger"] == "buildingLight" and s["pass"].get("light") not in LIGHTS:
            errors.append(f"{where}: light must be one of {sorted(LIGHTS)}")
        for a in s["allow"]:
            if not GUIDED_ALLOW.match(a):
                errors.append(f"{where}: unknown allow token {a}")
            kind = a.split(":", 1)[1] if a.startswith(("bar:", "place:")) else None
            if kind and kind not in buildings and kind not in buildings["walls"]:
                errors.append(f"{where}: unknown building {kind}")
        if s.get("look") and s["look"] not in buildings:
            errors.append(f"{where}: unknown look {s['look']}")
        passing, then = s["pass"], s["then"]
        need = TUTORIAL_TRIGGERS.get(passing["trigger"])
        if need is None:
            errors.append(f"{where}: unknown trigger {passing['trigger']}")
        for field in need or []:
            if field not in passing:
                errors.append(f"{where}: trigger {passing['trigger']} needs {field}")
        need = TUTORIAL_THEN.get(then["do"])
        if need is None:
            errors.append(f"{where}: unknown action {then['do']}")
        for field in need or []:
            if field not in then:
                errors.append(f"{where}: action {then['do']} needs {field}")
        if then["do"] in ("night", "wave"):
            if then["enemy"] not in enemies:
                errors.append(f"{where}: unknown enemy {then['enemy']}")
            if then["from"] not in places:
                errors.append(f"{where}: unknown place {then['from']}")
            check_swarm(then, where, errors)
        if passing.get("item") and passing["item"] not in items:
            errors.append(f"{where}: unknown item {passing['item']}")
        if passing["trigger"] == "unitNear":
            # 17 Nov (the mage step): a unit kind, prebuilt on the game's map so there is one to move.
            if passing.get("kind") not in load(folder, "units.json"):
                errors.append(f"{where}: unknown unit {passing.get('kind')}")
        elif passing.get("kind") and passing["kind"] not in buildings and passing["kind"] not in buildings["walls"]:
            errors.append(f"{where}: unknown building {passing['kind']}")
        if "place" in passing and passing["place"] not in places:
            errors.append(f"{where}: unknown place {passing['place']}")
        if "place" in passing and passing["trigger"] not in ("heroNear", "unitNear"):
            errors.append(f"{where}: a guided step names a result, not a spot (free building)")
        helper = s.get("helper")
        for key in ("ghostAt", "path", "from"):
            if helper and key in helper:
                errors.append(f"{where}: helper {key} pins a spot or a line; a guided step builds freely")
        acts = any(a not in ("none",) and not a.startswith("select:") for a in s["allow"]) and passing["trigger"] not in ("enemiesDead", "nightOver", "buttonPressed")
        if acts and (not helper or helper.get("kind") not in TUTORIAL_HELPERS or not helper.get("text")):
            errors.append(f"{where}: a step the player acts on needs a helper, with words")
        for key in ("place", "ghostAt", "from", "to"):
            if helper and key in helper and helper[key] not in places:
                errors.append(f"{where}: helper {key} {helper[key]} is not a place")
    check_guided_doable(folder, g, gid, buildings, errors)
    last = g["steps"][-1]
    # The last step comes after the night: it waits for nightOver, or (12 Nov, no two minutes of waiting) the step before
    # ends the night with "dawn" once the wave is dead and the last step is the Dawn line with its button.
    # 17 Nov (the repair step): day steps may sit between that dawn and the button, as long as no night starts after the dawn.
    dawns = [i for i, st in enumerate(g["steps"][:-1]) if st["then"]["do"] == "dawn"]
    after_night = last["pass"]["trigger"] == "nightOver" or (bool(dawns) and last["pass"]["trigger"] == "buttonPressed"
                                                             and not any(st["then"]["do"] in ("night", "wave") for st in g["steps"][dawns[-1]:-1]))
    # 30 Nov (FTT-520): a "standalone" game (the abbey tutorial, its own menu entry) opens the real game whatever follows it in the list.
    ends = {"nextGame"} if next_guided and not g.get("standalone") else {"openRealGame", "freePlay"} if g.get("standalone") else {"openRealGame"}
    if not after_night or last["then"]["do"] not in ends:
        errors.append(f"tutorial {gid}: the last step comes after the night (nightOver, or a button after a dawn step), then goes to the next game (the last guided game opens the real game)")


def check_guided_doable(folder, g, gid, buildings, errors):
    """16 Nov (Yassine stuck on "read the camp's light"): every step can be done with what it allows, says what to do in plain
    words (the helper's text), and points somewhere (a building on the bar or the map, the fire, an enemy, a key, a panel).
    16 Nov (Yassine: "you say collect 30 wood but we already have 100+"): no step may be met already when it begins, and no
    step may ask in words for an amount the pile already holds. Walks the steps in order, tracking what the player has by
    then: the map's and the game's prebuilt, the pile, the fire's level, and what each earlier step had him do (the least it
    asked). This reads the data only; the ui's Newcomer bench plays the steps for real."""
    m = load(folder, os.path.join("maps", g["map"] + ".json"))
    pre = [x for src in (m.get("prebuilt", {}), g.get("prebuilt", {})) for x in src.get("buildings", [])]
    count = {}
    for x in pre:
        count[x["kind"]] = count.get(x["kind"], 0) + 1
    walls = {}
    for w in m.get("prebuilt", {}).get("walls", []):
        walls[w["kind"]] = walls.get(w["kind"], 0) + int(abs(w["to"][0] - w["from"][0]) + abs(w["to"][1] - w["from"][1]))
    fed = sum(1 for x in pre if x.get("fill") and buildings.get(x["kind"], {}).get("kind") == "tower")
    held = {}
    level = m.get("startLevel", 1)
    pile = dict(m.get("startPile", {}), **g.get("startPile", {}))
    weapon, focus, carrying = "bow", "nearest", {}
    items_rows = load(folder, "items.json")
    by_name = {v.get("name", k).lower(): k for k, v in items_rows.items()}
    for s in g["steps"]:
        where = f"tutorial {gid} step {s['id']}"
        p, allow, helper = s["pass"], set(s["allow"]), s.get("helper") or {}
        trig, kind, c = p["trigger"], p.get("kind"), max(1, p.get("count", 1))
        watch = trig in ("enemiesDead", "nightOver", "buttonPressed")
        if not watch and not helper.get("text"):
            errors.append(f"{where}: needs a plain 'do this' line (helper text)")
        target = ((helper.get("kind") in ("arrowToBar", "arrowToBuilding") and helper.get("building"))
                  or helper.get("kind") in ("arrowToCore", "arrowToEnemy", "arrowToWall", "greenRoad", "arrowToPlace", "coverRoad", "arrowToHurt")
                  or (helper.get("kind") == "keycap" and helper.get("key")) or (helper.get("kind") == "arrowToUi" and helper.get("ui"))
                  or (helper.get("kind") == "arrowToUnit" and helper.get("unit"))
                  or s.get("look"))
        if not watch and not target:
            errors.append(f"{where}: points at nothing (a bar building, the map, the fire, an enemy, a key or a panel)")
        # Already met when it begins.
        met = {"buildingPlaced": count.get(kind, 0) >= c, "coreLevel": level >= c, "towerFed": fed >= c,
               "towerHolding": held.get((kind, p.get("item")), 0) >= c, "wallEdges": walls.get(kind, 0) >= c,
               "heroWeapon": weapon == p.get("weapon"), "focusSet": focus == p.get("focus"),
               "heroCarrying": carrying.get(p.get("item"), 0) >= c, "towerCovers": False, "pileReached": False}.get(trig, False)   # the pile here never spends, so a stock wait is never met early
        if met:
            errors.append(f"{where}: is already met when it begins ({trig} {kind or ''} {c}); drop it or ask for more")
        # Words asking for an amount the pile already holds (counted steps count from their start, so they are fine).
        if trig not in ("itemsArrived", "itemsMade", "itemsOut", "handedToCore", "heroCarrying"):
            for n, word in re.findall(r"(?:collect|gather|chop|get|bring|feed|fetch)\b[^.,:;]*?(\d+) ([a-z]+)", s["text"].lower() + " " + helper.get("text", "").lower()):
                item = by_name.get(word) or by_name.get(word.rstrip("s"))
                if item and pile.get(item, 0) >= int(n):
                    errors.append(f"{where}: says {n} {word}, but the pile already holds {pile[item]}; say what to click, not what to collect")
        # Can be done.
        def can_have(k):
            return count.get(k, 0) > 0 or ("place:" + k in allow and "bar:" + k in allow)
        if trig == "buildingPlaced" and not ("place:" + kind in allow and "bar:" + kind in allow):
            errors.append(f"{where}: asks to place a {kind} but does not allow bar:{kind} and place:{kind}")
        if trig == "wallEdges" and kind.startswith("gate"):
            # 19 Nov (sim c1a1efcd, ui card:makegate): a gate is made from a selected wall piece, never laid
            if "card:makegate" not in allow or not any(a.startswith("select:") for a in allow):
                errors.append(f"{where}: asks for a {kind} but does not allow select:<a wall> and card:makegate")
        elif trig == "wallEdges" and "wall:" + kind not in allow:
            errors.append(f"{where}: asks for {kind} walls but does not allow wall:{kind}")
        if trig == "selected":
            if "select:" + kind not in allow:
                errors.append(f"{where}: asks to click a {kind} but does not allow select:{kind}")
            if count.get(kind, 0) == 0:
                errors.append(f"{where}: asks to click a {kind} but none stands yet")
            if s.get("look") != kind:
                errors.append(f"{where}: a click step frames the building to click (look: {kind}); the ui draws its arrow there")
        if trig in ("itemsArrived", "itemsMade", "buildingLight", "towerFed", "towerHolding") and kind and kind != "hearthfire" and not can_have(kind):
            errors.append(f"{where}: waits on a {kind} the player cannot have by then")
        if trig in ("itemsArrived", "towerFed", "towerHolding") and "belt" not in allow and not (kind == "hearthfire"):
            errors.append(f"{where}: needs a belt and does not allow belt")
        if trig == "focusSet" and p.get("focus") not in ("nearest", "boss", "flyers", "ranged", "lowest_hp"):   # the sim's words (bacb9c1)
            errors.append(f"{where}: focus {p.get('focus')} is not one of nearest, boss, flyers, ranged, lowest_hp")
        # An item the hero is asked to carry must be open at the fire's level by then (stone opens at 2: game 0, 16 Nov).
        if trig in ("heroCarrying", "handedToCore") and items_rows.get(p.get("item"), {}).get("level", 1) > level:
            errors.append(f"{where}: asks for {p.get('item')}, which opens at level {items_rows[p['item']]['level']}; the fire is at {level} by then")
        if trig == "coreLevel" and "core:grow" not in allow:
            errors.append(f"{where}: asks to grow the fire and does not allow core:grow")
        for trig_name, token in (("heroWeapon", "hero:weapon"), ("heroRecalled", "hero:recall"), ("unitsCalled", "units:call"),
                                 ("unitsReleased", "units:release"), ("focusSet", "focus"), ("unitNear", "unit:move"), ("heroCarrying", "hero:gather"), ("handedToCore", "hero:unload")):
            if trig == trig_name and token not in allow and token not in g.get("alwaysAllow", []):
                errors.append(f"{where}: {trig} needs {token} allowed")
        # What the player has once it passes (the least it asked).
        if trig == "towerCovers" and not ("place:" + kind in allow and "bar:" + kind in allow):
            errors.append(f"{where}: asks for a {kind} covering the road but does not allow bar:{kind} and place:{kind}")
        if trig == "buildingPlaced" or (trig in ("towerFed", "towerHolding", "towerCovers", "towerLinked") and kind):
            count[kind] = max(count.get(kind, 0), c)
        if trig == "coreLevel":
            level = c
        if trig == "towerFed":
            fed = max(fed, c)
        if trig == "towerHolding":
            held[(kind, p.get("item"))] = c
            fed = max(fed, c)
        if trig == "wallEdges":
            walls[kind] = max(walls.get(kind, 0), c)
        if trig == "heroWeapon":
            weapon = p["weapon"]
        if trig == "focusSet":
            focus = p["focus"]
        if trig == "heroCarrying":
            carrying[p["item"]] = c
        if trig == "handedToCore":
            carrying = {}
            pile[p["item"]] = pile.get(p["item"], 0) + c


def check_first_night(folder, t, items, buildings, enemies, errors):
    """First Night (decided 5 Nov 14:50, kept 12 Nov beside the guided games): every step has one short instruction, a
    trigger the sim can check, what happens next and a helper for a stalled player; names exist; the planned time fits;
    the prebuilt pieces and the marked spots stand on free tiles of the map."""
    places = t["places"]
    m = load(folder, os.path.join("maps", t["map"] + ".json"))
    trees = {c: n["id"] for n in m["nodes"] if n["kind"] == "woods" for c in TERRAIN.tree_cells(n)}
    ores = [n for n in m["nodes"] if n["kind"] != "woods"]

    def must_be_free(pos, what, allow_tree=False, side=1):
        """Every tile under a side by side square round pos (odd sides on a centre, even sides on a corner) is free."""
        if not snaps(pos, side):
            errors.append(f"tutorial: {what} at {pos} is not on a tile {'centre' if side % 2 else 'corner'}")
            return
        h = (side - 1) / 2
        for dx in range(side):
            for dy in range(side):
                q = (pos[0] - h + dx, pos[1] - h + dy)
                if q in trees and not allow_tree:
                    errors.append(f"tutorial: {what} at {pos} stands on tree {trees[q]}")
                for n in ores:
                    if math.dist(q, n["pos"]) < n["radius"] and not allow_tree:
                        errors.append(f"tutorial: {what} at {pos} stands on node {n['id']}")

    pre = t["prebuilt"]
    for b in pre["buildings"]:
        must_be_free(b["pos"], b["kind"], allow_tree=b["kind"] == "lumber_camp", side=buildings.get(b["kind"], {}).get("tiles", 1))
    for s in pre["splitters"]:
        must_be_free(s["pos"], "fork")
    for line in belt_lines(pre):
        for a, b in zip(line, line[1:]):
            if a[0] != b[0] and a[1] != b[1]:
                errors.append(f"tutorial: belt leg {a} to {b} must run north, south, east or west")
            steps = int(max(abs(a[0] - b[0]), abs(a[1] - b[1])))
            for s in range(1, steps):
                must_be_free([a[0] + (b[0] - a[0]) * s / steps, a[1] + (b[1] - a[1]) * s / steps], "belt tile")
    must_be_free(places["towerSpot"]["pos"], "tower spot", side=buildings["arrow_tower"]["tiles"])
    must_be_free(places["spawn"]["pos"], "spawn")
    planned = sum(s["seconds"] for s in t["steps"])
    if planned > t["targetSeconds"]:
        errors.append(f"tutorial: the steps plan {planned} s, over the {t['targetSeconds']} s target")
    ids = [s["id"] for s in t["steps"]]
    if len(set(ids)) != len(ids):
        errors.append("tutorial: two steps share an id")
    if t["steps"][-1]["then"]["do"] != "openRealGame":
        errors.append("tutorial: the last step opens the real game")
    for s in t["steps"]:
        where = f"tutorial step {s['id']}"
        if not 0 < len(s["text"]) <= 45:
            errors.append(f"{where}: the instruction must be one short line, 45 letters at most")
        passing, then = s["pass"], s["then"]
        need = TUTORIAL_TRIGGERS.get(passing["trigger"])
        if need is None:
            errors.append(f"{where}: unknown trigger {passing['trigger']}")
        for field in need or []:
            if field not in passing:
                errors.append(f"{where}: trigger {passing['trigger']} needs {field}")
        need = TUTORIAL_THEN.get(then["do"])
        if need is None:
            errors.append(f"{where}: unknown action {then['do']}")
        for field in need or []:
            if field not in then:
                errors.append(f"{where}: action {then['do']} needs {field}")
        if then["do"] == "night":
            if then["enemy"] not in enemies:
                errors.append(f"{where}: unknown enemy {then['enemy']}")
            check_swarm(then, where, errors)
        if passing.get("item") and passing["item"] not in items:
            errors.append(f"{where}: unknown item {passing['item']}")
        for key in ("place",):
            if key in passing and passing[key] not in places:
                errors.append(f"{where}: unknown place {passing[key]}")
        for b in s["bar"]:
            if b not in buildings and b not in buildings["walls"]:
                errors.append(f"{where}: unknown bar entry {b}")
        if s["id"] != t["steps"][-1]["id"]:
            helper = s.get("helper")
            if not helper or helper.get("kind") not in TUTORIAL_HELPERS or not helper.get("text"):
                errors.append(f"{where}: a step needs a helper for a stalled player, with words")


def check_levels(folder, items, buildings, errors):
    """The core level ladder (decided 5 Nov 13:40). Every item, building and wall says its level, and nothing may need
    what its level has not unlocked: its price is at its level, and a recipe eats nothing above the level of what it
    makes. A tower, an extractor or a refiner needs one thing it can use at its own level; the sim hides feeds, nodes
    and recipes above the core's level, and they join as the core grows."""
    table = buildings["hearthfire"].get("levels", [])
    top = len(table)

    def level(row, where):
        n = row.get("level")
        if not (isinstance(n, int) and 1 <= n <= top):
            errors.append(f"{where}: level must be a whole number from 1 to {top}")
            return None
        return n

    def too_high(names, n):
        return sorted(k for k in names if k in items and items[k].get("level", top + 1) > n)

    for iname, it in items.items():
        level(it, f"item {iname}")
    sights = [row.get("sightTiles", 0) for row in table]
    if not all(a < b for a, b in zip(sights, sights[1:])):
        errors.append(f"hearthfire levels: sightTiles must grow at every level, got {sights}")
    for i, row in enumerate(table):
        bill = row.get("toNext")
        if i == top - 1:
            if bill:
                errors.append("hearthfire levels: the last level has nothing to grow to, so no toNext")
        elif not (isinstance(bill, list) and bill):
            errors.append(f"hearthfire level {row['level']}: toNext must be a list of item and count")
        else:
            for line in bill:
                if line.get("item") not in items or not line.get("count", 0) > 0:
                    errors.append(f"hearthfire level {row['level']}: toNext needs a known item and a count, got {line}")
                elif items[line["item"]].get("level", top + 1) > row["level"]:
                    errors.append(f"hearthfire level {row['level']}: grows with {line['item']}, which is not unlocked yet")
    reinforce = buildings["hearthfire"].get("reinforceLevel")
    if not (isinstance(reinforce, int) and 1 <= reinforce <= top):
        errors.append("hearthfire: reinforceLevel must be a level")
    for bname, b in list(buildings.items()) + [(f"wall {k}", w) for k, w in buildings["walls"].items()]:
        if bname == "walls":
            continue
        n = level(b, bname)
        if n is None:
            continue
        cost = {**b.get("cost", {}), **b.get("costPerTile", {}), **b.get("costPerMetre", {})}
        if too_high(cost, n):
            errors.append(f"{bname}: level {n} but its price needs {too_high(cost, n)}")
        recipes = b.get("recipes", [])
        usable = 0
        for r in recipes:
            # A recipe that makes an item stands at that item's level; one that makes a unit at its building's level.
            makes = max([items[k].get("level", top + 1) for k in r.get("out", {}) if k in items], default=n)
            if too_high(r["in"], makes):
                errors.append(f"{bname}: a recipe making level {makes} things eats {too_high(r['in'], makes)}")
            usable += makes <= n
        if recipes and not usable:
            errors.append(f"{bname}: level {n} but none of its recipes is unlocked by then")
        feeds = b.get("feeds", {})
        if feeds and len(too_high(feeds, n)) == len(feeds):
            errors.append(f"{bname}: level {n} but nothing it fires is unlocked by then")
        if b.get("kind") == "extractor":
            nodes = load(folder, "nodes.json")
            if not any(items[nodes[k]["item"]].get("level", top + 1) <= n for k in b["nodeKinds"] if k in nodes):
                errors.append(f"{bname}: level {n} but nothing it digs is unlocked by then")


def check_rift_openings(folder, errors):
    """18 Nov (sim 1bffd715): a rift sleeps until its opensNight and sends nothing before it, so no night or day row may name
    it on an earlier night (they would never play)."""
    for path in sorted(glob.glob(os.path.join(folder, "maps", "*.json"))):
        if path.endswith("-design.json"):
            continue
        m = json.load(open(path))
        opens = {r["id"]: r.get("opensNight", 0) for r in m.get("rifts", [])}
        # 18 Nov (design, Yassine): a rift's "side" is where its road reaches the defences, the word every screen shows.
        for r in m.get("rifts", []):
            if "side" in r and r["side"] not in ("north", "east", "south", "west"):
                errors.append(f"{os.path.basename(path)}: rift {r['id']} side {r['side']!r} is not north, east, south or west")
        # 18 Nov (agreed with shift-world): a woods node's "tree" is "leafy" or "pine" (tree_kinds.py), missing means leafy.
        for n in m.get("nodes", []):
            if isinstance(n, dict) and "tree" in n and (n.get("kind") != "woods" or n["tree"] not in ("leafy", "pine")):
                errors.append(f"{os.path.basename(path)}: node {n.get('id')} tree {n['tree']!r} is not leafy or pine on a woods node")
        for n in m.get("waves", {}).get("nights", []):
            for rid, first in opens.items():
                rows = n.get("byRift", {}).get(rid, []) + n.get("day", {}).get("byRift", {}).get(rid, [])
                rows += [b for b in n.get("bosses", []) if b.get("rift") == rid]
                if n["night"] < first and rows:
                    errors.append(f"{os.path.basename(path)}: night {n['night']} sends from {rid}, which opens on night {first}")


def check_fire_doors(folder, buildings, errors):
    """18 Nov (sim rules 36): a belt links to the base only on a door tile (the hearthfire row's doorTiles, each side's six
    tiles counted from 0 clockwise: north west to east, east north to south, south east to west, west south to north).
    Every prebuilt belt that ends against the base, on a map or in a guided game, must end on a door."""
    doors = set(buildings["hearthfire"].get("doorTiles", range(6)))
    sources = []
    for path in sorted(glob.glob(os.path.join(folder, "maps", "*.json"))):
        if path.endswith("-design.json"):
            continue
        m = json.load(open(path))
        if "hearthfire" in m:
            sources.append((os.path.basename(path), m["hearthfire"]["pos"], belt_lines(m.get("prebuilt"))))
    t = load(folder, "tutorial.json")
    for g in t.get("games", []):
        mp = os.path.join(folder, "maps", g["map"] + ".json")
        if os.path.exists(mp) and g.get("prebuilt", {}).get("belts"):
            sources.append((f"tutorial {g['id']}", json.load(open(mp))["hearthfire"]["pos"], belt_lines(g["prebuilt"])))
    for where, (fx, fy), belts in sources:
        for line in belts:
            for x, y in (line[0], line[-1]):
                dx, dy = x - fx, y - fy
                if not (abs(dx) <= 3.6 and abs(dy) <= 3.6) or (abs(dx) < 2.5 and abs(dy) < 2.5):
                    continue
                # 20 Nov: the side is the axis the end lies further out on (the tile beside the west wall's lowest row, dx -3.5 and
                # dy -2.5, was read as the south side's tile 6 when north and south were tested first)
                if dy >= abs(dx):
                    side, i = "north", math.floor(x - (fx - 3))
                elif dx >= abs(dy):
                    side, i = "east", math.floor((fy + 3) - y)
                elif -dy >= abs(dx):
                    side, i = "south", math.floor((fx + 3) - x)
                else:
                    side, i = "west", math.floor(y - (fy - 3))
                if i not in doors:
                    errors.append(f"{where}: a prebuilt belt ends on the base's {side} side at tile {i}, a wall; the doors are tiles {sorted(doors)}")


def check_range(m, buildings, enemies, errors):
    """The Range (19 Nov night, Yassine: "one strip for me and it won't attack another lane's monsters. Only that lane"): every
    strip of his is further from every other pair's lane than the longest reach in content (a tower's range at its best level,
    or an enemy's), so a tower there can only ever touch its own lane, and a lane's shooters only its own strip."""
    reach = max([v["range"] * max([1] + [t.get("rangeScale", 1) for t in v.get("tiers", [])]) for v in buildings.values() if isinstance(v, dict) and v.get("range")] +
                [v.get("range", 0) for v in enemies.values() if isinstance(v, dict)])
    lanes = {}
    for ln in m["range"]["lanes"]:
        (x0, y0), (x1, y1), w = ln["from"], ln["to"], ln.get("width", 6)
        lanes[ln["id"]] = (min(x0, x1) - 1, min(y0, y1) - w / 2, max(x0, x1) + 1, max(y0, y1) + w / 2)
    for pr in m["range"]["pairs"]:
        (ax, ay), (bx, by) = pr["strip"]
        sx0, sy0, sx1, sy1 = min(ax, bx), min(ay, by), max(ax, bx), max(ay, by)
        for lid, (lx0, ly0, lx1, ly1) in lanes.items():
            if lid == pr["lane"] or lid.startswith(pr["lane"] + "_"):   # its own lane, or a kind walking with it (a mixed row)
                continue
            d = math.hypot(max(0, lx0 - sx1, sx0 - lx1), max(0, ly0 - sy1, sy0 - ly1))
            if d <= reach:
                errors.append(f"range.json: the strip of {pr['lane']} is {d:.1f} m from lane {lid}, within the longest reach {reach:g} m: space the pairs out")


BREAKERS = {"exploder", "ram_carrier", "skeleton_catapult"}
BREACH_SECONDS = 8


def check_breach(m, mname, enemies, errors, wall_from):
    """19 Nov (Yassine: "Last wave of night 3 is useless, they'll explode a wall and then do nothing. We should have some runners
    tanking first, explosion, runners + archers, explosion, runners etc."): every breaker group (an exploder, a ram, a catapult)
    reaches the wall with, or at most BREACH_SECONDS before, a group that uses the breach; a night's last arrival is never breakers
    alone. Arrival at the wall = the group's start + the road to the base (to limits wallLine nearFrom, 19, from the fire) / its speed; an escort ("follows")
    walks with its leader."""
    T = TERRAIN.Terrain(m)
    seen = T.flood(m["hearthfire"]["pos"], "summer")
    fire = m["hearthfire"]["pos"]
    speed = {k: e.get("speed", 1) for k, e in (enemies.items() if isinstance(enemies, dict) else []) if isinstance(e, dict)}
    road = {}
    for r in m["rifts"]:
        cells = T.path(seen, r["pos"]) or []
        if cells and math.dist(cells[0], fire) < math.dist(cells[-1], fire):
            cells = cells[::-1]
        road[r["id"]] = next((i for i, c in enumerate(cells) if math.dist(c, fire) <= wall_from), len(cells))
    for n in m.get("waves", {}).get("nights", []):
        for rid, rows in n.get("byRift", {}).items():
            leader_at = {}
            groups = []   # (arrival, kind)
            for r in rows:
                if r.get("follows"):
                    continue
                for g in range(max(1, r.get("groups", 1))):
                    t = r.get("delaySeconds", 0) + g * r.get("secondsApart", 0) + road.get(rid, 0) / max(0.1, speed.get(r["enemy"], 1))
                    groups.append((t, r["enemy"]))
                    leader_at.setdefault(r["enemy"], []).append(t)
            for r in rows:
                for t in leader_at.get(r.get("follows"), []) if r.get("follows") else []:
                    groups.append((t, r["enemy"]))
            if not groups:
                continue
            for t, k in groups:
                if k in BREAKERS and not any(k2 not in BREAKERS and t - 2 <= t2 <= t + BREACH_SECONDS for t2, k2 in groups):
                    errors.append(f"{mname}: night {n['night']} {rid}: {k} reach the wall at {t:.0f} s with nothing to use the breach within {BREACH_SECONDS} s")
            last = max(t for t, _ in groups)
            if all(k in BREAKERS for t, k in groups if t >= last - 2):
                errors.append(f"{mname}: night {n['night']} {rid}: the last to arrive ({last:.0f} s) are breakers alone")


def check_view(folder, label, walk_maps):
    """Every check on one folder; walk_maps None walks every map, else only the listed ones. Returns the problems,
    each starting with label."""
    print(f"\n== {label} ==")
    items = load(folder, "items.json")
    buildings = load(folder, "buildings.json")
    enemies = load(folder, "enemies.json")
    units = load(folder, "units.json")
    waves = load(folder, "waves.json")
    load(folder, "seasons.json")
    hero = load(folder, "hero.json")
    load(folder, "limits.json")
    first = load(folder, os.path.join("maps", "first.json"))
    errors = []
    if os.path.exists(os.path.join(folder, "maps", "range.json")):
        check_range(load(folder, os.path.join("maps", "range.json")), buildings, enemies, errors)
    if os.path.exists(os.path.join(folder, "maps", "abbey.json")):
        check_breach(load(folder, os.path.join("maps", "abbey.json")), "abbey.json", enemies, errors, load(folder, "limits.json")["wallLine"]["nearFrom"])

    def need_item(name, where):
        if name not in items:
            errors.append(f"{where}: unknown item {name}")

    # Building takes time around the hero (7 Nov): every row says how long its frame takes. Only the Hearthfire is 0: the map
    # places it and no player ever builds it. Taking down is half of this, worked out by the sim.
    rows = {k: b for k, b in buildings.items() if k != "walls"}
    rows.update(buildings["walls"])
    for bname, b in rows.items():
        seconds = b.get("buildSeconds")
        if not isinstance(seconds, (int, float)) or seconds < 0 or (seconds == 0) != (bname == "hearthfire"):
            errors.append(f"{bname}: buildSeconds must be above 0 (the Hearthfire alone is 0), got {seconds}")
    if not hero.get("buildRadius", 0) > 0:
        errors.append("hero: no buildRadius")

    # The build bar (17 Nov, Yassine: "No handwritten plz, have a group based logic"): every building and wall names a group of
    # bar.json, or "hidden"; ui builds the bar from that alone. Each group's icon is a Buildings picture.
    bar = load(folder, "bar.json")
    bar_ids = [g["id"] for g in bar.get("groups", [])]
    if len(bar_ids) != len(set(bar_ids)) or not 1 <= len(bar_ids) <= 9:
        errors.append(f"bar.json: groups must be 1 to 9 distinct ids, got {bar_ids}")
    for gr in bar.get("groups", []):
        if not os.path.exists(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "unity", "Assets", "Hollowtide", "UI", "Resources", "Icons", gr.get("icon", "") + ".png")):
            errors.append(f"bar.json: group {gr['id']} icon {gr.get('icon')}.png is missing")
    # 19 Nov (design: every monster a map sends is complete): its Book line (displayName, plural, what, special), an advice line with
    # its counter (advice.json "first_seen" with its id), and its icon, Icons/Enemies/<id>.png. cast.json lists what the maps send.
    icons = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "unity", "Assets", "Hollowtide", "UI", "Resources", "Icons")
    advice = load(folder, "advice.json")["advice"]
    advised = {a.get("enemy") for a in advice if a.get("enemy")}   # first_seen rows, and the sim's own first_bats, first_ox, dragon_coming naming theirs
    for a in advice:
        if not os.path.exists(os.path.join(icons, a.get("icon", "") + ".png")):
            errors.append(f"advice.json: {a['id']} icon {a.get('icon')}.png is missing")
    for kind, maps in load(folder, "cast.json").items():
        if kind.startswith("_") or not maps or kind not in enemies:
            continue
        e = enemies[kind]
        for field in ("displayName", "plural", "what", "special"):
            if not str(e.get(field, "")).strip():
                errors.append(f"{kind}: sent by {', '.join(maps)} but its Book line has no {field}")
        if kind not in advised:
            errors.append(f"{kind}: sent by {', '.join(maps)} but has no advice line (advice.json, when first_seen, enemy {kind})")
        if not os.path.exists(os.path.join(icons, "Enemies", kind + ".png")):
            errors.append(f"{kind}: sent by {', '.join(maps)} but has no icon Enemies/{kind}.png")

    # 19 Nov (counter matrix, one source rule): each monster has a class, colour, special name, counter and beats sentences; each tower a
    # "vs" table and a counter sentence; every class named in a "vs" is a monster class. Strong and weak are derived from "vs", never typed.
    classes = {"swarm", "sapper", "flyer", "archer", "siege", "armoured", "shielded", "giant"}   # sapper: the exploder (19 Nov, the marksman favours it)
    for kind, e in enemies.items():
        if kind.startswith("_"):
            continue
        if e.get("class") not in classes:
            errors.append(f"{kind}: class must be one of {sorted(classes)}, got {e.get('class')}")
        for field in ("colour", "specialName", "counter", "beats"):
            if not str(e.get(field, "")).strip():
                errors.append(f"{kind}: no {field}")

    def check_vs(where, vs):
        for c, m in (vs or {}).items():
            if c not in classes or not isinstance(m, (int, float)) or m < 0:
                errors.append(f"{where}: vs {c} {m} (class must be one of {sorted(classes)}, multiplier 0 or more)")
    for bname, b in rows.items():
        if b.get("kind") == "tower":
            if "vs" not in b or not str(b.get("counter", "")).strip():
                errors.append(f"{bname}: a tower needs its vs table and its counter sentence")
            check_vs(bname, b.get("vs"))
            for item, feed in b.get("feeds", {}).items():
                check_vs(f"{bname} {item}", feed.get("vs"))
        if b.get("kind") == "trap":
            check_vs(bname, b.get("vs"))
    for uname, u in units.items():
        check_vs(uname, u.get("vs"))
    check_vs("hero", hero.get("vs"))
    focus = load(folder, "focus.json")
    for f, row in focus.items():
        if not f.startswith("_") and not os.path.exists(os.path.join(icons, row.get("icon", "") + ".png")):
            errors.append(f"focus.json: {f} icon {row.get('icon')}.png is missing")
    # 19 Nov night (sim rules 64): every wall, gate and trap says what it is made of; a building's material is its upgrade level.
    for bname, b in list(buildings["walls"].items()) + [(k, v) for k, v in rows.items() if isinstance(v, dict) and v.get("kind") == "trap"]:
        if b.get("material") not in ("wood", "stone", "iron"):
            errors.append(f"{bname}: material must be wood, stone or iron, got {b.get('material')}")
        elif (b.get("material") == "wood") != bool(b.get("burns", b.get("kind") == "trap")):
            errors.append(f"{bname}: material {b['material']} but burns is {b.get('burns')}")
    # 19 Nov (ui's passives row, one source rule): a card's standing properties are {"icon", "line"} pairs on the row; the icon must exist
    # and the line must be short enough for one card line.
    for bname, b in list(rows.items()) + list(buildings["walls"].items()):
        for p in (b.get("passives") or []) if isinstance(b, dict) else []:
            line = str(p.get("line", "")).strip()
            if not line or len(line) > 60:
                errors.append(f"{bname}: passive line must be 1 to 60 characters, got {line!r}")
            if not os.path.exists(os.path.join(icons, str(p.get("icon", "")) + ".png")):
                errors.append(f"{bname}: passive icon {p.get('icon')}.png is missing")

    all_rows = dict(rows)
    all_rows.update(buildings["walls"])
    for bname, b in all_rows.items():
        g = b.get("group")
        if g is None:
            errors.append(f"{bname}: no bar group (run content/bar_groups.py, or add it there)")
        elif g != "hidden" and g not in bar_ids:
            errors.append(f"{bname}: bar group {g} is not in bar.json")
        if "barOrder" in b and not isinstance(b["barOrder"], (int, float)):
            errors.append(f"{bname}: barOrder must be a number")
    # The bar's letter keys (17 Nov, ui): one capital letter each, no two alike, none of the keys the game keeps for itself.
    reserved, seen_keys = set("WASDQERHCVMXY"), {}
    for bname, b in all_rows.items():
        key = b.get("key")
        if key is None:
            continue
        if not (isinstance(key, str) and len(key) == 1 and key.isupper()):
            errors.append(f"{bname}: key {key!r} must be one capital letter")
        elif key in reserved:
            errors.append(f"{bname}: key {key} is kept by the game (W A S D Q E R H C V M X Y)")
        elif key in seen_keys:
            errors.append(f"{bname}: key {key} is also {seen_keys[key]}'s")
        seen_keys.setdefault(key, bname)

    # The grid is halved (8 Nov): a tile is one metre and "tiles" is a building's square side. Belts, bridges and walls
    # are laid tile by tile and carry no side; every other building says its side in its own "tiles" (the row is the only place that number lives).
    for bname, b in rows.items():
        if "costPerTile" in b or bname in buildings["walls"] or b.get("kind") == "trap":   # 17 Nov: a trap is laid as a row of tiles
            if "tiles" in b:
                errors.append(f"{bname}: laid tile by tile, so no tiles side")
            continue
        side = b.get("tiles")
        if not (isinstance(side, int) and 1 <= side <= 6):
            errors.append(f"{bname}: tiles must be a whole square side from 1 to 6, got {side}")
    check_tutorial_footprints(load(folder, "tutorial.json"), buildings, errors)
    check_fire_doors(folder, buildings, errors)
    errors += MAKER_DOORS.problems(rows)   # FTT-503: one door per good
    errors += MAKER_DOORS.garrison_fits(rows)   # FTT-517: a soldier never costs more than the barracks holds
    check_rift_openings(folder, errors)

    # Every item carries what the UI writes and shows ("needs 1 wood and 2 iron, makes iron arrows"): a name, a plural
    # and an icon, the icon being a picture shift-world rendered into UI/Resources/Icons/<icon>.png.
    icons = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "unity", "Assets", "Hollowtide", "UI", "Resources", "Icons")
    for iname, it in items.items():
        for field in ("name", "plural", "icon"):
            if not it.get(field):
                errors.append(f"item {iname}: no {field}")
        if it.get("icon") and os.path.isdir(icons) and not os.path.isfile(os.path.join(icons, it["icon"] + ".png")):
            errors.append(f"item {iname}: icon {it['icon']}.png is not in {icons}")

    for bname, b in buildings.items():
        for k in b.get("cost", {}):
            need_item(k, f"{bname} cost")
        for tier in b.get("tiers", []):   # 20 Nov: one ladder; the stone and iron steps are tiers
            for k in tier.get("price", {}):
                need_item(k, f"{bname} tier {tier.get('name')}")
        for old in ("stoneUpgradeCost", "ironUpgradeCost", "levelDamage", "levelRange", "levelRate"):
            if old in b:
                errors.append(f"{bname}: {old} is the old upgrade ladder; write the step in tiers (content/one_ladder.py)")
        # Stone arrows are made in the combiner (5 Nov 15:00), so raw stone at an arrow tower does nothing.
        if "tips" in b:
            errors.append(f"{bname}: tips are gone, an upgrade is an item made elsewhere")
        # Reinforce steps a gate up like a wall: gate to plank gate to stone gate (8 Nov).
        if "upgradeTo" in b and b["upgradeTo"] not in buildings:
            errors.append(f"{bname}: upgradeTo {b['upgradeTo']} is not a building")
        for k in {**b.get("costPerMetre", {}), **b.get("costPerTile", {})}:
            need_item(k, f"{bname} costPerTile or costPerMetre")
        for item, feed in b.get("feeds", {}).items():
            need_item(item, f"{bname} feed")
            if feed["damageKind"] not in DAMAGE_KINDS:
                errors.append(f"{bname} feed {item}: unknown damage kind {feed['damageKind']}")
            spi = feed.get("shotsPerItem", 1)
            if not (isinstance(spi, int) and spi >= 1):
                errors.append(f"{bname} feed {item}: shotsPerItem must be a whole number, 1 or more")
        # Maker axis (8 Nov, CONTRACT.md): a refiner takes belts only on its "in" sides and gives only on its "out" sides,
        # named at rotation 0. Every refiner has both; nothing else has either (it keeps every side).
        sides = ("north", "east", "south", "west")
        for key in ("in", "out"):
            if key in b and b.get("kind") != "refiner":
                errors.append(f"{bname}: only a refiner has \"{key}\" sides")
            if b.get("kind") == "refiner":
                got = sides_of(b, key)
                if not isinstance(got, list) or not got or any(x not in sides for x in got):
                    errors.append(f"{bname}: a refiner needs \"{key}\", a list of sides from {sides}")
        if b.get("kind") == "refiner" and isinstance(b.get("in"), list) and isinstance(b.get("out"), list) and set(b["in"]) & set(b["out"]):
            errors.append(f"{bname}: a side cannot be both in and out")
        for r in b.get("recipes", []):
            for k in r["in"]:
                need_item(k, f"{bname} recipe in")
            for k in r.get("out", {}):
                need_item(k, f"{bname} recipe out")
            if "unit" in r and r["unit"] not in units:
                errors.append(f"{bname}: unknown unit {r['unit']}")
        # The sim tries recipes from the last listed to the first and takes the first whose inputs are all there
        # (shift-sim, 2026-11-04). So a recipe listed after another must not need only part of that other's inputs,
        # or the other never runs: one-input recipes go first.
        rs = b.get("recipes", [])
        for i, ri in enumerate(rs):
            for rj in rs[i + 1:]:
                if set(rj["in"]) < set(ri["in"]):
                    errors.append(f"{bname}: recipe {sorted(rj['in'])} is listed after {sorted(ri['in'])} and would always win; list it first")
    check_levels(folder, items, buildings, errors)
    check_tutorial(folder, items, buildings, enemies, errors)
    check_raw_costs(buildings, errors)
    limits = load(folder, "limits.json")
    check_step_lives(buildings, limits, errors)
    check_step_stores(buildings, errors)
    check_his_relations(buildings, enemies, limits, errors)
    if not check_iron_step_ceiling(buildings, limits, errors) and label == "base files":
        print(f"note: no {IRON_STEP_CEILING_KEY} in limits.json, so the iron step price ceiling is not checked")
    if os.path.exists(os.path.join(folder, "tech.json")):
        check_tech(load(folder, "tech.json"), errors)
    # Every building, belt piece, splitter and wall can be hit, so each needs hp; every enemy needs a damage.
    for bname, b in buildings.items():
        # A trap (17 Nov) is not hit: its charges run out, a fire arrow burns it, a shield husk pushes it.
        if bname != "walls" and b.get("kind") != "trap" and not b.get("hp", 0) > 0:
            errors.append(f"{bname}: no hp")
    for wname, wall in buildings["walls"].items():
        if not wall.get("hp", 0) > 0:
            errors.append(f"wall {wname}: no hp")
        if not (isinstance(wall.get("maxAttackersPerEdge"), int) and wall["maxAttackersPerEdge"] > 0):
            errors.append(f"wall {wname}: no maxAttackersPerEdge")
        # A full mend never costs more than building the edge again (6 Nov).
        price = {**wall.get("cost", {}), **wall.get("costPerTile", {})}.get(wall.get("repairItem"))
        if price is None:
            errors.append(f"wall {wname}: it is not built from its repairItem")
        elif wall["hp"] / wall.get("repairPerItem", 1) > price:
            errors.append(f"wall {wname}: a full mend costs {wall['hp'] / wall.get('repairPerItem', 1):g}, the edge costs {price}")
    # behaviour: a walker goes around and only hits what fully blocks it; a breaker smashes the nearest wall or building on its way.
    for ename, e in enemies.items():
        if "damage" not in e:
            errors.append(f"{ename}: no damage")
        if e.get("behaviour") not in ("walker", "breaker"):
            errors.append(f"{ename}: behaviour must be walker or breaker")
    # Every building and wall has a plain name and a one line "what" for the bar and the tooltip.
    for bname, b in list(buildings.items()) + [(f"wall {k}", w) for k, w in buildings["walls"].items()]:
        if bname == "walls":
            continue
        for field in ("displayName", "what"):
            if not b.get(field):
                errors.append(f"{bname}: no {field}")
    # The belts decide a building's sides (7 Nov), and the junction took the place of the fork and the merge (7 Nov
    # evening): no row lists "inputs" or "outputs" any more. A list would mean nothing, so it is refused.
    for bname, b in buildings.items():
        if bname == "walls":
            continue
        for field in ("inputs", "outputs"):
            if b.get(field) is not None:
                errors.append(f"{bname}: {field} means nothing here, belts decide the sides")
        if b.get("kind") == "extractor" and not b.get("nodeKinds"):
            errors.append(f"{bname}: an extractor lists the node kinds it works in nodeKinds")
    # The boss keys shift-sim reads (7 Nov): each needs its partner, and what a boss leaves behind must exist.
    for ename, e in enemies.items():
        if "leapsWallLevel" in e and not e.get("leapSeconds", 0) > 0:
            errors.append(f"{ename}: leapsWallLevel needs leapSeconds above 0")
        if e.get("breathFreezesBelts") and not (e.get("breathEverySeconds", 0) > 0 and e.get("beltFreezeSeconds", 0) > 0):
            errors.append(f"{ename}: breathFreezesBelts needs breathEverySeconds and beltFreezeSeconds above 0")
        if "onDeath" in e and (e["onDeath"].get("enemy") not in enemies or not e["onDeath"].get("count", 0) > 0):
            errors.append(f"{ename}: onDeath must name an enemy and a count above 0")
        if "smashEverySeconds" in e and not e["smashEverySeconds"] > 0:
            errors.append(f"{ename}: smashEverySeconds must be above 0")
    # Every status effect carries its own numbers (shift-sim's field names), so nothing rests on a hidden default.
    need = {"burn": ["burnDamagePerSecond", "burnSeconds"], "slow": ["slowFactor", "slowSeconds"],
            "freeze": ["freezeSeconds"], "stun": ["stunSeconds"]}
    rows = [(f"{bn} feed {it}", f) for bn, b in buildings.items() if isinstance(b, dict) for it, f in b.get("feeds", {}).items()]
    rows += [(f"unit {un}", u) for un, u in units.items()]
    for where, row in rows:
        for field in need.get(row.get("effect"), []):
            if field not in row:
                errors.append(f"{where}: effect {row['effect']} needs {field}")
    for ename, e in enemies.items():
        if e.get("ignitesOnTouch") and "burnPerSecondOnBuildings" not in e:
            errors.append(f"{ename}: ignitesOnTouch needs burnPerSecondOnBuildings")
    # A tower with several feeds says which one it fires first; the list must name exactly its feeds.
    for bname, b in buildings.items():
        feeds = b.get("feeds", {}) if isinstance(b, dict) else {}
        if len(feeds) > 1 and sorted(b.get("feedPriority", [])) != sorted(feeds):
            errors.append(f"{bname}: feedPriority must list exactly its feeds {sorted(feeds)}")
    # 23 Nov (his "no, don't let for now but keep the code that does"): the fire does not heal by day; 0 is allowed, the key stays.
    # 25 Nov: its one home is each level (the rules refuse a level without it); the building's own value is gone.
    for lv in buildings["hearthfire"].get("levels", []):
        if not lv.get("healPerSecondByDay", -1) >= 0:
            errors.append(f"hearthfire level {lv.get('level')}: no healPerSecondByDay")
    if "healPerSecondByDay" in buildings["hearthfire"]:
        errors.append("hearthfire: healPerSecondByDay lives on each level, not on the building")
    for wname, wall in buildings["walls"].items():
        for k in list(wall.get("cost", {})) + list(wall.get("costPerMetre", {})):
            need_item(k, f"wall {wname}")

    for ename, e in enemies.items():
        for k in ("resist", "weakTo", "immune"):
            if k in e:
                errors.append(f"{ename}: {k} is gone since sim rules 60; a monster takes damage by its class from the attacker's vs")
        if "spawns" in e and e["spawns"]["enemy"] not in enemies:
            errors.append(f"{ename}: spawns unknown enemy")
        errors.extend(SUMMONS.problems(ename, e, enemies))

    check_nights(waves["nights"], enemies, len(first["rifts"]), "", errors)
    # A map's own "waves" key replaces the ring's on that map (Mountain hold), so it answers to the same rules.
    for mname in sorted(os.listdir(os.path.join(folder, "maps"))):
        if mname.endswith(".json") and "-design" not in mname:
            m = load(folder, os.path.join("maps", mname))
            if "waves" in m:
                check_nights(m["waves"].get("nights", []), enemies, len(m["rifts"]), f"{mname} ", errors, [r["id"] for r in m["rifts"]])
                # Swimmers only on maps with water (8 Nov evening).
                swimmers = {g["enemy"] for nt in m["waves"].get("nights", []) for g in nt.get("perRift", nt.get("total", [])) + [r for rs in nt.get("byRift", {}).values() for r in rs]
                            if enemies.get(g["enemy"], {}).get("swims")}
                if swimmers and not m.get("water"):
                    errors.append(f"{mname}: {sorted(swimmers)} swim but the map has no water")
                if not m["waves"].get("nights"):
                    errors.append(f"{mname}: a waves key with no nights")

    node_items = {"woods": "wood", "quarry": "stone", "iron": "iron_ore", "coal": "coal",
                  "copper": "copper", "silver": "silver"}
    for n in first["nodes"]:
        if n["kind"] not in node_items:
            errors.append(f"map node {n['id']}: unknown kind {n['kind']}")
        if n.get("purity") not in (0.5, 1.0, 2.0):
            errors.append(f"map node {n['id']}: purity must be 0.5, 1 or 2")

    for mname in sorted(os.listdir(os.path.join(folder, "maps"))):
        if mname.endswith(".json") and "-design" not in mname and (walk_maps is None or mname in walk_maps):
            check_terrain(load(folder, os.path.join("maps", mname)), mname, errors, buildings)
    # Two quarry rocks inside every start ring (8 Nov night, DESIGN.md "Raw and refined"): stone from the first day.
    for mname in sorted(os.listdir(os.path.join(folder, "maps"))):
        if mname.endswith(".json") and "-design" not in mname and not mname.startswith(TEST_MAP_PREFIX):
            m = load(folder, os.path.join("maps", mname))
            c, r = m["hearthfire"]["pos"], m.get("startRevealRadius", 0)
            near = [n for n in m["nodes"] if n["kind"] == "quarry" and math.dist(n["pos"], c) <= r]
            if len(near) < 2 and "range" not in m:
                errors.append(f"{mname}: {len(near)} quarry rocks inside the start ring, at least 2 wanted")

    # The counter matrix.
    print("Counter matrix (damage multiplier, 0 means nothing happens):")
    for ename, rows in MATRIX.items():
        e = enemies[ename]
        for verdict in ("dies", "shrugs", "blunted"):
            for tower, feed_item in rows.get(verdict, []):
                t = buildings[tower]
                feed = t["feeds"][feed_item]
                # A flyer needs a tower that hits the air, a walker one that hits the ground (the ballista mast does not), and
                # a water only tower (the harpoon pier) reaches swimmers alone.
                reach = (t["hitsAir"] if e["flies"] else t.get("hitsGround", True)) and (not t.get("hitsWaterOnly") or bool(e.get("swims")))
                m = multiplier(e, t, feed) if reach else 0.0
                ok = m >= 1.5 if verdict == "dies" else 0.0 < m <= 0.5 if verdict == "blunted" else m == 0.0
                if verdict == "dies" and ename == "rift_mother":
                    ok = m >= 1.0
                if verdict == "dies" and (label, ename, tower) in DIES_AT_FULL_DAMAGE:
                    ok = m >= 1.0
                mark = "ok " if ok else "BAD"
                print(f"  {mark} {ename:15s} {verdict:7s} {tower}+{feed_item}: x{m:g}{'' if reach else ' (cannot reach)'}")
                if not ok:
                    errors.append(f"matrix: {ename} {verdict} {tower}+{feed_item} gives x{m:g}")

    # Clean rates, items per minute.
    print("Rates per minute at normal purity:")
    nodes = load(folder, "nodes.json")
    if not nodes["woods"].get("cutSeconds", 0) > 0:
        errors.append("woods: no cutSeconds")
    # Every node kind an extractor names exists in nodes.json and on at least one map, and every node kind on a map is
    # in nodes.json and worked by some extractor (a mine that "finds no rocks" because of a name mismatch, 4 Nov).
    on_maps = set()
    for mname in os.listdir(os.path.join(folder, "maps")):
        if mname.endswith(".json") and "-design" not in mname:
            on_maps |= {n["kind"] for n in load(folder, os.path.join("maps", mname))["nodes"]}
    worked = set()
    for bname, b in buildings.items():
        for k in (b.get("nodeKinds", []) if isinstance(b, dict) else []):
            worked.add(k)
            if k not in nodes:
                errors.append(f"{bname}: nodeKinds names {k}, which is not in nodes.json")
            # 29 Nov (his words: "Remove the ponds also"): a hidden building (group "hidden", never in the build bar, the fishing
            # machine) may work a kind no map has; one the player can build still needs a map with its kind.
            if k not in on_maps and b.get("group") != "hidden":
                errors.append(f"{bname}: nodeKinds names {k}, which no map has")
    for k in sorted(on_maps):
        if k not in nodes:
            errors.append(f"node kind {k} is on a map but not in nodes.json")
        if k not in worked:
            errors.append(f"node kind {k} is on a map but no extractor works it")
    for kind, row in nodes.items():
        need_item(row.get("item", ""), f"node kind {kind}")
        ext = next((bn for bn, bb in buildings.items() if isinstance(bb, dict) and kind in bb.get("nodeKinds", [])), None)
        if ext is None:
            errors.append(f"node kind {kind}: no extractor row lists it in nodeKinds")
            continue
        spi = row.get("secondsPerItem", buildings[ext]["secondsPerItem"])
        print(f"  a {ext} on {kind} makes {60 / spi:g} {row.get('item')}")
    belt = buildings["belt"]
    print(f"  a belt carries {60 * belt['speed'] / belt['spacing']:g}")
    for rname in [n for n in ("mason", "forge", "combiner") if n in buildings]:
        for r in buildings[rname]["recipes"]:
            ins = ", ".join(f"{60 * v / r['seconds']:g} {k}" for k, v in r["in"].items())
            outs = ", ".join(f"{60 * v / r['seconds']:g} {k}" for k, v in r["out"].items())
            print(f"  {rname}: eats {ins}, makes {outs}")
    for tname, t in buildings.items():
        if t.get("kind") == "tower":
            eats = ", ".join(f"{60 * f['shotsPerSecond'] / f.get('shotsPerItem', 1):g} {k}" for k, f in t["feeds"].items())
            print(f"  {tname} at full fire eats {eats}")

    # 19 Nov (Yassine, the second time a tower refused arrows he made: "All turrets should take all types of arrows"): a tower
    # that shoots any arrow item takes every arrow item the player can make (an item named ...arrow, not
    # retired, that some recipe makes), so a new arrow or a new arrow tower can never miss one. The plain "arrow" has no maker
    # since 4 Nov (audit's known leftover), so it is not asked of towers.
    made = {out for b in buildings.values() if isinstance(b, dict) for r in b.get("recipes", []) or [] for out in r.get("out", {})}
    arrow_items = sorted(k for k, v in items.items() if isinstance(v, dict) and not v.get("retired") and "arrow" in k.split("_") and k in made)
    for tname, t in buildings.items():
        feeds = t.get("feeds", {}) if isinstance(t, dict) and t.get("kind") == "tower" else {}
        if any(k in feeds for k in arrow_items):
            missing = [k for k in arrow_items if k not in feeds]
            if missing:
                errors.append(f"{tname}: shoots arrows but has no feed for {', '.join(missing)} (every arrow tower takes every arrow item)")
    # 19 Nov (Yassine: "I don't want the towers to be able to eat raw materials at all. Besides wood for early game."): a tower
    # feed is wood or ammo, a made item nothing else uses (not raw, no recipe eats it, no building or wall costs it).
    used = set()
    for row in list(buildings.values()) + list(buildings.get("walls", {}).values()):
        if isinstance(row, dict):
            used |= {k for r in row.get("recipes", []) or [] for k in r.get("in", {})}
            used |= {k for key in row if key.endswith("Cost") or key in ("cost", "costPerTile") for k in (row[key] if isinstance(row[key], dict) else {})}
    ammo = {k for k, v in items.items() if isinstance(v, dict) and not v.get("raw") and k not in used}
    waiting = {("catapult", "stone"), ("tesla_tower", "copper"), ("tesla_tower", "silver")}   # waiting for his call: their made ammo (design, 19 Nov)
    for tname, t in buildings.items():
        for item in (t.get("feeds", {}) if isinstance(t, dict) and t.get("kind") == "tower" else {}):
            if item != "wood" and item not in ammo and (tname, item) not in waiting:
                errors.append(f"{tname}: eats {item}, a raw or half made material (a tower eats wood or made ammo only)")
    # 19 Nov (Yassine: "iron should be better than stone arrows"): on every tower an iron arrow hits at least as hard as a stone
    # arrow against every monster class (a feed's own "vs" replaces the tower's, sim rules 58; a class not listed is 1).
    for tname, t in buildings.items():
        feeds = t.get("feeds", {}) if isinstance(t, dict) else {}
        if "stone_arrow" in feeds and "iron_arrow" in feeds:
            vs_s = feeds["stone_arrow"].get("vs", t.get("vs", {}))
            vs_i = feeds["iron_arrow"].get("vs", t.get("vs", {}))
            for cls in sorted(set(vs_s) | set(vs_i) | {"(other)"}):
                hit_s = feeds["stone_arrow"]["damage"] * vs_s.get(cls, 1)
                hit_i = feeds["iron_arrow"]["damage"] * vs_i.get(cls, 1)
                if hit_i < hit_s:
                    errors.append(f"{tname}: an iron arrow hits {cls} for {hit_i:g}, less than a stone arrow's {hit_s:g}")

    # One arrow maker feeds one arrow tower at full fire, for every kind of arrow it makes (one maker per tower).
    # Not at ring 0, on purpose: there one maker feeds two towers through a belt fork, which is the lesson the fork is
    # for, and the belt (120 a minute) is the limit per tower (Yassine: "1 wood = 10 arrows and the tower fires faster").
    # Every combiner recipe took one plank (8 Nov); since plank merged into wood (15 Nov) it takes 2 wood, the same wood as before.
    for r in buildings["combiner"]["recipes"]:
        want = 3   # 25 Nov: stone arrows take 3 wood and a stone; 26 Nov (FTT-099): iron arrows take 3 wood and an iron too
        if r["in"].get("wood") != want or "plank" in r["in"]:
            errors.append(f"combiner recipe {r['in']} must take exactly {want} wood and no plank")

    # Retired rows (15 Nov, plank into wood) stay only so old saves load: nothing live may cost, eat or make a retired item.
    retired_items = {k for k, v in items.items() if v.get("retired")}
    rows = dict(buildings)
    rows.update({k: v for k, v in buildings.get("walls", {}).items() if isinstance(v, dict)})
    for name, row in rows.items():
        if not isinstance(row, dict) or row.get("retired"):
            continue
        used = set(row.get("cost", {})) | set(row.get("costPerTile", {})) | set(row.get("feeds", {})) | set(row.get("feedPriority", []))
        for r in row.get("recipes", []):
            used |= set(r.get("in", {})) | set(r.get("out", {}))
        for lv in row.get("levels", []):
            used |= {s["item"] for s in lv.get("toNext", [])}
        if row.get("repairItem"):
            used.add(row["repairItem"])
        if used & retired_items:
            errors.append(f"{name} still uses retired {sorted(used & retired_items)}")
        if row.get("upgradeTo") and rows.get(row["upgradeTo"], {}).get("retired"):
            errors.append(f"{name} upgrades to retired {row['upgradeTo']}")

    # A map's hand edited nights file (16 Nov, maps/<map>-nights.txt): a header "night <kind> ...", then one line a night of
    # whole numbers, each the kind's count for the whole night. The sim reads it at restart in place of the map's counts.
    enemies_rows = load(folder, "enemies.json")
    for fname in sorted(os.listdir(os.path.join(folder, "maps"))) if os.path.isdir(os.path.join(folder, "maps")) else []:
        if not fname.endswith("-nights.txt"):
            continue
        stem = fname[: -len("-nights.txt")]
        if not os.path.exists(os.path.join(folder, "maps", stem + ".json")):
            errors.append(f"maps/{fname}: no map {stem}.json beside it")
        kinds, seen = None, []
        with open(os.path.join(folder, "maps", fname)) as f:
            for i, raw in enumerate(f, 1):
                cols = raw.split("#", 1)[0].split()
                if not cols:
                    continue
                if kinds is None:
                    if cols[0] != "night":
                        errors.append(f"maps/{fname} line {i}: the first line must be night, then the kind names")
                        break
                    kinds = cols[1:]
                    for k in kinds:
                        if k not in enemies_rows:
                            errors.append(f"maps/{fname}: {k} is not an enemy in enemies.json")
                        elif enemies_rows[k].get("boss"):
                            errors.append(f"maps/{fname}: {k} is a boss; bosses stay in the map's waves")
                    continue
                if len(cols) != len(kinds) + 1 or not all(c.isdigit() for c in cols):
                    errors.append(f"maps/{fname} line {i}: a night number and {len(kinds)} whole numbers, found {cols}")
                    continue
                seen.append(int(cols[0]))
        if seen and seen != list(range(seen[0], seen[0] + len(seen))):
            errors.append(f"maps/{fname}: nights must run in order with no gap, found {seen}")

    # "One combiner feeds one tower" for iron and fire arrows is gone (11 Nov, early game audit): they now give 10 shots an
    # arrow like stone arrows give 30, so the ore mine, not the combiner, sets how many towers they feed.

    return [f"{label}: {e}" for e in errors]


if __name__ == "__main__":
    main()
