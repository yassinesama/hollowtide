# Writes Unity's import settings for the hero's model and palette, copied from the Barbarian's so the hero imports the
# same clips with the same settings. Blender names each exported clip "Rig|<clip>", so every takeName gets that prefix
# while the clip keeps the name the game asks for (Idle, Walking_A...). A file that exists keeps its guid (Unity's id
# for the asset), so a rebuild never breaks a reference.
# Run: python3 docs/art/hero/write_meta.py <folder with Hero.fbx>
import os
import re
import sys
import uuid

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
SRC = os.path.join(REPO, "unity/Assets/Hollowtide/Resources/Characters")
PAIRS = [("Barbarian.fbx.meta", "Hero.fbx.meta"), ("barbarian_texture.png.meta", "hero_texture.png.meta")]


def guid_of(path):
    if not os.path.exists(path):
        return uuid.uuid4().hex
    m = re.search(r"^guid: (\w+)", open(path).read(), re.M)
    return m.group(1) if m else uuid.uuid4().hex


def main(dest):
    for src_name, dest_name in PAIRS:
        text = open(os.path.join(SRC, src_name)).read()
        out = os.path.join(dest, dest_name)
        text = re.sub(r"^guid: \w+", "guid: " + guid_of(out), text, count=1, flags=re.M)
        text = re.sub(r"(\n\s+takeName: )(?!Rig\|)", r"\1Rig|", text)
        if dest_name.endswith(".png.meta"):
            text = re.sub(r"(\n\s+filterMode: )-?\d+", r"\g<1>0", text)   # point sampling: each palette square stays one flat colour
        open(out, "w").write(text)
        print("wrote", out)


main(sys.argv[1])
