"""Puts a map's mountains back as they stood at an older commit (23 Nov). The first map's maker reads its own game file as its input, so
a change to how the maker writes rock (bare_rock.open_map) only reaches it from the ridges as drawn, not from the ones it already cut.
Usage: python3 -I content/restore_mountains.py <map> <commit>   then rebuild the map with content/safe_map.py <map>."""
import json
import os
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))


def main():
    name, commit = sys.argv[1], sys.argv[2]
    path = os.path.join(HERE, "maps", f"{name}.json")
    old = json.loads(subprocess.run(["git", "-C", HERE, "show", f"{commit}:content/maps/{name}.json"], capture_output=True, text=True, check=True).stdout)
    with open(path) as f:
        text = f.read()
    m = json.loads(text)
    m["mountains"] = old["mountains"]
    with open(path, "w") as f:
        json.dump(m, f, indent=2)
        f.write("\n")
    print(f"{name}: {len(old['mountains'])} mountains from {commit}")


if __name__ == "__main__":
    main()
