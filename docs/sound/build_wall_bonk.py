#!/usr/bin/env python3
"""A skeleton climbing the runner pile bumps its head on an Ironbound wall top and slides back down (19 Nov 2026, sim's
ClimbBlocked; game design for Yassine: "a funny thud against the wall and a slide back down, in the spirit of the boing:
a bonk then a descending slide whistle or scrape"). Builds docs/sound/wall-bonk.html: made and found side by side, each
alone and in the moment (boing, boing, BONK and the slide, then a crowd), and with "write" writes the stand-in
climb_bonk.ogg (made M0) until he picks.

Usage: build_wall_bonk.py <download folder from fetch_oga.py> [write]
The folder holds these CC0 OpenGameArt packs (credited in CREDITS.md): 100-cc0-sfx and 30-weird-cc0-sfx (rubberduck),
15-strange-retro-sfx (Aureolus_Omicron). The falling slides were found by measuring the pitch with glide_scan.py, not by ear.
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
SFX = DL / "100-cc0-sfx/100-CC0-SFX_0"
WEIRD = DL / "30-weird-cc0-sfx/30-cc0-weird-sfx"
RETRO = DL / "15-strange-retro-sfx/strange_retrosfx_wav_0"
LEVEL = -19   # a touch over the head boing (-20): it is the punch line of the climb
CC0 = bc.CC0
MADE = ("Made here", "made here")


def t_of(seconds):
    return np.arange(int(seconds * RATE)) / RATE


def fade_end(x, fade=0.05):
    x = x.copy()
    n = min(int(fade * RATE), len(x))
    x[-n:] *= np.linspace(1, 0, n)
    return x


def cut(x, seconds, fade=0.06):
    return fade_end(start(x)[:int(seconds * RATE)], fade)


def bonk(rng, base=330, seconds=0.18):
    """A hollow wood block knock: two partials that drop a little in pitch as they ring out fast, plus a click."""
    t = t_of(seconds)
    drop = 1 + 0.15 * np.exp(-t / 0.02)
    x = np.sin(2 * np.pi * np.cumsum(base * drop) / RATE) * np.exp(-t / 0.05)
    x += 0.5 * np.sin(2 * np.pi * np.cumsum(base * 2.6 * drop) / RATE) * np.exp(-t / 0.025)
    click = rng.standard_normal(len(t)) * np.exp(-t / 0.002) * 0.4
    return fade_end((x + click).astype(np.float32), 0.02)


def whistle(f0, f1, seconds, rng, vib=5.5):
    """A slide whistle: a breathy pure tone gliding from f0 down to f1, a little vibrato, soft ends."""
    t = t_of(seconds)
    f = f0 * (f1 / f0) ** (t / seconds) * (1 + 0.012 * np.sin(2 * np.pi * vib * t))
    ph = 2 * np.pi * np.cumsum(f) / RATE
    breath = np.convolve(rng.standard_normal(len(t)), np.ones(12) / 12, mode="same") * 0.08
    x = (np.sin(ph) + 0.08 * np.sin(2 * ph)) * (1 + breath)
    env = np.minimum(t / 0.03, 1) * np.clip((seconds - t) / 0.12, 0, 1)
    return (x * env).astype(np.float32)


def scrape(seconds, rng):
    """Bone on stone sliding down: rough noise whose band falls, in uneven little bursts."""
    t = t_of(seconds)
    x = rng.standard_normal(len(t)).astype(np.float32)
    out = np.zeros_like(x)
    step = int(0.02 * RATE)
    for i in range(0, len(x) - step, step):   # a short band per slice, the band sinking as it slides
        k = i / len(x)
        lo, hi = 1800 * (1 - 0.7 * k), 4200 * (1 - 0.6 * k)
        seg = x[i:i + 2 * step]
        f = np.fft.rfftfreq(len(seg), 1 / RATE)
        s = np.fft.rfft(seg)
        s[(f < lo) | (f > hi)] = 0
        out[i:i + len(seg)] += np.fft.irfft(s, len(seg)) * np.hanning(len(seg)) * rng.uniform(0.4, 1.0)
    env = np.minimum(t / 0.02, 1) * np.clip((seconds - t) / 0.15, 0, 1)
    return (out * env).astype(np.float32)


def made(rng):
    bones = load(AUDIO / "die_bones_1.ogg")
    m0 = mix([(bonk(rng, 330), 0, 1.0), (whistle(1300, 330, 0.6, rng), 0.08, 0.3)], 0.75)
    m1 = mix([(bonk(rng, 280), 0, 1.0), (scrape(0.6, rng), 0.06, 0.45), (speed(cut(bones, 0.2), 1.6), 0.55, 0.3)], 0.8)
    t = t_of(0.55)   # a falling boing: the head boing's spring, bending down instead of up
    bend = 1 - 0.55 * (1 - np.exp(-t / 0.15))
    wob = 1 + 0.07 * np.sin(2 * np.pi * 14 * t) * np.exp(-t / 0.25)
    ph = 2 * np.pi * np.cumsum(420 * bend * wob) / RATE
    fall = (sum(np.sin(k * ph) / k ** 1.3 for k in range(1, 7)) * np.exp(-t / 0.22)).astype(np.float32)
    m2 = mix([(bonk(rng, 380), 0, 1.0), (fade_end(fall, 0.05), 0.06, 0.6)], 0.7)
    return [
        ("made", "Bonk, slide whistle", "A hollow wood knock, then a slide whistle falling two octaves.", fade_end(m0), "Made from numbers"),
        ("made", "Bonk, bony scrape", "A knock, then bone scraping down stone and a little rattle at the bottom.", fade_end(m1), "Made here: numbers and the bones falling in the game (die_bones_1)"),
        ("made", "Bonk, falling boing", "A knock, then the head boing's spring bending down instead of up.", fade_end(m2), "Made from numbers, the same spring as the head boing"),
    ]


def found():
    a = mix([(cut(load(SFX / "wooden_01.ogg"), 0.2, 0.05), 0, 1.0), (cut(load(RETRO / "strange_retrosfx06_fall3.wav"), 0.8, 0.15), 0.07, 0.3)], 0.9)
    b = mix([(cut(load(SFX / "pot_01.ogg"), 0.25, 0.05), 0, 1.0), (cut(load(WEIRD / "weird_08.ogg"), 0.42, 0.08), 0.06, 0.5)], 0.6)
    c = mix([(cut(load(SFX / "metal_06.ogg"), 0.25, 0.06), 0, 0.9), (cut(load(RETRO / "strange_retrosfx05_fall2.wav"), 0.8, 0.15), 0.07, 0.35)], 0.9)
    d = cut(load(SFX / "slam_04.ogg"), 0.3, 0.05)
    return [
        ("found", "Wood block, retro fall", "A wood knock, then a retro whistle falling from 560 to 129 Hz (measured).", a,
         "Two found clips put together: rubberduck, 100 CC0 SFX (wooden_01); Aureolus_Omicron, 15 strange retro SFX (fall3)"),
        ("found", "Pot, high whistle", "A pot knock, then a short high whistle falling from 3100 to 1050 Hz.", b,
         "Two found clips put together: rubberduck, 100 CC0 SFX (pot_01); rubberduck, 30 weird CC0 SFX (weird_08)"),
        ("found", "Clank, retro fall", "A dull metal clank, then a shorter retro fall.", c,
         "Two found clips put together: rubberduck, 100 CC0 SFX (metal_06); Aureolus_Omicron, 15 strange retro SFX (fall2)"),
        ("found", "One slam", "A single found slam that itself drops from 1690 to 160 Hz in 0.3 s: bump and fall in one.", d,
         "rubberduck, 100 CC0 SFX (slam_04)"),
    ]


def place(out, x, at, gain=1.0):
    s = int(at * RATE)
    n = min(len(x), len(out) - s)
    if n > 0:
        out[s:s + n] += gain * x[:n]


def moment(x, rng):
    """The pile at an Ironbound wall: boing, boing up two rows, BONK on the wall top and the slide back, a try again
    (boing, bonk), then three more bumping, kept to the caps (at most 3 at once, a new one at most every 0.25 s)."""
    bed = even(load(AUDIO / "pile_scrabble.ogg"), -28)
    boings = [load(AUDIO / ("head_boing_%d.ogg" % i)) for i in (1, 2, 3)]
    out = np.zeros(int(4.6 * RATE), np.float32)
    place(out, bed, 0.1)
    for at in (0.3, 0.7, 2.1):
        place(out, speed(boings[rng.integers(3)], rng.uniform(0.94, 1.06)), at)
    for at in (1.1, 2.5, 3.2, 3.45, 3.7):
        place(out, speed(x, rng.uniform(0.92, 1.08)), at, rng.uniform(0.85, 1.0))
    return out


def page(sounds, rng):
    groups = {"B": [], "F": [], "M": [], "N": []}
    for kind, name, line, x, src in sounds:
        lab = "%s: %s" % (kind, name)
        lic = MADE if kind == "made" else CC0
        groups["B" if kind == "made" else "F"].append(dict(name=lab, line=line, made=[x], source=src, licence=lic, raw=True))
        groups["M" if kind == "made" else "N"].append(dict(name=lab, line="Boing, boing up the pile, BONK on the wall top and the slide back; a try again; three more bumping.",
                                                           made=[moment(x, rng)], source=src, licence=lic, raw=True))
    sub = ("A skeleton climbing the pile bumps its head on an Ironbound wall top and slides back down. Pick one: three made here (B0 to B2) "
           "and four found, free to use (F0 to F3). The same number plays in the climb (M for made, N for found). "
           "B0 is in the game as a stand-in until you pick. Nobody has listened yet: made and levelled by measuring. Hover or tap a name for the source.")
    then = [
        ("When it plays", "Each time a climber bumps an Ironbound wall top and slides back (sim's ClimbBlocked)."),
        ("Many at once", "Like the boing: at most 3 at once and one every 0.25 s at most, a small pitch shift each time so a crowd does not sound cloned."),
        ("Loudness", "-19 dB, a touch over the head boing (-20): the bonk is the punch line of the climb."),
        ("Free to use", "Found ones are CC0 from OpenGameArt, listed in CREDITS.md; made ones are numbers and the bones already in the game."),
    ]
    return dict(title="Wall bonk", sub=sub, seconds=1, fade=0.1, then=then,
                groups=[("B", "The bonk alone, made here", groups["B"]), ("F", "The bonk alone, found", groups["F"]),
                        ("M", "On the pile, made here", groups["M"]), ("N", "On the pile, found", groups["N"])])


def main():
    rng = np.random.default_rng(1121)
    sounds = [(k, n, l, even(x, LEVEL), s) for k, n, l, x, s in made(rng) + found()]
    for k, n, l, x, s in sounds:
        print("%-28s %4.2f s" % ("%s: %s" % (k, n), len(x) / RATE), flush=True)
    if len(sys.argv) > 2 and sys.argv[2] == "write":
        report("climb_bonk.ogg", write_clip(sounds[0][3], AUDIO / "climb_bonk.ogg", LEVEL))   # the stand-in: made B0
    bc.build(page(sounds, rng), "wall-bonk.html")


if __name__ == "__main__":
    main()
