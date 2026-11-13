#!/usr/bin/env python3
"""Build docs/sound/combat-sounds.html: an arrow hitting an enemy, the hero's blade hitting an enemy, and the swing itself
(13 Nov 2026, Yassine playing: three sounds missing).

Usage: build_combat_sounds.py <folder from fetch_oga.py>
The folder holds, unpacked (bsdtar -xf for the .7z ones): swishes-sound-pack swish-bamboo-stick-weapon-swhoshes
20-sword-sound-effects-attacks-and-clashes 3-melee-sounds 50-rpg-sound-effects 37-hitspunches impact 100-cc0-sfx
75-cc0-breaking-falling-hit-sfx. All CC0, listed in CREDITS.md. The words on the cards come from the pack names and from
describe_clips.py (length, attack, brightness): nobody listened. Each card has several takes; the second button plays a crowd,
6 takes inside half a second with pitch and volume spread, as many hits as one swing or a volley can make.
"""
import pathlib
import sys

import numpy as np

import build_choices as bc
from measure_steps import RATE, envelope, load

P = pathlib.Path(sys.argv[1])


# speed and mix as in build_bosses.py, which cannot be imported here: it loads its own packs when imported.
def speed(x, rate):
    """Play faster (rate above 1, higher and shorter) or slower (below 1, deeper and longer)."""
    n = int(len(x) / rate)
    return np.interp(np.arange(n) * rate, np.arange(len(x)), x).astype(np.float32)


def mix(layers, seconds, fade=0.3):
    """layers: (sound, start in seconds, gain), each cut to where it starts and made peak 1 before its gain."""
    out = np.zeros(int(seconds * RATE), np.float32)
    for x, at, gain in layers:
        env = np.abs(x)
        x = x[max(0, int(np.argmax(env > env.max() * 0.03)) - 44):]
        x = x / (np.abs(x).max() + 1e-9)
        i = int(at * RATE)
        n = min(len(x), len(out) - i)
        if n > 0:
            out[i:i + n] += gain * x[:n]
    n = int(fade * RATE)
    out[-n:] *= np.linspace(1, 0, n)
    out[:44] *= np.linspace(0, 1, 44)
    return out
CC0 = bc.CC0
MOMENTS = {"A": ("arrow_hit.webm", 0.3), "H": ("sword_hit.webm", 0.3), "W": ("sword_swing.webm", 0.3)}   # shift-feel's clips: the hit or the swing lands 0.3 s in


def from_peak(x, before=0.015):
    """Start a sound just before its loudest moment, so the impact lands on the game's hit and not after a slow rise."""
    peak = int(np.argmax(envelope(x))) * 441
    return x[max(0, peak - int(before * RATE)):]


def page():
    hits = P / "37-hitspunches/hits"
    qubo = P / "impact/qubodupImpact"
    brk = P / "75-cc0-breaking-falling-hit-sfx/sfx_breaking_and_falling"
    sfx = P / "100-cc0-sfx/100-CC0-SFX_0"
    ken = P / "50-rpg-sound-effects/RPGsounds_Kenney/OGG"
    stars = P / "20-sword-sound-effects-attacks-and-clashes/sword_-_starninjas_1/sword - StarNinjas"
    bamboo = P / "swish-bamboo-stick-weapon-swhoshes"
    melee = P / "3-melee-sounds/melee_sounds/melee sounds"
    swish = P / "swishes-sound-pack/swishes/swishes"
    crack = load(brk / "bfh1_wood_breaking_02.ogg")
    chop = load(ken / "chop.ogg")
    meat = load(qubo / "qubodupImpactMeat02.flac")
    slices = [from_peak(load(ken / f)) for f in ("knifeSlice.ogg", "knifeSlice2.ogg")]
    indep = "Independent.nu, 37 hits and punches"
    breaking = "rubberduck, 75 CC0 breaking, falling and hit sfx"

    arrow = [
        dict(name="Body thud", line="A short dull thump", files=[hits / f"hit{i}.mp3.flac" for i in (22, 27, 28, 29, 34)], seconds=0.3, fade=0.08,
             source=indep, licence=CC0, note="The five dullest, shortest hits of the pack. Five takes."),
        dict(name="Thunk into bone", line="A wooden thunk with a small dry crack", made=[mix([(t, 0, 0.8), (speed(crack, r), 0.01, 0.35)], 0.3, 0.08)
             for t, r in ((load(qubo / "qubodupImpactWood.flac"), 1.2), (load(brk / "bfh1_wood_hit_01.ogg"), 1.0), (load(brk / "bfh1_wood_hit_03.ogg"), 1.3), (load(sfx / "wooden_01.ogg"), 1.1))],
             source=f"qubodup, Impact (wood); {breaking} (wood hit, wood breaking); rubberduck, 100 CC0 SFX (wooden)", licence=CC0, note="Made here: most enemies are bones, so the arrow lands with a crack. Four takes."),
        dict(name="Arrow thwack", line="A sharp chop over a low knock", made=[mix([(speed(chop, r), 0, 0.9), (load(sfx / "hit_04.ogg"), 0, 0.6)], 0.3, 0.08) for r in (0.9, 1.0, 1.12)],
             source="Kenney, 50 RPG sound effects (chop); rubberduck, 100 CC0 SFX (hit)", licence=CC0, note="Made here. Three takes."),
        dict(name="Soft wet hit", line="A fleshy smack", made=[mix([(speed(meat, r), 0, 1)], 0.3, 0.1) for r in (0.9, 1.0, 1.15)],
             source="qubodup, Impact (meat)", licence=CC0, note="One recording played at three speeds, for the living enemies more than the bones. Three takes."),
    ]
    sword = [
        dict(name="Blade bite", line="A bright blade strike that rings", files=[stars / f"sword.{i}.ogg" for i in (5, 6, 8)], seconds=0.4, fade=0.12,
             source="StarNinjas, 20 sword sound effects", licence=CC0, note="The three of the pack that start on the hit. Three takes."),
        dict(name="Slash and thud", line="A blade slice with a body thump under it", made=[mix([(slices[k % 2], 0, 0.8), (load(hits / f"hit{i}.mp3.flac"), 0.005, 0.7)], 0.35, 0.1) for k, i in enumerate((10, 15, 23))],
             source=f"Kenney, 50 RPG sound effects (knife slice, cut from its loudest moment); {indep}", licence=CC0, note="Made here. Three takes."),
        dict(name="Bone crack", line="A heavy knock that cracks bone", made=[mix([(load(hits / f"hit{i}.mp3.flac"), 0, 0.8), (speed(crack, r), 0.0, 0.5)], 0.35, 0.1) for i, r in ((14, 0.9), (17, 1.0), (12, 1.15))],
             source=f"{indep}; {breaking} (wood breaking, as the crack)", licence=CC0, note="Made here: the axe on skeletons. Three takes."),
        dict(name="Heavy chop", line="An axe chop into something soft", made=[mix([(speed(chop, r), 0, 0.8), (speed(meat, r), 0.0, 0.7)], 0.35, 0.1) for r in (0.85, 0.95, 1.05)],
             source="Kenney, 50 RPG sound effects (chop); qubodup, Impact (meat)", licence=CC0, note="Made here. Three takes."),
    ]
    swing = [
        dict(name="Bamboo swish", line="A quick airy swish", files=[bamboo / f"swosh-{i:02d}.flac" for i in (17, 18, 21, 25, 27)], seconds=0.4, fade=0.12,
             source="qubodup, Swish: bamboo stick weapon swooshes", licence=CC0, note="The five shortest that rise and fall like a swing (0.2 to 0.3 s). Five takes."),
        dict(name="Blade whoosh", line="A whoosh with a thin metal ring", files=[stars / f"sword.{i}.ogg" for i in (1, 2, 4)], seconds=0.5, fade=0.15,
             source="StarNinjas, 20 sword sound effects", licence=CC0, note="Three takes."),
        dict(name="Heavy axe swing", line="Deeper and slower, a weight going round", made=[mix([(speed(load(bamboo / f"swosh-{i:02d}.flac"), 0.8), 0, 1)], 0.55, 0.15) for i in (13, 15, 19)],
             source="qubodup, Swish: bamboo stick weapon swooshes, played slower", licence=CC0, note="Made here: the hero's weapon is an axe. Three takes."),
        dict(name="Short swish", line="Small and soft, for a fast swinger", made=[mix([(load(melee / "sword sound.wav"), 0, 1)], 0.35, 0.1), mix([(load(melee / "melee sound.wav"), 0, 1)], 0.35, 0.1)]
             + [mix([(speed(load(swish / f"swish-{i}.wav"), 0.8), 0, 1)], 0.35, 0.1) for i in (3, 5)],
             source="remaxim, 3 melee sounds; artisticdude, Swishes Sound Pack (played slower)", licence=CC0, note="Four takes."),
    ]
    groups = [
        ("A", "An arrow hits an enemy (hero bow, archer tower, archer unit)", arrow),
        ("H", "The hero's blade hits an enemy (each enemy in the swing)", sword),
        ("W", "The swing itself (every swing, hit or miss)", swing),
    ]
    sub = ("Three sounds missing from the game today: an arrow hitting an enemy, the blade hitting an enemy, and the swing. Pick one card per row (A, H, W). "
           "Each card has several takes so a crowd of hits does not repeat; the second button plays 6 of them inside half a second, each a little higher or lower and softer or louder, "
           "as one swing through a group or one volley sounds. All CC0. Nobody has listened: the words come from the pack names and from measuring each sound. "
           "A row with a short muted game clip plays it with the sound at the moment it happens. Hover or tap a name for the source.")
    then = [
        ("Silent today", "The game has no sound for these three yet: the rules already announce each hit and each swing, the sound table just has no row for them."),
        ("Arrows and blades told apart", "Arrows hit as pierce, the blade as physical. Enemy blows on walls and buildings are physical too, so the game needs one small change (world's) to give a hit on an enemy its own sound name. Asked for."),
        ("Never a machine gun", "In the game each hit picks one of the takes, never the same one twice running, with its pitch moved up or down a little. At most 3 of each sound play at once; more hits in the same moment stay silent rather than pile up."),
        ("Swing for knights too", "The same swing sound would play for the knight unit's blows, softer."),
    ]
    moments = {g: (f"moments/{name}", at) for g, (name, at) in MOMENTS.items() if (bc.HERE / "moments" / name).exists()}
    run = {"count": 6, "gap": 0.0, "loose": 0.5, "jitter": 0.08, "vol": 0.4, "label": "6 in 0.5 s"}
    return dict(title="Combat sounds", sub=sub, seconds=0.4, fade=0.1, then=then, groups=groups, moments=moments, run=run)


def main():
    bc.build(page(), "combat-sounds.html")


if __name__ == "__main__":
    main()
