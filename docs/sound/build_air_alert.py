#!/usr/bin/env python3
"""The flyer warning (19 Nov 2026, Yassine via shift-ui: "have an alert when bats approach sneaky"; it then grew to bats
and kites, "Aerial attack spotted"). World plays row Alert.AirSpotted when flyers head for one of our buildings, with a
6 s cooldown (shift-world, 19 Nov). Builds docs/sound/air-alert.html: the warning made and found side by side, alone and
in a quiet night, and with "write" writes his picks (19 Nov: the bat screech C0, then hero line A1 or A2) as
alert_air_spotted_1 and 2.ogg.

Usage: build_air_alert.py <spoken folder> <download folder> [write]
The spoken folder is speak.py --only alerts (lines alert_air_spotted_1 to 3 in voice_lines.json, the hero's voice).
The download folder is fetch_oga.py with these CC0 OpenGameArt packs, credited in CREDITS.md: bat-screeches
(AntumDeluge), 95-sfx-pack-beats-warrior-nian (liujiajun), dragon-flap-0 (VishwaJai). Nobody has listened yet: the
picks were made by measuring, and the page plays nothing until he presses play.
"""
import pathlib
import sys

import numpy as np

import build_choices as bc
from build_steps import even, report, write_clip
from build_voices import APACHE, pitch, room, tidy
from build_wall_hits import mix, speed, start
from measure_steps import RATE, load

SPOKEN = pathlib.Path(sys.argv[1])
DL = pathlib.Path(sys.argv[2])
AUDIO = pathlib.Path(__file__).resolve().parents[2] / "unity/Assets/Hollowtide/Art/Audio"
LEVEL = -14       # as loud as the hero's other alerts (Alert.EnemySpotted, Alert.UnderAttack: -14 dB)
CC0 = bc.CC0
MADE = ("Made here", "made here")


def t_of(seconds):
    return np.arange(int(seconds * RATE)) / RATE


def fade_end(x, fade=0.05):
    x = x.copy()
    n = min(int(fade * RATE), len(x))
    x[-n:] *= np.linspace(1, 0, n)
    return x


def cut(x, seconds, fade=0.08):
    return fade_end(start(x)[:int(seconds * RATE)], fade)


def flutter(rng, seconds=0.9, rate=14.0, swell=True):
    """Leathery wings: short puffs of soft noise, rate a second, swelling in as the flyers come close."""
    out = np.zeros(int(seconds * RATE), np.float32)
    beat = 1 / rate
    at = 0.0
    while at < seconds - 0.05:
        n = int(0.05 * RATE)
        t = t_of(0.05)
        puff = rng.standard_normal(n) * np.sin(np.pi * t / 0.05) ** 2
        puff = np.convolve(puff, np.ones(6) / 6, mode="same")       # dull it: a wing, not a hiss
        g = (0.3 + 0.7 * at / seconds) if swell else 1.0
        s = int(at * RATE)
        k = min(n, len(out) - s)
        out[s:s + k] += g * rng.uniform(0.7, 1.0) * puff[:k]
        at += beat * rng.uniform(0.85, 1.15)
    return out


def squeak(rng, f=5200, seconds=0.06):
    """One tiny bat chirp: a quick sweep down, high and thin."""
    t = t_of(seconds)
    fr = f * (0.7 ** (t / seconds))
    return (np.sin(2 * np.pi * np.cumsum(fr) / RATE) * np.sin(np.pi * t / seconds) ** 2).astype(np.float32)


def place(out, x, at, gain=1.0):
    s = int(at * RATE)
    n = min(len(x), len(out) - s)
    if n > 0:
        out[s:s + n] += gain * x[:n]


def voices():
    out = []
    for n, line in enumerate(["Aerial attack spotted!", "Flyers incoming!", "Eyes on the sky!"], 1):
        x = room(pitch(tidy(load(SPOKEN / f"alert_air_spotted_{n}.wav")), -1), 40 + n)
        out.append(("made", f'Hero: "{line}"', "The hero calls it, same voice as his Enemy spotted.", x,
                    "Kokoro speech model, speaker am_adam (the hero's voice), pitch -1, a small room added here", APACHE))
    return out


def made(rng):
    a = flutter(rng)
    for at in (0.35, 0.5, 0.72):
        place(a, squeak(rng, rng.uniform(4600, 5600)), at, 0.5)
    b = mix([(flutter(rng, 0.8), 0, 0.6), (load(AUDIO / "alert_edge_1.ogg"), 0.25, 1.0)], 1.4)
    c = np.zeros(int(0.9 * RATE), np.float32)
    for at, f in ((0.0, 1760), (0.18, 1320), (0.45, 1760), (0.63, 1320)):   # two quick low-high pairs, like a hushed warning whistle
        t = t_of(0.14)
        place(c, (np.sin(2 * np.pi * f * t) * np.sin(np.pi * t / 0.14) ** 2).astype(np.float32), at)
    c = mix([(c, 0, 1.0), (flutter(rng, 0.9, swell=False), 0, 0.35)], 0.9)
    return [
        ("made", "Wings and squeaks", "Wings swell in close, three little bat chirps on top. No bell, no voice: sneaky.", fade_end(a), "Made from numbers", MADE),
        ("made", "Wings, then the bell", "Wings swell in, then the game's own out-of-view bell.", fade_end(b),
         "Made here: numbers and the game's alert bell (alert_edge_1)", MADE),
        ("made", "Hushed whistle", "Two soft low-high whistle pairs over a light flutter, like a lookout's signal.", fade_end(c), "Made from numbers", MADE),
    ]


def found():
    bats = DL / "bat-screeches"
    flap = load(DL / "dragon-flap-0/dragonflap.wav")
    d = mix([(cut(flap, 0.8), 0, 0.8), (load(bats / "bat_02.ogg"), 0.3, 1.0)], 1.2)
    e = mix([(cut(flap, 0.8), 0, 0.8), (load(AUDIO / "kite_screech_1.ogg"), 0.3, 0.9)], 1.4)
    return [
        ("found", "Bat screech", "A real bat screech, short and high.", fade_end(load(bats / "bat_01.ogg")), "AntumDeluge, Bat screeches (bat_01), CC0", CC0),
        ("found", "Bat squeak, game style", "A small cartoon bat call.", fade_end(load(DL / "95-sfx-pack-beats-warrior-nian/snd_bat.ogg")),
         "liujiajun, 95 SFX pack, Beats Warrior Nian (snd_bat), CC0", CC0),
        ("found", "Wing flaps, bat screech", "Big wing flaps, then a bat screech.", fade_end(d),
         "Two found clips put together: VishwaJai, Dragon flap; AntumDeluge, Bat screeches (bat_02), CC0", CC0),
        ("found", "Wing flaps, kite screech", "Wing flaps, then the kite's own screech from the game: covers both flyers.", fade_end(e),
         "Two found clips put together: VishwaJai, Dragon flap; the game's kite screech (kite_screech_1), CC0", CC0),
    ]


def moment(x, rng):
    """A quiet night at the camp: crickets and the wind, then the warning once, and again 6 s later (world's cooldown)."""
    out = np.zeros(int(9.0 * RATE), np.float32)
    bed = even(load(AUDIO / "night_crickets.ogg"), -30)
    wind = even(load(AUDIO / "night_wind_loop.ogg"), -32)
    place(out, bed[:len(out)], 0)
    place(out, wind[:len(out)], 0)
    place(out, x, 1.0)
    place(out, speed(x, rng.uniform(0.97, 1.03)), 7.0)
    return out


PICKS = ("A1", "A2")   # Yassine, 19 Nov: A1 "Flyers incoming!", A2 "Eyes on the sky!" and C0 the bat screech
VOICE_AT = 0.7          # seconds into the screech when the hero speaks: its loud part is over by then (measured on its waveform)


def keyed(cards):
    """The cards by their page name: A0, B1, C3 ..."""
    out, seen = {}, {}
    for k, n, l, x, s, lic in cards:
        key = "A" if "Kokoro" in s else ("B" if k == "made" else "C")
        out["%s%d" % (key, seen.get(key, 0))] = x
        seen[key] = seen.get(key, 0) + 1
    return out


def picked(cards):
    """His pick: the bat screech, then one of his two hero lines. The game's row plays one clip at a time, so each clip
    holds both: the screech, and the hero's line coming in as it fades."""
    k = keyed(cards)
    return [even(mix([(k["C0"], 0, 0.8), (k[p], VOICE_AT, 1.0)], VOICE_AT + len(k[p]) / RATE), LEVEL) for p in PICKS]


def page(cards, rng):
    g = {k: [] for k in "KABCMNP"}
    src = "Two clips put together: AntumDeluge, Bat screeches (bat_01), CC0; the hero's line, Kokoro speech model, speaker am_adam, Apache 2.0"
    for x, line, n in zip(picked(cards), ("Flyers incoming!", "Eyes on the sky!"), (1, 2)):
        g["K"].append(dict(name='picked %d: bat screech, "%s"' % (n, line), line="In the game now as alert_air_spotted_%d: the screech, then the hero." % n,
                           made=[x], source=src, licence=APACHE, raw=True))
        g["K"].append(dict(name='picked %d in a quiet night' % n, line="A quiet night, then this warning, and again 6 s later.",
                           made=[moment(x, rng)], source=src, licence=APACHE, raw=True))
    for i, (kind, name, line, x, src, lic) in enumerate(cards):
        key = "A" if "Kokoro" in src else ("B" if kind == "made" else "C")
        g[key].append(dict(name="%s: %s" % (kind, name), line=line, made=[x], source=src, licence=lic, raw=True))
        g[{"A": "M", "B": "N", "C": "P"}[key]].append(dict(name="%s: %s" % (kind, name), line="A quiet night, then this warning, and again 6 s later.",
                           made=[moment(x, rng)], source=src, licence=lic, raw=True))
    sub = ("Bats and kites head for one of your buildings: one short warning so you look up. Picked 19 Nov: A1, A2 and C0. Each warning "
           "is the bat screech C0, then the hero says A1 or A2, one at random (row K, in the game). Below, every choice as it was offered: hero lines "
           "A0 to A2, made B0 to B2, found C0 to C3, each in a quiet night (M, N, P). Levelled by measuring to -14 dB like the hero's other alerts. "
           "Hover or tap a name for the source.")
    then = [
        ("When it plays", "World plays it when flyers head for one of our buildings, at most once every 6 s (row Alert.AirSpotted)."),
        ("Picked", "Bat screech then \"Flyers incoming!\" or \"Eyes on the sky!\", one at random, both in one clip each."),
        ("Loudness", "-14 dB, the same as Enemy spotted and Under attack."),
        ("Free to use", "Found ones are CC0 from OpenGameArt, listed in CREDITS.md; the voice is Kokoro (Apache 2.0), as his other lines."),
    ]
    return dict(title="Flyer warning", sub=sub, seconds=1, fade=0.1, then=then,
                groups=[("K", "Picked: the bat screech, then the hero", g["K"]), ("A", "The hero calls it", g["A"]), ("B", "Made here, no voice", g["B"]), ("C", "Found", g["C"]),
                        ("M", "The hero lines in a quiet night", g["M"]), ("N", "The made ones in a quiet night", g["N"]),
                        ("P", "The found ones in a quiet night", g["P"])])


def main():
    rng = np.random.default_rng(1119)
    cards = [(k, n, l, even(x, LEVEL), s, lic) for k, n, l, x, s, lic in voices() + made(rng) + found()]
    for k, n, l, x, s, lic in cards:
        print("%-40s %4.2f s" % ("%s: %s" % (k, n), len(x) / RATE), flush=True)
    if len(sys.argv) > 3 and sys.argv[3] == "write":
        for n, x in enumerate(picked(cards), 1):
            name = "alert_air_spotted_%d.ogg" % n
            report(name, write_clip(x, AUDIO / name, LEVEL))
    bc.build(page(cards, rng), "air-alert.html")


if __name__ == "__main__":
    main()
