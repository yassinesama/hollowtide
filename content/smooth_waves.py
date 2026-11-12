"""Smooths a list of nights so each night's weight grows by the same factor, night 1 and the last night kept as they are.

A night's weight is its enemy count times its strength (nightlyStrength to the power of night minus 1), the same number
the checker's wave table prints. Every row of a night is scaled by the same factor, so who comes each night stays the same;
only how many changes. Bosses are not counted and not changed.

Used by hand_maps.py for valley and mountain hold. Run as a script, it smooths waves.json and the ring 0 nights in
rings.json in place, one night per line as they are written:
python3 -I content/smooth_waves.py
"""
import json
import math
import os
import re

MAX_STEP = 1.5   # what the curve aims for; the checker fails a step above 1.6


def count(night, rifts):
    return sum(r.get("count", 0) for r in night.get("perRift", [])) * rifts + sum(r.get("count", 0) for r in night.get("total", []))


def smooth(nights, strength=1.0, rifts=1):
    """The nights with counts scaled onto an even curve from the first night's weight to the last's. Returns new dicts."""
    out = [json.loads(json.dumps(n)) for n in nights]
    if len(out) < 3:
        return out
    first, last = out[0], out[-1]
    w0 = count(first, rifts) * strength ** (first["night"] - 1)
    w1 = count(last, rifts) * strength ** (last["night"] - 1)
    span = last["night"] - first["night"]
    step = (w1 / w0) ** (1 / span)
    for night in out[1:-1]:
        n = night["night"]
        have = count(night, rifts) * strength ** (n - 1)
        want = w0 * step ** (n - first["night"])
        k = want / have
        for key in ("perRift", "total"):
            for row in night.get(key, []):
                row["count"] = max(1, int(round(row["count"] * k)))
    return out


def rewrite(path, nights_of, rifts):
    """Smooth the nights in one file, rewriting only the one line each night sits on."""
    with open(path) as f:
        text = f.read()
    nights = nights_of(json.loads(text))
    strength = 1.0
    new = smooth(nights, strength, rifts)
    for old, fresh in zip(nights, new):
        if old == fresh:
            continue
        line = re.search(r'\{"night": %d, [^\n]*?\}(?=,?\n)' % old["night"], text)
        if not line or json.loads(line.group(0)) != old:
            raise SystemExit(f"{path}: night {old['night']} is not on one line as written")
        text = text[:line.start()] + json.dumps(fresh) + text[line.end():]
    with open(path, "w") as f:
        f.write(text)
    print(f"smoothed {path}: step {smooth_step(new, strength, rifts):.3f}")


def smooth_step(nights, strength, rifts):
    w = [count(n, rifts) * strength ** (n["night"] - 1) for n in nights]
    return max(b / a for a, b in zip(w, w[1:]) if a)


if __name__ == "__main__":
    here = os.path.dirname(os.path.abspath(__file__))
    # waves.json plays on the generated maps and first, which have two rifts; ring 0 nights the same maps at ring 0.
    rewrite(os.path.join(here, "waves.json"), lambda j: j["nights"], rifts=2)
    rewrite(os.path.join(here, "rings.json"), lambda j: j["0"]["waves"]["nights"], rifts=2)
