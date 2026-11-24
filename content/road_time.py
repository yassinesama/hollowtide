"""How long each kind walks from each rift to the wall of a map, the way the map check counts it (check.check_breach: the road
in cells from the rift to 19 m from the fire, over the kind's speed in enemies.json). Used to time a row so it reaches the wall
with another (24 Nov, night 4's husks with the 30 s runners).
Usage: python3 -I content/road_time.py <map> [kind ...]"""
import json
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import check  # noqa: E402


def main():
    name, kinds = sys.argv[1], sys.argv[2:]
    with open(os.path.join(HERE, "maps", f"{name}.json")) as f:
        m = json.load(f)
    with open(os.path.join(HERE, "enemies.json")) as f:
        enemies = json.load(f)
    T = check.TERRAIN.Terrain(m)
    fire = m["hearthfire"]["pos"]
    seen = T.flood(fire, "summer")
    for r in m["rifts"]:
        cells = T.path(seen, r["pos"]) or []
        if cells and math.dist(cells[0], fire) < math.dist(cells[-1], fire):
            cells = cells[::-1]
        road = next((i for i, c in enumerate(cells) if math.dist(c, fire) <= 19), len(cells))
        walks = ", ".join(f"{k} {road / max(0.1, enemies[k].get('speed', 1)):.1f} s (speed {enemies[k].get('speed', 1)})" for k in kinds)
        print(f"{r['id']}: road {road} cells to the wall; {walks}")


if __name__ == "__main__":
    main()
