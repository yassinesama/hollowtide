#!/usr/bin/env python3
"""Real sounds for the war drummer and the hoard rat (26 Nov 2026, card monster-sounds, his pick on FTT-158: "a drum sound
while a war drummer lives, rat noises when they come and when they eat our stocks"), and their pick page.

Usage: build_monster_sounds.py <folder from fetch_oga.py> [write]
The folder holds these OpenGameArt packs, all CC0 (in CREDITS.md): horde-war-drums-loop 52-cc0-drums-and-synths
an-interesting-snare-drum-sound squeaky-rat (its .7z unpacked into squeaky-rat/x) mouse-imitation tiny-creatures-sounds
7-eating-crunches rabbit-eating the-messy-feast. The made takes come from numbers and clips already in the game.
Without "write" it builds docs/sound/monster-sounds.html; with "write" it also writes the first proposal of each moment
to Art/Audio (drum_beat_1 and 2, rat_squeak_1 to 3, rat_eat_1 to 3), the names content/sounds.json is pointed at.
Not picked by ear: cut and levelled by measuring.

Events (rules 133), each with the enemy kind and a place:
- DrumBeat: once a second while a war drummer lives, at most one sounding. One deep hit, short enough to end before the next.
- RaidHeading: a hoard rat picks a new quarry and runs for it. A squeak or two, at most two sounding.
- StockEaten: a hoard rat eats stock from a storehouse, a maker or a gatherer. A gnaw and a crunch, at most three sounding.
"""
import pathlib
import sys

import numpy as np

import build_choices as bc
from build_steps import even, report, write_clip
from build_wall_hits import mix, speed, start
from measure_steps import RATE, load

P = pathlib.Path(sys.argv[1])
AUDIO = pathlib.Path(__file__).resolve().parents[2] / "unity/Assets/Hollowtide/Art/Audio"
CC0 = bc.CC0
MADE = ("Made here", "made here")
DRUMS = P / "52-cc0-drums-and-synths"
RAT = P / "squeaky-rat/x/qubodupSqueakyRat"
CRUNCH = P / "7-eating-crunches/crunch_-_tito"
LEVELS = {"drum_beat": -14, "rat_squeak": -20, "rat_eat": -21}


def pack(name):
    return next(DRUMS.rglob(name))


def cut(x, a, b, fade=0.06):
    x = x[int(a * RATE):int(b * RATE)].copy()
    n = min(int(fade * RATE), len(x))
    x[-n:] *= np.linspace(1, 0, n)
    x[:44] *= np.linspace(0, 1, 44)
    return x


def noise(seconds, rng, lo, hi):
    x = rng.standard_normal(int(seconds * RATE)).astype(np.float32)
    f = np.fft.rfftfreq(len(x), 1 / RATE)
    s = np.fft.rfft(x)
    s[(f < lo) | (f > hi)] = 0
    return np.fft.irfft(s, len(x)).astype(np.float32)


# ---------------------------------------------------------------- the war drum

def drums(rng):
    """Found: single hits cut from the horde war drums loop, a kick slowed into a big drum, the snare; made: a skin drum
    from numbers (a low tone falling in pitch under a slap of noise)."""
    horde = bc.slices(P / "horde-war-drums-loop/horde_war_drums_by_william_hector.wav", 3, 0.7, 0.25, gap=0.35)
    kick = [bc.trim(speed(start(load(pack(k))), 0.72), 0.8, 0.3) for k in ("kick3.ogg", "kick6.ogg")]
    tom = [bc.trim(speed(start(load(pack(k))), 0.6), 0.8, 0.3) for k in ("perc2.ogg", "perc5.ogg")]
    snare = [bc.trim(start(load(P / "an-interesting-snare-drum-sound/best_snare_0.wav")), 0.6, 0.25)]
    made = []
    for base in (72, 64):
        t = np.arange(int(0.75 * RATE)) / RATE
        f = base * (1 + 0.6 * np.exp(-t / 0.05))
        body = np.sin(2 * np.pi * np.cumsum(f) / RATE) * np.exp(-t / 0.22)
        skin = noise(0.75, rng, 200, 2500) * np.exp(-t / 0.03) * 0.6
        made.append(bc.trim((body + 0.3 * np.sin(2 * np.pi * 2.3 * np.cumsum(f) / RATE) * np.exp(-t / 0.1) + skin).astype(np.float32), 0.75, 0.25))
    return {"horde": horde, "kick": kick, "tom": tom, "snare": snare, "made": made}


def march(takes, rng):
    """The drummer walking in: one beat a second for four seconds, left and right takes in turn, under quiet steps."""
    steps = [load(f) for f in sorted(AUDIO.glob("step_earth_*.ogg"))] or [load(AUDIO / "step_earth.ogg")]
    bed = mix([(steps[rng.integers(len(steps))], 0.55 * i, 0.25) for i in range(8)], 4.4)
    beats = [even(x, LEVELS["drum_beat"]) for x in takes]
    out = even(bed, -30)
    for i in range(4):
        b = beats[i % len(beats)]
        s = int((0.2 + i) * RATE)
        out[s:s + len(b)] += b[:len(out) - s]
    return out


# ---------------------------------------------------------------- the rat coming

def squeaks(rng):
    """Found: the squeaky rat's attack and pain calls, a mouse imitation, a tiny creature's cry played high; made: a squeak
    from numbers (a quick chirp up and down) over a patter of tiny feet."""
    rat = [bc.trim(load(RAT / f), 0.5, 0.05) for f in ("qubodupSqueakyRatAttack.ogg", "qubodupSqueakyRatPain.ogg", "qubodupSqueakyRatDeath.ogg")]
    mouse = [bc.trim(start(load(P / "mouse-imitation/mouse-2.wav")), 0.9, 0.15)]
    tiny = [bc.trim(speed(start(load(P / "tiny-creatures-sounds/battlecry1.ogg")), 1.5), 0.6, 0.15)]
    made = []
    for base in (2600, 3100):
        t = np.arange(int(0.45 * RATE)) / RATE
        chirps = np.zeros_like(t)
        for at in (0.0, 0.16):
            u = np.clip(t - at, 0, None)
            on = (t >= at) & (u < 0.12)
            f = base * (1 + 0.35 * np.sin(np.pi * np.clip(u / 0.12, 0, 1)))
            chirps += on * np.sin(2 * np.pi * np.cumsum(f) / RATE) * np.sin(np.pi * np.clip(u / 0.12, 0, 1))
        feet = sum(noise(0.45, rng, 1500, 6000) * np.exp(-np.clip(t - k * 0.035, 0, None) / 0.006) * (t >= k * 0.035) for k in range(12)) * 0.4
        made.append((chirps * 0.8 + feet).astype(np.float32))
    return {"rat": rat, "mouse": mouse, "tiny": tiny, "made": made}


def raid(takes, rng):
    """Three rats setting off, a squeak each, half a second apart."""
    out = np.zeros(int(2.4 * RATE), np.float32)
    for i in range(3):
        x = even(speed(takes[i % len(takes)], rng.uniform(0.94, 1.08)), LEVELS["rat_squeak"])
        s = int((0.2 + 0.55 * i) * RATE)
        out[s:s + len(x)] += x[:len(out) - s]
    return out


# ---------------------------------------------------------------- the rat eating

def eats(rng):
    """Found: the eating crunches played a little higher (a small mouth), a rabbit chewing, the messy feast; made: a gnaw
    from numbers (fast little scrapes of filtered noise) ending on a crunch."""
    crunch = [bc.trim(speed(start(load(CRUNCH / ("crunch.%d.ogg" % k))), 1.3), 0.7, 0.2) for k in (1, 3, 5)]
    rabbit = bc.slices(P / "rabbit-eating/RabbitEating.wav", 2, 0.9, 0.25, gap=1.5)
    feast = [x for x in bc.slices(P / "the-messy-feast/messyeaters.mp3", 4, 0.9, 0.25, gap=2.0) if len(x) >= 0.5 * RATE][:2]   # a hit near the file's end cuts short
    made = []
    for rate in (14, 18):
        t = np.arange(int(0.7 * RATE)) / RATE
        scrape = noise(0.7, rng, 2500, 8000) * (0.5 + 0.5 * np.sign(np.sin(2 * np.pi * rate * t))) * np.clip((0.5 - t) / 0.1, 0, 1)
        snap = noise(0.7, rng, 600, 5000) * np.exp(-np.clip(t - 0.5, 0, None) / 0.03) * (t >= 0.5) * 2.0
        made.append((scrape * 0.5 + snap).astype(np.float32))
    return {"crunch": crunch, "rabbit": rabbit, "feast": feast, "made": made}


def feast_moment(takes, rng):
    """Rats at a storehouse: an eat every 0.6 s for three seconds, two of them overlapping."""
    out = np.zeros(int(3.2 * RATE), np.float32)
    for i, at in enumerate((0.1, 0.5, 0.9, 1.5, 1.8, 2.4)):
        x = even(speed(takes[i % len(takes)], rng.uniform(0.92, 1.1)), LEVELS["rat_eat"])
        s = int(at * RATE)
        out[s:s + len(x)] += x[:len(out) - s]
    return out


# ---------------------------------------------------------------- the page

def found(name, line, takes, source):
    return dict(name=name + " (found)", line=line, made=takes, source=source, licence=CC0)


def made(name, line, takes, source="Made from numbers"):
    return dict(name=name + " (made)", line=line, made=takes, source=source, licence=MADE)


def page(d, s, e, moments):
    groups = [
        ("D", "War drum: one beat a second while a drummer lives (pick one)", [
            found("Kick, slowed", "A bass drum played slower, so it booms like a big hand drum. Two takes.", d["kick"],
                  "fvcalderan, 52 CC0 drums and synths (kick 3 and 6), https://opengameart.org/content/52-cc0-drums-and-synths"),
            found("War drums loop", "Short bursts cut from a band of big war drums: each is a small roll, not one hit. Three takes.", d["horde"],
                  "William Hector, Horde war drums loop, https://opengameart.org/content/horde-war-drums-loop"),
            found("Low percussion, slowed", "A hand drum played much slower: a deep wooden thud. Two takes.", d["tom"],
                  "fvcalderan, 52 CC0 drums and synths (perc 2 and 5)"),
            found("Snare", "A crisp marching snare, lighter than a war drum.", d["snare"],
                  "Spring Spring, An interesting snare drum sound, https://opengameart.org/content/an-interesting-snare-drum-sound"),
            made("Skin drum", "A low tone falling in pitch under a slap on the skin. Two takes, the second deeper.", d["made"])]),
        ("DM", "The moment: a drummer marching, four beats", [
            dict(name=n, line="Four beats one second apart over quiet steps.", made=[m], source=src, licence=lic, raw=True) for n, m, src, lic in moments["drum"]]),
        ("R", "Rats coming: a rat picks what to eat and runs (pick one)", [
            found("Squeaky rat", "A real rat's squeaks: angry, hurt, dying. Three takes.", s["rat"],
                  "qubodup, Squeaky rat, https://opengameart.org/content/squeaky-rat"),
            found("Mouse imitation", "A person squeaking like a mouse: longer and funnier.", s["mouse"],
                  "AntumDeluge, Mouse imitation, https://opengameart.org/content/mouse-imitation"),
            found("Tiny creature, high", "A small creature's battle cry, played half again as high.", s["tiny"],
                  "fvcalderan, Tiny creatures sounds, https://opengameart.org/content/tiny-creatures-sounds"),
            made("Chirp and patter", "Two quick squeaks over the patter of tiny feet. Two takes.", s["made"])]),
        ("RM", "The moment: three rats setting off", [
            dict(name=n, line="Three squeaks half a second apart, each a touch higher or lower.", made=[m], source=src, licence=lic, raw=True) for n, m, src, lic in moments["raid"]]),
        ("E", "Rats eating your stock (pick one)", [
            found("Eating crunches, higher", "Crunchy bites played a little higher, a small mouth. Three takes.", e["crunch"],
                  "StarNinjas, 7 eating crunches, https://opengameart.org/content/7-eating-crunches"),
            found("Rabbit eating", "A rabbit chewing: soft quick nibbling. Two takes.", e["rabbit"],
                  "Voltiment555, Rabbit eating, https://opengameart.org/content/rabbit-eating"),
            found("Messy feast", "Wet greedy eating, gross. Two takes.", e["feast"],
                  "Eldritch Grim, The messy feast, https://opengameart.org/content/the-messy-feast"),
            made("Gnaw and snap", "Fast little scrapes of teeth ending on a crunch. Two takes.", e["made"])]),
        ("EM", "The moment: rats at a storehouse", [
            dict(name=n, line="Six bites over three seconds, two at once at times.", made=[m], source=src, licence=lic, raw=True) for n, m, src, lic in moments["feast"]]),
    ]
    sub = ("Real sounds for the war drummer and the hoard rat, to replace the stand-ins (the ram's boom, the kite's screech, the pile scrabble). "
           "Each moment has found sounds (free CC0 from OpenGameArt, labelled found) and made ones (labelled made). The first card of each "
           "is already in the game: pick another and it is swapped. Nobody has listened yet: cut and levelled by measuring, not by ear. "
           "Hover or tap a name for the source.")
    then = [
        ("War drum", "One beat a second while a drummer lives, never two at once; the game picks one of the takes each beat."),
        ("Rats coming", "One squeak when a rat picks what to eat next, at most two at once."),
        ("Rats eating", "One bite each time a rat eats from a storehouse, a workshop or a camp, at most three at once."),
        ("Free to use", "Every found sound is CC0, listed in CREDITS.md and the game's LICENSES.md."),
    ]
    return dict(title="War drummer and hoard rat sounds", sub=sub, seconds=4, fade=0.2, then=then, groups=groups)


def main():
    rng = np.random.default_rng(1126)
    d, s, e = drums(rng), squeaks(rng), eats(rng)
    moments = {
        "drum": [("Kick, slowed", march(d["kick"], rng), "fvcalderan, 52 CC0 drums and synths", CC0),
                 ("War drums loop", march(d["horde"], rng), "William Hector, Horde war drums loop", CC0),
                 ("Skin drum (made)", march(d["made"], rng), "Made from numbers", MADE)],
        "raid": [("Squeaky rat", raid(s["rat"], rng), "qubodup, Squeaky rat", CC0),
                 ("Chirp and patter (made)", raid(s["made"], rng), "Made from numbers", MADE)],
        "feast": [("Eating crunches", feast_moment(e["crunch"], rng), "StarNinjas, 7 eating crunches", CC0),
                  ("Rabbit eating", feast_moment(e["rabbit"], rng), "Voltiment555, Rabbit eating", CC0),
                  ("Gnaw and snap (made)", feast_moment(e["made"], rng), "Made from numbers", MADE)],
    }
    bc.build(page(d, s, e, moments), "monster-sounds.html")
    if len(sys.argv) > 2 and sys.argv[2] == "write":
        out = [("drum_beat_%d.ogg" % (i + 1), x, "drum_beat") for i, x in enumerate(d["kick"])]   # the loop's takes are small rolls, they blur at one a second
        out += [("rat_squeak_%d.ogg" % (i + 1), x, "rat_squeak") for i, x in enumerate(s["rat"])]
        out += [("rat_eat_%d.ogg" % (i + 1), x, "rat_eat") for i, x in enumerate(e["crunch"])]
        for name, x, lv in out:
            report(name, write_clip(x, AUDIO / name, LEVELS[lv]))


if __name__ == "__main__":
    main()
