#!/usr/bin/env python3
"""The full moon wolf howl at dusk (19 Nov 2026, Yassine via game design: "when full moon night, i want to hear the wolf
screaming to indicate it is at the dusk"). Builds docs/sound/full-moon.html with three howls to pick from, each alone and
then at the real dusk moment (the dusk horn, the day music fading out, the night wind coming in), and with "write"
writes all three to Art/Audio/moon_howl_1 to 3 (he kept all three, 19 Nov).

Usage: build_wolf_howl.py <folder with the downloads> [write]  (write puts all three out as moon_howl_1 to 3)
The folder holds (each downloaded by hand with curl, 19 Nov):
- nps_wolf_denali.mp3: https://www.nps.gov/nps-audiovideo/legacy/mp3/nri/avElement/nri-WolfDENA.mp3 , US National Park
  Service, recorded at Denali, a work of the US government, so public domain (page: https://www.nps.gov/subjects/sound/sounds-wolf.htm ).
- fws_wolf_howls.ogg: https://commons.wikimedia.org/wiki/File:Wolf_howls.ogg , US Fish and Wildlife Service, public domain.
Not picked by ear: cut where loud_spans.py found one held pitch, levelled by measurement.
- A: one wolf, Denali, the 4.2 s howl, a clear rise and a long held note.
- B: a pack, 7 s from the wildlife service recording, several wolves overlapping, further away and wilder.
- C: made from numbers: one howl gliding up from 380 to 560 Hz, held with a slow wobble, falling away, a second wolf
  answering lower from further off, with an echo off the hills.
All three at -12 dB, as loud as a boss roar and the rift waking, so they cut through the dusk horn and music.
"""
import pathlib
import sys

import numpy as np

import build_choices as bc
from build_steps import even, report, write_clip
from measure_steps import RATE, load

HERE = pathlib.Path(__file__).resolve().parent
AUDIO = HERE.parents[1] / "unity/Assets/Hollowtide/Art/Audio"
PD = ("Public domain", "public domain")
LEVEL = -12
HOWL_AT = 3.0   # seconds after the dusk horn starts (the horn is 3.3 s, so the howl rises as the horn dies); the game row can move it


def cut(x, a, b, rise=0.25, fall=0.9):
    x = x[int(a * RATE):int(b * RATE)].copy()
    t = np.arange(len(x)) / RATE
    return (x * np.minimum(t / rise, 1) * np.clip((t[-1] - t) / fall, 0, 1)).astype(np.float32)


def voice(f0, rng, breath=0.05):
    """A held animal call on the pitch curve f0 (Hz per sample): a few harmonics, a little breath, soft edges."""
    phase = 2 * np.pi * np.cumsum(f0) / RATE
    x = np.sin(phase) + 0.35 * np.sin(2 * phase + 0.4) + 0.12 * np.sin(3 * phase + 1.1) + 0.05 * np.sin(4 * phase)
    noise = rng.standard_normal(len(f0)).astype(np.float32)
    noise = np.convolve(noise, np.ones(8) / 8, mode="same")
    return (x + breath * noise * (1 + 0.5 * np.sin(phase))).astype(np.float32)


def curve(points, n):
    """A smooth line through (seconds, value) points, n samples long."""
    t = np.arange(n) / RATE
    xs, ys = zip(*points)
    y = np.interp(t, xs, ys)
    k = int(0.08 * RATE)
    return np.convolve(np.pad(y, k, mode="edge"), np.ones(k) / k, mode="same")[k:-k]


def made_howl(seed=19):
    rng = np.random.default_rng(seed)
    n = int(7.0 * RATE)
    t = np.arange(n) / RATE
    wobble = 6 * np.sin(2 * np.pi * 4.5 * t) * curve([(0, 0), (1.0, 0), (1.6, 1), (3.4, 1), (4.0, 0)], n)
    f1 = curve([(0, 380), (0.7, 545), (1.2, 560), (3.0, 540), (3.6, 500), (4.2, 400), (7, 400)], n) + wobble
    a1 = curve([(0, 0), (0.15, 0.5), (0.8, 1), (3.3, 0.9), (4.1, 0.0), (7, 0)], n)
    f2 = curve([(0, 330), (2.6, 330), (3.2, 470), (4.6, 455), (5.2, 400), (5.8, 340), (7, 340)], n)
    a2 = curve([(0, 0), (2.6, 0), (3.2, 0.32), (4.8, 0.28), (5.7, 0), (7, 0)], n)
    x = a1 * voice(f1, rng) + a2 * voice(f2, rng, 0.08)
    # Far hills: a few late quiet copies, darker each time (a running average takes off the top).
    out = x.copy()
    for delay, gain in ((0.21, 0.30), (0.38, 0.22), (0.63, 0.15), (0.97, 0.09)):
        d = int(delay * RATE)
        late = np.convolve(x, np.ones(6) / 6, mode="same")
        out[d:] += gain * late[:-d]
    return out.astype(np.float32)


def howls(dl):
    return {
        "A": cut(load(dl / "nps_wolf_denali.mp3"), 0.15, 4.7, 0.15, 0.8),
        "B": cut(load(dl / "fws_wolf_howls.ogg"), 13.2, 20.2, 0.4, 1.2),
        "C": made_howl(),
    }


def at_dusk(howl):
    """The dusk moment as the game plays it: the horn (volume 1), the day music half way through its fade (0.35 x 0.5),
    the night wind coming in (0.2, half way in), and the howl HOWL_AT s after the horn. Every clip is levelled first, as in the game."""
    horn = load(AUDIO / "dusk_horn.ogg")
    music = load(AUDIO / "music_day.ogg")
    wind = load(AUDIO / "night_wind_loop.ogg")
    h = even(howl, LEVEL)   # levelled the way write_clip levels the game's clip
    n = int((HOWL_AT + len(h) / RATE + 0.5) * RATE)
    t = np.arange(n) / RATE
    out = np.zeros(n, np.float32)
    m = np.resize(music[int(30 * RATE):], n) * 0.35 * np.clip(0.6 - t / 20, 0, 1)
    w = np.resize(wind, n) * 0.2 * np.clip(0.3 + t / 12, 0, 1)
    out += m + w
    out[:min(n, len(horn))] += horn[:n]
    s = int(HOWL_AT * RATE)
    out[s:s + len(h)] += h[:n - s]
    return out


def page(dl):
    hw = howls(dl)
    words = {
        "A": ("One wolf, close", "Denali park recording: a clear rise and one long held note, 4.5 s.",
              "US National Park Service, wolf at Denali, nps.gov/subjects/sound/sounds-wolf.htm"),
        "B": ("A pack, far off", "Several wolves overlapping, wilder and further away, 7 s.",
              "US Fish and Wildlife Service, Wolf howls, commons.wikimedia.org/wiki/File:Wolf_howls.ogg"),
        "C": ("Made here", "One wolf gliding up and holding, a second answers lower from far off, an echo off the hills, 7 s.",
              "Made from numbers in build_wolf_howl.py, no recording, nothing to credit"),
    }
    alone, dusk = [], []
    for k in "ABC":
        name, line, src = words[k]
        alone.append(dict(name=name, line=line, made=[hw[k]], source=src, licence=PD if k != "C" else ("Made here", "made here")))
        dusk.append(dict(name=name, line="The dusk horn, then the howl %.1f s later, over the fading day music and the night wind." % HOWL_AT,
                         made=[at_dusk(hw[k])], source=src, licence=PD if k != "C" else ("Made here", "made here"), raw=True))
    sub = ("A full moon night: the monsters come enraged, and a wolf howls at dusk to say so. Pick 0, 1 or 2 (the same number is the same howl in both rows). "
           "The first row is the howl alone; the second is the real dusk moment as the game would play it. "
           "Nobody has listened yet: cut and levelled by measuring, not by ear. Hover or tap a name for the source.")
    then = [
        ("When it plays", "At the start of dusk on a full moon night only, %.1f s after the dusk horn, heard everywhere, once." % HOWL_AT),
        ("Loud enough", "At -12 dB, as loud as a boss roar or a rift waking. The day music is already fading out at dusk."),
        ("Music dips under it", "Asked of the game: the music goes down while the howl plays and comes back after, so the howl is never buried."),
        ("Free to use", "A and B are recordings by US government parks and wildlife services, free for anyone. C is made here."),
    ]
    return dict(title="Full moon howl", sub=sub, seconds=8, fade=0.3, then=then,
                groups=[("H", "The howl alone", alone), ("D", "At dusk, as in the game", dusk)])


def main():
    dl = pathlib.Path(sys.argv[1])
    if len(sys.argv) > 2 and sys.argv[2] == "write":
        # 19 Nov, Yassine kept all three: one per full moon dusk, at random, so they go out as moon_howl_1 to 3.
        for i, x in enumerate(howls(dl)[k] for k in "ABC"):
            name = "moon_howl_%d.ogg" % (i + 1)
            report(name, write_clip(x, AUDIO / name, LEVEL))
        return
    bc.build(page(dl), "full-moon.html")


if __name__ == "__main__":
    main()
