#!/usr/bin/env python3
"""Sounds for the new monsters (19 Nov 2026, game design's night ask while Yassine sleeps), and their page.

Usage: build_new_monsters.py <folder from fetch_oga.py> [write]
The folder holds these OpenGameArt packs, all CC0 (in CREDITS.md): tiny-creatures-sounds witch-cackle evil-cackle-laugh-2
synthesized-explosion 25-cc0-bang-firework-sfx. Everything else is made from clips already in the game or from numbers.
Without "write" it builds docs/sound/new-monsters.html; with "write" it also writes the stand-in clips to Art/Audio
(19 Nov, Yassine: "for the laughs, can use all of them", so all three are written as tnt_laugh_1 to 3 and the game picks
one at random each time). Not picked by ear: shaped and levelled by measuring.

Events (sim, 19 Nov), each with the enemy kind and a place:
- exploder (the TNT guy): FuseLit at the start of a 1 s fuse, then Exploded. His ask: "I want the TNT guys to laugh with a
  funny voice before they explode". The laugh plays on FuseLit, 0.6 to 1 s, so it ends as the blast comes.
- ram carrier: AttackWindup when it draws back, EnemyStruck at the blow on the wall.
- skeleton catapult: ShotFired and ProjectileLanded with its own projectile, skullRock.
- shield dome: DomeUp, DomeDown, and Bounced when an arrow stops on it. A ballista bolt going through is a plain hit
  today; DomePierced is a row waiting for an event (asked).
- runner pile: PileFormed when runners start climbing over each other at a wall.
- head step (19 Nov, Yassine: "a sound for when a skeleton steps on the head of his ally", then "like a boing, boing"): a
  short cartoon spring boing, pitch bending up, one per climb stage (a climber stepping onto the row in front), three
  takes at slightly different pitches. Event name asked of sim.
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
BANG = P / "25-cc0-bang-firework-sfx/25-CC0-bang-sfx"
LEVELS = {"laugh": -17, "blast": -11, "ram_windup": -18, "ram_hit": -12, "skullcat_shot": -17, "skullcat_land": -14,
          "dome_up": -20, "dome_ping": -21, "dome_break": -15, "pile_scrabble": -22, "head_boing": -20}


def cut(x, a, b, fade=0.08):
    x = x[int(a * RATE):int(b * RATE)].copy()
    n = min(int(fade * RATE), len(x))
    x[-n:] *= np.linspace(1, 0, n)
    x[:44] *= np.linspace(0, 1, 44)
    return x


def tone(freqs, seconds, decay, rng=None, gains=None):
    """A struck or held tone: partials at freqs (Hz), each fading at its own rate (decay seconds to a third)."""
    t = np.arange(int(seconds * RATE)) / RATE
    out = np.zeros_like(t)
    for i, f in enumerate(freqs):
        g = gains[i] if gains else 1 / (i + 1)
        out += g * np.sin(2 * np.pi * f * t + (rng.uniform(0, 6) if rng is not None else 0)) * np.exp(-t / (decay / (1 + 0.4 * i)))
    return out.astype(np.float32)


def noise(seconds, rng, lo, hi):
    x = rng.standard_normal(int(seconds * RATE)).astype(np.float32)
    f = np.fft.rfftfreq(len(x), 1 / RATE)
    s = np.fft.rfft(x)
    s[(f < lo) | (f > hi)] = 0
    return np.fft.irfft(s, len(x)).astype(np.float32)


def laughs():
    return {
        0: ("Tiny creature giggle", "A small creature's giggle, already squeaky, a touch faster.",
            speed(cut(start(load(P / "tiny-creatures-sounds/laugh.ogg")), 0, 1.1), 1.12), "fvcalderan, Tiny creatures sounds"),
        1: ("Witch cackle, sped up", "A witch's cackle made faster and higher, a goblin's.",
            speed(cut(load(P / "witch-cackle/witch_cackle-1.ogg"), 0.12, 1.05), 1.35), "AntumDeluge, Witch cackle"),
        2: ("Chipmunk cackle", "An evil cackle played half again as fast: high and silly.",
            speed(cut(load(P / "evil-cackle-laugh-2/evil_cackle_laugh_2.ogg"), 0.12, 1.5), 1.6), "Nocturnal_Vanguard, Evil cackle laugh 2"),
    }


def blasts():
    tail = speed(load(P / "synthesized-explosion/synthetic_explosion_1.flac"), 0.8)
    a = mix([(load(BANG / "cannon_02.ogg"), 0, 1.0), (load(BANG / "bang_09.ogg"), 0, 0.8), (tail, 0.02, 0.45)], 1.6)
    b = mix([(load(BANG / "cannon_02.ogg"), 0, 0.9), (load(BANG / "bang_06.ogg"), 0, 0.9), (speed(tail, 1.1), 0.02, 0.4)], 1.6)
    return [bc.trim(a, 1.6, 0.6), bc.trim(b, 1.6, 0.6)]


def run_in(rng):
    """Small feet running in, half a second of quick steps."""
    steps = [load(AUDIO / ("step_earth_%d.ogg" % i)) for i in range(1, 4)] if (AUDIO / "step_earth_1.ogg").exists() else [load(AUDIO / "step_earth.ogg")]
    return mix([(speed(steps[rng.integers(len(steps))], 1.5), 0.13 * i, 0.5) for i in range(7)], 1.0)


def moment(laugh, blast, rng):
    """Runs in, the fuse is lit and it laughs, the blast 1 s after the fuse (sim's fuse is 1 s)."""
    feet = even(run_in(rng), -26)
    l, b = even(laugh, LEVELS["laugh"]), even(blast, LEVELS["blast"])
    out = np.zeros(int(3.6 * RATE), np.float32)
    out[:len(feet)] += feet
    s = int(0.9 * RATE)
    out[s:s + len(l)] += l[:len(out) - s]
    s = int(1.9 * RATE)
    out[s:s + len(b)] += b[:len(out) - s]
    return out


def ram(rng):
    ox = load(AUDIO / "roar_rift_ox.ogg")
    creak = load(AUDIO / "night_creak.ogg")
    windup = mix([(speed(cut(start(ox), 0, 0.7), 1.25), 0, 0.7), (speed(creak, 1.2), 0.1, 0.6)], 1.0)
    gates = [load(AUDIO / ("wall_hit_gate_%d.ogg" % i)) for i in (1, 2, 3)]
    charge = load(AUDIO / "boss_charge_hit_1.ogg")
    hits = [mix([(speed(gates[i], 0.72), 0, 1.0), (charge, 0, 0.5), (speed(load(AUDIO / "wall_crack_wood_1.ogg"), 0.9), 0.05, 0.35)], 1.2) for i in (0, 2)]
    return bc.trim(windup, 1.0, 0.2), [bc.trim(h, 1.2, 0.4) for h in hits]


def catapult(rng):
    creak = load(AUDIO / "night_creak.ogg")
    throw = load(AUDIO / "catapult_throw_1.ogg")
    shot = mix([(speed(creak, 1.5), 0, 0.7), (throw, 0.3, 1.0)], 1.4)
    bones = load(AUDIO / "die_bones.ogg") if (AUDIO / "die_bones.ogg").exists() else load(sorted(AUDIO.glob("die_bones_*.ogg"))[0])
    land = mix([(load(AUDIO / "shot_catapult_hit.wav"), 0, 1.0), (speed(bones, 1.2), 0.03, 0.5)], 1.2)
    return bc.trim(shot, 1.4, 0.3), bc.trim(land, 1.2, 0.4)


def dome(rng):
    t = np.arange(int(1.3 * RATE)) / RATE
    f = 110 + 120 * np.minimum(t / 0.9, 1) ** 0.6
    ph = 2 * np.pi * np.cumsum(f) / RATE
    hum = (np.sin(ph) + 0.4 * np.sin(2 * ph) + 0.2 * np.sin(3.01 * ph)) * np.minimum(t / 0.5, 1) * np.clip((1.3 - t) / 0.4, 0, 1)
    shimmer = noise(1.3, rng, 3000, 7000) * np.minimum(t / 0.9, 1) * np.clip((1.3 - t) / 0.3, 0, 1) * 0.15
    up = (hum * 0.6 + shimmer).astype(np.float32)
    pings = []
    for base in (1900, 2250):
        p = tone([base, base * 1.51, base * 2.17, base * 2.9], 0.5, 0.18, rng, [1, 0.6, 0.4, 0.2])
        p[:int(0.004 * RATE)] += noise(0.004, rng, 2000, 9000) * 2
        pings.append(p)
    crack = load(AUDIO / "crack.ogg")
    t2 = np.arange(int(1.2 * RATE)) / RATE
    glass = noise(1.2, rng, 2500, 9000) * np.exp(-t2 / 0.18) * (0.6 + 0.4 * (rng.random(len(t2)) > 0.97))
    fall = np.sin(2 * np.pi * np.cumsum(230 - 150 * np.minimum(t2 / 0.8, 1)) / RATE) * np.exp(-t2 / 0.35) * 0.5
    brk = mix([(crack, 0, 1.0), (glass.astype(np.float32), 0, 0.7), (fall.astype(np.float32), 0.02, 0.5), (pings[0], 0, 0.4)], 1.2)
    return up, pings, bc.trim(brk, 1.2, 0.4)


def pile(rng):
    steps = [load(f) for f in sorted(AUDIO.glob("step_earth_*.ogg"))] or [load(AUDIO / "step_earth.ogg")]
    clicks = load(AUDIO / "die_bones.ogg") if (AUDIO / "die_bones.ogg").exists() else load(sorted(AUDIO.glob("die_bones_*.ogg"))[0])
    layers = [(speed(cut(start(steps[rng.integers(len(steps))]), 0, 0.12), rng.uniform(1.4, 2.0)), rng.uniform(0, 1.4), rng.uniform(0.3, 0.8)) for _ in range(30)]
    layers += [(speed(cut(start(clicks), 0, 0.15), rng.uniform(1.5, 2.2)), rng.uniform(0, 1.3), 0.25) for _ in range(5)]
    x = mix(layers, 1.6)
    t = np.arange(len(x)) / RATE
    return (x * np.minimum(t / 0.2, 1) * np.clip((1.6 - t) / 0.4, 0, 1)).astype(np.float32)


def boing(rng, base, seconds=0.34):
    """A cartoon spring boing from numbers: a soft thump as the foot lands, then a buzzy twang whose pitch springs up
    from base to about 1.7 times it and wobbles (a fast vibrato that dies away), fading out within the clip."""
    t = np.arange(int(seconds * RATE)) / RATE
    bend = 1 + 0.7 * (1 - np.exp(-t / 0.07))
    wob = 1 + 0.06 * np.sin(2 * np.pi * 16 * t) * np.exp(-t / 0.12)
    ph = 2 * np.pi * np.cumsum(base * bend * wob) / RATE
    twang = sum(np.sin(k * ph) / k ** 1.3 for k in range(1, 7)) * np.exp(-t / 0.11) * np.minimum(t / 0.004, 1)
    thump = np.sin(2 * np.pi * 95 * t) * np.exp(-t / 0.025) * 0.8
    x = (twang * 0.7 + thump).astype(np.float32)
    x[-int(0.04 * RATE):] *= np.linspace(1, 0, int(0.04 * RATE))
    return x


def boings(rng):
    return [boing(rng, b) for b in (210, 245, 285)]


def climb(made, rng):
    """One climber over two rows (boing, boing), then a crowd climbing, kept to the game's caps: a new boing at most
    every 0.25 s (about 4 a second), never more than 3 sounding."""
    bed = even(made["pile_scrabble"], -28)
    b = [even(x, LEVELS["head_boing"]) for x in made["head_boing"]]
    out = np.zeros(int(3.2 * RATE), np.float32)
    out[int(0.2 * RATE):int(0.2 * RATE) + len(bed)] += bed[:len(out) - int(0.2 * RATE)]
    for at in (0.45, 0.85, 1.5, 1.75, 2.0, 2.25, 2.5):
        x = speed(b[rng.integers(3)], rng.uniform(0.92, 1.08))
        s = int(at * RATE)
        out[s:s + len(x)] += x[:len(out) - s]
    return out


def page(made):
    L, blast, m = made["laughs"], made["blasts"], made["moments"]
    groups = [
        ("L", "TNT guy laughs (pick one)", [dict(name=n, line=line, made=[x], source=src, licence=CC0) for k, (n, line, x, src) in sorted(L.items())]),
        ("M", "The moment: runs in, laughs, boom", [dict(name=L[k][0], line="Feet running in, the laugh on the fuse, the blast 1 s later.", made=[m[k]],
                                                          source=L[k][3] + ", the blast made here from CC0 bangs", licence=CC0, raw=True) for k in sorted(L)]),
        ("B", "The blast", [dict(name="Blast", line="A punchy bang over a deep boom and a short rumble. Two takes.", made=blast,
                                source="rubberduck, 25 CC0 bang sfx (cannon 2, bang 6 and 9), qubodup, Synthesized explosion", licence=CC0)]),
        ("R", "Ram carrier", [dict(name="Wind up", line="A grunt and a creak of wood as it draws the ram back.", made=[made["ram_windup"]], source="Made here from the ox roar and the night creak in the game", licence=MADE),
                              dict(name="Ram hits the wall", line="A deep door boom with a crunch of wood. Two takes.", made=made["ram_hit"], source="Made here from the gate blows, the ox charge hit and a wood crack in the game", licence=MADE)]),
        ("K", "Skeleton catapult", [dict(name="Throw", line="A creak, then the arm lets go.", made=[made["skullcat_shot"]], source="Made here from the night creak and the catapult throw in the game", licence=MADE),
                                    dict(name="Skull rock lands", line="A rock hit with a rattle of bones.", made=[made["skullcat_land"]], source="Made here from the catapult hit and the bones falling in the game", licence=MADE)]),
        ("D", "Shield dome", [dict(name="Dome rises", line="A hum rising with a soft shimmer.", made=[made["dome_up"]], source="Made from numbers", licence=MADE),
                              dict(name="Arrow pings off", line="A short bright ping, like an arrow on glass. Two takes.", made=made["dome_ping"], source="Made from numbers", licence=MADE),
                              dict(name="Dome breaks", line="A crack, glass bits and the hum falling away.", made=[made["dome_break"]], source="Made here from the crack in the game and numbers", licence=MADE)]),
        ("P", "Runner pile", [dict(name="Scrabble", line="Many small feet and bones scrambling over each other.", made=[made["pile_scrabble"]], source="Made here from the earth steps and bones in the game", licence=MADE)]),
        ("H", "Head step: boing", [dict(name="Boing %d" % (i + 1), line=w, made=[x], source="Made from numbers", licence=MADE)
                                   for i, (x, w) in enumerate(zip(made["head_boing"], ("The lowest spring.", "A little higher.", "The highest, the silliest.")))]
                                  + [dict(name="The climb", line="One skeleton over two rows: boing, boing. Then a crowd climbing, kept to 4 a second.", made=[made["climb"]],
                                          source="Made here: the three boings over the pile scrabble", licence=MADE, raw=True)]),
    ]
    sub = ("Sounds for the new monsters. The TNT guy's laugh is yours to pick: L0, L1 or L2 (M plays the same three in the game moment). "
           "The rest are first proposals, already in the game: say if one is wrong. Nobody has listened yet: made and levelled by measuring, not by ear. "
           "Hover or tap a name for the source.")
    then = [
        ("When the laugh plays", "When the fuse is lit, 1 s before the blast, so the laugh ends as it blows."),
        ("Many at once", "At most 2 laughs and 3 blasts at the same time; the rest stay quiet, so a crowd of TNT guys does not become noise."),
        ("Boing on a head", "One per row climbed, one of the three at random with a small pitch shift. At most 3 at once and about 4 a second, so a big climb does not rattle."),
        ("Arrows on the dome", "At most 3 pings at once, a little quieter than an arrow hit, so a volley on a dome rattles without roaring."),
        ("Free to use", "Laughs and bangs are CC0 from OpenGameArt, listed in CREDITS.md; everything else is made here."),
    ]
    return dict(title="New monster sounds", sub=sub, seconds=4, fade=0.2, then=then, groups=groups)


def main():
    rng = np.random.default_rng(1119)
    made = {"laughs": laughs(), "blasts": blasts()}
    made["moments"] = {k: moment(v[2], made["blasts"][0], rng) for k, v in made["laughs"].items()}
    made["ram_windup"], made["ram_hit"] = ram(rng)
    made["skullcat_shot"], made["skullcat_land"] = catapult(rng)
    made["dome_up"], made["dome_ping"], made["dome_break"] = dome(rng)
    made["pile_scrabble"] = pile(rng)
    made["head_boing"] = boings(rng)
    made["climb"] = climb(made, rng)
    bc.build(page(made), "new-monsters.html")
    if len(sys.argv) > 2 and sys.argv[2] == "write":
        out = [("tnt_laugh_%d.ogg" % (k + 1), v[2], "laugh") for k, v in made["laughs"].items()]
        # The blast is no longer written: 19 Nov Yassine picked two found booms instead (build_big_boom.py, tnt_boom_1 and 2).
        out += [("ram_windup.ogg", made["ram_windup"], "ram_windup")]
        out += [("ram_hit_%d.ogg" % (i + 1), x, "ram_hit") for i, x in enumerate(made["ram_hit"])]
        out += [("skullcat_shot.ogg", made["skullcat_shot"], "skullcat_shot"), ("skullcat_land.ogg", made["skullcat_land"], "skullcat_land")]
        out += [("dome_up.ogg", made["dome_up"], "dome_up"), ("dome_break.ogg", made["dome_break"], "dome_break")]
        out += [("dome_ping_%d.ogg" % (i + 1), x, "dome_ping") for i, x in enumerate(made["dome_ping"])]
        out += [("pile_scrabble.ogg", made["pile_scrabble"], "pile_scrabble")]
        out += [("head_boing_%d.ogg" % (i + 1), x, "head_boing") for i, x in enumerate(made["head_boing"])]
        for name, x, lv in out:
            report(name, write_clip(x, AUDIO / name, LEVELS[lv]))


if __name__ == "__main__":
    main()
