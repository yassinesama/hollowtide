"""FTT-503 (his answer on FTT-500: "one door per good"): a maker that takes N kinds of thing at once needs at least N doors to take them in.

Why: since rules 157 a refiner blocks. A thing it cannot take now (its own input while full) waits on the belt in front of it. With one
door and two goods on one belt, a full stone hopper holds up the wood behind it and the arrow maker crafts nothing (scene fletcherline,
0 crafted in 300 s). One door per good on different sides means each good has its own belt, so a full one never starves the other.

A row's "in" is a side word or a list of side words (sim/Game/Content.Buildings.cs SideBits). One door is one side. A row with no "in"
takes belts on every side and is not checked here.
"""


def doors_of(row):
    """The number of doors a row has: its "in" sides, or None when the row has no "in" (every side)."""
    got = row.get("in")
    if got is None:
        return None
    return 1 if isinstance(got, str) else len(got)


def goods_at_once(row):
    """The most kinds of thing one recipe of this row takes in together (the arrow maker: wood and a mineral, 2)."""
    return max((len(r.get("in", {})) for r in row.get("recipes", [])), default=0)


def problems(rows):
    """One line for each refiner row that has fewer doors than the goods one of its recipes takes in at once."""
    errors = []
    for name, row in rows.items():
        if row.get("kind") != "refiner":
            continue
        doors, goods = doors_of(row), goods_at_once(row)
        if doors is not None and doors < goods:
            errors.append(f"{name}: a recipe takes {goods} goods in at once but \"in\" names {doors} side(s); one door per good "
                          f"(rules 157: a full input blocks the belt, so goods sharing a door starve each other)")
    return errors


def garrison_fits(rows):
    """29 Nov (FTT-517): a barracks pays a soldier from what it holds, at most its "inputCap" (else "hopperMax") of an item. A soldier
    costing more than that never trains (the archer at 30 wood in a 20 wood barracks). One line for each such soldier."""
    errors = []
    for name, row in rows.items():
        cap = row.get("inputCap", row.get("hopperMax"))
        for g in row.get("garrison", []) if cap is not None else []:
            for item, n in g.get("in", {}).items():
                if n > cap:
                    errors.append(f"{name}: a {g.get('unit')} costs {n} {item} but the barracks holds at most {cap} of it; it can never train")
    return errors
