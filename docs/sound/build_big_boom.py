#!/usr/bin/env python3
"""The exploder's big boom (19 Nov 2026, Yassine via game design: when the TNT guy blows up he wants "a big boom" with the
camera trembling). Builds docs/sound/big-boom.html: four made booms and four found ones side by side, each alone, then in
the game moment (runs in, laughs, BOOM) and three going off close together. Nothing is written to the game: the current
blast (tnt_blast_1 and 2) stays until he picks.

Usage: build_big_boom.py <tnt download folder> <boom download folder> [write]  (write puts his two picks out as tnt_boom_1 and 2)
- tnt folder (fetch_oga.py, earlier tonight): 25-cc0-bang-firework-sfx, synthesized-explosion, muffled-distant-explosion.
- boom folder (fetch_oga.py): chunky-explosion, explosion-0, battle-at-sea. All CC0, credited in CREDITS.md.
Standing rule from him (19 Nov): every pick shows found clips and made ones side by side, each labelled.

Made, each hitting hard at the start (a strong low thump) and carrying a 150 to 500 Hz body and a bright crack so it
still reads on laptop speakers, which play almost nothing under about 150 Hz:
1. Deep: a sub thump falling from 90 to 38 Hz, the cannon slowed down, a long low tail of 2.8 s.
2. Crack then rumble: a sharp high crack, then a rolling thunder rumble swelling in for 2 s.
3. Ka-boom: a cartoon "ka" click, then a fat bending "BOOM" with a wobble and a puff of smoke after, like the boing.
4. Debris: the blast, then wood splinters and pebbles raining down for 2 s.
Found: Joth's Chunky explosion, TinyWorlds' Explosion, Thimras' ship destroyed (wood breaking) and cannon on a wall.
Not picked by ear: shaped and levelled by measuring. All at LEVEL, louder than the blast today (-11) and under the
loudest boss roar.
"""
import pathlib
import sys

import numpy as np

import build_choices as bc
from build_steps import even, report, write_clip
from build_wall_hits import mix, speed, start
from measure_steps import RATE, load

TNT, BOOM = pathlib.Path(sys.argv[1]), pathlib.Path(sys.argv[2])
BANG = TNT / "25-cc0-bang-firework-sfx/25-CC0-bang-sfx"
AUDIO = pathlib.Path(__file__).resolve().parents[2] / "unity/Assets/Hollowtide/Art/Audio"
LEVEL = -9
CC0 = bc.CC0
MADE = ("Made here", "made here")


def band(x, lo, hi):
    """Keep only lo to hi Hz. Padded with silence to twice the length first, so the loud start does not wrap round onto the end."""
    n = 2 * len(x)
    f = np.fft.rfftfreq(n, 1 / RATE)
    s = np.fft.rfft(x, n)
    s[(f < lo) | (f > hi)] = 0
    return np.fft.irfft(s, n)[:len(x)].astype(np.float32)


def noise(seconds, rng, lo, hi):
    return band(rng.standard_normal(int(seconds * RATE)).astype(np.float32), lo, hi)


def t_of(seconds):
    return np.arange(int(seconds * RATE)) / RATE


def thump(f0, f1, fall, seconds, decay, drive=1.0):
    """A low hit whose pitch drops from f0 to f1 (fall: seconds to get most of the way)."""
    t = t_of(seconds)
    f = f1 + (f0 - f1) * np.exp(-t / fall)
    x = np.sin(2 * np.pi * np.cumsum(f) / RATE) * np.exp(-t / decay) * np.minimum(t / 0.003, 1)
    return (np.tanh(drive * x) / np.tanh(drive)).astype(np.float32)


def shape(x, attack, decay, seconds=None):
    t = np.arange(len(x)) / RATE
    return (x * np.minimum(t / attack, 1) * np.exp(-t / decay)).astype(np.float32)


def tail_fade(x, seconds, fade):
    x = x[:int(seconds * RATE)].copy()
    n = int(fade * RATE)
    x[-n:] *= np.linspace(1, 0, n) ** 2
    return x


def deep(rng):
    cannon = speed(load(BANG / "cannon_02.ogg"), 0.7)
    tail = band(speed(load(TNT / "synthesized-explosion/synthetic_explosion_1.flac"), 0.55), 20, 700)
    rumble = shape(noise(3.0, rng, 28, 180), 0.25, 0.9)
    body = shape(noise(0.8, rng, 150, 600), 0.002, 0.14)
    x = mix([(thump(90, 38, 0.15, 1.6, 0.45, 1.6), 0, 1.0), (cannon, 0, 0.8), (body, 0, 0.9), (tail, 0.02, 0.55), (rumble, 0.05, 0.5)], 3.0)
    return tail_fade(x, 2.8, 1.2)


def crack_rumble(rng):
    crack = band(start(load(BANG / "bang_09.ogg")), 1200, 16000)
    shot = start(load(BANG / "shot_01.ogg"))
    t = t_of(2.4)
    roll = 1 + 0.6 * band(rng.standard_normal(len(t)).astype(np.float32), 2, 9) / 0.05   # a slow uneven roll, like thunder
    roll = np.clip(roll / np.abs(roll).max() * 0.6 + 0.6, 0.15, 1.2)
    rumble = (noise(2.4, rng, 30, 260) + 1.0 * noise(2.4, rng, 150, 500)) * roll
    rumble = (rumble * np.minimum(t / 0.18, 1) * np.exp(-np.maximum(t - 0.3, 0) / 0.7)).astype(np.float32)
    far = band(load(TNT / "muffled-distant-explosion/nenadsimic__muffled_distant_explosion.ogg"), 20, 900)
    x = mix([(crack, 0, 1.0), (shot, 0, 0.6), (thump(75, 45, 0.05, 0.4, 0.09), 0, 0.6), (rumble, 0.06, 0.75), (far, 0.1, 0.4)], 2.5)
    return tail_fade(x, 2.3, 0.9)


def ka_boom(rng):
    t = t_of(0.05)
    ka = (noise(0.05, rng, 1800, 7000) * np.exp(-t / 0.008) + 0.6 * np.sin(2 * np.pi * np.cumsum(900 - 6000 * t) / RATE) * np.exp(-t / 0.015)).astype(np.float32)
    t = t_of(1.0)
    wob = 1 + 0.08 * np.sin(2 * np.pi * 7 * t) * np.exp(-t / 0.3)
    f = (48 + 112 * np.exp(-t / 0.12)) * wob
    ph = 2 * np.pi * np.cumsum(f) / RATE
    boom = sum(np.sin(k * ph) / np.sqrt(k) for k in range(1, 9)) * np.exp(-t / 0.35) * np.minimum(t / 0.004, 1)
    boom = (np.tanh(1.4 * boom) + 0.35 * noise(1.0, rng, 80, 1500) * np.exp(-t / 0.18)).astype(np.float32)
    t = t_of(0.6)
    puff = (noise(0.6, rng, 300, 3000) * np.minimum(t / 0.06, 1) * np.exp(-t / 0.18)).astype(np.float32)
    x = mix([(ka, 0, 0.7), (boom, 0.09, 1.0), (puff, 0.55, 0.22)], 1.6)
    return tail_fade(x, 1.5, 0.3)


def debris(rng):
    tail = speed(load(TNT / "synthesized-explosion/synthetic_explosion_1.flac"), 0.8)
    layers = [(load(BANG / "cannon_02.ogg"), 0, 1.0), (load(BANG / "bang_06.ogg"), 0, 0.8), (tail, 0.02, 0.4),
              (thump(80, 40, 0.1, 0.8, 0.3, 1.4), 0, 0.7)]
    wood = [load(AUDIO / ("wall_crack_wood_%d.ogg" % i)) for i in (1, 2, 3)] + [load(AUDIO / ("chop_wood_%d.ogg" % i)) for i in (1, 2, 3)]
    stone = [load(AUDIO / ("stone_hit_%d.ogg" % i)) for i in (1, 2, 3)]
    for i in range(14):   # wood pieces landing, thicker early, thinning out
        at = 0.25 + 1.6 * (i / 14) ** 1.5 + rng.uniform(0, 0.08)
        w = speed(start(wood[rng.integers(len(wood))])[:int(0.14 * RATE)], rng.uniform(1.3, 1.9))
        layers.append((shape(w, 0.001, 0.05), at, rng.uniform(0.15, 0.35) * (1 - 0.4 * i / 14)))
    for i in range(6):    # pebbles
        s = speed(start(stone[rng.integers(3)])[:int(0.1 * RATE)], rng.uniform(1.8, 2.4))
        layers.append((shape(s, 0.001, 0.03), rng.uniform(0.35, 1.6), rng.uniform(0.1, 0.2)))
    for _ in range(45):   # splinters: tiny dry ticks
        tick = shape(noise(0.02, rng, 2500, 9000), 0.0005, 0.004)
        layers.append((tick, 0.2 + rng.exponential(0.5), rng.uniform(0.05, 0.14)))
    x = mix(layers, 2.8)
    return tail_fade(x, 2.6, 0.5)


def found():
    dl = BOOM
    return [
        ("Chunky", "A real recorded blast with a thick chunky middle and a long settle.", tail_fade(start(load(dl / "chunky-explosion/Chunky_Explosion.mp3")), 2.8, 1.0),
         "Joth, Chunky explosion, opengameart.org/content/chunky-explosion"),
        ("Short and loud", "A recorded explosion, tight and punchy, 1 s.", tail_fade(start(load(dl / "explosion-0/explosion.wav")), 1.0, 0.25),
         "TinyWorlds, Explosion, opengameart.org/content/explosion-0"),
        ("Ship blown apart", "A blast with wood breaking up after it (the first 3 s of a ship being destroyed).", tail_fade(start(load(dl / "battle-at-sea/ship_destroyed_short.ogg")), 3.0, 1.0),
         "Thimras, Battle at sea (ship destroyed), opengameart.org/content/battle-at-sea"),
        ("Cannonball on a wall", "A heavy hit and stone giving way, no water.", tail_fade(start(load(dl / "battle-at-sea/cannon_hit_wall_no_splash.ogg")), 2.5, 0.8),
         "Thimras, Battle at sea (cannon hit wall, no splash), opengameart.org/content/battle-at-sea"),
    ]


def run_in(rng):
    steps = [load(AUDIO / ("step_earth_%d.ogg" % i)) for i in range(1, 4)]
    return mix([(speed(steps[rng.integers(3)], 1.5), 0.13 * i, 0.5) for i in range(7)], 1.0)


def place(out, x, at, gain=1.0):
    s = int(at * RATE)
    n = min(len(x), len(out) - s)
    out[s:s + n] += gain * x[:n]


def moment(boom, rng):
    """One TNT guy: feet running in, the laugh on the fuse, the boom 1 s later (sim's fuse)."""
    out = np.zeros(int(1.9 * RATE + len(boom) + 0.3 * RATE), np.float32)
    place(out, even(run_in(rng), -26), 0)
    place(out, load(AUDIO / ("tnt_laugh_%d.ogg" % (rng.integers(3) + 1))), 0.9)
    place(out, boom, 1.9)
    return out


def three(boom, rng):
    """Three TNT guys close together, as the game plays it: fuses lit 0.25 s apart, only 2 laughs (the cap), then three
    booms (the cap is 3), each with the row's small pitch shift (8 percent) and volume shift (15 percent). They add up."""
    out = np.zeros(int(1.6 * RATE + len(boom) * 1.1 + 0.6 * RATE), np.float32)
    place(out, even(run_in(rng), -24), 0)
    for i, at in enumerate((0.4, 0.65, 0.9)):
        if i < 2:
            place(out, speed(load(AUDIO / ("tnt_laugh_%d.ogg" % (i + 1))), rng.uniform(0.9, 1.1)), at)
        place(out, speed(boom, rng.uniform(0.92, 1.08)), at + 1.0, rng.uniform(0.85, 1.0))
    return out


def limit(x, ceiling_db=-1.0, release=0.15):
    """A soft limiter like world's MasterLimiter (19 Nov: -1 dB ceiling, instant, back up over 0.15 s): when the sum goes over the ceiling, turn it down at once and
    come back up over release seconds, so three booms together get louder without crackling."""
    c = 10 ** (ceiling_db / 20)
    want = np.minimum(1.0, c / (np.abs(x) + 1e-9))
    g = np.empty_like(want)
    k = np.exp(-1 / (release * RATE))
    cur = 1.0
    for i, w in enumerate(want):   # down at once, back up slowly
        cur = w if w < cur else w + (cur - w) * k
        g[i] = cur
    look = int(0.002 * RATE)   # start turning down 2 ms early so the first wave is not cut flat
    g = np.minimum(g, np.concatenate([g[look:], np.ones(look)]))
    return (x * np.convolve(g, np.ones(look) / look, mode="same")).astype(np.float32)


def db(v):
    return 20 * np.log10(max(float(v), 1e-9))


def loud50(x, seconds=0.05):
    n = int(seconds * RATE)
    return db(np.sqrt(np.convolve(x * x, np.ones(n) / n, mode="valid")).max())


def numbers(x):
    """Measured: the loudest 50 ms, the same through a laptop (nothing under 200 Hz), and how much of the first half
    second is deep low end (under 150 Hz)."""
    head = x[:int(0.5 * RATE)]
    low = band(head, 20, 150)
    return dict(loud=loud50(x), laptop=loud50(band(x, 200, 20000)), low=100 * float((low ** 2).sum() / ((head ** 2).sum() + 1e-12)), peak=db(np.abs(x).max()))


def note(m):
    return (" Measured: loudest 50 ms %.1f dB (the loudest boss roar is -5.8, the blast today -10.1); on a laptop, with nothing under 200 Hz, %.1f dB; "
            "low end under 150 Hz is %d percent of the first half second; peak %.1f dB." % (m["loud"], m["laptop"], round(m["low"]), m["peak"]))


def page(booms, rng):
    groups = {"B": [], "M": [], "T": []}
    for kind, name, line, x, src in booms:
        lab = "%s: %s" % (kind, name)
        lic = MADE if kind == "made" else CC0
        m = numbers(x)
        print("%-30s %4.2f s  loudest 50 ms %6.1f  laptop %6.1f  low %3d%%  peak %5.1f" % (lab, len(x) / RATE, m["loud"], m["laptop"], m["low"], m["peak"]), flush=True)
        groups["B"].append(dict(name=lab, line=line, made=[x], source=src + "." + note(m), licence=lic, raw=True))
        groups["M"].append(dict(name=lab, line="Feet running in, the laugh on the fuse, BOOM 1 s later.", made=[moment(x, rng)], source=src, licence=lic, raw=True))
        raw = three(x, rng)
        tr = limit(raw)
        groups["T"].append(dict(name=lab, line="Three TNT guys a quarter second apart: two laughs (the cap), three booms stacking.", made=[tr],
                                source=("%s. Measured: added up as the game does today, the three peak at %.1f dB, over full scale, so they would crackle; "
                                        "here they go through the soft limiter world put on the game (19 Nov, MasterLimiter.cs), as in the game from the next build. Their loudest second is %.1f dB above one boom alone: the peaks stay at the top, "
                                        "the boom gets thicker and longer." % (src, db(np.abs(raw).max()), loud50(tr, 1.0) - loud50(x, 1.0))),
                                licence=lic, raw=True))
    sub = ("The exploder's boom, to pick one: four made here (B0 to B3) and four found real recordings, free to use (F0 to F3). "
           "The same number plays in the game moment (M for made, N for found) and three going off together (T for made, U for found). "
           "Nothing changed in the game: the blast today stays until you pick. Nobody has listened yet: made and levelled by measuring. "
           "Hover or tap a name for the source and the measured loudness.")
    then = [
        ("Loud", "All at the same level: louder than the blast today and every sound in the game but the loudest boss roar."),
        ("Laptop speakers", "Each has a strong middle and a crack on top, so it still hits on a laptop, which plays almost no deep bass; the measured laptop loudness is in each tooltip."),
        ("Many at once", "At most 3 booms and 2 laughs at the same time, as in the game today; three booms close together add up and get louder, as T and U show; a limiter on the game's whole sound (in from the next build) keeps them from crackling."),
        ("Camera shake", "The camera trembling on the boom is in the game (world, 19 Nov): it shakes on the same moment the boom starts, stronger the closer to the middle of the view, so the biggest hit and the shake land together."),
        ("Free to use", "Found ones are CC0 from OpenGameArt, listed in CREDITS.md; made ones use CC0 bangs and clips already in the game."),
    ]
    split = []
    for key, title, cards in (("B", "The boom alone", groups["B"]), ("M", "The moment: runs in, laughs, BOOM", groups["M"]), ("T", "Three going off close together", groups["T"])):
        split.append((key, title + ", made here", [c for c in cards if c["name"].startswith("made")]))
        split.append(({"B": "F", "M": "N", "T": "U"}[key], title + ", found", [c for c in cards if c["name"].startswith("found")]))
    return dict(title="Big boom", sub=sub, seconds=4, fade=0.2, then=then, groups=split)


def lifted(x, want=-12.0):
    """Level a made boom, and if a laptop would lose it (its loudness with nothing under 200 Hz under want), add the
    overtones of its own low end (squared, so they fade with it), a growl in the 160 to 1200 Hz range that small speakers do play, until it reaches want."""
    low = band(x, 25, 160)
    n = low / (np.abs(low).max() + 1e-9)
    h = band(n * np.abs(n), 160, 1200) * np.abs(x).max()   # squared, so the growl fades with the boom instead of holding
    for g in (0, 0.2, 0.4, 0.6, 0.8, 1.0, 1.3, 1.6, 2.0, 2.5, 3.0, 4.0):
        y = even(x + g * h, LEVEL)
        if numbers(y)["laptop"] >= want:
            break
    return y


def main():
    if len(sys.argv) > 3 and sys.argv[3] == "write":
        # 19 Nov, Yassine picked "f3 and n0": the cannonball on a wall (F3) and the Chunky explosion (N0 is found 0 in the
        # moment), written at the page's level as tnt_boom_1 and 2; the Exploded row picks one at random per blast.
        f = {n: x for n, _, x, _ in found()}
        for name, key in (("tnt_boom_1.ogg", "Cannonball on a wall"), ("tnt_boom_2.ogg", "Chunky")):
            report(name, write_clip(f[key], AUDIO / name, LEVEL))
        return
    rng = np.random.default_rng(1120)
    made = [("made", "Deep", "A deep heavy boom with a long low tail.", deep(rng), "Made here: a low thump from numbers, rubberduck's cannon slowed down, qubodup's synthesized explosion"),
            ("made", "Crack, rumble", "A sharp crack, then a rolling rumble like thunder.", crack_rumble(rng), "Made here: rubberduck's bang and shot, NenadSimic's muffled explosion, a rumble from numbers"),
            ("made", "Ka-boom", "A cartoon ka, then a fat bending BOOM and a puff of smoke.", ka_boom(rng), "Made from numbers"),
            ("made", "Debris", "The blast, then wood splinters and pebbles raining down.", debris(rng), "Made here: rubberduck's cannon and bang, qubodup's explosion, the wood cracks, chops and stone hits in the game")]
    booms = [(k, n, l, lifted(x), s) for k, n, l, x, s in made]
    booms += [("found", n, l, even(x, LEVEL), s) for n, l, x, s in found()]
    for name in ("tnt_blast_1.ogg", "boss_roar.ogg"):
        if not (AUDIO / name).exists():   # the old blast left the game on 19 Nov; it measured -10.1 dB, written into the page notes
            continue
        m = numbers(load(AUDIO / name))
        print("%-30s loudest 50 ms %6.1f  laptop %6.1f  low %3d%%  (game today)" % (name, m["loud"], m["laptop"], m["low"]), flush=True)
    bc.build(page(booms, rng), "big-boom.html")


if __name__ == "__main__":
    main()
