# Prints how many nodes of an FBX file carry each local scale ("Lcl Scaling"), read straight from the binary file. Unity
# multiplies these down the bone chain, so a hand bone left at scale 100 makes whatever is put in the hand 100 times bigger.
# Run: python3 docs/art/hero/fbx_scales.py <a.fbx> [<b.fbx> ...]
import collections
import struct
import sys

KEY = b"Lcl Scaling"

for path in sys.argv[1:]:
    data = open(path, "rb").read()
    seen = collections.Counter()
    i = data.find(b"S" + struct.pack("<I", len(KEY)) + KEY)
    while i >= 0:
        j = i + 5 + len(KEY)
        ok = True
        for _ in range(3):  # type name, label, flags
            if data[j:j + 1] != b"S":
                ok = False
                break
            n = struct.unpack("<I", data[j + 1:j + 5])[0]
            j += 5 + n
        if not ok or data[j:j + 1] != b"D":
            i = data.find(b"S" + struct.pack("<I", len(KEY)) + KEY, i + 1)
            continue
        vals = tuple(round(struct.unpack("<d", data[j + 1 + k * 9:j + 9 + k * 9])[0], 4) for k in range(3))
        seen[vals] += 1
        i = data.find(b"S" + struct.pack("<I", len(KEY)) + KEY, j)
    print("==", path)
    for vals, n in seen.most_common():
        print("  ", vals, "on", n, "nodes")
