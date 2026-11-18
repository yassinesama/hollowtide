"""The stake trap (design, 17 Nov): a strip of sharpened wooden stakes leaning toward the enemy on a plank sled, all wood.
One module is one tile (1 m wide along x, the sled reaches the tile's edges so modules side by side join up to 4 wide).
The enemy comes from +z; the stakes lean that way. The front is +z: round 2 (18 Nov, Yassine could not tell which way a trap
faced) leans the stakes 55 degrees toward the front with long pale points, and closes the back (-z) with a low plank board, so
the trap reads one way from any turn of the camera.

Parts, all children of the empty stake_trap_root at the origin (move the root to push it: the whole trap slides as one):
- stake_trap_frame: the sled (two runners, deck planks, two stake logs with lashings, back props).
- stake_trap_stakes: the stakes that last.
- stake_trap_stakes_break: the stakes that break first. Half used: hide this, show stake_trap_stubs.
- stake_trap_stubs: their broken stumps and two snapped halves lying in front. Hidden when fresh.
- stake_trap_burnt: the whole trap charred (sled and every stake burnt to a stump). Burnt: show only this.
Burning is the fresh or half used trap plus feel's fire, no model of its own.

Run in Blender after build_wood_set.py is loaded (NO_BUILD = True). Writes into Art/Feel/wood-set/ only with export=True.
"""
import math
import os

import bpy

T = "stake_trap"
LEAN = 55.0                              # degrees from straight up, toward +z (the front)
ROWS = ((-0.02, (-0.4, -0.2, 0.0, 0.2, 0.4), 0.8), (-0.28, (-0.3, -0.1, 0.1, 0.3), 0.68))   # z, xs, length
BREAKS = {(0, 1), (0, 4), (1, 0), (1, 2)}  # (row, index) of the stakes that break first
LOG_Y = 0.17


def lean(base, long):
    a = math.radians(LEAN)
    return (base[0], base[1] + long * math.cos(a), base[2] + long * math.sin(a))


def sled(s, burnt=False):
    wood, light, rope = ("coal", "coal_light", "coal") if burnt else ("frame", "plank", "rope")
    for z in (-0.36, 0.3):              # the runners, turned up at the ends like a sledge
        s.box((0.0, 0.05, z), (0.98, 0.1, 0.1), wood, chamfer=0.012)
    for x in (-0.32, 0.0, 0.32):        # deck planks across the runners
        s.box((x, 0.12, -0.03), (0.28, 0.04, 0.82), light, chamfer=0.008)
    for z, xs, long in ROWS:            # the logs the stakes are set in, lashed to the deck at both ends
        s.cyl((-0.49, LOG_Y, z), (0.49, LOG_Y, z), 0.06, "bark" if not burnt else "coal", sides=7, chamfer=0.0)
        for x in (-0.44, 0.44):
            s.lathe((x - 0.025, LOG_Y, z), (x + 0.025, LOG_Y, z), [(0, 0.075), (1, 0.075)], rope, sides=6, smooth=False)
    for x in (-0.25, 0.25):             # props from the back runner up under the front log
        s.beam((x, 0.12, -0.36), (x, LOG_Y + 0.02, -0.02), 0.03, wood)
    if not burnt:                       # the closed back: a low board of planks with two uprights and a cap
        for y in (0.2, 0.32):
            s.box((0.0, y, -0.44), (0.96, 0.11, 0.04), light, chamfer=0.008)
        for x in (-0.42, 0.42):
            s.box((x, 0.22, -0.465), (0.06, 0.3, 0.05), wood, chamfer=0.008)
        s.box((0.0, 0.39, -0.445), (1.0, 0.04, 0.08), wood, chamfer=0.006)
    else:
        s.box((0.0, 0.17, -0.44), (0.8, 0.12, 0.04), "coal", chamfer=0.008)


def stake(s, base, long, colour="bark", tip="cut"):
    end = lean(base, long)
    mid = lean(base, long * 0.68)
    s.cyl(base, mid, 0.035, colour, sides=6, chamfer=0.0)
    s.lathe(mid, end, [(0, 0.04), (1, 0.0)], tip, sides=6, smooth=False)


def stub(s, base, long, colour="bark"):
    """A stake snapped low: a short stump with a jagged top and one splinter."""
    end = lean(base, long)
    s.cyl(base, end, 0.035, colour, sides=6, chamfer=0.0)
    s.lathe(end, lean(base, long + 0.06), [(0, 0.035), (0.5, 0.02), (1, 0.004)], "cut" if colour == "bark" else "rust", sides=4, smooth=False)


def parts():
    frame, keep, brk, stubs, burnt = (Shape(T + n) for n in ("_frame", "_stakes", "_stakes_break", "_stubs", "_burnt"))
    sled(frame)
    sled(burnt, burnt=True)
    for r, (z, xs, long) in enumerate(ROWS):
        for i, x in enumerate(xs):
            base = (x, LOG_Y, z)
            if (r, i) in BREAKS:
                stake(brk, base, long)
                stub(stubs, base, 0.2)
            else:
                stake(keep, base, long)
            stub(burnt, base, 0.14 + 0.05 * ((i + r) % 2), colour="coal")
    for x, turn in ((-0.22, 25.0), (0.3, -15.0)):   # two snapped halves lying on the ground in front
        stubs.beam((x - 0.2, 0.03, 0.62), (x + 0.2, 0.03, 0.62 + math.radians(turn) * 0.4), 0.03, "bark")
        stubs.lathe((x + 0.2, 0.03, 0.62 + math.radians(turn) * 0.4), (x + 0.32, 0.03, 0.62 + math.radians(turn) * 0.5),
                    [(0, 0.03), (1, 0.0)], "cut", sides=5, smooth=False)
    return [frame, keep, brk, stubs, burnt]


S_PIVOTS = {T + n: (0.0, 0.0, 0.0) for n in ("_root", "_frame", "_stakes", "_stakes_break", "_stubs", "_burnt")}
S_CHILDREN = {T + n: T + "_root" for n in ("_frame", "_stakes", "_stakes_break", "_stubs", "_burnt")}
STATES = {"fresh": {T + "_stubs": [("hide",)], T + "_burnt": [("hide",)]},
          "half_used": {T + "_stakes_break": [("hide",)], T + "_burnt": [("hide",)]},
          "burnt": {T + n: [("hide",)] for n in ("_frame", "_stakes", "_stakes_break", "_stubs")}}


def build_stake_trap(export=False):
    obs = assemble(parts(), bpy.data.materials["oak"], S_PIVOTS, S_CHILDREN, empties=[T + "_root"])
    if export:
        os.makedirs(GAME_OUT, exist_ok=True)
        oak.export(os.path.join(GAME_OUT, T + ".glb"), obs)
    print(T, "tris", tris(obs))
    return obs
