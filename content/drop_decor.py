"""19 Nov night (Yassine: every decorative fir and the small rocks that pave the path or ring the mountains "just take them off and
make extra space"; world draws every rock cell as one mass now, so a decor rock reads as clutter). Removes, from every map's props,
the decor rocks (pebbles, small boulders, the canyon's scree and sandstone) and every decorative pine; detail.py no longer makes
them and the abbey's hand decor leaves its pines out; check.py fails a map that still lists one.
Run once: python3 -I content/drop_decor.py [maps folder]"""
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
GONE_KINDS = {"pebbles", "boulder_small", "scree", "sand_boulders", "sand_slab", "sand_stack", "sand_stack_tall", "sand_arch"}


def gone(kind):
    return kind in GONE_KINDS or "pine" in kind


def main(folder):
    for f in sorted(os.listdir(folder)):
        if not f.endswith(".json") or "-design" in f:
            continue
        p = os.path.join(folder, f)
        m = json.load(open(p))
        props = m.get("props")
        if not props:
            continue
        kinds = props["kinds"]
        keep = [it for it in props["items"] if not gone(kinds[it[0]])]
        if len(keep) == len(props["items"]):
            continue
        n = len(props["items"]) - len(keep)
        props["items"] = keep
        # the props sit on one line: rewrite that line alone, the rest of the file as it was
        lines = open(p).read().split("\n")
        at = [i for i, ln in enumerate(lines) if ln.startswith('  "props":')]
        assert len(at) == 1, f
        comma = "," if lines[at[0]].rstrip().endswith(",") else ""
        lines[at[0]] = '  "props": ' + json.dumps(props) + comma
        s = "\n".join(lines)
        json.loads(s)
        open(p + ".tmp", "w").write(s)
        os.replace(p + ".tmp", p)
        print(f"{f}: {n} decor rocks and pines left out")


if __name__ == "__main__":
    main(sys.argv[1] if len(sys.argv) > 1 else os.path.join(HERE, "maps"))
