#!/usr/bin/env python3
"""Copy the golden oak models into docs/oak/ so the review page at docs/oak.html can show them.

Plain words: content builds the models as glb files (a 3D file a browser can open) under
unity/Assets/Hollowtide/Art/Models/oak/. This script copies every glb from there into docs/oak/ and
writes docs/oak/manifest.json, a list of which models exist, so the page shows a real model where one
exists and a flat placeholder box where it does not. Run it before make docs-deploy.

  python3 docs/tools/oak_sync.py
"""
import json
import pathlib
import shutil
import time

ROOT = pathlib.Path(__file__).resolve().parents[2]
MODELS = ROOT / "unity" / "Assets" / "Hollowtide" / "Art" / "Models"
# (source folder under Art/Models, folder under docs/): the oak pieces and the bosses, same recipe.
PAIRS = [(MODELS / "oak", ROOT / "docs" / "oak"), (MODELS / "bosses", ROOT / "docs" / "bosses"),
         (MODELS / "creatures", ROOT / "docs" / "creatures")]   # the second wave enemies (8 Nov evening)


def main():
    for src, dst in PAIRS:
        sync(src, dst)
    return 0


def sync(SRC, DST):
    DST.mkdir(parents=True, exist_ok=True)
    names = []
    for old in DST.glob("*.glb"):
        if not (SRC / old.name).exists():
            old.unlink()
            print("removed stale " + old.name)
    if SRC.is_dir():
        for glb in sorted(SRC.glob("*.glb")):
            shutil.copy2(glb, DST / glb.name)
            names.append(glb.stem)
    (DST / "manifest.json").write_text(json.dumps({
        "models": names,
        "written": time.strftime("%Y-%m-%d %H:%M"),
        "source": str(SRC.relative_to(ROOT)),
    }, indent=2))
    print(f"{len(names)} models in {DST}: {', '.join(names) or 'none yet, placeholders only'}")


if __name__ == "__main__":
    raise SystemExit(main())
