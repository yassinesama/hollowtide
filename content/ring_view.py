"""Write the content one ring build actually sees: the normal files with that ring's overrides from rings.json laid on top.

Usage: python3 -I ring_view.py <content folder> <ring> <out folder>

rings.json holds, per ring, a patch per file ("buildings", "enemies", "waves", ...). The merge rule, which the
sim must follow too: two objects merge key by key (deeper keys win from the patch), anything else (a number,
a string, a list) is replaced whole. So a patch can change one tower's shots per second without repeating the
tower, and a list of recipes or nights replaces the old list completely.
A ring with no entry in rings.json gets the normal files unchanged. A map is patched under the key
"maps/<file name without .json>", for example "maps/first".
"""

import json
import os
import sys


def merge(base, patch):
    if isinstance(base, dict) and isinstance(patch, dict):
        out = dict(base)
        for k, v in patch.items():
            out[k] = merge(base[k], v) if k in base else v
        return out
    return patch


def main():
    write_view(sys.argv[1], sys.argv[2], sys.argv[3])


def write_view(src, ring, out, say=print):
    """Write ring's merged view of the content folder src into out; returns the names of the patched files and maps."""
    patched = []
    with open(os.path.join(src, "rings.json")) as f:
        patches = json.load(f).get(ring, {})
    os.makedirs(out, exist_ok=True)
    for name in os.listdir(src):
        path = os.path.join(src, name)
        if name.endswith(".json") and name != "rings.json":
            with open(path) as f:
                data = json.load(f)
            key = name[:-5]
            if key in patches:
                data = merge(data, patches[key])
                patched.append(name)
                say(f"{name}: ring {ring} overrides applied")
            with open(os.path.join(out, name), "w") as f:
                json.dump(data, f, indent=1)
        elif name == "maps":
            # A map is patched under the key "maps/<name>" (for example "maps/first"), same merge rule.
            os.makedirs(os.path.join(out, "maps"), exist_ok=True)
            for m in os.listdir(path):
                if not m.endswith(".json"):
                    continue
                with open(os.path.join(path, m)) as f:
                    data = json.load(f)
                key = "maps/" + m[:-5]
                if key in patches:
                    data = merge(data, patches[key])
                    patched.append(key)
                    say(f"{key}.json: ring {ring} overrides applied")
                with open(os.path.join(out, "maps", m), "w") as f:
                    json.dump(data, f, indent=1)
    say(f"wrote ring {ring} view to {out}")
    return patched


if __name__ == "__main__":
    main()
