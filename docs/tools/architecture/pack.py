"""A thing as ONE folder: take a monster out of the game as a folder, or put a folder into the game. No code change either way.

    python3 -I docs/tools/architecture/pack.py export <enemy id> [<folder>]     default folder: packs/hollowtide/things/enemies/<id>
    python3 -I docs/tools/architecture/pack.py import <folder> [--as <new id>]  writes each part to its home, then runs the things check
    python3 -I docs/tools/architecture/pack.py recipe                           the add-to-game recipe proven on a copy: a throwaway
                                                                                monster and building, their checklists before and after.
    python3 -I docs/tools/architecture/pack.py roundtrip                        the proof: export one, import it under another id into a
                                                                                copy of the game's data, check the copy. Exit 1 if it fails.

The folder (what "a thing has ONE home" looks like when it travels, to another map set or another game on this engine):
    thing.json    {"id", "type": "enemy", "rules": its row of content/enemies.json, "look": its row of the look table or null,
                   "effects", "clips": its entries of the look table, "counters": its row of content/counters.json}
    poses.json    its pose table with the present block, when it is a posed kind
    icon.png      its picture (and icon.png.meta, Unity's import settings, when there is one)
    model.*       its model file, when one is found under Art/Feel/enemies

The game keeps its own layout (rows in content/, looks in World/Resources): the folder is the travel form, written and read only
here. After an import, `make things` says what is still missing (a cast row and a wave come from content/cast.py and the map).
"""
import json
import os
import re
import shutil
import sys
import tempfile
import uuid

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, "..", "..", ".."))

# Where each part of an enemy lives, relative to a root that looks like the repo.
ENEMIES = "content/enemies.json"
COUNTERS = "content/counters.json"
LOOKS = "unity/Assets/Hollowtide/World/Resources/World/Looks.json"
POSES_GAME = "unity/Assets/Hollowtide/World/Resources/World/Poses"
POSES_SOURCE = "docs/art/enemies/poses"
ICONS = "unity/Assets/Hollowtide/UI/Resources/Icons/Enemies"
MODELS = "unity/Assets/Hollowtide/Art/Feel/enemies"


def read_or_empty(path):
    return open(path).read() if os.path.exists(path) else ""


def load(root, rel):
    path = os.path.join(root, rel)
    return json.load(open(path)) if os.path.exists(path) else {}


def export(root, tid, folder):
    rules = load(root, ENEMIES).get(tid)
    if not isinstance(rules, dict):
        raise SystemExit(f"{tid}: no such row in {ENEMIES}")
    looks = load(root, LOOKS)
    thing = {"id": tid, "type": "enemy", "rules": rules,
             "look": looks.get("enemies", {}).get(tid),
             "effects": looks.get("effects", {}).get(tid),
             "clips": looks.get("clips", {}).get(tid),
             "counters": load(root, COUNTERS).get("enemies", {}).get(tid)}
    os.makedirs(folder, exist_ok=True)
    json.dump(thing, open(os.path.join(folder, "thing.json"), "w"), indent=1)
    parts = ["thing.json"]
    pose = os.path.join(root, POSES_GAME, tid + ".json")
    if os.path.exists(pose):
        shutil.copy(pose, os.path.join(folder, "poses.json"))
        parts.append("poses.json")
    for name, out in ((tid + ".png", "icon.png"), (tid + ".png.meta", "icon.png.meta")):
        src = os.path.join(root, ICONS, name)
        if os.path.exists(src):
            shutil.copy(src, os.path.join(folder, out))
            parts.append(out)
    models = os.path.join(root, MODELS)
    for f in sorted(os.listdir(models)) if os.path.isdir(models) else []:
        if os.path.splitext(f)[0] == tid and not f.endswith(".meta"):
            shutil.copy(os.path.join(models, f), os.path.join(folder, "model" + os.path.splitext(f)[1]))
            parts.append("model" + os.path.splitext(f)[1])
    return parts


def insert_row(path, section, tid, row):
    """Adds "tid": row as the last entry of a JSON object, as text, so the rest of the file keeps its layout.
    section None: the file's top object; else the object under that key."""
    text = open(path).read()
    whole = json.loads(text)
    target = whole if section is None else whole.setdefault(section, {})
    if tid in target:
        raise SystemExit(f"{tid} is already in {os.path.basename(path)}" + (f" {section}" if section else ""))
    line = json.dumps(tid) + ": " + json.dumps(row)
    if section is None:
        end = text.rstrip().rfind("}")
        body = text[:end].rstrip()
        text = body + ("," if not body.endswith("{") else "") + "\n  " + line + "\n}\n"
    else:
        key = json.dumps(section) + ": {"
        at = text.find(key)
        if at < 0:   # the section does not exist yet: add it before the file's last brace
            end = text.rstrip().rfind("}")
            body = text[:end].rstrip()
            text = body + ",\n  " + json.dumps(section) + ": {\n    " + line + "\n  }\n}\n"
        else:
            at += len(key)
            empty = text[at:].lstrip().startswith("}")
            text = text[:at] + "\n    " + line + ("" if empty else ",") + text[at:]
    json.loads(text)
    open(path, "w").write(text)


def name_row(path, tid, shown, plural=None):
    """The recipe's own shown name for a copied row (on the COPY of the data only, so the file's layout does not matter)."""
    whole = json.load(open(path))
    whole[tid]["displayName"] = shown
    if plural and "plural" in whole[tid]:
        whole[tid]["plural"] = plural
    json.dump(whole, open(path, "w"), indent=1)


def import_folder(root, folder, new_id=None):
    thing = json.load(open(os.path.join(folder, "thing.json")))
    tid = new_id or thing["id"]
    if thing.get("type") != "enemy":
        raise SystemExit("only enemies travel as folders for now")
    wrote = []
    insert_row(os.path.join(root, ENEMIES), None, tid, thing["rules"])
    wrote.append(ENEMIES)
    looks_now = load(root, LOOKS)
    parent = thing["id"]
    if new_id and new_id != parent and parent in looks_now.get("enemies", {}):
        # 23 Nov (world 8f13eb3e: "like" covers the look, its sounds and its effects): a copy of a kind already in this game is ONE
        # look line, {"like": parent}; it is drawn at the ratio of the two content sizes and lays its own words over the parent's later.
        insert_row(os.path.join(root, LOOKS), "enemies", tid, {"like": parent})
        wrote.append(f"{LOOKS} enemies (like {parent})")
        thing = dict(thing, look=None, effects=None, clips=None)
    for key, section in (("look", "enemies"), ("effects", "effects"), ("clips", "clips")):
        if thing.get(key):
            insert_row(os.path.join(root, LOOKS), section, tid, thing[key])
            wrote.append(f"{LOOKS} {section}")
    if thing.get("counters"):
        insert_row(os.path.join(root, COUNTERS), "enemies", tid, thing["counters"])
        wrote.append(COUNTERS)
    pose = os.path.join(folder, "poses.json")
    if os.path.exists(pose):
        for rel in (POSES_GAME, POSES_SOURCE):
            os.makedirs(os.path.join(root, rel), exist_ok=True)
            shutil.copy(pose, os.path.join(root, rel, tid + ".json"))
        wrote.append(f"{POSES_GAME}/{tid}.json and its source copy")
    for name, out in (("icon.png", tid + ".png"), ("icon.png.meta", tid + ".png.meta")):
        src = os.path.join(folder, name)
        if os.path.exists(src):
            os.makedirs(os.path.join(root, ICONS), exist_ok=True)
            if name.endswith(".meta") and new_id and new_id != thing["id"]:
                # 23 Nov (map): under a new id the picture keeps its parent's import settings with a fresh identity (two files must
                # never share a Unity guid). Before, the .meta was left out and make thing said NO icon.
                text = re.sub(r"^guid: [0-9a-f]{32}$", f"guid: {uuid.uuid4().hex}", open(src).read(), count=1, flags=re.M)
                open(os.path.join(root, ICONS, out), "w").write(text)
            else:
                shutil.copy(src, os.path.join(root, ICONS, out))
            wrote.append(f"{ICONS}/{out}")
    for f in os.listdir(folder):
        if f.startswith("model."):
            os.makedirs(os.path.join(root, MODELS), exist_ok=True)
            shutil.copy(os.path.join(folder, f), os.path.join(root, MODELS, tid + os.path.splitext(f)[1]))
            wrote.append(f"{MODELS}/{tid}{os.path.splitext(f)[1]}")
    return tid, wrote


def copy_of_the_data(dest):
    """A small copy of the repo: only the files a thing lives in and the check reads (content's json and its scripts: the calculator rule runs economy.py)."""
    for rel in ("content", "docs/art/enemies/poses", "docs/tools/architecture", POSES_GAME, "unity/Assets/Hollowtide/UI/Resources/Icons",
                os.path.dirname(LOOKS)):
        src = os.path.join(REPO, rel)
        if rel == "content":
            os.makedirs(os.path.join(dest, rel), exist_ok=True)
            for f in os.listdir(src):
                if f.endswith((".json", ".py")):
                    shutil.copy(os.path.join(src, f), os.path.join(dest, rel, f))
        elif rel == os.path.dirname(LOOKS):
            os.makedirs(os.path.join(dest, rel), exist_ok=True)
            for f in ("Looks.json", "ArtTable.asset"):
                if os.path.exists(os.path.join(src, f)):
                    shutil.copy(os.path.join(src, f), os.path.join(dest, rel, f))
        else:
            shutil.copytree(src, os.path.join(dest, rel), dirs_exist_ok=True, ignore=shutil.ignore_patterns("__pycache__"))


def check_copy(root, tid):
    """The things check, run on the copy, for one id: [(need, ok, detail)]."""
    import importlib.util
    spec = importlib.util.spec_from_file_location("things_check_copy", os.path.join(root, "docs", "tools", "architecture", "things_check.py"))
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    return [c for kind, t, checks in mod.everything() if t == tid for c in checks]


def roundtrip(quiet=False):
    """Export a posed kind and a crowd kind, import each under a new id into a copy of the data, and check the copy: everything a folder
    can carry must come out complete. What a folder cannot carry (a cast row, a wave: they belong to a map) is expected to be missing."""
    looks = load(REPO, LOOKS).get("enemies", {})
    posed = sorted(f[:-5] for f in os.listdir(os.path.join(REPO, POSES_GAME)) if f.endswith(".json") and "present" in json.load(open(os.path.join(REPO, POSES_GAME, f))))
    crowd = sorted(k for k, v in looks.items() if v.get("by") == "crowd")
    problems = []
    for source in [k for k in (posed[:1] + crowd[:1])]:
        with tempfile.TemporaryDirectory(prefix="ht-pack-") as tmp:
            folder, root = os.path.join(tmp, "thing"), os.path.join(tmp, "game")
            export(REPO, source, folder)
            copy_of_the_data(root)
            new_id = source + "_copy"
            import_folder(root, folder, new_id)
            name_row(os.path.join(root, ENEMIES), new_id, new_id.replace("_", " ").capitalize(), new_id.replace("_", " ") + "s")
            for need, ok, detail in check_copy(root, new_id):
                if ok or need in ("cast", "wave", "model"):   # a map sends it; the art table is refilled by a build
                    continue
                problems.append(f"{source} as {new_id}: {need}: {detail}")
            if not quiet:
                print(f"round trip of {source}: exported, imported as {new_id} into a copy, checked")
    return problems


def recipe(quiet=False):
    """The proof that the add-to-game recipe works, on a COPY of the data (the game is not touched): a throwaway monster comes in as
    a folder, a throwaway building is added the way a worker would (a row, then what `make thing` lists), and each ends complete.
    Returns the problems; prints the two checklists (before and after) unless quiet."""
    problems = []
    def say(text):
        if not quiet:
            print(text)
    def lines(root, tid):
        return [(need, ok, detail) for need, ok, detail in check_copy(root, tid)]
    with tempfile.TemporaryDirectory(prefix="ht-recipe-") as tmp:
        root, folder = os.path.join(tmp, "game"), os.path.join(tmp, "thing")
        copy_of_the_data(root)
        # 1. a monster: copied from an existing one as a folder
        looks = load(REPO, LOOKS).get("enemies", {})
        source = sorted(k for k, v in looks.items() if v.get("by") == "crowd")[0]
        export(REPO, source, folder)
        import_folder(root, folder, "throwaway_monster")
        if "name" not in {need for need, ok, _ in lines(root, "throwaway_monster") if not ok}:
            problems.append("monster: the checklist did not ask a copied row for its own shown name")
        guids = [re.findall(r"^guid: (\w+)$", read_or_empty(os.path.join(at, ICONS, f"{t}.png.meta")), re.M) for at, t in ((REPO, source), (root, "throwaway_monster"))]
        if guids[0] and (not guids[1] or guids[1] == guids[0]):
            problems.append("monster: the imported icon has no import settings (.meta) of its own, or shares its parent's Unity id")
        name_row(os.path.join(root, ENEMIES), "throwaway_monster", "Throwaway monster", "throwaway monsters")
        say(f"a throwaway monster, copied from {source} as a folder, then given its own name:")
        for need, ok, detail in lines(root, "throwaway_monster"):
            say(f"  {'yes' if ok else 'NO '}  {need}: {detail}")
            if not ok and need not in ("cast", "wave", "model"):   # a map sends it; the art table is refilled by a build
                problems.append(f"monster: {need}: {detail}")
        # 2. a building: only its row first, as a worker would start
        rows = load(REPO, "content/buildings.json")
        model = "sawmill" if "sawmill" in rows else sorted(k for k, v in rows.items() if isinstance(v, dict) and v.get("group"))[0]
        insert_row(os.path.join(root, "content/buildings.json"), None, "throwaway_building", rows[model])
        before = lines(root, "throwaway_building")
        say(f"a throwaway building, its row only (copied from {model}):")
        for need, ok, detail in before:
            say(f"  {'yes' if ok else 'NO '}  {need}: {detail}")
        missing = {need for need, ok, _ in before if not ok}
        if not {"icon", "look", "name"} <= missing:
            problems.append(f"building: the checklist did not ask for a name, an icon and a look on a copied row (it asked for: {sorted(missing)})")
        # ... then what the checklist asked for: its own name, an icon and a look row
        name_row(os.path.join(root, "content/buildings.json"), "throwaway_building", "Throwaway building")
        icons = os.path.join(root, "unity/Assets/Hollowtide/UI/Resources/Icons/Buildings")
        shutil.copy(os.path.join(icons, model + ".png"), os.path.join(icons, "throwaway_building.png"))
        # (in the real game the picture is drawn by Hollowtide > Render icons and Unity writes its .meta; here both are copies)
        if os.path.exists(os.path.join(icons, model + ".png.meta")):
            shutil.copy(os.path.join(icons, model + ".png.meta"), os.path.join(icons, "throwaway_building.png.meta"))
        # and one icon per upgrade step it has (the checklist's "steps"), named <id>_<material> like the game's own
        for st in rows[model].get("tiers") or []:
            mat = st.get("material")
            src = os.path.join(icons, f"{model}_{mat}.png") if mat and not st.get("model") else None
            if src and os.path.exists(src):
                shutil.copy(src, os.path.join(icons, f"throwaway_building_{mat}.png"))
                if os.path.exists(src + ".meta"):
                    shutil.copy(src + ".meta", os.path.join(icons, f"throwaway_building_{mat}.png.meta"))
        look_row = load(REPO, LOOKS).get("buildings", {}).get(model) or {"made": "saw_bench"}
        insert_row(os.path.join(root, LOOKS), "buildings", "throwaway_building", look_row)
        say("the same building after filling what the checklist asked for (its name, an icon, a look row, its step icons):")
        for need, ok, detail in lines(root, "throwaway_building"):
            say(f"  {'yes' if ok else 'NO '}  {need}: {detail}")
            if not ok:
                problems.append(f"building: {need}: {detail}")
        # 3. FTT-373 (his rule 27 Nov: buildings and belts are one system): a throwaway refiner whose belt ports are off the tile grid
        # (a footprint one and a half tiles deep, so its entry and exit edges fall between tiles) must be refused by the checklist
        bad = dict(rows[model], depth=1.5)
        insert_row(os.path.join(root, "content/buildings.json"), None, "throwaway_refiner", bad)
        caught = [detail for need, ok, detail in lines(root, "throwaway_refiner") if need == "belt_ports" and not ok]
        say(f"a throwaway refiner with its belt ports off the tile grid (depth 1.5): {'refused, ' + caught[0] if caught else 'NOT refused'}")
        if not caught:
            problems.append("building: throwaway_refiner has its belt ports off the tile grid (depth 1.5) and the checklist let it through")
    return problems


def main():
    if len(sys.argv) < 2:
        print(__doc__)
        return 2
    verb = sys.argv[1]
    if verb == "export":
        tid = sys.argv[2]
        folder = sys.argv[3] if len(sys.argv) > 3 else os.path.join(REPO, "packs", "hollowtide", "things", "enemies", tid)
        parts = export(REPO, tid, folder)
        print(f"{tid} exported to {folder}: {', '.join(parts)}")
        return 0
    if verb == "import":
        folder = sys.argv[2]
        new_id = sys.argv[sys.argv.index("--as") + 1] if "--as" in sys.argv else None
        tid, wrote = import_folder(REPO, folder, new_id)
        print(f"{tid} imported: " + "; ".join(wrote))
        print("now: make thing ID=" + tid)
        return 0
    if verb == "recipe":
        problems = recipe()
        for p in problems:
            print("  " + p)
        print("recipe ok: a new monster and a new building end complete with no code" if not problems else f"recipe: {len(problems)} problems")
        return 1 if problems else 0
    if verb == "roundtrip":
        problems = roundtrip()
        for p in problems:
            print("  " + p)
        print("pack round trip ok" if not problems else f"pack round trip: {len(problems)} problems")
        return 1 if problems else 0
    print(__doc__)
    return 2


if __name__ == "__main__":
    sys.exit(main())
