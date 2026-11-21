# Prints an FBX file's unit settings (UnitScaleFactor and the axis words), read straight from the binary file, since Unity
# scales a model by them on import and Blender's importer hides them.
# Run: python3 docs/art/hero/fbx_units.py <a.fbx> [<b.fbx> ...]
import struct
import sys

KEYS = [b"UnitScaleFactor", b"OriginalUnitScaleFactor", b"UpAxis", b"FrontAxis", b"CoordAxis"]

for path in sys.argv[1:]:
    data = open(path, "rb").read()
    print("==", path)
    for key in KEYS:
        i = data.find(b"S" + struct.pack("<I", len(key)) + key)
        if i < 0:
            print(" ", key.decode(), "missing")
            continue
        j = i + 5 + len(key)
        # Skip the three more string properties (type name, label, flags), then read the number.
        for _ in range(3):
            n = struct.unpack("<I", data[j + 1:j + 5])[0]
            j += 5 + n
        t = chr(data[j])
        val = struct.unpack("<d", data[j + 1:j + 9])[0] if t == "D" else struct.unpack("<i", data[j + 1:j + 5])[0]
        print(" ", key.decode(), val)
