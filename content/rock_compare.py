"""Two map files' rock side by side over one window, to see what a maker change did (23 Nov). A file may be <commit>:<path>.
Usage: python3 -I content/rock_compare.py <a> <b> x0 x1 y0 y1   (metres, north up; "#" rock in both, "+" only in b, "-" only in a)"""
import json
import os
import subprocess
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bare_rock  # noqa: E402


def load(ref):
    if ":" in ref and not os.path.exists(ref):
        root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
        return json.loads(subprocess.run(["git", "-C", root, "show", ref], capture_output=True, text=True, check=True).stdout)
    with open(ref) as f:
        return json.load(f)


def main():
    a, b = load(sys.argv[1]), load(sys.argv[2])
    x0, x1, y0, y1 = map(int, sys.argv[3:7])
    ra, w, h = bare_rock.map_rock(a)
    rb, _, _ = bare_rock.map_rock(b)
    for y in range(y1 - 1, y0 - 1, -1):
        j = int(y + h / 2)
        row = ""
        for x in range(x0, x1):
            c = (int(x + w / 2), j)
            row += "#" if c in ra and c in rb else "+" if c in rb else "-" if c in ra else "."
        print(f"{y + 0.5:6.1f} {row}")


if __name__ == "__main__":
    main()
