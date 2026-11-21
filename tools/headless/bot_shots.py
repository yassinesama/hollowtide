"""Pictures of each bot's base at each dusk (21 Nov, his ask to watch the bots): map_shot's sight view (each tower's reach, the road
points it sees in green, hidden by a wall in red), one whole-map picture per bot and night.

    python3 tools/headless/bot_shots.py <bases folder> <out folder>
The bases are the plan-films output (bases/<bot>-n<night>.json, his-bases format).
"""
import glob
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "..", "docs", "map"))
import map_shot  # noqa: E402


def main():
    bases, out = sys.argv[1], sys.argv[2]
    for f in sorted(glob.glob(os.path.join(bases, "*.json"))):
        tag = os.path.basename(f)[:-5]
        d = os.path.join(out, tag)
        made = map_shot.shoot_sight("abbey", f, d)
        whole = os.path.join(out, tag + ".png")
        os.replace(made[0], whole)
        for p in made[1:]:
            os.remove(p)
        os.rmdir(d)
        print(whole)


if __name__ == "__main__":
    main()
