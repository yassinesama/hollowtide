#!/usr/bin/env python3
"""The skeleton catapult throws a whole runner over the wall (19 Nov 2026, Yassine via game design): the runner flies,
lands (half damage) and attacks where it falls. Game design's ask: "a rising then falling waaaah yell or whistle for the
arc, and a bony crash with a little oof on landing", in the family of the TNT laugh and the head boing. Builds
docs/sound/runner-fling.html: the yell and the landing, made and found side by side, alone and in the moment (catapult
creak and release, the yell over the wall, the crash), and with "write" writes his picks (19 Nov): runner_fling_yell_1
and 2 (made A0, A1) and runner_fling_land_1 to 3 (made C0 to C2).

Usage: build_runner_fling.py <voice download folder> <effects download folder> [write]
The voice folder (fetch_oga.py) holds these CC0 OpenGameArt packs, credited in CREDITS.md: male-gruntyelling-sounds
(HaelDB, CC0 or OGA-BY, we take CC0), goblins-sound-pack, hurt-sound-effects (EZduzziteh), high-pitch-scream-sounds2.
The effects folder is the one build_wall_bonk.py uses (100-cc0-sfx, rubberduck). The yells were chosen by measuring how
their pitch moves with glide_scan.py, not by ear: nobody has listened yet.
"""
import pathlib
import sys

import numpy as np

import build_choices as bc
from build_steps import even, report, write_clip
from build_wall_hits import mix, speed, start
from measure_steps import RATE, load

VOICE = pathlib.Path(sys.argv[1])
FX = pathlib.Path(sys.argv[2]) / "100-cc0-sfx/100-CC0-SFX_0"
YELLS = VOICE / "male-gruntyelling-sounds/yelling_sounds/yelling sounds"
GOBLIN = VOICE / "goblins-sound-pack/goblins_0/goblins"
HURT = VOICE / "hurt-sound-effects"
AUDIO = pathlib.Path(__file__).resolve().parents[2] / "unity/Assets/Hollowtide/Art/Audio"
FLIGHT = 1.5       # seconds in the air: sim's ThrowFlightSeconds default (sim 8790aaa7, Tables.cs), no content file sets flightSeconds
LEVELS = {"yell": -17, "land": -15}   # the yell as loud as the TNT laugh, the landing a touch over it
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


def fit(x, seconds):
    """Squeeze or stretch a clip to a length by playing it faster or slower (the pitch moves with it)."""
    return speed(start(x), len(start(x)) / (seconds * RATE))


VOWELS = {"a": [(800, 90), (1200, 110), (2500, 160)], "o": [(500, 80), (850, 100), (2400, 160)],
          "u": [(320, 70), (800, 100), (2250, 160)]}


def voice(f0, vowel, rng, breath=0.05):
    """A cartoon voice: a buzz of harmonics on the pitch line f0 (Hz per sample), coloured by the vowel's three mouth
    peaks (formants), so it says "aaa" or "ooo"."""
    ph = 2 * np.pi * np.cumsum(f0) / RATE
    out = np.zeros(len(f0))
    for k in range(1, 40):
        fk = k * f0
        g = sum(np.exp(-((fk - F) / B) ** 2 / 2) * (1.0 if i == 0 else 0.6 / i) for i, (F, B) in enumerate(VOWELS[vowel]))
        g = g * (fk < 5000) / k ** 0.6
        out += g * np.sin(k * ph)
    out *= 1 + breath * np.convolve(rng.standard_normal(len(out)), np.ones(8) / 8, mode="same")
    return out.astype(np.float32)


def arc(lo, top, end, seconds, peak_at=0.35, vib=6.0):
    """A pitch line that climbs from lo to top by peak_at of the way, then falls to end, with a wobble that grows."""
    t = t_of(seconds)
    k = t / seconds
    up = lo * (top / lo) ** np.clip(k / peak_at, 0, 1)
    down = top * (end / top) ** np.clip((k - peak_at) / (1 - peak_at), 0, 1)
    f = np.where(k < peak_at, up, down)
    return f * (1 + 0.03 * k * np.sin(2 * np.pi * vib * t))


def env(seconds, attack=0.04, release=0.15):
    t = t_of(seconds)
    return np.minimum(t / attack, 1) * np.clip((seconds - t) / release, 0, 1)


def whistle(f, rng):
    ph = 2 * np.pi * np.cumsum(f) / RATE
    breath = np.convolve(rng.standard_normal(len(f)), np.ones(12) / 12, mode="same") * 0.08
    return ((np.sin(ph) + 0.08 * np.sin(2 * ph)) * (1 + breath)).astype(np.float32)


def bend(x, f, base):
    """Bend a found voice along a pitch line: play it faster where f is above base, slower where below."""
    pos = np.cumsum(f / base)
    pos = pos[pos < len(x) - 1]
    return np.interp(pos, np.arange(len(x)), x).astype(np.float32)


def yells_made(rng):
    s = FLIGHT
    y0 = voice(arc(260, 620, 200, s), "a", rng) * env(s)
    y1 = whistle(arc(600, 1600, 380, s, peak_at=0.4), rng) * env(s, 0.03, 0.12)
    found = fit(load(YELLS / "1yell9.wav"), 1.5 * s)   # the most whistle-like found voice (291 to 409 Hz, tonal 0.94, measured), stretched so the bend fills the flight
    y2 = fade_end(bend(found, arc(1.0, 1.9, 0.75, s), 1.0), 0.15)   # the pitch line as a speed: 1 is as recorded
    return [
        ("made", "Cartoon waaah", "A made cartoon voice going waaAAAaah: up as it flies, down as it falls.", y0.astype(np.float32), "Made from numbers"),
        ("made", "Slide whistle arc", "A slide whistle up then down over the arc, no voice.", y1, "Made from numbers"),
        ("made", "Found voice, bent", "A found man's yell bent up then down along the arc.", y2,
         "Made here from a CC0 voice: HaelDB, Male grunt and yelling sounds (1yell9)"),
    ]


def yells_found():
    g = mix([(load(GOBLIN / "goblin-3.wav"), 0, 1.0), (load(GOBLIN / "goblin-8.wav"), 0.8, 0.9)], FLIGHT)
    return [
        ("found", "Rising yell", "A man's yell climbing from 452 to 1281 Hz (measured), cut at the landing.", cut(load(YELLS / "2yell3.wav"), FLIGHT, 0.15),
         "HaelDB, Male grunt and yelling sounds (2yell3), CC0"),
        ("found", "Falling yell", "A man's yell sliding down from 1410 to 291 Hz: the fall part of the arc.", cut(load(YELLS / "1yell15.wav"), FLIGHT, 0.15),
         "HaelDB, Male grunt and yelling sounds (1yell15), CC0"),
        ("found", "Goblin squeal", "Two goblin squeals put together: one going up, one coming down.", fade_end(g, 0.1),
         "Two found clips put together: goblins sound pack (goblin-3, goblin-8), CC0"),
        ("found", "Creature scream", "A high creature scream that climbs, cut to the flight.", cut(load(VOICE / "high-pitch-scream-sounds2/high_pitch_scream.mp3"), FLIGHT, 0.2),
         "High pitch scream sounds 2 (OpenGameArt), CC0"),
    ]


def thump(rng, seconds=0.3):
    t = t_of(seconds)
    f = 50 + 60 * np.exp(-t / 0.03)
    x = np.sin(2 * np.pi * np.cumsum(f) / RATE) * np.exp(-t / 0.08)
    n = rng.standard_normal(len(t)) * np.exp(-t / 0.012)
    n = np.convolve(n, np.ones(20) / 20, mode="same")
    return (x + 0.8 * n).astype(np.float32)


def clatter(rng, seconds=0.5, count=14):
    """Bones landing in a heap: many tiny dry knocks, close together at first, spreading out."""
    out = np.zeros(int(seconds * RATE), np.float32)
    for i in range(count):
        at = seconds * 0.8 * (i / count) ** 1.8 + rng.uniform(0, 0.01)
        t = t_of(0.05)
        f = rng.uniform(900, 2600)
        k = (np.sin(2 * np.pi * f * t) + 0.5 * np.sin(2 * np.pi * f * 2.7 * t)) * np.exp(-t / 0.008) * rng.uniform(0.4, 1) * (1 - 0.5 * i / count)
        s = int(at * RATE)
        n = min(len(k), len(out) - s)
        out[s:s + n] += k[:n]
    return out


def oof(rng, seconds=0.24):
    f = 230 * (150 / 230) ** (t_of(seconds) / seconds)
    return voice(f, "u", rng, 0.15) * env(seconds, 0.01, 0.1)


def lands_made(rng):
    bones = load(AUDIO / "die_bones_1.ogg")
    l0 = mix([(thump(rng), 0, 1.0), (clatter(rng), 0.01, 0.55), (oof(rng), 0.06, 0.7)], 0.7)
    l1 = mix([(thump(rng), 0, 1.0), (cut(bones, 0.5), 0.02, 0.6), (oof(rng), 0.08, 0.75)], 0.7)
    l2 = mix([(thump(rng), 0, 0.9), (clatter(rng, 0.4, 10), 0.01, 0.5), (voice(240 * (130 / 240) ** (t_of(0.4) / 0.4), "o", rng, 0.2) * env(0.4, 0.01, 0.2), 0.05, 0.75)], 0.7)
    return [
        ("made", "Thump, clatter, oof", "A soft body thump, a heap of little bone knocks, a short made oof.", fade_end(l0), "Made from numbers"),
        ("made", "Thump, game bones, oof", "The thump, the bones the runners already drop in the game, the made oof.", fade_end(l1),
         "Made here: numbers and the game's bones (die_bones_1, AntumDeluge, Bones 2, CC0)"),
        ("made", "Thump, clatter, ooohh", "The same crash with a longer, sadder ooohh.", fade_end(l2), "Made from numbers"),
    ]


def lands_found():
    a = mix([(cut(load(FX / "slam_02.ogg"), 0.3), 0, 1.0), (cut(load(FX / "dishes_01.ogg"), 0.5), 0.02, 0.45), (load(HURT / "hurt_03.mp3"), 0.05, 0.7)], 0.7)
    b = mix([(cut(load(AUDIO / "die_runner.ogg"), 0.6), 0, 1.0), (load(YELLS / "3grunt4.wav"), 0.04, 0.6)], 0.7)
    c = mix([(cut(load(FX / "hit_01.ogg"), 0.3), 0, 1.0), (cut(load(AUDIO / "die_bones_2.ogg"), 0.5), 0.02, 0.6), (load(GOBLIN / "goblin-11.wav"), 0.05, 0.7)], 0.7)
    return [
        ("found", "Slam, dishes, hurt", "A found slam, a clatter of crockery for the bones, a short found oof.", fade_end(a),
         "Three found clips put together: rubberduck, 100 CC0 SFX (slam_02, dishes_01); EZduzziteh, Hurt sound effects (hurt_03), CC0"),
        ("found", "Bones rattle, grunt", "The bones rattle the game uses when a runner dies, with a found grunt.", fade_end(b),
         "Two found clips put together: congusbongus, Bones rattle (die_runner); HaelDB, Male grunt and yelling sounds (3grunt4), CC0"),
        ("found", "Hit, bones, goblin grunt", "A found hit, the game's bones, a low goblin grunt.", fade_end(c),
         "Three found clips put together: rubberduck, 100 CC0 SFX (hit_01); AntumDeluge, Bones 2; goblins sound pack (goblin-11), CC0"),
    ]


def place(out, x, at, gain=1.0):
    s = int(at * RATE)
    n = min(len(x), len(out) - s)
    if n > 0:
        out[s:s + n] += gain * x[:n]


def moment(yell, land, rng):
    """The skeleton catapult at the wall: creak and release, the runner yells over the wall and crashes down; then two
    more throws close together, kept to the caps (2 yells at once, 3 landings)."""
    shot = even(load(AUDIO / "skullcat_shot.ogg"), -17)
    release = int(np.argmax(np.abs(shot))) / RATE      # the arm lets go at the loudest point of the throw
    out = np.zeros(int(6.0 * RATE), np.float32)
    for at in (0.1, 2.6, 3.3):
        place(out, speed(shot, rng.uniform(0.95, 1.05)), at)
        r = rng.uniform(0.94, 1.06)
        place(out, speed(yell, r), at + release, rng.uniform(0.85, 1.0))
        place(out, speed(land, rng.uniform(0.92, 1.08)), at + release + len(yell) / r / RATE - 0.05)
    return out


def page(yells, lands, rng):
    y_default, l_default = yells[0][3], lands[0][3]
    g = {k: [] for k in "ABCDMNPQ"}
    for kind, name, line, x, src in yells:
        lab, lic = "%s: %s" % (kind, name), (MADE if kind == "made" else CC0)
        g["A" if kind == "made" else "B"].append(dict(name=lab, line=line, made=[x], source=src, licence=lic, raw=True))
        g["M" if kind == "made" else "N"].append(dict(name=lab, line="Creak, release, this yell over the wall, the made crash L0; two more throws.",
                                                      made=[moment(x, l_default, rng)], source=src, licence=lic, raw=True))
    for kind, name, line, x, src in lands:
        lab, lic = "%s: %s" % (kind, name), (MADE if kind == "made" else CC0)
        g["C" if kind == "made" else "D"].append(dict(name=lab, line=line, made=[x], source=src, licence=lic, raw=True))
        g["P" if kind == "made" else "Q"].append(dict(name=lab, line="Creak, release, the made yell Y0 over the wall, this crash; two more throws.",
                                                      made=[moment(y_default, x, rng)], source=src, licence=lic, raw=True))
    sub = ("The skeleton catapult throws a runner over the wall: it yells in the air and crashes down. Two picks: the yell (made A0 to A2, "
           "found B0 to B3) and the landing (made C0 to C2, found D0 to D2). Each plays alone and in the throw (M, N for the yells, P, Q for the landings). "
           "Picked 19 Nov: yells A0 and A1, landings C0, C1 and C2, one at random each time, in the game. Levelled by measuring. Hover or tap a name for the source.")
    then = [
        ("When it plays", "The yell when the catapult lets go of a runner, the crash when it lands (sim's events, names to come)."),
        ("Flight", "Every yell is cut to %.1f s, sim's real flight time (measured in sim: a thrown runner is in the air 1.5 s)." % FLIGHT),
        ("Many at once", "At most 2 yells and 3 landings at the same time, a small pitch shift each time, so a volley of runners is not a choir."),
        ("Loudness", "Yell -17 dB like the TNT laugh, landing -15 dB."),
        ("Free to use", "Found ones are CC0 from OpenGameArt, listed in CREDITS.md; made ones are numbers and sounds already in the game."),
    ]
    return dict(title="Runner fling", sub=sub, seconds=1, fade=0.1, then=then,
                groups=[("A", "The yell alone, made here", g["A"]), ("B", "The yell alone, found", g["B"]),
                        ("C", "The landing alone, made here", g["C"]), ("D", "The landing alone, found", g["D"]),
                        ("M", "The throw with each made yell", g["M"]), ("N", "The throw with each found yell", g["N"]),
                        ("P", "The throw with each made landing", g["P"]), ("Q", "The throw with each found landing", g["Q"])])


def main():
    rng = np.random.default_rng(1119)
    yells = [(k, n, l, even(x, LEVELS["yell"]), s) for k, n, l, x, s in yells_made(rng) + yells_found()]
    lands = [(k, n, l, even(x, LEVELS["land"]), s) for k, n, l, x, s in lands_made(rng) + lands_found()]
    for k, n, l, x, s in yells + lands:
        print("%-32s %4.2f s" % ("%s: %s" % (k, n), len(x) / RATE), flush=True)
    if len(sys.argv) > 3 and sys.argv[3] == "write":
        # his picks (19 Nov): yells A0 and A1, landings C0 to C2, one at random each time
        for i in (0, 1):
            name = "runner_fling_yell_%d.ogg" % (i + 1)
            report(name, write_clip(yells[i][3], AUDIO / name, LEVELS["yell"]))
        for i in (0, 1, 2):
            name = "runner_fling_land_%d.ogg" % (i + 1)
            report(name, write_clip(lands[i][3], AUDIO / name, LEVELS["land"]))
    bc.build(page(yells, lands, rng), "runner-fling.html")


if __name__ == "__main__":
    main()
