"""The one reader of an enemy row's summons for the Python tools (the rules read them in sim/Game/Content.SummonAtLife.cs).

A row calls others in one of three lists:
- "summons" with "summonEverySeconds": one entry each time the clock runs out, in order, once each.
- "summonsAtLife" (rules 139): [{"lifeBelow": 0.75, "summons": [...]}, ...], highest share first. Each step's entries come once,
  the first time the caller's life is at or under that share of its full life. Example: the necromancer calls two bone hounds at
  three quarters of its life.
- "summonsWhenIdle" (rules 139): {"everySeconds": 1, "summons": [...]}: the whole list each everySeconds while no blow of its own is ready.

An entry is a monster's name, or {"enemy": name, "life": x, "damage": x, "speed": x} with all three written (a number
the rules need is on its row, his rule of 25 Nov). Each coefficient multiplies what the summoned monster gets from its
own row on that night; 1 keeps the row's number. A plain name comes out exactly as a wave one would.

Example: {"enemy": "rift_ox", "life": 0.5, "damage": 1, "speed": 1} is a rift ox with half the life a wave ox has that night.
"""

COEFFICIENTS = ("life", "damage", "speed")


def _lists(row):
    """(label, list) for each summons list of the row, in the order the rules read them."""
    out = []
    if "summons" in row:
        out.append(("summons", row.get("summons") or []))
    for i, step in enumerate(row.get("summonsAtLife", []) or [], 1):
        label = f"summonsAtLife step {i}"
        out.append((label, step.get("summons", []) if isinstance(step, dict) else []))
    idle = row.get("summonsWhenIdle")
    if isinstance(idle, dict):
        out.append(("summonsWhenIdle", idle.get("summons", [])))
    return out


def entries(row):
    """(name, life, damage, speed) for each monster an enemy row calls, every list, in order."""
    out = []
    for _, entries_ in _lists(row):
        for entry in entries_:
            if isinstance(entry, dict):
                out.append((entry.get("enemy"),) + tuple(entry.get(c, 1) for c in COEFFICIENTS))
            else:
                out.append((entry, 1, 1, 1))
    return out


def names(row):
    """The monster names an enemy row calls, every list, in order."""
    return [e[0] for e in entries(row)]


def _entry_problems(where_list, entries_, enemies):
    errors = []
    for i, entry in enumerate(entries_, 1):
        where = f"{where_list} entry {i}"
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
    return errors


def problems(ename, row, enemies):
    """Plain sentences, one per bad summons word of this row ([] when all is well)."""
    errors = []
    for label, entries_ in _lists(row):
        errors += _entry_problems(f"{ename}: {label}", entries_, enemies)
    if "summons" in row and not row.get("summonEverySeconds", 0) > 0:
        errors.append(f"{ename}: summons without summonEverySeconds")
    if "summonsAtLife" in row:
        if "summons" in row or "summonEverySeconds" in row:
            errors.append(f"{ename}: summonsAtLife and summons (by the clock) cannot both be written")
        last = 1.0
        for i, step in enumerate(row.get("summonsAtLife") or [], 1):
            if not isinstance(step, dict) or not isinstance(step.get("summons"), list):
                errors.append(f"{ename}: summonsAtLife step {i} must be {{\"lifeBelow\": share, \"summons\": [...]}}")
                continue
            below = step.get("lifeBelow")
            if isinstance(below, bool) or not isinstance(below, (int, float)):
                errors.append(f"{ename}: summonsAtLife step {i}: lifeBelow must be a number, not {below!r}")
            elif not 0 < below < last:
                errors.append(f"{ename}: summonsAtLife step {i}: lifeBelow {below} must be above 0 and under {last} (highest first)")
            else:
                last = below
    idle = row.get("summonsWhenIdle")
    if idle is not None:
        if not isinstance(idle, dict) or not isinstance(idle.get("summons"), list):
            errors.append(f"{ename}: summonsWhenIdle must be {{\"everySeconds\": seconds, \"summons\": [...]}}")
        else:
            every = idle.get("everySeconds")
            if isinstance(every, bool) or not isinstance(every, (int, float)) or every <= 0:
                errors.append(f"{ename}: summonsWhenIdle everySeconds must be a number above 0, not {every!r}")
    return errors
