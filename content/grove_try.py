"""Try a grove on a hand map fast (22 Nov, card grey-floor): build the map into tmp/grove-try with one extra woods row, then report the
two checks a grove can break: open tiles with no tree in sight (clusters.far_from_trees) and grove trees on rock.
Usage: python3 -I content/grove_try.py abbey <id> <x old tiles> <y old tiles> <trees> [...more id x y trees]
Only the abbey's ABBEY_WOOD_MORE is patched, in memory; content/ is not touched. Put the winner in hand_maps.py by hand."""
import importlib.util
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "..", "tmp", "grove-try")


def load(name):
    spec = importlib.util.spec_from_file_location(name, os.path.join(HERE, name + ".py"))
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    return mod


def main():
    stem, rest = sys.argv[1], sys.argv[2:]
    os.makedirs(OUT, exist_ok=True)
    os.environ["HAND_MAPS_OUT"] = OUT
    sys.argv = ["hand_maps.py", stem]
    hm = load("hand_maps")
    extra = [(rest[i], (float(rest[i + 1]), float(rest[i + 2]), int(rest[i + 3]))) for i in range(0, len(rest), 4)]
    hm.ABBEY_WOOD_MORE = [w for w in hm.ABBEY_WOOD_MORE if w[0] not in {e[0] for e in extra}] + extra
    hm.main()
    m = json.load(open(os.path.join(OUT, f"{stem}.json")))
    sys.argv = ["check.py"]
    check = load("check")
    errors = []
    check.check_terrain(m, f"{stem}.json", errors)
    print(f"{extra}: " + ("; ".join(errors) if errors else "terrain checks pass"))


if __name__ == "__main__":
    main()
