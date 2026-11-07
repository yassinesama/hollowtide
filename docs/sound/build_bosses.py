"""Build docs/sound/bosses.html: choices for the four undead bosses (Smashed, BeltsFrozen, hound landing, a roar for each boss).

Usage: build_bosses.py <folder with the unpacked packs>
Uses the same page and levelling as build_choices.py. The packs are listed in CREDITS.md, all CC0 on OpenGameArt.
Several cards are layers made here: a wood crash with a bone rattle on top, a hiss of noise that sweeps from high to low.
"""
import pathlib
import sys

import numpy as np

import build_choices as bc
from measure_steps import RATE, load

P = pathlib.Path(sys.argv[1])
AUDIO = bc.AUDIO
PICK = " (picked)"
CC0 = bc.CC0
WOOD = P / "woodcrack/wood_impact"
RATTLE = sorted((P / "bonesrattle").rglob("*.ogg"))
BONES = load(P / "bones2/bones-2.wav")


def speed(x, rate):
    """Play faster (rate above 1, higher and shorter) or slower (below 1, deeper and longer)."""
    n = int(len(x) / rate)
    return np.interp(np.arange(n) * rate, np.arange(len(x)), x).astype(np.float32)


def start(x):
    """Cut the silence before the sound starts."""
    env = np.abs(x)
    first = int(np.argmax(env > env.max() * 0.03))
    return x[max(0, first - 44):]


def norm(x):
    return x / (np.abs(x).max() + 1e-9)


def mix(layers, seconds, fade=0.3):
    """layers: (sound, start in seconds, gain). Each layer is peak 1 before its gain, so gains read as shares."""
    out = np.zeros(int(seconds * RATE), np.float32)
    for x, at, gain in layers:
        x = norm(start(x))
        i = int(at * RATE)
        n = min(len(x), len(out) - i)
        if n > 0:
            out[i:i + n] += gain * x[:n]
    n = int(fade * RATE)
    out[-n:] *= np.linspace(1, 0, n)
    out[:44] *= np.linspace(0, 1, 44)
    return out


def rattle(seed, count, first, last):
    """A few loose bone clicks spread between two times."""
    rng = np.random.default_rng(seed)
    times = np.sort(rng.uniform(first, last, count))
    return [(load(RATTLE[int(rng.integers(len(RATTLE)))]), float(t), float(rng.uniform(0.25, 0.45))) for t in times]


def hiss(seed, seconds=1.6, high=7000, low=2200):
    """Noise through a narrow band that slides from high to low: an icy breath passing along a line."""
    rng = np.random.default_rng(seed)
    noise = rng.standard_normal(int(seconds * RATE) + 4096).astype(np.float32)
    out = np.zeros(len(noise), np.float32)
    size, hop = 2048, 512
    hann = np.hanning(size)
    hz = np.fft.rfftfreq(size, 1 / RATE)
    for i in range(0, len(noise) - size, hop):
        t = i / RATE / seconds
        centre = high * (low / high) ** t
        mask = np.exp(-0.5 * (np.log2(np.maximum(hz, 1) / centre) / 0.45) ** 2)
        out[i:i + size] += np.fft.irfft(np.fft.rfft(noise[i:i + size] * hann) * mask) * hann
    out = out[:int(seconds * RATE)]
    t = np.arange(len(out)) / RATE
    shape = np.minimum(t / 0.12, 1) * np.clip((seconds - t) / (seconds * 0.6), 0, 1)
    return (out * shape).astype(np.float32)


def crackles(seed, count, first, last):
    """Small ice cracks as the frost lands."""
    rng = np.random.default_rng(seed)
    frost = load(AUDIO / "shot_frost.ogg")
    return [(speed(frost, float(rng.uniform(0.8, 1.3))), float(t), float(rng.uniform(0.15, 0.3))) for t in np.sort(rng.uniform(first, last, count))]


def page():
    wood = [load(WOOD / f"impactwood{i:02d}.mp3.flac") for i in (2, 3, 7, 24)]
    splinter = [load(WOOD / f"crack{i:02d}.mp3.flac") for i in (7, 9, 10)]
    stomp = load(P / "creature2/stomp_01.ogg")
    freeze = load(P / "freeze/freeze.wav")
    ice = load(P / "icespells/ice.wav")
    snap = load(P / "icespells/coldsnap.wav")
    stone = load(P / "impact/qubodupImpact/qubodupImpactStone.flac")
    knock = load(P / "breaking/bfh1_wood_hit_02.ogg")
    crash = load(P / "crash/qubodup-crash.ogg")
    c1, c2 = P / "creature1", P / "creature2"
    moan = load(next((P / "ghost").rglob("qubodup-GhostMoan05.wav")))
    indep = "Independent.nu, 35 wooden cracks, hits and destructions"
    bones = "AntumDeluge, Bones 2, and congusbongus, Bones rattle"
    creature = "rubberduck, 80 CC0 creature SFX (1 and 2)"
    smashed = [
        dict(name="Today", line="What a broken building plays now", files=[AUDIO / "die_big.wav"], source="die_big.wav, the BuildingDestroyed sound today, for comparison", licence=CC0),
        dict(name="Wood crash", line="Heavy wood breaking, 4 takes", made=[mix([(w, 0, 1)], 1.4) for w in wood], source=indep, licence=CC0),
        dict(name="Crash and bones", line="The crash, then bones rattle", made=[mix([(w, 0, 1), (BONES, 0.12, 0.6)], 1.5) for w in wood], source=f"{indep}; {bones}", licence=CC0, note="Made here: the bone rattle starts 0.12 s after the crash."),
        dict(name="Stomp, crash, bones", line="A deep foot, the wood, loose bones", made=[mix([(stomp, 0, 0.9), (w, 0.04, 0.8)] + rattle(k, 4, 0.15, 0.7), 1.4) for k, w in enumerate(wood)], source=f"{creature} (stomp); {indep}; {bones}", licence=CC0, note="Made here from three layers."),
        dict(name="Splinters and bones", line="Lighter: snapping planks, bones", made=[mix([(s, 0, 1), (BONES, 0.08, 0.5)], 1.2) for s in splinter], source=f"{indep}; {bones}", licence=CC0, note="Made here: less low end than the others, so it may cut through a busy fight better."),
    ]
    breath = [
        dict(name="Today", line="What a frozen tower plays now", made=[mix([(load(AUDIO / "shot_frost_whoosh.wav"), 0, 1), (load(AUDIO / "shot_frost.ogg"), 0.02, 0.8)], 0.4, 0.1)], source="shot_frost_whoosh.wav and shot_frost.ogg, the TowerFrozen sound today, for comparison", licence=CC0),
        dict(name="Freeze spell", line="A cold whoosh that rises and falls", files=[P / "freeze/freeze.wav"], seconds=1.9, fade=0.3, source="artisticdude, Freeze spell", licence=CC0),
        dict(name="Ice spells", line="Short bright frost, 2 takes", files=[P / "icespells/ice.wav", P / "icespells/coldsnap.wav"], seconds=1.0, fade=0.2, source="bart, Ice spells", licence=CC0),
        dict(name="Sliding hiss", line="A hiss that slides high to low", made=[mix([(hiss(k), 0, 1)] + crackles(k, 5, 0.5, 1.4), 1.7) for k in range(3)], source="Made here from noise, with small cracks from shot_frost.ogg (Kenney, CC0)", licence=CC0, note="The slide is the breath passing along the belt, about 1.6 s. Three takes, each a little different."),
        dict(name="Freeze and frost", line="The freeze spell, ice cracks at the end", made=[mix([(freeze, 0, 1), (ice, 1.1, 0.5)] + crackles(k + 7, 4, 1.0, 1.7), 2.0) for k in range(2)], source="artisticdude, Freeze spell; bart, Ice spells; Kenney, Interface Sounds", licence=CC0, note="Made here: the belt icing over at the end."),
    ]
    landing = [
        dict(name="Stone thud", line="Short and dull, a bone click", made=[mix([(speed(stone, 0.7), 0, 1)] + rattle(k + 20, 2, 0.03, 0.2), 0.5, 0.15) for k in range(3)], source=f"qubodup, Impact (stone, played deeper); {bones}", licence=CC0),
        dict(name="Deep stomp", line="Very low, felt more than heard", made=[mix([(stomp, 0, 1)] + rattle(k + 30, 3, 0.03, 0.25), 0.5, 0.15) for k in range(3)], source=f"{creature} (stomp); {bones}", licence=CC0, note="Almost all of it is under 250 Hz, so a phone speaker loses most of it."),
        dict(name="Knock and bones", line="A wood knock, then a short rattle", made=[mix([(speed(knock, 0.8), 0, 1), (BONES[:int(0.5 * RATE)], 0.05, 0.45)], 0.6, 0.2)], source=f"rubberduck, 75 CC0 breaking, falling and hit sfx; {bones}", licence=CC0),
        dict(name="Thump", line="A rounder collision thump", made=[mix([(crash, 0, 1)] + rattle(k + 40, 2, 0.04, 0.2), 0.5, 0.15) for k in range(3)], source=f"qubodup, Crash collision; {bones}", licence=CC0),
    ]
    roars = [
        dict(name="Today", line="The rift mother's roar, every boss", files=[AUDIO / "boss_roar.ogg"], seconds=1.0, fade=0.2, source="boss_roar.ogg, rubberduck, 80 CC0 creature SFX 2, the WaveStarted.boss sound today", licence=CC0),
        dict(name="Bone hound", line="Quicker, higher snarl, bones", made=[mix([(speed(load(c2 / "roar_05.ogg"), 1.2), 0, 1)] + rattle(50, 3, 0.1, 0.5), 0.9, 0.2)], source=f"{creature}, played faster; {bones}", licence=CC0),
        dict(name="Rift ox", line="A low bellow over a stomp", made=[mix([(stomp, 0, 0.7), (speed(load(c2 / "roar_05.ogg"), 0.75), 0.05, 1), (BONES, 0.3, 0.35)], 1.3, 0.3)], source=f"{creature}, played slower; {bones}", licence=CC0),
        dict(name="Bone dragon", line="A deep roar, bones shaking", made=[mix([(speed(load(c2 / "roar_06.ogg"), 0.85), 0, 1), (BONES, 0.15, 0.45)], 1.2, 0.3)], source=f"{creature}, played a bit slower; {bones}", licence=CC0),
        dict(name="Skull colossus", line="The deepest: a moan and a roar", made=[mix([(moan, 0, 0.8), (speed(load(c1 / "roar_02.ogg"), 0.8), 0.1, 1), (BONES, 0.25, 0.5)], 1.6, 0.4)], source=f"qubodup, Ghost monster voice; {creature}; {bones}", licence=CC0, note="Mostly under 250 Hz, so a phone speaker keeps only the bones and the top of the roar."),
    ]
    for cards, keys in ((smashed, (2,)), (breath, (4,)), (landing, (3,)), (roars, (1, 2, 3, 4))):
        for k in keys:
            cards[k]["line"] += PICK
    sub = "Picked on 7 Nov 2026: S2, B4 and H3 by Yassine, the roars R1 to R4 one per boss by the design session, marked picked. They are cut into game clips by build_boss_picks.py and named in the sound table; the game plays them once the player code reads the new rows. The words on the cards come from the pack names and from measuring each sound. Hover or tap a name for the source."
    then = [
        ("All CC0", "Every pack here is CC0, free with no credit line. Read on each pack page on 7 Nov 2026."),
        ("Smashed every 8 s", "The colossus breaks a building every 8 s, so the crash cards stay under 1.5 s and the game should play one at a time."),
        ("Phones lose the deep parts", "Cards that are mostly under 250 Hz (Deep stomp, Skull colossus) sound thin on a phone. The others keep enough above it."),
        ("A roar per boss needs a small code change", "Today one boss roar plays for any boss wave. Four roars need the player to pick the roar by boss name, like Died.golem does for deaths. The worker who owns the player code can do that."),
    ]
    return dict(title="Boss sounds", sub=sub, seconds=1.0, fade=0.2, then=then, groups=[
        ("S", "Smashed: the skull colossus wrecks a building", smashed),
        ("B", "Belts frozen: the bone dragon's breath", breath),
        ("H", "The bone hound lands after a leap", landing),
        ("R", "A roar as each boss walks out of the rift", roars),
    ])


def main():
    bc.build(page(), "bosses.html")


if __name__ == "__main__":
    main()
