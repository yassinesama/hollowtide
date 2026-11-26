"""The one reader of an enemy row's "summons" list for the Python tools (the rules read it in sim/Game/Content.cs).

An entry is a monster's name, or {"enemy": name, "life": x, "damage": x, "speed": x} with all three written (a number
the rules need is on its row, his rule of 25 Nov). Each coefficient multiplies what the summoned monster gets from its
own row on that night; 1 keeps the row's number. A plain name comes out exactly as a wave one would.

Example: {"enemy": "rift_ox", "life": 0.5, "damage": 1, "speed": 1} is a rift ox with half the life a wave ox has that night.
"""

COEFFICIENTS = ("life", "damage", "speed")


def entries(row):
    """(name, life, damage, speed) for each summons of an enemy row, in order."""
    out = []
    for entry in row.get("summons", []):
        if isinstance(entry, dict):
            out.append((entry.get("enemy"),) + tuple(entry.get(c, 1) for c in COEFFICIENTS))
        else:
            out.append((entry, 1, 1, 1))
    return out


def names(row):
    """The monster names an enemy row summons, in order."""
    return [e[0] for e in entries(row)]


def problems(ename, row, enemies):
    """Plain sentences, one per bad summons entry of this row ([] when all is well)."""
    errors = []
    for i, entry in enumerate(row.get("summons", []), 1):
        where = f"{ename}: summons entry {i}"
        if isinstance(entry, dict):
            name = entry.get("enemy")
            extra = sorted(set(entry) - {"enemy"} - set(COEFFICIENTS))
            if extra:
                errors.append(f"{where} has words the game does not read: {', '.join(extra)} (only enemy, life, damage, speed)")
            for c in COEFFICIENTS:
                v = entry.get(c)
                if v is None:
                    errors.append(f"{where} ({name}): {c} is missing (write 1 to keep its row's {c})")
                elif isinstance(v, bool) or not isinstance(v, (int, float)):
                    errors.append(f"{where} ({name}): {c} must be a number, not {v!r}")
                elif v <= 0:
                    errors.append(f"{where} ({name}): {c} must be above 0, not {v}")
        elif isinstance(entry, str):
            name = entry
        else:
            errors.append(f"{where} must be a monster name or {{\"enemy\": ..., \"life\": ...}}, not {entry!r}")
            continue
        if name not in enemies:
            errors.append(f"{where}: unknown monster {name!r}")
    if "summons" in row and not row.get("summonEverySeconds", 0) > 0:
        errors.append(f"{ename}: summons without summonEverySeconds")
    return errors
