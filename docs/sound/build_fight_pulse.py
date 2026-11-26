#!/usr/bin/env python3
"""A low drum beat while monsters hit his walls or buildings (26 Nov 2026, card fight-pulse, his decision via
shift-game-design: the night stays without music, a drum loop plays only while the walls are hit and fades out when the
last attacker is dead or gone), and its pick page.

Usage: build_fight_pulse.py <folder from fetch_oga.py> [write]
The folder holds these OpenGameArt packs, all CC0 (in CREDITS.md): 52-cc0-drums-and-synths horde-war-drums-loop.
Without "write" it builds docs/sound/fight-pulse.html; with "write" it also writes his pick to Art/Audio
(fight_pulse_loop.ogg), the name content/sounds.json is pointed at. His pick (26 Nov): F3, the war drums band as recorded
(William Hector's loop, a seamless loop as published).

Every made take is whole bars long and the tail of each hit that runs past the end is laid back over the start, so it
loops with no seam. The loop is played like fire.burning: a "near" loop whose volume follows a state of the world.
"""
import pathlib
import sys

import numpy as np

import build_choices as bc
from build_steps import even, report, write_clip
from build_wall_hits import speed, start
from measure_steps import RATE, load

P = pathlib.Path(sys.argv[1])
AUDIO = bc.AUDIO
CC0 = bc.CC0
MADE = ("Made here", "made here")
DRUMS = next((P / "52-cc0-drums-and-synths").glob("*/"))
FILE_DB = -20      # in the file; the row volume sets how loud it is heard
HEARD_DB = -23     # in the moment: under the wall hits (-16), over the night wind (-34)


def hit(name, rate):
    x = speed(start(load(DRUMS / name)), rate)
    return x / (np.abs(x).max() + 1e-9)


def pattern(bpm, bars, steps):
    """steps: (beat in the bar, counted from 0 in quarter notes, sound, gain). Whole bars, tails wrapped round."""
    beat = 60.0 / bpm
    n = int(round(bars * 4 * beat * RATE))
    out = np.zeros(n + int(3 * RATE), np.float32)
    for bar in range(bars):
        for at, x, g in steps:
            i = int(round((bar * 4 + at) * beat * RATE))
            out[i:i + len(x)] += x * g
    loop = out[:n].copy()
    tail = out[n:]
    loop[:len(tail)] += tail[:n]
    return loop


def takes():
    kick, kick_low = hit("kick3.ogg", 0.6), hit("kick6.ogg", 0.55)
    tom_hi, tom_lo = hit("perc5.ogg", 0.55), hit("perc2.ogg", 0.5)
    heart = pattern(70, 4, [(0, kick, 1.0), (0.45, kick, 0.7), (2, kick, 1.0), (2.45, kick, 0.7)])
    march = pattern(88, 4, [(0, kick_low, 1.0), (1, tom_lo, 0.5), (2, kick_low, 0.9), (2.5, kick_low, 0.6), (3, tom_lo, 0.5)])
    toms = pattern(100, 4, [(0, kick_low, 1.0), (1, tom_lo, 0.6), (1.5, tom_hi, 0.45), (2, tom_lo, 0.7), (3, tom_lo, 0.6), (3.5, tom_hi, 0.5)])
    horde = load(P / "horde-war-drums-loop/horde_war_drums_by_william_hector.wav")
    slow = speed(horde, 0.85)
    return {"heart": heart, "march": march, "toms": toms, "horde": horde, "slow": slow}


def card_piece(loop, seconds=8.0):
    x = np.tile(loop, int(np.ceil(seconds * RATE / len(loop))))[:int(seconds * RATE)].copy()
    n = int(0.5 * RATE)
    x[-n:] *= np.linspace(1, 0, n)
    return x


def siege(loop, rng):
    """14 s of night: the wind, then runners hit the wall from 1.5 s to 9 s (a blow every 0.6 s or so), the drum fades in
    over 1 s with the first blow, the last runner dies at 9.5 s and the drum fades out over 3 s."""
    seconds = 14.0
    n = int(seconds * RATE)
    t = np.arange(n) / RATE
    out = even(np.tile(load(AUDIO / "night_wind_loop.ogg"), 1)[:n], -34)
    hits = [load(AUDIO / ("wall_hit_wood_%d.ogg" % k)) for k in (1, 2, 3, 4)]
    at = 1.5
    while at < 9.0:
        x = even(hits[int(rng.integers(4))], -16) * rng.uniform(0.6, 1.0)
        i = int(at * RATE)
        out[i:i + len(x)] += x[:n - i]
        at += rng.uniform(0.4, 0.8)
    die = even(load(AUDIO / "die_bones_1.ogg"), -18)
    i = int(9.5 * RATE)
    out[i:i + len(die)] += die[:n - i]
    gain = np.clip((t - 1.5) / 1.0, 0, 1) * np.clip(1 - (t - 9.5) / 3.0, 0, 1)
    drum = even(np.tile(loop, int(np.ceil(n / len(loop))))[:n], HEARD_DB)
    return (out + drum * gain).astype(np.float32)


def page(t, moments):
    src = "fvcalderan, 52 CC0 drums and synths, https://opengameart.org/content/52-cc0-drums-and-synths"
    horde = "William Hector, Horde war drums loop, https://opengameart.org/content/horde-war-drums-loop"
    groups = [
        ("F", "The beat while monsters hit your walls (pick one)", [
            dict(name="Heartbeat drum (made)", line="A slow double thump, like a big heart: boom-boom ... boom-boom.", made=[card_piece(t["heart"])], source="Made from " + src, licence=MADE),
            dict(name="War march (made)", line="A steady deep march: a big drum and a low hand drum.", made=[card_piece(t["march"])], source="Made from " + src, licence=MADE),
            dict(name="Rolling toms (made)", line="Faster hand drums rolling over a deep hit: more urgent.", made=[card_piece(t["toms"])], source="Made from " + src, licence=MADE),
            dict(name="War drums band (found)", line="A full band of big war drums, as recorded.", made=[card_piece(t["horde"])], source=horde, licence=CC0),
            dict(name="War drums band, slower (found)", line="The same band played slower and deeper.", made=[card_piece(t["slow"])], source=horde, licence=CC0)]),
        ("FM", "The moment: runners at the wall, then the last one dies", [
            dict(name=nm, line="Night wind, blows on the wall for 7 s with the drum under them, the last runner dies, the drum fades out.", made=[x], source=s, licence=l, raw=True)
            for nm, x, s, l in moments]),
    ]
    sub = ("The night has no music. This beat comes in only while monsters are hitting your walls or buildings, and fades out when "
           "the last attacker is dead or gone. Made ones (labelled made) are drums laid out here; found ones are free CC0 recordings "
           "from OpenGameArt. The first card is what goes in if you pick nothing else. Nobody has listened yet. Hover or tap a name for the source.")
    then = [
        ("When", "Fades in over a second with the first blow on a wall or building, fades out over three seconds once no monster is hitting anything."),
        ("Loudness", "Under the blows on the wall, over the night wind."),
        ("Free to use", "Every sound is CC0, listed in CREDITS.md and the game's LICENSES.md."),
    ]
    return dict(title="Fight pulse", sub=sub, seconds=8, fade=0.5, then=then, groups=groups)


def main():
    rng = np.random.default_rng(1126)
    t = takes()
    moments = [("Heartbeat drum (made)", siege(t["heart"], rng), "Made", MADE),
               ("War march (made)", siege(t["march"], rng), "Made", MADE),
               ("Rolling toms (made)", siege(t["toms"], rng), "Made", MADE),
               ("War drums band, slower", siege(t["slow"], rng), "William Hector, Horde war drums loop", CC0)]
    bc.build(page(t, moments), "fight-pulse.html")
    if len(sys.argv) > 2 and sys.argv[2] == "write":
        report("fight_pulse_loop.ogg", write_clip(t["horde"], AUDIO / "fight_pulse_loop.ogg", FILE_DB))


if __name__ == "__main__":
    main()
