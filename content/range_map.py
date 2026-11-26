"""The Range (19 Nov night, Yassine: "prepare a map where crowds of monsters ... pass from left to right, new ones every 20 sec,
they pop and disappear. And let me build infinitely ... 1 lane mine, 1 lane monster"; "do the distance enough so that I have one
strip for me and it won't attack another lane's monsters. Only that lane ... no need for any decorations, it's a functional map";
"I'll need 3x the monster strip"). His tool to balance towers by eye.
A grid: one row per monster kind (walkers, then flyers, then bosses), three columns A, B, C. Each cell is a PAIR: a low monster lane
running west to east and, north of it, his raised strip (flat, straight borders) to build on, reached by a ramp into a small pocket
behind it that no monster can reach. Pairs sit further apart than the longest reach in content (a tower's range at its best level,
or an enemy's), plus a margin, so a tower can only ever touch its own lane; check.py holds that. Everything else is rock; no
decoration. The fire and a sealed rift sit in a home pocket at the south west, away from every lane. The "range" block names the
lanes for the sim (spawn 10 every 20 s at the west end, gone at the east end; bosses 1) and the flags (endless pile, all unlocked,
build anywhere, no night, no lose).
Usage: python3 -I content/range_map.py   (writes maps/range.json through hand_maps' writer; run it through safe_map.py's check)"""
import importlib.util
import json
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))


def load_module(name):
    spec = importlib.util.spec_from_file_location(name, os.path.join(HERE, name + ".py"))
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    return mod


LANE, STRIP, POCKET = 6, 10, 2          # metres, north to south: pocket, strip, lane
STRIP_LEN, LANE_OVER = 48, 4            # the lane runs LANE_OVER past each end of the strip
MARGIN = 6
COLUMNS = "ABC"
# rows of several kinds walking together (19 Nov night, design: "a Shield giant walking with 9 runners under its dome", so the
# dome's cover of others can be judged): the first kind names the row
MIXED = {"dome": [("shield_husk", 1), ("runner", 9, 3)]}   # (kind, count[, lane width]): the runners close in, under the dome (sim 19ea5df9)
LEAVE_OUT = {"fire_elemental", "ice_elemental", "mire_eel", "drowned"}   # gone from the game, or swimmers needing water


def reach():
    """The longest reach in content: a tower's range at its best level, or an enemy's."""
    b = json.load(open(os.path.join(HERE, "buildings.json")))
    e = json.load(open(os.path.join(HERE, "enemies.json")))
    towers = [v["range"] * max(v.get("levelRange", [1])) for v in b.values() if isinstance(v, dict) and v.get("range")]
    enemies = [v.get("range", 0) for v in e.values() if isinstance(v, dict)]
    return max(towers + enemies)


def kinds():
    e = json.load(open(os.path.join(HERE, "enemies.json")))
    rows = [(k, v) for k, v in e.items() if isinstance(v, dict) and k not in LEAVE_OUT]
    walk = [k for k, v in rows if not v.get("flies") and not v.get("boss")]
    fly = [k for k, v in rows if v.get("flies") and not v.get("boss")]
    boss = [k for k, v in rows if v.get("boss")]
    return walk + fly + boss, {k for k, v in rows if v.get("boss")}


def design():
    gap = math.ceil(reach()) + MARGIN
    order, bosses = kinds()
    order = order + list(MIXED)
    cell_w = STRIP_LEN + 2 * LANE_OVER
    pitch_x, pitch_y = cell_w + gap, LANE + STRIP + POCKET + gap
    home_h = 24
    W = len(COLUMNS) * pitch_x + gap
    H = len(order) * pitch_y + home_h + gap
    W += W % 2
    H += H % 2
    rows = [["#"] * W for _ in range(H)]
    lanes, pairs = [], []
    # row r of the drawing is y = H/2 - r - 0.5; kinds from the top down
    for i, kind in enumerate(order):
        top = gap + i * pitch_y                      # drawing row of the pocket's top
        for j, col in enumerate(COLUMNS):
            left = gap + j * pitch_x                 # drawing column of the lane's west end
            s0, s1 = left + LANE_OVER, left + LANE_OVER + STRIP_LEN
            mid = (s0 + s1) // 2
            for r in range(top, top + POCKET):       # the pocket behind the strip
                for c in range(mid - 2, mid + 2):
                    rows[r][c] = "."
            for r in range(top + POCKET, top + POCKET + STRIP):
                for c in range(s0, s1):
                    rows[r][c] = "/" if r == top + POCKET and mid - 2 <= c < mid + 2 else "^"
            for r in range(top + POCKET + STRIP, top + POCKET + STRIP + LANE):
                for c in range(left, left + cell_w):
                    rows[r][c] = "."
            y = H / 2 - (top + POCKET + STRIP + LANE / 2)
            group = MIXED.get(kind) or [(kind, 1 if kind in bosses else 10)]
            for k, (enemy, count, *wide) in enumerate(group):   # a mixed row: one lane per kind, same place, same tick
                lanes.append({"id": f"{kind}_{col}" + (f"_{enemy}" if k else ""), "enemy": enemy, "count": count, "everySeconds": 20,
                              "from": [-W / 2 + left + 1, y], "to": [-W / 2 + left + cell_w - 1, y], "width": wide[0] if wide else LANE,
                              "label": {"kind": group[0][0], "column": col, "pos": [-W / 2 + left - 2, y]}})
            pairs.append({"lane": f"{kind}_{col}", "strip": [[-W / 2 + s0, H / 2 - top - POCKET], [-W / 2 + s1, H / 2 - top - POCKET - STRIP]]})
    # home: the fire and a sealed rift, south west, a gap away from the last row
    h0 = H - home_h
    for r in range(h0, H - 2):
        for c in range(2, 40):
            rows[r][c] = "."
    base = [-W / 2 + 10, H / 2 - (h0 + home_h / 2) + 1]
    rift = [-W / 2 + 32, base[1]]
    return {"name": "range", "title": "The Range", "width": W, "height": H, "rows": ["".join(r) for r in rows], "base": base,
            "rifts": [{"id": "home_rift", "pos": rift, "deadRadius": 2, "opensNight": 99}], "startLevel": 3,
            # every item in the pile from the start (19 Nov night: on his build every build was refused not_enough_wood with
            # an empty start pile; the endless pile keeps what is there topped up)
            "startPile": {k: 9999 for k in json.load(open(os.path.join(HERE, "items.json")))}}, lanes, pairs, gap


def main():
    mfd = load_module("map_from_design")
    hand_maps = load_module("hand_maps")
    d, lanes, pairs, gap = design()
    _, m, _ = mfd.build(d)
    m["noWin"] = True
    # 19 Nov night (Yassine: "on each strip, have 2 towers built: left column the arrow tower, volley in the middle and ballista on
    # the last. Have a wall set for the volley one because they hardly hit moving targets"): two towers side by side on every strip's
    # lane edge, the middle of its length; on every column B lane a reinforced wall across it, inside the volleys' reach, downstream
    m["prebuilt"] = {"buildings": [], "splitters": [], "belts": [], "walls": []}
    kind = {"A": "arrow_tower", "B": "volley_tower", "C": "ballista_mast"}
    by_id = {ln["id"]: ln for ln in lanes}
    for pr in pairs:
        ln = by_id[pr["lane"]]
        (sx0, sy0), (sx1, sy1) = pr["strip"]
        edge, mid = min(sy0, sy1), round((sx0 + sx1) / 2)
        col = ln["label"]["column"]
        for dx in (-1, 1):
            m["prebuilt"]["buildings"].append({"kind": kind[col], "pos": [mid + dx, edge + 1], "rotation": 0})
        if col == "B":
            yc = ln["from"][1]
            m["prebuilt"]["walls"].append({"from": [mid + 6, yc - LANE / 2], "to": [mid + 6, yc + LANE / 2], "kind": "reinforced"})
    e = json.load(open(os.path.join(HERE, "enemies.json")))
    m["maxRing"] = max(v.get("ring", 0) for k, v in e.items() if isinstance(v, dict) and k not in LEAVE_OUT)   # every kind exists
    m["range"] = {"lanes": lanes, "pairs": pairs, "gap": gap, "endlessPile": True, "allUnlocked": True, "buildAnywhere": True,
                  "noNight": True, "noLose": True, "bare": True, "endlessAmmo": True, "wallsHold": True}
    say = f"{len(lanes)} lanes ({len(pairs) // 3} rows x 3), pairs {gap} m apart (longest reach {reach():g} m + {MARGIN})"
    # its own writer: the map is already in one metre tiles (no grow) and carries no decoration (no detail pass)
    path = os.path.join(os.environ.get("HAND_MAPS_OUT") or os.path.join(HERE, "maps"), "range.json")
    load_module("menu_words").apply("range", m)   # the menu words (FTT-267)
    with open(path + ".tmp", "w") as f:
        f.write(hand_maps.mapgen.dump(m))
    os.replace(path + ".tmp", path)
    png = hand_maps.mapgen.draw(m, {}, "range")
    print(f"range: {say}; wrote {path} and {png}")


if __name__ == "__main__":
    main()
