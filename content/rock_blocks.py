"""World draws a 2 by 2 block of 1 m cells (aligned to even cells from the map's corner) as mountain only when all four are rock
(world 6e807223). Counts, per map, rock cells in a mixed block (they look like grass but block) and the raised tiles towers can use.
Usage: python3 -I content/rock_blocks.py <map.json>..."""
import importlib.util
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
spec = importlib.util.spec_from_file_location("terrain", os.path.join(HERE, "terrain.py"))
t = importlib.util.module_from_spec(spec)
spec.loader.exec_module(t)


def mixed_rock(m):
    T = t.Terrain(m)
    hw, hh = m["width"] / 2, m["height"] / 2
    out = []
    for x0 in range(int(-hw), int(hw), 2):
        for y0 in range(int(-hh), int(hh), 2):
            cells = [(x0 + i + 0.5, y0 + j + 0.5) for i in (0, 1) for j in (0, 1)]
            rock = [c for c in cells if c in T.rock]
            if 0 < len(rock) < 4:
                out += rock
    return out, T


if __name__ == "__main__":
    for p in sys.argv[1:]:
        m = json.load(open(p))
        bad, T = mixed_rock(m)
        raised = {c for c in T.plateau_of if c not in T.rock and c not in T.trees and c not in T.ramp_tiles}
        print(f"{os.path.basename(p)}: {len(bad)} rock cells in mixed blocks (look like grass, block), {len(raised)} raised tiles for towers")
