"""The data model of the game as a drawing: docs/data-model.md, a Mermaid block GitHub draws (guard 1, his yes on 20 Nov).

    python3 -I docs/tools/architecture/data_model.py            writes the page when what it reads changed, else says "same"
    python3 -I docs/tools/architecture/data_model.py --check    exit 1 when the page is stale (the commit gate runs this)

What it reads, and ONLY the shape of it (which tables, which fields, which links), never the numbers, so a price change does not
redraw anything: docs/tools/architecture/things.schema.json (the things and what each must have), the field names used in each
content table, the sections of the look table, the keys of a map. A hash of that shape is written in the page; the page is written
again only when the hash changes.
"""
import hashlib
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
SCHEMA = os.path.join(HERE, "things.schema.json")
LOOKS = os.path.join(ROOT, "unity", "Assets", "Hollowtide", "World", "Resources", "World", "Looks.json")
OUT = os.path.join(ROOT, "docs", "data-model.md")
MAP = os.path.join(ROOT, "content", "maps", "abbey.json")


def load(path):
    return json.load(open(path)) if os.path.exists(path) else {}


def fields(table, at_least=1):
    """The field names the rows of a content table use, most used first (a field on fewer rows than at_least is left out)."""
    rows = [v for k, v in load(os.path.join(ROOT, "content", table)).items() if isinstance(v, dict) and not k.startswith("_")]
    count = {}
    for r in rows:
        for k in r:
            count[k] = count.get(k, 0) + 1
    return sorted((k for k, n in count.items() if n >= at_least), key=lambda k: (-count[k], k))


def shape():
    """Everything the drawing depends on, as plain data: hashed to decide whether to draw again."""
    schema = load(SCHEMA)
    kinds = {k: v for k, v in schema.items() if isinstance(v, dict) and "table" in v}
    return {
        "kinds": {k: {"table": v["table"], "needs": v.get("needs", []), "values": v.get("values", [])} for k, v in kinds.items()},
        "fields": {v["table"]: fields(v["table"], 2) for v in kinds.values()},
        "looks": sorted(k for k in load(LOOKS) if not k.startswith("_")),
        "map": sorted(load(MAP).keys()),
    }


def mermaid(s):
    """The erDiagram: one box per kind of record, its fields (the ones on two rows or more), and the links between them."""
    def box(name, table, extra=()):
        fs = s["fields"].get(table, [])
        lines = [f"    {name} {{"]
        for f in list(fs)[:14]:
            lines.append(f"        field {f}")
        if len(fs) > 14:
            lines.append(f"        more and_{len(fs) - 14}_others")
        for f in extra:
            lines.append(f"        {f}")
        lines.append("    }")
        return lines
    out = ["erDiagram"]
    out += box("ENEMY", "enemies.json")
    out += box("BUILDING", "buildings.json")
    out += box("UNIT", "units.json")
    out += box("ITEM", "items.json")
    out += ["    TIER {", "        text name", "        map price", "        number rateScale", "        number damageScale",
            "        text material", "        number unlockLevel", "        text model", "    }"]
    out += ["    FEED {", "        text item", "        text projectile", "        number damage", "        number shotsPerSecond", "    }"]
    out += ["    RECIPE {", "        map in", "        map out", "        number seconds", "    }"]
    out += ["    MAP {"] + [f"        field {k}" for k in s["map"][:16]] + ["    }"]
    out += ["    WAVE {", "        number night", "        list groups", "    }"]
    out += ["    LOOK_ROW {"] + [f"        section {k}" for k in s["looks"]] + ["    }"]
    out += ["    POSE_TABLE {", "        list poses", "        block present", "    }"]
    out += ["    ICON {", "        file png", "    }"]
    out += ["    CAST_ROW {", "        text sentBy", "        text drawn", "    }"]
    out += [
        '    BUILDING ||--o{ TIER : "climbs by (one ladder)"',
        '    BUILDING ||--o{ FEED : "a tower feeds on"',
        '    FEED }o--|| ITEM : "eats"',
        '    BUILDING ||--o{ RECIPE : "a workshop makes"',
        '    RECIPE }o--o{ ITEM : "in and out"',
        '    BUILDING }o--|| ITEM : "costs (cost, tier price)"',
        '    UNIT }o--|| BUILDING : "comes from (barracks)"',
        '    MAP ||--o{ WAVE : "sends at night"',
        '    WAVE }o--o{ ENEMY : "made of"',
        '    ENEMY ||--o| LOOK_ROW : "drawn by (crowd, creature, boss)"',
        '    ENEMY ||--o| POSE_TABLE : "or posed by"',
        '    BUILDING ||--o| LOOK_ROW : "drawn by, or its own model"',
        '    UNIT ||--|| LOOK_ROW : "drawn by"',
        '    ENEMY ||--|| ICON : "pictured by"',
        '    BUILDING ||--|| ICON : "pictured by"',
        '    UNIT ||--|| ICON : "pictured by"',
        '    ITEM ||--|| ICON : "pictured by"',
        '    ENEMY ||--|| CAST_ROW : "listed in the cast"',
    ]
    return out


def page(s, digest):
    needs = "\n".join(f"- **{k}** ({v['table']}): must have {', '.join(v['needs'])}" for k, v in s["kinds"].items())
    return f"""<!-- generated by docs/tools/architecture/data_model.py from the shape of things.schema.json, the content tables, the look table and a map; inputs {digest}; do not edit by hand, run make data-model -->
# The data model

Every thing of the game is a ROW in a content table plus the blocks it opts into (composition, no class per kind). The boxes are the kinds of record, the lines how they point to each other. Fields listed are the ones used on two rows or more of that table.

```mermaid
{chr(10).join(mermaid(s))}
```

What each thing must have before a commit (things.schema.json, checked by `make things`):

{needs}
"""


def digest(s):
    return hashlib.sha256(json.dumps(s, sort_keys=True).encode()).hexdigest()[:16]


def stale():
    """None when the page is current, else the reason."""
    if not os.path.exists(OUT):
        return "no docs/data-model.md yet"
    d = digest(shape())
    return None if f"inputs {d};" in open(OUT).read(400) else "the data's shape changed since docs/data-model.md was drawn"


def main():
    # 21 Nov (map: the drawing took other sessions' uncommitted files): make data-model draws from what is STAGED, in a copy, and
    # writes only the drawing back. --tree draws from the working tree as before (used inside that copy).
    if "--check" not in sys.argv and "--tree" not in sys.argv and not os.environ.get("HEALTH_TREE"):
        import shutil, subprocess
        sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
        import health
        # 26 Nov (screens, FTT-266: the shared index held world's staged Looks.json, so the drawing made from it never matched what
        # "git commit -- <paths>" is checked against, the last commit plus those paths): --only <paths> (make data-model PATHS=...)
        # draws from the last commit plus the working tree's copy of those paths only, in a private index.
        only = sys.argv[sys.argv.index("--only") + 1:] if "--only" in sys.argv else []
        if only:
            import tempfile
            index = tempfile.mktemp(prefix="ht-data-model-index-")
            os.environ["GIT_INDEX_FILE"] = index
            root = health.ROOT
            if subprocess.run(["git", "-C", root, "read-tree", "HEAD"]).returncode or subprocess.run(["git", "-C", root, "add", "--"] + only).returncode:
                print("data model: could not build the last commit plus " + " ".join(only)); return 1
        tmp = health.head_copy(["content", "docs/data-model.md", "docs/tools/architecture", "unity/Assets/Hollowtide/World/Resources/World/Looks.json"], "index")
        if not tmp:
            print("data model: could not copy the staged files"); return 1
        try:
            run = subprocess.run([sys.executable, "-I", "docs/tools/architecture/data_model.py", "--tree"], cwd=tmp, capture_output=True, text=True)
            print((run.stdout.strip() + (" (from the last commit plus " + " ".join(only) + ")" if only else " (from the staged files; stage your content change first)")).strip())
            if run.returncode == 0:
                shutil.copy(os.path.join(tmp, "docs", "data-model.md"), OUT)
            return run.returncode
        finally:
            shutil.rmtree(tmp, ignore_errors=True)
            if only and os.path.exists(os.environ["GIT_INDEX_FILE"]):
                os.remove(os.environ["GIT_INDEX_FILE"])
    s = shape()
    d = digest(s)
    if "--check" in sys.argv:
        why = stale()
        print(f"data model: {why}: run make data-model" if why else "data model: current")
        return 1 if why else 0
    if os.path.exists(OUT) and f"inputs {d};" in open(OUT).read(400):
        print("data model: same, not redrawn")
        return 0
    open(OUT, "w").write(page(s, d))
    print("data model: drawn again: docs/data-model.md")
    return 0


if __name__ == "__main__":
    sys.exit(main())
