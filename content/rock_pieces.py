"""How many separate rock masses a map has (8 way connected cells), and how many bare grey floor cells are left with room (23 Nov: the
grey-floor opening must not cut a ridge in two). A file may be <commit>:<path>.
Usage: python3 -I content/rock_pieces.py <map file> [<map file> ...]"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bare_rock  # noqa: E402
from rock_compare import load  # noqa: E402


def main():
    for ref in sys.argv[1:]:
        m = load(ref)
        rock, w, h = bare_rock.map_rock(m)
        masses = bare_rock.groups(rock)
        print(f"{ref}: {len(masses)} rock masses, {len(rock)} rock cells, {len(bare_rock.leftover(m))} grey floor cells with room")
        for g in sorted(masses, key=len):
            xs, ys = [c[0] - w / 2 for c in g], [c[1] - h / 2 for c in g]
            print(f"    {len(g)} cells, x {min(xs):.0f} to {max(xs) + 1:.0f}, y {min(ys):.0f} to {max(ys) + 1:.0f}")


if __name__ == "__main__":
    main()
