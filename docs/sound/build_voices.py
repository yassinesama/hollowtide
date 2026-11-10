"""Build docs/sound/voices.html: candidate voices for the knight, archer, pyromancer and hero (10 Nov 2026).

Usage: build_voices.py <folder of lines spoken by speak.py>
Each row is one unit. Card 0 is what the game has now (shift-feel's lines, made with the Mac's own speech, in
unity/.../Art/Feel/Resources/Voices). Cards 1 to 3 are voices A to C of voice_lines.json, spoken by Kokoro
(Apache 2.0), then given here a pitch change, the silence trimmed and a small room so they sit in the world.
Yassine picks one card per unit. A row shows a game moment clip once shift-feel's clip is in docs/sound/moments.
"""
import json
import pathlib
import sys

import numpy as np

import build_choices as bc
from measure_steps import load

SPOKEN = pathlib.Path(sys.argv[1])
FEEL = bc.HERE.parents[1] / "unity/Assets/Hollowtide/Art/Feel/Resources/Voices"
SPEC = json.loads((bc.HERE / "voice_lines.json").read_text())
RATE = 44100
APACHE = ("Apache 2.0: free to use in the game, credit line in CREDITS.md", "Apache 2.0")
APPLE = ("Apple's licence lets the Mac's voices be used for personal, non-commercial projects only, so this card is a risk for a public release", "Apple, risky")
PICKED = {"K": (1,), "A": (3,), "Y": (1,), "H": (1,), "S": (0, 1, 2), "U": (0,)}   # Yassine, 10 Nov 2026; cut into the game by build_voice_picks.py
UNITS = [("K", "knight", "The knight"), ("A", "archer", "The archer"), ("Y", "pyromancer", "The pyromancer"), ("H", "hero", "The hero")]
MOMENTS = {   # group: (game moment clip from shift-feel in docs/sound/moments, second the line starts); a row shows it only once the file is there
    "K": ("voice_knight.webm", 0.2),
    "A": ("voice_archer.webm", 0.2),
    "Y": ("voice_pyromancer.webm", 0.2),
    "H": ("voice_hero.webm", 0.2),
}


def tidy(x, quiet=0.01):
    """Trim the silence at both ends, keep 20 ms before the first sound, fade the last 30 ms."""
    loud = np.flatnonzero(np.abs(x) > quiet * np.max(np.abs(x)))
    x = x[max(0, loud[0] - 882): loud[-1] + 2205].copy()
    n = min(len(x), 1323)
    x[-n:] *= np.linspace(1, 0, n)
    return x


def pitch(x, semitones):
    """Lower or raise the voice by playing it slower or faster (it also gets a little longer or shorter)."""
    if not semitones:
        return x
    f = 2 ** (semitones / 12)
    return np.interp(np.arange(0, len(x) - 1, f), np.arange(len(x)), x).astype(np.float32)


def room(x, seed, wet=0.12, seconds=0.25):
    """A small room: the line plus a soft tail of its own echoes, so it does not sound dry like a phone."""
    rng = np.random.default_rng(seed)
    n = int(seconds * RATE)
    tail = rng.standard_normal(n).astype(np.float32) * np.exp(-np.linspace(0, 7, n)).astype(np.float32)
    tail /= np.sqrt(np.sum(tail ** 2))
    out = np.concatenate([x, np.zeros(n, np.float32)])
    echo = np.convolve(x, tail).astype(np.float32)
    out[: len(echo)] += wet * echo
    return out


def lines(unit):
    u = SPEC["units"][unit]
    return " / ".join(f"{m}: " + ", ".join(f'"{t}"' for t in u["lines"][m]) for m in SPEC["moments"])


def page():
    groups = []
    for key, unit, title in UNITS:
        u = SPEC["units"][unit]
        now = sorted(FEEL.glob(f"{unit}_*.wav"))
        cards = [dict(name="In the game now", line="shift-feel's lines, the Mac's own speech", made=[tidy(load(f)) for f in now], raw=False,
                      source="the Mac's say command, made by shift-feel's make_voices.sh, for comparison; its words differ a little from the cards beside it", licence=APPLE)]
        for n, (letter, v) in enumerate(u["voices"].items()):
            takes = [room(pitch(tidy(load(SPOKEN / f"{unit}_{letter}_{m}_{i}.wav")), v["pitch"]), n + 7 * i)
                     for m in SPEC["moments"] for i in range(1, len(u["lines"][m]) + 1)]
            cards.append(dict(name=f"Voice {letter}", line=v["words"], made=takes, source=f"Kokoro speech model, speaker {v['speaker']}, speed {v['speed']}, pitch {v['pitch']:+d} semitones, a small room added here", licence=APACHE,
                              note=f"Six lines: {lines(unit)}."))
        for k in PICKED.get(key, ()):
            cards[k]["line"] += " (picked)"
        groups.append((key, f"{title}: {lines(unit)}", cards))
    alerts = SPEC.get("alerts")
    if alerts:
        unit, letter = alerts["voice"]["unit"], alerts["voice"]["letter"]
        v = SPEC["units"][unit]["voices"][letter]
        for key, kind, title in (("S", "spotted", "Hero alert when enemies are first seen (Alert.EnemySpotted)"), ("U", "under_attack", "Hero alert when something of ours is hit (Alert.UnderAttack)")):
            cards = [dict(name=f'"{line}"', line=f"The hero's picked voice ({letter} of the hero row)", made=[room(pitch(tidy(load(SPOKEN / f"alert_{kind}_{n}.wav")), v["pitch"]), 30 + n)],
                          source=f"Kokoro speech model, speaker {v['speaker']}, speed {v['speed']}, pitch {v['pitch']:+d} semitones, a small room added here", licence=APACHE)
                     for n, line in enumerate(alerts["lines"][kind], 1)]
            for k in PICKED.get(key, ()):
                cards[k]["line"] += " (picked)"
            groups.append((key, f"{title}: pick one or more lines; the game picks among the picked ones", cards))
    sub = ("Picked on 10 Nov: K1 A3 Y1 H1, now in the game. New at the bottom: rows S and U, the hero's alert calls in his picked voice; pick the lines you like. Once plays one line at random, Three lines plays three in a row like a few clicks in the game. "
           "Card 0 is what the game has now, made with the Mac's speech; Apple only allows that for personal, non-commercial use, so it is a risk for the public jam release. "
           "Cards 1 to 3 are made with Kokoro, a free speech model (Apache 2.0) that a game may ship. The words can change too: say which, they are remade in a minute. "
           "The page was made without listening; the words on the cards describe the speaker. Hover or tap a name for the source.")
    then = [
        ("Licence", "Kokoro and its voices are Apache 2.0: free in the game with a credit line. The Mac's own voices are not meant for a public game."),
        ("When they speak", "Select, move order and attack order, once per order, not once per unit: ten archers ordered at once say one line."),
        ("Words", "One or two words, medieval and simple. Any line can be swapped before the pick is cut into game files."),
    ]
    moments = {g: (f"moments/{name}", at) for g, (name, at) in MOMENTS.items() if (bc.HERE / "moments" / name).exists()}
    run = {"label": "Three lines", "count": 3, "gap": 1.4, "loose": 0.2, "jitter": 0}
    return dict(title="Unit voices", sub=sub, seconds=2.0, fade=0.05, then=then, groups=groups, moments=moments, run=run)


def main():
    bc.build(page(), "voices.html")


if __name__ == "__main__":
    main()
