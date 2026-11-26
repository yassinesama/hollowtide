"""How far each rift walks to the fire, around the rock (22 Nov, card grey-floor: does opening ground change the monsters' roads?).
A rough measure: 8 way steps over cells that are not rock, raised ground and ramps counted as open; prints metres per rift and the
cells of the way that lie within 3 m of a cell that was rock. Usage: python3 -I content/rift_paths.py <map> [<other map file>]
With a second file (an older build of the map, e.g. git show HEAD:content/maps/abbey.json > tmp/x.json) it prints both."""
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import bare_rock  # noqa: E402


def walk(m):
    rock, w, h = bare_rock.map_rock(m)
    return bare_rock.walks(m, rock, w, h)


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
