"""Is every thing of the game complete? Monsters, buildings, units, items, against docs/tools/architecture/things.schema.json.

    python3 -I docs/tools/architecture/things_check.py             one line per incomplete thing; exit 1 if any (`make things`)
    python3 -I docs/tools/architecture/things_check.py --id <id>   the checklist of one thing, every line with yes or NO (`make thing ID=<id>`)
    python3 -I docs/tools/architecture/things_check.py --table     every thing, one line each

The schema is the ONE place that says what a thing must have. The commit gate (.githooks/pre-commit, through health.py)
runs this, so a monster without an icon cannot be committed. Read only, no Unity, under a second.

HOW TO ADD A RULE (do it in the same pass as the fix, whenever something reached the game half done):
  1. write a function below with @need("<word>"): it gets the kind, the id, the row and the context, and returns
     (ok, one short line saying what is there or what is missing and how to fix it). Return None when the rule does
     not apply to this thing (a monster with no pose table has no poses to check).
  2. add "<word>" to the "needs" list of the kinds it applies to in things.schema.json.
  3. run `make things`. Fix what it finds, or the rule is wrong.
A new fact the rules need (a table, a folder) goes in context(), read once.
"""
import json
import os
import re
import sys

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
CONTENT = os.path.join(ROOT, "content")
UNITY = os.path.join(ROOT, "unity", "Assets", "Hollowtide")
SCHEMA = os.path.join(os.path.dirname(os.path.abspath(__file__)), "things.schema.json")
POSES_GAME = os.path.join(UNITY, "World", "Resources", "World", "Poses")
POSES_SOURCE = os.path.join(ROOT, "docs", "art", "enemies", "poses")

NEEDS = {}


def need(word):
    def register(fn):
        NEEDS[word] = fn
        return fn
    return register


def read(path):
    return open(path, errors="ignore").read() if os.path.exists(path) else ""


def table(name):
    path = os.path.join(CONTENT, name)
    return json.load(open(path)) if os.path.exists(path) else {}


def context():
    """Every fact the rules read, once."""
    unknown = os.path.join(UNITY, "UI", "Resources", "Icons", "unknown.png")
    looks_file = os.path.join(UNITY, "World", "Resources", "World", "Looks.json")
    looks_all = json.load(open(looks_file)) if os.path.exists(looks_file) else {}
    look_rows = looks_all.get("enemies", {})
    posed = {f[:-5]: json.load(open(os.path.join(POSES_GAME, f))) for f in os.listdir(POSES_GAME) if f.endswith(".json")} if os.path.isdir(POSES_GAME) else {}
    enemies = {k: v for k, v in table("enemies.json").items() if isinstance(v, dict) and not k.startswith("_")}
    cast = table("cast.json")
    return {
        "unknown": open(unknown, "rb").read() if os.path.exists(unknown) else None,
        "look_rows": look_rows,
        "look_sections": {s: looks_all.get(s, {}) for s in ("clips", "effects")},
        "building_looks": looks_all.get("buildings", {}),
        "unit_looks": looks_all.get("units", {}),
        "item_looks": looks_all.get("items", {}),
        "belt_shapes": looks_all.get("beltShapes", []),
        "posed": posed,
        "art": set(re.findall(r"^  - (\S+)$", read(os.path.join(UNITY, "World", "Resources", "World", "ArtTable.asset")), re.M)),
        "cast": cast,
        "sent": {k for k, v in cast.items() if isinstance(v, dict) and v},
        "advice_rows": [a for a in table("advice.json").get("advice", []) if isinstance(a, dict)],
        "advised": {a.get("enemy") for a in table("advice.json").get("advice", []) if isinstance(a, dict) and a.get("enemy")},
        "counters": table("counters.json").get("enemies", {}),
        "classes": {v.get("class") for v in enemies.values() if v.get("class")},
        "items": {k for k, v in table("items.json").items() if isinstance(v, dict)},
        "shots": looks_all.get("shots", {}),
        "calculator": calculator_roles(),
        "feel_files": feel_files(),
    }


def feel_files():
    """{model file name: [folders under Art/Feel holding it]}: the art table takes the first it meets, so two of one name there is
    a coin toss (Art/Feel over Art/Models is on purpose and not counted)."""
    feel = os.path.join(UNITY, "Art", "Feel")
    found = {}
    for here, _, files in os.walk(feel):
        for f in files:
            if f.endswith(".glb"):
                found.setdefault(f[:-4], []).append(os.path.relpath(here, feel))
    return found


def calculator_roles():
    """{(table, id): (role, missing)} from the economy calculator of THIS root's content (content/economy.py coverage), so a copy of the
    data is checked with its own calculator and rows."""
    import importlib.util
    path = os.path.join(CONTENT, "economy.py")
    if not os.path.exists(path):
        return None
    spec = importlib.util.spec_from_file_location("economy_of_this_root", path)
    E = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(E)
    rows = {n: table(n + ".json") for n in ("buildings", "items", "units", "nodes")}
    rows["given"] = E.given_items(CONTENT)
    return E.coverage(rows)


def projectiles_in(v):
    """Every "projectile" value in a row, at any depth (a tower names one per feed)."""
    out = set()
    if isinstance(v, dict):
        for k, x in v.items():
            if k == "projectile" and isinstance(x, str):
                out.add(x)
            out |= projectiles_in(x)
    elif isinstance(v, list):
        for x in v:
            out |= projectiles_in(x)
    return out


# ---- the rules ----

@need("values")
def values(kind, tid, row, spec, ctx):
    missing = [v for v in spec.get("values", []) if v not in row]
    return (not missing, "all set" if not missing else "not set in the row: " + ", ".join(missing))


@need("icon")
def icon(kind, tid, row, spec, ctx):
    path = os.path.join(ROOT, spec["icon"].format(id=tid))
    rel = os.path.relpath(path, ROOT)
    if not os.path.exists(path):
        return (False, f"no picture {rel} (make icons draws it)")
    if ctx["unknown"] and open(path, "rb").read() == ctx["unknown"]:
        return (False, "the '?' placeholder, not its own picture (make icons)")
    if not os.path.exists(path + ".meta"):
        return (False, f"{rel} has no .meta file beside it: Unity would import it with default settings")
    framed = framing(path)
    if framed:
        return (False, f"{rel}: {framed} (make icons frames on the drawn pixels)")
    return (True, rel)


def framing(path):
    """20 Nov (his review of the sheet: face portraits sat to the left, cut): the drawn pixels' box is centred across (within 6 percent
    of the picture's width) and touches neither the left nor the right edge. None when well framed, else what is wrong."""
    try:
        from PIL import Image
    except ImportError:
        return None
    im = Image.open(path).convert("RGBA")
    box = im.getchannel("A").point(lambda a: 255 if a > 40 else 0).getbbox()
    if not box:
        return "nothing drawn"
    w = im.width
    left, right = box[0], box[2]
    if left <= 1 or right >= w - 1:
        return "the drawing touches the " + ("left" if left <= 1 else "right") + " edge (cut)"
    off = ((left + right) / 2 - w / 2) / w
    if abs(off) > 0.06:
        return f"the drawing sits {abs(off) * 100:.0f} percent to the {'left' if off < 0 else 'right'} of the middle"
    return None


@need("steps")
def steps(kind, tid, row, spec, ctx):
    """20 Nov (design: the Upgrade button shows the next step's picture): every ladder step drawn by a model of its own has its icon,
    named as the screens read it (the step's model, else <kind>_<material>). A step with no model of its own is named, not failed."""
    tiers = row.get("tiers") or []
    if not tiers:
        return None
    icons = os.path.join(ROOT, "unity", "Assets", "Hollowtide", "UI", "Resources", "Icons", "Buildings")
    oak = (ctx["building_looks"].get(tid) or {}).get("oak")
    missing, own_none = [], []
    for st in tiers:
        model, material = st.get("model"), st.get("material")
        name = model or (f"{tid}_{material}" if material else None)
        if not name:
            continue
        drawn = model in ctx["art"] if model else (f"{tid}_{material}" in ctx["art"] or (oak and f"{oak}_{material}" in ctx["art"]))
        if not drawn:
            own_none.append(name)
        if not os.path.exists(os.path.join(icons, name + ".png")):   # 20 Nov (design): every step has its icon, own model or not
            missing.append(name)
    if missing:
        return (False, "no icon for the step " + ", ".join(missing) + " (make icons draws it)")
    return (True, "every step has its icon" + (f"; drawn with no model of its own: {', '.join(own_none)}" if own_none else ""))


def resolved_look(rows, tid):
    """A look row as the game reads it (LookTable, 23 Nov world 57590049): "like" copies another kind's row, its own words laid over it,
    a word set to null taken away. Returns (row or None, why it is wrong or None). A like row that types its own size is refused: the
    size of a like kind comes from the ratio of the two content sizes (LookTable.SizeShare), so a typed one would drift from content."""
    seen, chain, at = set(), [], tid
    while at in rows and at not in seen:
        seen.add(at)
        chain.append(rows[at])
        at = rows[at].get("like")
        if at is None:
            break
        if at not in rows:
            return None, f"its look row is \"like\" {at}, which has no look row"
    else:
        if at in seen:
            return None, f"its look rows are \"like\" each other in a loop ({' > '.join(seen)})"
    if not chain:
        return None, None
    own = chain[0]
    if own.get("like") and any(k in own for k in ("size", "scale")) or own.get("like") and any(k in (own.get("skinned") or {}) for k in ("size", "scale")):
        return None, f"its look row is like {own['like']} and also types its own size: drop it, the drawing takes the ratio of the content sizes"
    def over(onto, words):   # LookTable.Over: a block over a block word by word, null takes a word away
        for k, v in words.items():
            if v is None:
                onto.pop(k, None)
            elif isinstance(v, dict) and isinstance(onto.get(k), dict):
                onto[k] = dict(onto[k])
                over(onto[k], v)
            else:
                onto[k] = v
    out = {}
    for r in reversed(chain):
        over(out, r)
    return out, None


@need("look")
def look(kind, tid, row, spec, ctx):
    if kind == "unit":
        u = ctx["unit_looks"].get(tid)
        ok = bool(u and u.get("model") and u.get("attack"))
        return (ok, "its row in the look table (units): model and attack clip" if ok else "not drawn: give it a row with a model and an attack clip in Looks.json \"units\"")
    if kind == "item":
        # 26 Nov (card arrow-item-models: the fire and stun arrows reached the game with no row in Looks.json "items", so the
        # belts and the storehouse drew them as plain blocks): an item is drawn from its "items" row or a model file item_<id>.
        if tid in ctx["item_looks"]:
            return (True, "its row in the look table (items)")
        if "item_" + tid in ctx["art"]:
            return (True, f"the model file item_{tid} in the art table")
        return (False, f"drawn as a plain block on the belts: give it a row in Looks.json \"items\", or a model file called item_{tid} in the art table")
    if kind == "building":
        b = ctx["building_looks"].get(tid) or {}
        if b.get("hex") or b.get("made") or b.get("oak") in ctx["art"]:
            return (True, "its row in the look table (buildings)")
        if tid in ctx["art"]:
            return (True, "the model file of its own name in the art table")
        if "shape" in row:   # a belt: laid piece by piece by the belt renderer, from the table's beltShapes
            ok = bool(ctx["belt_shapes"])
            return (ok, "a belt: drawn by the belt renderer from Looks.json beltShapes" if ok else "a belt, but Looks.json has no beltShapes list")
        if row.get("group") is None or row.get("retired"):
            return None
        return (False, f"drawn as a plain block: give it a model file called {tid} in the art table, or a row in Looks.json \"buildings\" (hex, made or oak)")
    if tid in ctx["posed"] and "present" in ctx["posed"][tid]:
        return (True, "a pose table with a present block")
    row, why = resolved_look(ctx["look_rows"], tid)
    if why:
        return (False, why)
    like = ctx["look_rows"].get(tid, {}).get("like")
    if like:   # 23 Nov (world 8f13eb3e): "like" covers sounds and effects too, so a copied row says nothing and drifts from the parent
        same = [s for s in ("clips", "effects") if tid in ctx["look_sections"].get(s, {})
                and ctx["look_sections"][s][tid] == ctx["look_sections"][s].get(like)]
        if same:
            return (False, f"its {' and '.join(same)} row is a copy of {like}'s: take it out, \"like\" gives it (keep only words that differ)")
    if row and row.get("by") in ("crowd", "creature", "boss"):
        like = ctx["look_rows"].get(tid, {}).get("like")
        return (True, "its row in the look table (World/Looks.json): drawn by the " + row["by"] + " code" + (f", like {like}" if like else ""))
    return (False, "nothing draws it: give it a row in unity/Assets/Hollowtide/World/Resources/World/Looks.json, or a present block in its pose table")


@need("one_model")
def one_model(kind, tid, row, spec, ctx):
    """27 Nov (FTT-395: the new scaffold lumber camp went into Art/Feel/gatherers while the old one of the same name sat in
    Art/Feel/wood-set): each model file of a building, its own and its steps' (plank, stone, iron), is in Art/Feel once."""
    oak = (ctx["building_looks"].get(tid) or {}).get("oak") or tid
    names = [oak] + [f"{oak}_{m}" for m in ("plank", "stone", "iron")]
    twice = [f"{n} ({', '.join(ctx['feel_files'][n])})" for n in names if len(ctx["feel_files"].get(n, [])) > 1]
    if twice:
        return (False, "two model files of one name in Art/Feel, the game picks one by chance: " + "; ".join(twice) + " (retire the old one with retire.py)")
    return (True, "each of its model files is in Art/Feel once at most")


@need("model")
def model(kind, tid, row, spec, ctx):
    if tid not in ctx["posed"]:
        return None
    return (tid in ctx["art"], "its model is in the art table" if tid in ctx["art"] else f"it has a pose table but no model called {tid} in the art table (a build refills it)")


@need("poses")
def poses(kind, tid, row, spec, ctx):
    if tid not in ctx["posed"]:
        return None
    a, b = os.path.join(POSES_SOURCE, tid + ".json"), os.path.join(POSES_GAME, tid + ".json")
    if not os.path.exists(a):
        return (False, "the game has its pose table but the source in docs/art/enemies/poses is missing")
    same = open(a, "rb").read() == open(b, "rb").read()
    return (same, "source and game copy of its pose table are the same" if same else "its pose table differs between docs/art/enemies/poses and the game's copy")


@need("cast")
def cast(kind, tid, row, spec, ctx):
    return (tid in ctx["cast"], "row in cast.json" if tid in ctx["cast"] else "no row in content/cast.json: run python3 -I content/cast.py")


@need("name")
def name(kind, tid, row, spec, ctx):
    """23 Nov (map, after the baby runner and the blue archer came in by thing-import): a copied row keeps its parent's shown name,
    plural and texts, and nothing said so. Two things of one table never share a shown name or plural."""
    rows = {k: v for k, v in table(spec["table"]).items() if isinstance(v, dict) and not k.startswith("_") and k != tid
            and k not in spec.get("skip", []) and not v.get("retired")}
    same = [f"{field} \"{row[field]}\" is also {k}'s" for field in ("displayName", "name", "plural") if str(row.get(field, "")).strip()
            for k, v in rows.items() if str(v.get(field, "")).strip().lower() == str(row[field]).strip().lower()]
    if not (row.get("displayName") or row.get("name")):
        return None
    return (not same, "its shown name is its own" if not same else "; ".join(same) + " (a copied row: write its own name, plural and texts)")


@need("advice")
def advice(kind, tid, row, spec, ctx):
    """23 Nov (map): content/check.py refuses a monster a map sends with no advice line, and make thing did not list it."""
    if tid not in ctx["sent"]:
        return None
    if tid not in ctx["advised"]:
        return (False, f"no advice line: add {{\"when\": \"first_seen\", \"enemy\": \"{tid}\", ...}} to content/advice.json (its counter, for the first night it comes)")
    # 23 Nov (audit of the Red archer rename): the first_seen line still said "Bone archers"; it must use the shown name of today.
    names = [str(row.get(f, "")).strip().lower() for f in ("displayName", "plural") if str(row.get(f, "")).strip()]
    lines = [a.get("line", "") for a in ctx["advice_rows"] if a.get("when") == "first_seen" and a.get("enemy") == tid]
    stale = [l for l in lines if names and not any(n in l.lower() for n in names)]
    return (not stale, "an advice line for when it is first seen, naming it as shown" if not stale
            else f"its first_seen advice line does not use its shown name ({row.get('displayName')}): \"{stale[0][:60]}...\" (renamed, and the text kept the old name?)")


@need("abilities")
def abilities(kind, tid, row, spec, ctx):
    """23 Nov (map, after the blue archer burned walls in his game): thing-import copied the red archer's fire arrows into the blue one
    and nothing said so, while its text said walls only. A row that sets an ability field (things.schema.json "abilities") must name it
    in its special, specialName or what, with one of that field's words: a copied ability that nobody meant then shows as a NO."""
    table = {k: v for k, v in spec.get("abilities", {}).items() if not k.startswith("_")}
    text = " ".join(str(row.get(f, "")) for f in ("special", "specialName", "what")).lower()
    silent = [f for f, words in table.items() if row.get(f) and not any(w in text for w in words)]
    return (not silent, "every ability it has is in its text" if not silent
            else "; ".join(f"{f} is set but its special says nothing of it (words: {', '.join(table[f][:3])})" for f in silent)
            + " (copied from a parent by thing-import? take the field out, or say it in the special)")


@need("wave")
def wave(kind, tid, row, spec, ctx):
    if tid in ctx["sent"]:
        if tid in spec.get("unused", {}):
            # a note, not a refusal: the map's cast commit and the schema line belong to two owners, so a refusal would block the map
            return (True, "a playable map sends it (things.schema.json still names it under \"unused\": that line is stale, ask shift-audit to take it out)")
        return (True, "a playable map sends it")
    why = spec.get("unused", {}).get(tid)
    return (why is not None, "no map sends it, on purpose: " + why if why else "no playable map sends it: add it to a wave, or name it under \"unused\" in things.schema.json with the reason")


@need("counters")
def counters(kind, tid, row, spec, ctx):
    return (tid in ctx["counters"], "row in counters.json" if tid in ctx["counters"] else "no row in content/counters.json (its best tower, for the Book)")


@need("class")
def klass(kind, tid, row, spec, ctx):
    answered = set()
    for b in table("buildings.json").values():
        if isinstance(b, dict):
            answered |= set((b.get("vs") or {}).keys())
    c = row.get("class")
    return (c in answered, f"class {c}, which a tower has a damage number for" if c in answered else f"class {c}: no tower's \"vs\" names it (a typo, or a new class no tower answers)")


@need("vs")
def vs(kind, tid, row, spec, ctx):
    if not row.get("vs"):
        return None
    wrong = [c for c in row["vs"] if c not in ctx["classes"]]
    return (not wrong, "its damage numbers name real monster classes" if not wrong else "its \"vs\" names classes no monster has: " + ", ".join(wrong))


OPPOSITE = {"north": "south", "south": "north", "east": "west", "west": "east"}


@need("belt_ports")
def belt_ports(kind, tid, row, spec, ctx):
    """28 Nov, FTT-373 (his rule 27 Nov, docs/DESIGN.md: buildings and belts are one system; one entry tile and one exit tile, one belt
    wide, straight across): a row that names its belt sides ("in", "out") has each port on a tile edge where a straight belt meets it.
    Its footprint is whole tiles ("tiles" across, "depth" along, so its edges lie on the grid), "in" names one side and "out" the side
    straight across, and "port" (which tile of the entry side, from 0) is a tile of that side; the rules quietly move a port past the
    end, so the row would not say where it is. A row with "doorTiles" places its doors itself.
    29 Nov, FTT-503 (his answer to FTT-500, "one door per good": a refiner always blocked its input, and with one door a full belt of
    one good starves the other): a maker may name up to one entry side per input good its recipes take (the forge: ore and coal, two),
    never its exit side; the exit lies straight across from one of its entries."""
    if "in" not in row and "out" not in row:
        if row.get("kind") == "refiner":   # shift-audit's question: a refiner that names no sides would take a belt anywhere
            return False, 'a refiner names no belt sides: give it "in" and "out" (one entry, the exit straight across)'
        return None
    wrong = []
    tiles = row.get("tiles", 1)
    depth = row.get("depth") or tiles
    for word, size in (("tiles", tiles), ("depth", depth)):
        if not isinstance(size, (int, float)) or size < 1 or size != int(size):
            wrong.append(f'"{word}" {size} is not a whole number of tiles, so its belt edges fall between tiles')
    ins, outs = ([v] if isinstance(v, str) else list(v or []) for v in (row.get("in"), row.get("out")))
    unknown = [s for s in ins + outs if s not in OPPOSITE]
    if unknown:
        wrong.append("unknown side " + ", ".join(map(str, unknown)))
    elif "doorTiles" not in row:
        goods = len({g for r in row.get("recipes") or [] for g in (r.get("in") or {})}) or 1
        if not 1 <= len(ins) <= goods or len(set(ins)) != len(ins):
            wrong.append(f'"in" names {len(ins)} sides, one entry side per input good is the rule ({goods} goods)')
        elif set(outs) & set(ins):
            wrong.append(f'"out" {"/".join(outs)} is also an entry side')
        elif outs and (len(outs) != 1 or outs[0] not in {OPPOSITE[s] for s in ins}):
            wrong.append(f'"out" {"/".join(outs)} is not straight across from an entry ({"/".join(OPPOSITE[s] for s in ins)})')
        port = row.get("port")
        for side in ins:
            span = tiles if side in ("north", "south") else depth
            if port is not None and (not isinstance(port, int) or not 0 <= port < span):
                wrong.append(f'"port" {port} is not a tile of its {side} side (0 to {int(span) - 1})')
    if wrong:
        return False, "belt ports off the grid: " + "; ".join(wrong)
    where = f'entry {"/".join(ins)}' + (f', exit {"/".join(outs)} straight across' if outs else "")
    return True, f"belt ports line up ({where}, {tiles} by {depth} tiles)"


@need("cost")
def cost(kind, tid, row, spec, ctx):
    priced = {}
    for key in ("cost", "stoneUpgradeCost", "ironUpgradeCost"):
        priced.update(row.get(key) or {})
    for tier in row.get("tiers") or []:
        priced.update(tier.get("price") or {})
    if not priced:
        return None
    wrong = [i for i in priced if i not in ctx["items"]]
    return (not wrong, "priced in items that exist" if not wrong else "its price names items that do not exist: " + ", ".join(wrong))


@need("shot")
def shot(kind, tid, row, spec, ctx):
    """23 Nov (the white ball, world 01e7b06e): the rules gave a row that shoots over walls a shot named in code ("boneArrow"), so
    no rule saw it had no look and it drew as a plain white ball from 8 Nov. Core dropped that default (27ec1b77); the row names its
    shot ("projectile"), and the "shots" rule then demands its look row."""
    if not row.get("shootsOverWalls"):
        return None
    return (bool(row.get("projectile")), f"shoots over walls with its \"{row.get('projectile')}\" shot" if row.get("projectile")
            else "shoots over walls but names no shot: write \"projectile\" in its row (and a Looks.json \"shots\" row for it)")


@need("shots")
def shots(kind, tid, row, spec, ctx):
    """21 Nov (world, after moving projectile looks into Looks.json "shots", e1535394): a projectile with no shots row draws as a
    plain ball and only says so in the stand-ins log. Every projectile a row names has its look row."""
    named = projectiles_in(row)
    if not named:
        return None
    missing = sorted(p for p in named if p not in ctx["shots"])
    return (not missing, "its projectiles have a look row (Looks.json shots)" if not missing else "no row in unity/Assets/Hollowtide/World/Resources/World/Looks.json \"shots\" for: " + ", ".join(missing) + " (it would draw as a plain ball)")


@need("calculator")
def calculator(kind, tid, row, spec, ctx):
    """27 Nov (his words: adding one new building must make it visible to the calculator; if no prediction can be worked out from its row,
    say what is missing): the economy calculator (content/economy.py ROLES) reads a role from the row's own words."""
    if ctx["calculator"] is None:
        return (False, "no content/economy.py beside the content: the calculator cannot read the row")
    role, missing = ctx["calculator"].get((spec["table"][:-5], tid), ("", "the calculator does not read this table"))
    return (not missing, f"the calculator reads it as: {role}" if not missing else missing)


# ---- running them ----

def everything():
    """[(kind, id, [(need, ok, detail)])] for every thing of every kind in the schema."""
    schema = json.load(open(SCHEMA))
    ctx = context()
    out = []
    for kind, spec in schema.items():
        if kind.startswith("_"):
            continue
        for tid, row in table(spec["table"]).items():
            if not isinstance(row, dict) or tid.startswith("_") or tid in spec.get("skip", []) or row.get("retired"):
                continue
            checks = []
            for word in spec.get("needs", []):
                if word not in NEEDS:
                    checks.append((word, False, f"things.schema.json asks for \"{word}\" but things_check.py has no rule of that name"))
                    continue
                result = NEEDS[word](kind, tid, row, spec, ctx)
                if result is not None:
                    checks.append((word, result[0], result[1]))
            out.append((kind, tid, checks))
    return out


def problems():
    """One short line per incomplete thing."""
    lines = []
    for kind, tid, checks in everything():
        bad = [f"{what}: {detail}" for what, ok, detail in checks if not ok]
        if bad:
            lines.append(f"{kind} {tid}: " + "; ".join(bad))
    return lines


def main():
    if "--id" in sys.argv:
        want = sys.argv[sys.argv.index("--id") + 1]
        found = [(k, t, c) for k, t, c in everything() if t == want]
        if not found:
            print(f"{want}: no row yet. Add \"{want}\": {{}} to the table of its kind in content/ (enemies.json, buildings.json, units.json, items.json), then run this again: it lists what to fill.")
            return 1
        for kind, tid, checks in found:
            print(f"{kind} {tid}")
            for what, ok, detail in checks:
                print(f"  {'yes' if ok else 'NO '}  {what}: {detail}")
        return 0 if all(ok for _, _, c in found for _, ok, _ in c) else 1
    if "--table" in sys.argv:
        for kind, tid, checks in everything():
            print(f"{kind:9}{tid:22}" + "  ".join(f"{what} {'yes' if ok else 'NO'}" for what, ok, _ in checks))
        return 0
    lines = problems()
    if not lines:
        print(f"things ok: {len(everything())} things complete")
        return 0
    print(f"things: {len(lines)} incomplete")
    for l in lines[:12]:
        print("  " + l[:240])
    if len(lines) > 12:
        print(f"  ... and {len(lines) - 12} more")
    return 1


if __name__ == "__main__":
    sys.exit(main())
