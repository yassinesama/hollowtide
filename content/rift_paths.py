"""How far each rift walks to the fire, around the rock (22 Nov, card grey-floor: does opening ground change the monsters' roads?).
A rough measure: 8 way steps over cells that are not rock, raised ground and ramps counted as open; prints metres per rift and the
cells of the way that lie within 3 m of a cell that was rock. Usage: python3 -I content/rift_paths.py <map> [<other map file>]
With a second file (an older build of the map, e.g. git show HEAD:content/maps/abbey.json > tmp/x.json) it prints both."""
import heapq
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import bare_rock  # noqa: E402


def walk(m):
    rock, w, h = bare_rock.map_rock(m)
    cell = lambda x, y: (int(x + w / 2), int(y + h / 2))
    fire = cell(*m["hearthfire"]["pos"]) if isinstance(m["hearthfire"], dict) else cell(*m["hearthfire"])
    dist = {fire: 0.0}
    q = [(0.0, fire)]
    while q:
        d, c = heapq.heappop(q)
        if d > dist.get(c, 1e9):
            continue
        for dx in (-1, 0, 1):
            for dy in (-1, 0, 1):
                n = (c[0] + dx, c[1] + dy)
                if n == c or not (0 <= n[0] < w and 0 <= n[1] < h) or n in rock:
                    continue
                if dx and dy and ((c[0] + dx, c[1]) in rock or (c[0], c[1] + dy) in rock):
                    continue
                nd = d + (1.414 if dx and dy else 1.0)
                if nd < dist.get(n, 1e9):
                    dist[n] = nd
                    heapq.heappush(q, (nd, n))
    out = {}
    for r in m.get("rifts", []):
        pos = r.get("pos") or r.get("position")
        out[r.get("id")] = round(dist.get(cell(*pos), -1), 1)
    return out


def main():
    m = json.load(open(os.path.join(HERE, "maps", f"{sys.argv[1]}.json")))
    now = walk(m)
    if len(sys.argv) > 2:
        old = walk(json.load(open(sys.argv[2])))
        for k in now:
            print(f"{k}: {old.get(k)} m before, {now[k]} m now")
    else:
        for k, v in now.items():
            print(f"{k}: {v} m")


if __name__ == "__main__":
    main()
