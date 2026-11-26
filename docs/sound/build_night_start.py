#!/usr/bin/env python3
"""A signal when a normal night's monsters come out (26 Nov 2026, card night-start-signal, his yes via shift-game-design: only
boss nights had a sound when the monsters arrive), and its pick page.

Usage: build_night_start.py <folder from fetch_oga.py> [write]
The folder holds these OpenGameArt packs, all CC0 (in CREDITS.md): 52-cc0-drums-and-synths horde-war-drums-loop
their-coming-generic-horn-sound 100-cc0-sfx. Without "write" it builds docs/sound/night-start.html; with "write" it also
writes his pick to Art/Audio (night_start_1 and 2), the names content/sounds.json is pointed at. His pick (26 Nov): N3, the
war drums roll (William Hector, both takes), and the dusk horn dropped so only the drum plays as the night starts.

Event: the rules already send WaveStarted when a rift lets its night's monsters out (Kind -1 when no boss, GameTests
Day_then_dusk_then_night_then_the_next_day), one per rift, so a plain "WaveStarted" row plays it; a boss wave keeps its
roar (WaveStarted.boss rows). The dusk horn (dusk_horn.ogg, StumpyStrust's horn) already plays 20 s before, so this one is
drums first, to sound different.
"""
import pathlib
import sys

import numpy as np

import build_choices as bc
from build_steps import even, report, write_clip
from build_wall_hits import mix, speed, start
from measure_steps import RATE, load

P = pathlib.Path(sys.argv[1])
AUDIO = bc.AUDIO
CC0 = bc.CC0
MADE = ("Made here", "made here")
DRUMS = next((P / "52-cc0-drums-and-synths").glob("*/"))
HORN = P / "their-coming-generic-horn-sound/theircoming3.ogg"
LEVEL = -14   # like the alerts and the dusk horn: heard everywhere, over the night bed


def drum(name, rate):
    return speed(start(load(DRUMS / name)), rate)


def booms(kick, gaps, gains):
    """Drum hits at the given times, each its own loudness: boom, boom, BOOM."""
    return mix([(drum(kick, r), at, g) for at, g, r in zip(gaps, gains, (0.62, 0.6, 0.55, 0.55))], gaps[-1] + 1.8)


def takes():
    three = [bc.trim(booms("kick3.ogg", (0, 0.42, 0.84), (0.55, 0.7, 1.0)), 2.6, 0.6),
             bc.trim(booms("kick6.ogg", (0, 0.5, 1.0), (0.55, 0.7, 1.0)), 2.8, 0.6)]
    horn = speed(start(load(HORN)), 0.8)
    with_horn = [bc.trim(mix([(drum("kick3.ogg", 0.6), 0.0, 0.8), (drum("kick3.ogg", 0.58), 0.45, 0.9),
                              (horn[:int(1.4 * RATE)] * np.linspace(1, 0, int(1.4 * RATE)) ** 0.5, 0.85, 0.6)], 2.6), 2.6, 0.6)]
    roll = [bc.trim(x, 2.0, 0.5) for x in bc.slices(P / "horde-war-drums-loop/horde_war_drums_by_william_hector.wav", 2, 2.0, 0.5, gap=3.0)]
    gong = [bc.trim(speed(start(load(next(P.rglob("gong_01.ogg")))), 0.8), 2.6, 0.9)]
    tom = [bc.trim(mix([(drum("perc2.ogg", 0.5), 0.0, 0.7), (drum("perc5.ogg", 0.5), 0.3, 0.8), (drum("kick6.ogg", 0.55), 0.6, 1.0)], 2.4), 2.4, 0.6)]
    return {"three": three, "horn": with_horn, "roll": roll, "gong": gong, "tom": tom}


def nightfall(signal):
    """The dusk horn, the night wind coming up under it, and the signal four seconds later (in the game dusk lasts 20 s)."""
    out = np.zeros(int(8.0 * RATE), np.float32)
    bed = even(np.tile(load(AUDIO / "night_wind_loop.ogg"), 1)[:len(out)], -34) * np.linspace(0.3, 1, len(out))
    out[:len(bed)] += bed
    horn = even(load(AUDIO / "dusk_horn.ogg"), -14)
    out[:min(len(horn), len(out))] += horn[:len(out)]
    x = even(signal, LEVEL)
    s = int(4.0 * RATE)
    out[s:s + len(x)] += x[:len(out) - s]
    return out


def found(name, line, made, source):
    return dict(name=name + " (found)", line=line, made=made, source=source, licence=CC0)


def made(name, line, made_, source):
    return dict(name=name + " (made)", line=line, made=made_, source=source, licence=MADE)


DRUM_SRC = "fvcalderan, 52 CC0 drums and synths, https://opengameart.org/content/52-cc0-drums-and-synths"


def page(t, moments):
    groups = [
        ("N", "A normal night starts: the monsters come out (pick one)", [
            made("Boom, boom, BOOM", "Three big war drum hits, each louder. Two takes.", t["three"], "Made from " + DRUM_SRC),
            made("Two booms and a horn", "Two drum hits, then a short low horn.", t["horn"], "Made from fvcalderan's drums and StumpyStrust's horn, played lower"),
            made("Hand drums to a boom", "Two deep hand drums leading into a big hit.", t["tom"], "Made from " + DRUM_SRC),
            found("War drums roll", "A burst of a big war drum band. Two takes.", t["roll"], "William Hector, Horde war drums loop, https://opengameart.org/content/horde-war-drums-loop"),
            found("Low gong", "One deep gong, played lower.", t["gong"], "rubberduck, 100 CC0 SFX, https://opengameart.org/content/100-cc0-sfx")]),
        ("NM", "The moment: dusk falls, then the monsters come out", [
            dict(name=n, line="The dusk horn, the night wind, then the signal 4 s later (20 s in the game).", made=[x], source=s, licence=l, raw=True)
            for n, x, s, l in moments]),
    ]
    sub = ("A sound for the moment a normal night's monsters come out of the rifts, as boss nights already have their roar. "
           "The dusk horn plays before it, so these are drums first. Made ones (labelled made) mix free sounds; found ones are free CC0 "
           "recordings from OpenGameArt. The first card is what goes in if you pick nothing else. Nobody has listened yet. Hover or tap a name for the source.")
    then = [
        ("When", "Once when the night's monsters leave the rifts, heard everywhere; with two rifts it still plays once."),
        ("Boss nights", "No change: the boss's own roar plays instead."),
        ("Free to use", "Every found sound is CC0, listed in CREDITS.md and the game's LICENSES.md."),
    ]
    return dict(title="Night start signal", sub=sub, seconds=3, fade=0.5, then=then, groups=groups)


def main():
    t = takes()
    moments = [("Boom, boom, BOOM (made)", nightfall(t["three"][0]), "Made", MADE),
               ("Two booms and a horn (made)", nightfall(t["horn"][0]), "Made", MADE),
               ("War drums roll", nightfall(t["roll"][0]), "William Hector, Horde war drums loop", CC0),
               ("Low gong", nightfall(t["gong"][0]), "rubberduck, 100 CC0 SFX", CC0)]
    bc.build(page(t, moments), "night-start.html")
    if len(sys.argv) > 2 and sys.argv[2] == "write":
        for i, x in enumerate(t["roll"]):
            report("night_start_%d.ogg" % (i + 1), write_clip(x, AUDIO / ("night_start_%d.ogg" % (i + 1)), LEVEL))


if __name__ == "__main__":
    main()
