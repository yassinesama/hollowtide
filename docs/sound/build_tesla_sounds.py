#!/usr/bin/env python3
"""Sounds for the lightning tower (26 Nov 2026, card tesla-sounds, his words: "when the tesla explodes a missile, we should hear
it, and maybe a different one for the meteor. Better noise for the tesla when it shoots. And some bzzbzzz when enemies are
electrified"), and their pick page.

Usage: build_tesla_sounds.py <folder from fetch_oga.py> [write]
The folder holds these OpenGameArt packs, all CC0 (in CREDITS.md): electricity-game-sound-pack electricity-sound-effects-0
rain-long-thunder synthesized-explosion chunky-explosion battle-at-sea. The made takes come from numbers, these packs and
clips already in the game. Without "write" it builds docs/sound/tesla-sounds.html; with "write" it also writes the first
card of each moment to Art/Audio (tesla_shot_1 and 2, zap_stone_1 and 2, zap_meteor_1 and 2, shock_buzz_loop), the names
content/sounds.json is pointed at. Not picked by ear: cut and levelled by measuring.

Events (rules 134):
- ShotFired.arc: the tower shoots, one a second on copper, one every two seconds on silver; one shot chains to 3 or 6 monsters.
- ShotZapped: the tower zaps an enemy shot in the air, Kind the projectile (skullRock, the skeleton catapult's stone, or
  meteor, the necromancer's), at most one per tower every 4 s. Pieces fall, no damage.
- the shock: a monster stunned by lightning (0.2 s on copper, 1 s on silver). A loop near it while the stun lasts.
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
TODAY = ("In the game today", "today")
ELEC = P / "electricity-game-sound-pack"
SPARK = P / "electricity-sound-effects-0"
THUNDER = P / "rain-long-thunder/rain-thunder.ogg"
SEA = P / "battle-at-sea"
LEVELS = {"tesla_shot": -16, "zap_stone": -15, "zap_meteor": -13, "shock_buzz": -26}
BUZZ_LOOP = 0.6   # seconds in the written loop; a copper stun (0.2 s) hears a part of it, a silver one (1 s) it and a bit


def noise(seconds, rng, lo, hi):
    x = rng.standard_normal(int(seconds * RATE)).astype(np.float32)
    f = np.fft.rfftfreq(len(x), 1 / RATE)
    s = np.fft.rfft(x)
    s[(f < lo) | (f > hi)] = 0
    return np.fft.irfft(s, len(x)).astype(np.float32)


def thunder_crack():
    """The loudest clap of the long thunder recording (near 22 s), from 20 ms before its peak, 1.2 s: the crack comes first."""
    x = load(THUNDER)
    span = x[int(21.9 * RATE):int(23.3 * RATE)]
    peak = int(np.argmax(np.abs(span))) + int(21.9 * RATE) - int(0.02 * RATE)
    return x[peak:peak + int(1.2 * RATE)].copy()


def buzz(seconds, rng, base, pulse):
    """A cartoon electric buzz: a raw saw tone that jitters in pitch, chopped on and off `pulse` times a second, with crackle."""
    t = np.arange(int(seconds * RATE)) / RATE
    f = base * (1 + 0.04 * np.sin(2 * np.pi * 31 * t) + 0.03 * rng.standard_normal(len(t)).cumsum() / np.sqrt(len(t)))
    phase = np.cumsum(f) / RATE
    saw = 2 * (phase % 1) - 1
    chop = 0.35 + 0.65 * (np.sin(2 * np.pi * pulse * t) > -0.2)
    crackle = noise(seconds, rng, 2000, 9000) * (rng.random(len(t)) < 0.004).astype(np.float32).cumsum() % 2
    return (saw * chop * 0.6 + crackle * 0.25).astype(np.float32)


def seamless(x, seconds, fade=0.08):
    """A loop of `seconds` whose end runs into its start with no click: the tail past the end is faded over the head."""
    n, f = int(seconds * RATE), int(fade * RATE)
    x = x[:n + f].copy()
    if len(x) < n + f:
        x = np.tile(x, (n + f) // len(x) + 1)[:n + f]
    out = x[:n].copy()
    ramp = np.linspace(0, 1, f)
    out[:f] = out[:f] * ramp + x[n:n + f] * (1 - ramp)
    return out


def held(loop, seconds, fade=0.06):
    """The loop played for `seconds` then stopped with a short fade, as the game does when the stun ends."""
    x = np.tile(loop, int(seconds / (len(loop) / RATE)) + 1)[:int(seconds * RATE)].copy()
    n = int(fade * RATE)
    x[-n:] *= np.linspace(1, 0, n)
    return x


def pebbles(rng, seconds, count, lo, hi):
    """Small pieces landing: short bright clicks spread over the fall, getting softer."""
    out = np.zeros(int(seconds * RATE), np.float32)
    for k in range(count):
        at = rng.uniform(0.25, seconds - 0.1)
        hit = noise(0.05, rng, lo, hi) * np.exp(-np.arange(int(0.05 * RATE)) / RATE / 0.008)
        i = int(at * RATE)
        out[i:i + len(hit)] += hit[:len(out) - i] * rng.uniform(0.3, 1.0) * (1 - at / seconds * 0.6)
    return out


# ---------------------------------------------------------------- the tower's shot

def shots(rng):
    """Found: the electric pack's hit and ground hit, the thunder clap played fast; made: a spark snap on a jagged buzz with a
    low thunder tail, so it sounds like a bolt and not a laser."""
    today = [bc.trim(load(AUDIO / "shot_tesla.mp3"), 0.9, 0.2)]
    hit = [bc.trim(load(ELEC / "death_1.wav"), 0.8, 0.3)]
    ground = [bc.trim(load(ELEC / "groundhit.wav"), 0.3, 0.08), bc.trim(speed(load(ELEC / "groundhit.wav"), 0.85), 0.35, 0.08)]
    clap = [bc.trim(speed(start(thunder_crack()), 1.7), 0.7, 0.3)]
    spark = load(SPARK / "spark.wav")
    made = []
    for pitch, base in ((1.0, 95), (0.85, 80)):
        layers = [(speed(spark, pitch), 0.0, 1.0), (buzz(0.2, rng, base, 40) * np.linspace(1, 0, int(0.2 * RATE)), 0.01, 0.3),
                  (speed(start(thunder_crack()), 1.4 * pitch), 0.02, 0.55), (noise(0.03, rng, 3000, 12000), 0.0, 0.9)]
        made.append(bc.trim(mix(layers, 0.8), 0.8, 0.3))
    return {"today": today, "hit": hit, "ground": ground, "clap": clap, "made": made}


def volley(takes, rng):
    """The tower firing on copper: four shots a second apart."""
    out = np.zeros(int(4.2 * RATE), np.float32)
    for i in range(4):
        x = even(speed(takes[i % len(takes)], rng.uniform(0.95, 1.05)), LEVELS["tesla_shot"])
        s = int((0.15 + i) * RATE)
        out[s:s + len(x)] += x[:len(out) - s]
    return out


# ---------------------------------------------------------------- a catapult stone zapped in the air

def stone_zaps(rng, shot):
    """Found: a cannonball on a wall, the synth blast played small; made: the bolt's snap, a stone cracking (the game's stone
    wall crack) and pebbles landing, or the snap and the skull rock's own bone rattle."""
    wall = [bc.trim(load(SEA / "cannon_hit_wall_no_splash.ogg"), 1.3, 0.4)]
    blast = [bc.trim(speed(start(load(P / "synthesized-explosion/synthetic_explosion_1.flac")), 1.5), 0.7, 0.3)]
    spark = load(SPARK / "spark.wav")
    crack = [load(AUDIO / ("wall_crack_stone_%d.ogg" % k)) for k in (1, 2)]
    made = [bc.trim(mix([(spark, 0.0, 1.0), (shot, 0.0, 0.5), (crack[k], 0.04, 0.9), (pebbles(rng, 1.4, 9, 1500, 6000), 0.0, 0.5)], 1.4), 1.4, 0.3)
            for k in (0, 1)]
    bones = [bc.trim(mix([(spark, 0.0, 1.0), (shot, 0.0, 0.5), (speed(load(AUDIO / "skullcat_land.ogg"), r), 0.05, 0.9)], 1.3), 1.3, 0.3)
             for r in (1.15, 1.3)]
    return {"wall": wall, "blast": blast, "made": made, "bones": bones}


# ---------------------------------------------------------------- the meteor zapped in the air

def meteor_zaps(rng, shot):
    """Found: the electric pack's big boom, a chunky explosion, a cannonball hit; made: a thunder clap with the game's own
    blast, embers crackling and stones raining, or a bigger electric burst."""
    boom = [bc.trim(load(ELEC / "deathboom.wav"), 1.8, 0.6)]
    chunky = [bc.trim(load(P / "chunky-explosion/Chunky_Explosion.mp3"), 2.0, 0.7)]
    cannon = [bc.trim(load(SEA / "cannon_hit_1.ogg"), 2.0, 0.7)]
    embers = load(AUDIO / "hearthfire_crackle.ogg")[:int(1.6 * RATE)]
    made = [bc.trim(mix([(shot, 0.0, 0.6), (thunder_crack(), 0.02, 0.8), (load(AUDIO / ("tnt_boom_%d.ogg" % k)), 0.05, 0.9),
                         (embers, 0.3, 0.35), (pebbles(rng, 2.0, 14, 800, 4000), 0.2, 0.6)], 2.2), 2.2, 0.6) for k in (1, 2)]
    burst = [bc.trim(mix([(load(ELEC / "death_1.wav"), 0.0, 1.0), (load(ELEC / "deathboom.wav"), 0.03, 0.9),
                          (speed(thunder_crack(), 0.8), 0.05, 0.6)], 2.0), 2.0, 0.6)]
    return {"boom": boom, "chunky": chunky, "cannon": cannon, "made": made, "burst": burst}


def in_the_air(takes, rng, thrown, level, gap):
    """The thrower lets go, the tower zaps it a second later; twice."""
    out = np.zeros(int((2 * gap + 0.4) * RATE), np.float32)
    for i in range(2):
        s = int((0.1 + i * gap) * RATE)
        if thrown is not None:
            t = even(thrown, -20)
            out[s:s + len(t)] += t[:len(out) - s]
        x = even(takes[i % len(takes)], level)
        z = s + int(1.0 * RATE)
        out[z:z + len(x)] += x[:len(out) - z]
    return out


# ---------------------------------------------------------------- the buzz on a stunned monster

def buzzes(rng):
    """Every take is a seamless loop. Found: a stretch of the pack's snap loop, the small continuous spark; made: a cartoon
    bzz-bzz (a raw buzz chopped on and off) in two pitches, and a low hum with sparks on it."""
    snap = load(ELEC / "snaploop.wav")
    snap = [seamless(snap[int(2.0 * RATE):], BUZZ_LOOP)]
    cont = [seamless(np.tile(load(SPARK / "continuousspark.wav"), 4), BUZZ_LOOP)]
    made = [seamless(buzz(BUZZ_LOOP + 0.1, rng, base, pulse), BUZZ_LOOP) for base, pulse in ((140, 9), (110, 12))]
    hum = load(ELEC / "shieldloop.wav")
    sparks = np.zeros(int((BUZZ_LOOP + 0.1) * RATE), np.float32)
    for at in rng.uniform(0, BUZZ_LOOP, 7):
        x = load(SPARK / "spark.wav") * rng.uniform(0.3, 0.8)
        i = int(at * RATE)
        sparks[i:i + len(x)] += x[:len(sparks) - i]
    hummed = [seamless(np.tile(hum, 3)[:len(sparks)] / (np.abs(hum).max() + 1e-9) * 0.6 + sparks, BUZZ_LOOP)]
    return {"snap": snap, "cont": cont, "made": made, "hum": hummed}


def card_takes(loops):
    return [held(x, 1.2) for x in loops]


def shocked(loop, shot, rng):
    """A silver shot chains to three monsters: each buzzes for its 1 s stun, a beat apart, then it stops; twice."""
    out = np.zeros(int(4.4 * RATE), np.float32)
    for w in range(2):
        s0 = int((0.1 + 2.0 * w) * RATE)
        x = even(shot, LEVELS["tesla_shot"])
        out[s0:s0 + len(x)] += x[:len(out) - s0]
        for k in range(3):
            b = even(held(loop, 1.0), LEVELS["shock_buzz"]) * rng.uniform(0.7, 1.0)
            s = s0 + int((0.03 + 0.05 * k) * RATE)
            out[s:s + len(b)] += b[:len(out) - s]
    return out


# ---------------------------------------------------------------- the page

def found(name, line, takes, source):
    return dict(name=name + " (found)", line=line, made=takes, source=source, licence=CC0)


def made(name, line, takes, source="Made from numbers"):
    return dict(name=name + " (made)", line=line, made=takes, source=source, licence=MADE)


def moment(name, line, x, source, licence):
    return dict(name=name, line=line, made=[x], source=source, licence=licence, raw=True)


ELEC_SRC = "faxcorp, Electricity game sound pack, https://opengameart.org/content/electricity-game-sound-pack"
SPARK_SRC = "BMacZero, Electricity sound effects, https://opengameart.org/content/electricity-sound-effects-0"
THUNDER_SRC = "WuxiaScrub, Rain long thunder, https://opengameart.org/content/rain-long-thunder"


def page(s, z, m, b, moments):
    groups = [
        ("S", "The tower's shot: a sharp electric crack, scary (pick one)", [
            made("Snap and thunder", "A spark snaps, a jagged buzz, a short roll of thunder under it. Two takes, the second lower.", s["made"],
                 "Made from BMacZero's spark, WuxiaScrub's thunder and a buzz from numbers"),
            found("Electric hit", "A bright electric crack with a fizzing tail.", s["hit"], ELEC_SRC),
            found("Ground hit", "A very short dry zap, a whip of electricity. Two takes.", s["ground"], ELEC_SRC),
            found("Thunder clap, fast", "A real thunder clap played fast and cut short: a crack more than a zap.", s["clap"], THUNDER_SRC),
            dict(name="Today", line="The zap the tower makes now, to compare.", made=s["today"],
                 source="Kenney, 63 Digital sound effects (shot_tesla.mp3, in the game now)", licence=TODAY)]),
        ("SM", "The moment: the tower firing, four shots", [
            moment(n, "Four shots one second apart, as on copper.", x, src, lic) for n, x, src, lic in moments["shot"]]),
        ("Z", "A catapult stone zapped in the air: crack and pieces (pick one)", [
            made("Zap, crack, pebbles", "The bolt snaps, the stone cracks, pebbles rain down. Two takes.", z["made"],
                 "Made from BMacZero's spark, the game's stone wall crack and pebbles from numbers"),
            made("Zap and bone rattle", "The bolt snaps and the skull rock bursts into rattling bones. Two takes.", z["bones"],
                 "Made from BMacZero's spark and the game's skull rock landing"),
            found("Cannonball on a wall", "A stone smashing apart: a thud and a crumble.", z["wall"],
                  "Thimras, Battle at sea, https://opengameart.org/content/battle-at-sea"),
            found("Small blast", "A synth explosion played higher, so it pops small.", z["blast"],
                  "qubodup, Synthesized explosion, https://opengameart.org/content/synthesized-explosion")]),
        ("ZM", "The moment: the skeleton catapult throws, the tower zaps it", [
            moment(n, "The catapult throws, a second later the stone is zapped; twice.", x, src, lic) for n, x, src, lic in moments["stone"]]),
        ("M", "The meteor zapped in the air: a bigger burst (pick one)", [
            made("Thunder blast and embers", "A thunder clap, a blast, embers crackling, stones raining. Two takes.", m["made"],
                 "Made from WuxiaScrub's thunder, the game's blast (Thimras and Joth) and fire crackle (AntumDeluge), stones from numbers"),
            made("Electric burst", "A huge electric crack into a booming burst.", m["burst"], "Made from faxcorp's hit and boom and WuxiaScrub's thunder"),
            found("Electric boom", "A deep electric explosion with a long fizz.", m["boom"], ELEC_SRC),
            found("Chunky explosion", "A full explosion with debris.", m["chunky"], "Joth, Chunky explosion, https://opengameart.org/content/chunky-explosion"),
            found("Cannonball hit", "A heavy boom and a crash.", m["cannon"], "Thimras, Battle at sea, https://opengameart.org/content/battle-at-sea")]),
        ("MM", "The moment: two meteors zapped", [
            moment(n, "Two meteors zapped two seconds apart.", x, src, lic) for n, x, src, lic in moments["meteor"]]),
        ("B", "Bzzbzz on a stunned monster, while the stun lasts (pick one)", [
            made("Cartoon bzz-bzz", "A raw buzz chopped on and off, like a cartoon shock. Two takes, the second lower and faster.", b["made"]),
            made("Hum and sparks", "A low electric hum with sparks popping on it.", b["hum"], "Made from faxcorp's shield loop and BMacZero's spark"),
            found("Snapping", "Fast electric snapping, a stretch of a longer loop.", b["snap"], ELEC_SRC),
            found("Continuous spark", "A thin fizz of sparks.", b["cont"], SPARK_SRC)]),
        ("BM", "The moment: a silver shot stuns three monsters for a second", [
            moment(n, "Today's shot, then three monsters buzz for their 1 s stun and stop; twice.", x, src, lic) for n, x, src, lic in moments["buzz"]]),
    ]
    sub = ("Four new sounds for the lightning tower. Each has made sounds (labelled made) and found ones (free CC0 from OpenGameArt, "
           "labelled found), and a game moment below it so you hear it at the game's speed. The first card of each is what goes in "
           "if you pick nothing else. Nobody has listened yet: cut and levelled by measuring, not by ear. Hover or tap a name for the source.")
    then = [
        ("The shot", "Plays each time the tower shoots, once a second on copper, once every two seconds on silver."),
        ("Stone zapped", "Plays where the skeleton catapult's stone was when the tower zaps it; at most once every 4 seconds a tower."),
        ("Meteor zapped", "Plays where the necromancer's meteor was when the tower zaps it, bigger than the stone."),
        ("The buzz", "Loops near a stunned monster and stops when the stun ends (a fifth of a second on copper, a second on silver). Soft, so a crowd of them stays quiet."),
        ("Free to use", "Every found sound is CC0, listed in CREDITS.md and the game's LICENSES.md."),
    ]
    return dict(title="Lightning tower sounds", sub=sub, seconds=2, fade=0.2, then=then, groups=groups)


def main():
    rng = np.random.default_rng(1126)
    s = shots(rng)
    shot = s["made"][0]
    z, m, b = stone_zaps(rng, shot), meteor_zaps(rng, shot), buzzes(rng)
    thrown = load(AUDIO / "skullcat_shot.ogg")
    moments = {
        "shot": [("Snap and thunder (made)", volley(s["made"], rng), "Made from numbers and CC0 clips", MADE),
                 ("Electric hit", volley(s["hit"], rng), ELEC_SRC, CC0),
                 ("Ground hit", volley(s["ground"], rng), ELEC_SRC, CC0),
                 ("Today", volley(s["today"], rng), "shot_tesla.mp3", TODAY)],
        "stone": [("Zap, crack, pebbles (made)", in_the_air(z["made"], rng, thrown, LEVELS["zap_stone"], 2.2), "Made", MADE),
                  ("Zap and bone rattle (made)", in_the_air(z["bones"], rng, thrown, LEVELS["zap_stone"], 2.2), "Made", MADE),
                  ("Cannonball on a wall", in_the_air(z["wall"], rng, thrown, LEVELS["zap_stone"], 2.2), "Thimras, Battle at sea", CC0)],
        "meteor": [("Thunder blast and embers (made)", in_the_air(m["made"], rng, None, LEVELS["zap_meteor"], 2.5), "Made", MADE),
                   ("Electric burst (made)", in_the_air(m["burst"], rng, None, LEVELS["zap_meteor"], 2.5), "Made", MADE),
                   ("Electric boom", in_the_air(m["boom"], rng, None, LEVELS["zap_meteor"], 2.5), ELEC_SRC, CC0)],
        "buzz": [("Cartoon bzz-bzz (made)", shocked(b["made"][0], s["today"][0], rng), "Made from numbers", MADE),
                 ("Hum and sparks (made)", shocked(b["hum"][0], s["today"][0], rng), "Made", MADE),
                 ("Snapping", shocked(b["snap"][0], s["today"][0], rng), ELEC_SRC, CC0)],
    }
    shown = dict(b, made=card_takes(b["made"]), hum=card_takes(b["hum"]), snap=card_takes(b["snap"]), cont=card_takes(b["cont"]))
    bc.build(page(s, z, m, shown, moments), "tesla-sounds.html")
    if len(sys.argv) > 2 and sys.argv[2] == "write":
        # His picks on FTT-271 (26 Nov): shot S1 and S2, stone zapped Z2, meteor zapped M0, buzz B0 and B3.
        out = [("tesla_shot_%d.ogg" % (i + 1), x, "tesla_shot") for i, x in enumerate(s["hit"] + s["ground"])]
        out += [("zap_stone_%d.ogg" % (i + 1), x, "zap_stone") for i, x in enumerate(z["wall"])]
        out += [("zap_meteor_%d.ogg" % (i + 1), x, "zap_meteor") for i, x in enumerate(m["made"])]
        out += [("shock_buzz_%d.ogg" % (i + 1), x, "shock_buzz") for i, x in enumerate(b["made"] + b["cont"])]
        for name, x, lv in out:
            report(name, write_clip(x, AUDIO / name, LEVELS[lv]))


if __name__ == "__main__":
    main()
