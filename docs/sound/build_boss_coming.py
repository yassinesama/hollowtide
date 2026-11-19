#!/usr/bin/env python3
"""The boss warning at dusk (19 Nov 2026, Yassine via game design: a boss alert that tells the player to get ready).
Sim sends BossComing (149, sim 8de1285d) at the dusk before a boss night, with the boss's kind; world plays row
BossComing.<boss> heard everywhere, else plain BossComing. Game design's ask: "something big is coming", the boss's own
roar far off and quiet, a low ominous note under it, never on the dusk horn or the full moon howl.

Builds docs/sound/boss-coming.html: the sting made and found side by side, alone, in a plain dusk (horn, then the
sting) and in a full moon dusk (horn, howl, then the sting); and with "write" writes the stand-in pick for every boss:
boss_coming.ogg (the plain boss roar, for the bosses with no roar of their own) and boss_coming_<boss>.ogg.

Timing: the rows wait DELAY seconds after dusk. The dusk horn sounds to 3.1 s, the howl starts at 3 s and sounds to at
most 7.0 s more (measured on moon_howl_2), so 10.5 s clears both.

Usage: build_boss_coming.py <download folder> [write]
The download folder is fetch_oga.py with these CC0 OpenGameArt packs, credited in CREDITS.md:
their-coming-generic-horn-sound (StumpyStrust), a-kinda-cool-sound-effect (Spring Spring), droning-sound-effects
(bretbernhoft). Nobody has listened yet: the page plays nothing until he presses play.
"""
import pathlib
import sys

import numpy as np

import build_choices as bc
from build_steps import even, report, write_clip
from build_wall_hits import mix, speed, start
from measure_steps import RATE, load

DL = pathlib.Path(sys.argv[1])
AUDIO = pathlib.Path(__file__).resolve().parents[2] / "unity/Assets/Hollowtide/Art/Audio"
LEVEL = -16       # far and quiet: under the -12 dB howl and boss roars, clear over a calm dusk
DELAY = 10.5      # seconds after dusk: past the horn and the longest howl (worked out above)
SECONDS = 4.5
NOTE = 0.1        # the low note's share: about 4 dB under the far roar (measured), so the roar leads and the note is felt under it
STAND_IN = 0      # my pick until he chooses: made card A0
ROARS = {"skull_colossus": "roar_skull_colossus.ogg", "bone_dragon": "roar_bone_dragon.ogg",
         "rift_ox": "roar_rift_ox.ogg", "bone_hound": "roar_bone_hound.ogg", None: "boss_roar.ogg"}   # None: every other boss
SHOW = "skull_colossus"   # the boss the style cards use
CC0 = bc.CC0
MADE = ("Made here", "made here")


def t_of(seconds):
    return np.arange(int(seconds * RATE)) / RATE


def fade_end(x, fade=0.3):
    x = x.copy()
    n = min(int(fade * RATE), len(x))
    x[-n:] *= np.linspace(1, 0, n)
    return x


def lowpass(x, cut):
    """Take the highs out above cut Hz, softly: what a sound loses on its way across a valley."""
    n = len(x)
    f = np.fft.rfftfreq(n, 1 / RATE)
    g = 1 / (1 + (f / cut) ** 4)
    return np.fft.irfft(np.fft.rfft(x) * g, n).astype(np.float32)


def tail(x, seed, seconds=1.6, wet=0.5):
    """A long open-air tail: the roar heard from far away is mostly its own echo."""
    rng = np.random.default_rng(seed)
    n = int(seconds * RATE)
    t = rng.standard_normal(n).astype(np.float32) * np.exp(-np.linspace(0, 6, n)).astype(np.float32)
    t /= np.sqrt(np.sum(t ** 2))
    out = np.concatenate([x, np.zeros(n, np.float32)])
    out[:len(x) + n - 1] += wet * np.convolve(x, t).astype(np.float32)
    return out


def far(roar, seed, cut=1400, slow=0.85):
    """The boss's roar far off: slower and deeper, the highs gone, a long tail. Cut at 1400 Hz, not lower: at 700 Hz most of
    it sat under what a laptop or phone speaker plays (measured 19 Nov)."""
    return tail(lowpass(speed(start(roar), slow), cut), seed)


def low_note(seconds, f=46.25, swell=0.4):
    """A low ominous note (F sharp an octave and a half under the bass), its fifth faint on top, swelling in and out."""
    t = t_of(seconds)
    x = np.sin(2 * np.pi * f * t) + 0.35 * np.sin(2 * np.pi * 1.5 * f * t) + 0.2 * np.sin(2 * np.pi * 2 * f * t)
    x *= 1 + 0.15 * np.sin(2 * np.pi * 0.7 * t)
    k = t / seconds
    return (x * np.minimum(k / swell, 1) * np.clip((1 - k) / 0.35, 0, 1)).astype(np.float32)


def drum(seed, seconds=1.2):
    """One deep war drum hit, a long way off."""
    rng = np.random.default_rng(seed)
    t = t_of(seconds)
    f = 55 + 40 * np.exp(-t / 0.05)
    x = np.sin(2 * np.pi * np.cumsum(f) / RATE) * np.exp(-t / 0.35)
    n = np.convolve(rng.standard_normal(len(t)), np.ones(30) / 30, mode="same") * np.exp(-t / 0.03)
    return lowpass((x + 0.5 * n).astype(np.float32), 400)


def styles():
    """Each style as a recipe on any roar, so the stand-in can be cut for every boss."""
    return [
        ("Far roar over a low note", "A low note swells in, the boss roars far off over it, the note fades out.",
         lambda r, s: mix([(low_note(SECONDS), 0, NOTE), (far(r, s), 0.9, 1.0)], SECONDS)),
        ("War drums, then the roar", "Two slow deep drum hits far off, then the roar, the low note under all of it.",
         lambda r, s: mix([(low_note(SECONDS), 0, NOTE * 0.8), (drum(s), 0.2, 0.9), (drum(s + 1), 1.0, 0.9), (far(r, s), 1.9, 1.0)], SECONDS)),
        ("Roar echoing in the hills", "One far roar coming back off the hills twice, quieter each time, over the low note.",
         lambda r, s: mix([(low_note(SECONDS), 0, NOTE * 0.9), (far(r, s), 0.6, 1.0), (far(r, s + 1, 900), 1.6, 0.45), (far(r, s + 2, 600), 2.6, 0.2)], SECONDS)),
    ]


def made():
    roar = load(AUDIO / ROARS[SHOW])
    return [("made", name, line, fade_end(f(roar, 20 + i)), "Made here: numbers and the game's skull colossus roar (roar_skull_colossus)", MADE)
            for i, (name, line, f) in enumerate(styles())]


def cut(x, seconds):
    return fade_end(start(x)[:int(seconds * RATE)])


def found():
    roar = load(AUDIO / ROARS[SHOW])
    drone = cut(load(DL / "droning-sound-effects/drone55demo.mp3"), SECONDS)
    horn = cut(load(DL / "their-coming-generic-horn-sound/theircoming.ogg"), SECONDS)
    cool = cut(load(DL / "a-kinda-cool-sound-effect/sound_21.ogg"), SECONDS)
    return [
        ("found", "Found drone, far roar", "A found low drone, the boss roaring far off over it.", fade_end(mix([(drone, 0, 0.25), (far(roar, 31), 0.9, 1.0)], SECONDS)),
         "Found drone put with the game's roar: bretbernhoft, Droning sound effects (drone55), CC0; roar_skull_colossus", CC0),
        ("found", "Their coming horn", "A found far war horn made for this: they are coming. Alone, no roar.", horn,
         "StumpyStrust, Their coming generic horn sound, CC0", CC0),
        ("found", "Dark swell", "A found dark rising swell. Alone, no roar.", cool, "Spring Spring, A kinda cool sound effect (sound 21), CC0", CC0),
    ]


def place(out, x, at, gain=1.0):
    s = int(at * RATE)
    n = min(len(x), len(out) - s)
    if n > 0:
        out[s:s + n] += gain * x[:n]


def dusk(x, moon):
    """The dusk as the game plays it: the horn at 0, on a full moon the howl 3 s in, then the sting DELAY s after dusk."""
    out = np.zeros(int((DELAY + len(x) / RATE + 0.5) * RATE), np.float32)
    place(out, even(load(AUDIO / "night_crickets.ogg"), -32)[:len(out)], 0)
    place(out, even(load(AUDIO / "dusk_horn.ogg"), -14), 0)
    if moon:
        place(out, even(load(AUDIO / "moon_howl_2.ogg"), -12), 3.0)
    place(out, x, DELAY)
    return out


def page(cards):
    g = {k: [] for k in "ABMNPQK"}
    for kind, name, line, x, src, lic in cards:
        lab = "%s: %s" % (kind, name)
        mine = kind == "made"
        g["A" if mine else "B"].append(dict(name=lab, line=line, made=[x], source=src, licence=lic, raw=True))
        g["M" if mine else "N"].append(dict(name=lab, line="Plain dusk: the horn, then this sting %.1f s after dusk." % DELAY, made=[dusk(x, False)], source=src, licence=lic, raw=True))
        g["P" if mine else "Q"].append(dict(name=lab, line="Full moon dusk: the horn, the howl, then this sting.", made=[dusk(x, True)], source=src, licence=lic, raw=True))
    for boss, x in stand_ins().items():
        g["K"].append(dict(name="stand-in: %s" % (boss or "every other boss"), line="Style A0 with this boss's own roar (%s)." % ROARS[boss],
                           made=[x], source="Made here: numbers and the game's %s" % ROARS[boss], licence=MADE, raw=True))
    sub = ("At the dusk before a boss night: something big is coming, get ready. The boss's own roar far off and quiet over a low note. "
           "Made A0 to A2 (shown with the skull colossus), found B0 to B2, each in a plain dusk (M, N) and a full moon dusk (P, Q). "
           "In the game now as a stand-in: A0, one per boss (row K). Pick one style: it is cut for every boss. Hover or tap a name for the source.")
    then = [
        ("When it plays", "Once, at the dusk before a boss night, heard everywhere (sim BossComing, rows BossComing.<boss>)."),
        ("Timing", "%.1f s after dusk: the horn is over by 3.1 s and the longest howl by 10 s (measured), so it never lands on them." % DELAY),
        ("Loudness", "-16 dB: far and quiet, under the -12 dB howl and the boss's own roar when it walks out."),
        ("When it arrives", "Silent on purpose: the boss's own roar already plays as it leaves the rift."),
        ("Free to use", "Found ones are CC0 from OpenGameArt, listed in CREDITS.md; the roars are the game's own."),
    ]
    return dict(title="Boss coming", sub=sub, seconds=1, fade=0.1, then=then,
                groups=[("K", "In the game now: the stand-in for each boss", g["K"]),
                        ("A", "The sting alone, made here", g["A"]), ("B", "The sting alone, found", g["B"]),
                        ("M", "Plain dusk, made", g["M"]), ("N", "Plain dusk, found", g["N"]),
                        ("P", "Full moon dusk, made", g["P"]), ("Q", "Full moon dusk, found", g["Q"])])


def stand_ins():
    f = styles()[STAND_IN][2]
    return {boss: even(fade_end(f(load(AUDIO / clip), 20)), LEVEL) for boss, clip in ROARS.items()}


def main():
    cards = [(k, n, l, even(x, LEVEL), s, lic) for k, n, l, x, s, lic in made() + found()]
    for k, n, l, x, s, lic in cards:
        print("%-36s %4.2f s" % ("%s: %s" % (k, n), len(x) / RATE), flush=True)
    if len(sys.argv) > 2 and sys.argv[2] == "write":
        for boss, x in stand_ins().items():
            name = "boss_coming.ogg" if boss is None else "boss_coming_%s.ogg" % boss
            report(name, write_clip(x, AUDIO / name, LEVEL))
    bc.build(page(cards), "boss-coming.html")


if __name__ == "__main__":
    main()
