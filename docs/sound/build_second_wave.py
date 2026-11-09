"""Build docs/sound/second-wave.html: choices for the second wave sounds (8 Nov 2026).

Usage: build_second_wave.py <folder with the boss packs> <folder with the fire packs> <folder with the night packs>
Same three folders as build_build_sounds.py: rubberduck 80 CC0 creature SFX 1 and 2, 100 CC0 SFX and 75 breaking sounds,
Independent.nu wooden cracks, AntumDeluge and congusbongus bones, qubodup Impact (boss packs); rubberduck 80 CC0 RPG SFX
(fire packs); Kenney 50 RPG sound effects (night packs). Clips already in the game are reused too. All CC0, in CREDITS.md.
Groups: ballista bolt, harpoon shot, skimming barrel burst, carrion kite screech, kite snatching an item, eel bite,
eel splash, bone archer loosing, shield husk blocking, a drowned rising. Most cards are layers made here.
"""
import pathlib
import sys

import numpy as np

import build_choices as bc
from build_bosses import PICK, WOOD, hiss, mix, rattle, speed
from measure_steps import load

P = pathlib.Path(sys.argv[1])
F = pathlib.Path(sys.argv[2])
N = pathlib.Path(sys.argv[3])
AUDIO = bc.AUDIO
CC0 = bc.CC0
PICKED = {"B": (2,), "H": (1,), "R": (1,), "K": (0,)}   # Yassine, 8 Nov 2026; the other rows wait for the game moment clips
MOMENTS = {   # group: (game moment clip from shift-feel in docs/sound/moments, second the moment lands, measured by shift-feel); a row shows it only once the file is there; no clip yet for the barrel burst (R)
    "B": ("ballista_loose.webm", 0.2), "H": ("harpoon_loose.webm", 0.3), "K": ("kite_dive.webm", 0.3),
    "S": ("kite_snatch.webm", 0.3), "E": ("eel_bite.webm", 0.3), "W": ("eel_surface.webm", 0.3),
    "A": ("archer_loose.webm", 0.2), "D": ("husk_block.webm", 0.2), "U": ("drowned_rise.webm", 0.2),
}


def page():
    c1, c2, sfx, brk, rpg, ken = P / "creature1", P / "creature2", P / "sfx100", P / "breaking", F / "rpg", N / "kenneyrpg/OGG"
    bow = [load(AUDIO / f"shot_longbow_{i}.ogg") for i in (1, 3, 5)]
    release = load(AUDIO / "shot_arrow_release.wav")
    whoosh = load(AUDIO / "shot_frost_whoosh.wav")
    tick = load(AUDIO / "item_tick.ogg")
    slam = load(sfx / "slam_03.ogg")
    twang = load(sfx / "spring_05.ogg")
    impact_wood = load(P / "impact/qubodupImpact/qubodupImpactWood.flac")
    impact_metal = load(P / "impact/qubodupImpact/qubodupImpactMetal.flac")
    wood = [load(WOOD / f"impactwood{i:02d}.mp3.flac") for i in (2, 3, 7)]
    splinter = [load(WOOD / f"crack{i:02d}.mp3.flac") for i in (7, 9, 10)]
    chain = [load(rpg / f"chain_0{i}.ogg") for i in (1, 2, 3)]
    metal_rpg = load(rpg / "metal_03.ogg")
    metal_low = load(sfx / "metal_07.ogg")
    splash = [load(sfx / f"splash_0{i}.ogg") for i in (1, 2)]
    plop = load(sfx / "plop_02.ogg")
    wood_break = [load(brk / f"bfh1_wood_breaking_0{i}.ogg") for i in (1, 2, 3)]
    scream = [load(c1 / f"scream_0{i}.ogg") for i in (1, 2)]
    alien = [load(c1 / "alien_01.ogg"), load(c2 / "alien_08.ogg")]
    attack = [load(c2 / f"attack_0{i}.ogg") for i in (3, 4)]
    cloth = [load(ken / f"cloth{i}.ogg") for i in (2, 4)]
    item = load(rpg / "item_misc_01.ogg")
    book = load(ken / "bookPlace1.ogg")
    eat = [load(c1 / f"eat_0{i}.ogg") for i in (1, 2, 4)]
    snap = load(c2 / "attack_01.ogg")
    slime = [load(c2 / f"slime_0{i}.ogg") for i in (1, 3)]
    wet = load(rpg / "creature_slime_01.ogg")
    creak = load(ken / "creak1.ogg")
    shot = [load(sfx / f"shot_0{i}.ogg") for i in (1, 2)]
    leather = load(ken / "dropLeather.ogg")
    wooden = load(sfx / "wooden_01.ogg")
    burble = load(c1 / "burble_01.ogg")
    groan = [load(c2 / "monster_10.ogg"), load(c2 / "die_02.ogg")]
    breath = load(c1 / "breath.ogg")
    c1_src = "rubberduck, 80 CC0 creature SFX"
    c2_src = "rubberduck, 80 CC0 creature SFX 2"
    hundred = "rubberduck, 100 CC0 SFX"
    rubber = "rubberduck, 80 CC0 RPG SFX"
    breaking = "rubberduck, 75 CC0 breaking, falling and hit sfx"
    kenney = "Kenney, 50 RPG sound effects"
    indep = "Independent.nu, 35 wooden cracks, hits and destructions"
    longbow = "shot_longbow (Ben Jaszczak and Brian Nelson, Medieval sound effects, weapon textures), the arrow tower today"
    swish = "shot_frost_whoosh.wav (artisticdude, Swishes Sound Pack)"

    ballista = [
        dict(name="Arrow tower today", line="The longbow shot, for comparison", files=[AUDIO / "shot_longbow_1.ogg"], seconds=0.5, fade=0.15, source=longbow, licence=CC0),
        dict(name="Heavy twang", line="The longbow, deeper, with a wooden thump", made=[mix([(speed(b, 0.7), 0, 1), (slam, 0, 0.6)], 0.8, 0.25) for b in bow], source=f"{longbow}, played slower; {hundred} (slam)", licence=CC0, note="Made here: a big bow on a frame. Three takes."),
        dict(name="Low spring", line="A deep thrumming string, a rush", made=[mix([(speed(twang, r), 0, 1), (speed(whoosh, 0.6), 0.04, 0.6)], 0.8, 0.25) for r in (1.0, 1.15)], source=f"{hundred} (spring); {swish}, played slower", licence=CC0, note="Made here. The deepest of the three. Two takes."),
        dict(name="Click and loose", line="A latch clicks, then the bolt flies", made=[mix([(metal_rpg, 0, 0.5), (speed(b, 0.75), 0.08, 1), (impact_wood, 0.08, 0.5)], 0.9, 0.25) for b in bow[:2]], source=f"{rubber} (metal); {longbow}, played slower; qubodup, Impact (wood)", licence=CC0, note="Made here. Two takes."),
    ]
    harpoon = [
        dict(name="Twang and rope", line="A deep string, then a chain running out", made=[mix([(speed(twang, 1.2), 0, 1), (c, 0.1, 0.5)], 0.9, 0.3) for c in chain[:2]], source=f"{hundred} (spring); {rubber} (chain)", licence=CC0, note="Made here. Two takes."),
        dict(name="Whoosh and chain", line="A heavy rush with a rattling chain", made=[mix([(speed(whoosh, 0.5), 0, 1), (c, 0.03, 0.6), (metal_low, 0, 0.5)], 0.9, 0.3) for c in chain[1:]], source=f"{swish}, played slower; {rubber} (chain); {hundred} (metal)", licence=CC0, note="Made here. Two takes."),
        dict(name="Metal thunk", line="A short iron thunk, a bit of chain", made=[mix([(metal_low, 0, 1), (impact_metal, 0, 0.5), (chain[k], 0.06, 0.35)], 0.7, 0.25) for k in range(2)], source=f"{hundred} (metal); qubodup, Impact (metal); {rubber} (chain)", licence=CC0, note="Made here. Two takes."),
    ]
    barrel = [
        dict(name="Cracks and water", line="The barrel splits, water sprays", made=[mix([(w, 0, 1), (splash[k % 2], 0.03, 0.8)], 0.9, 0.3) for k, w in enumerate(wood_break)], source=f"{breaking} (wood breaking); {hundred} (splash)", licence=CC0, note="Made here. Three takes."),
        dict(name="Wood burst", line="A hard crack of staves flying", made=[mix([(w, 0, 1), (s, 0.04, 0.7)], 0.8, 0.25) for w, s in zip(wood, splinter)], source=indep, licence=CC0, note="Made here. Dry, no water. Three takes."),
        dict(name="Pop and splash", line="A dull pop, then a splash", made=[mix([(impact_wood, 0, 0.8), (plop, 0, 0.6), (splash[k], 0.06, 1)], 0.8, 0.25) for k in range(2)], source=f"qubodup, Impact (wood); {hundred} (plop, splash)", licence=CC0, note="Made here. Softer than the others. Two takes."),
    ]
    screech = [
        dict(name="Screech", line="A shrill cry, played faster", made=[mix([(speed(s, 1.3), 0, 1)], 0.7, 0.25) for s in scream], source=f"{c1_src} (scream), played faster", licence=CC0, note="Two takes."),
        dict(name="Thin cry", line="A higher, thinner call", made=[mix([(speed(a, 1.2), 0, 1)], 0.6, 0.2) for a in alien], source=f"{c1_src} and {c2_src} (alien), played faster", licence=CC0, note="Two takes."),
        dict(name="Hiss and screech", line="A raspy attack cry", made=[mix([(speed(a, 1.1), 0, 1)], 0.7, 0.25) for a in attack], source=f"{c2_src} (attack)", licence=CC0, note="Two takes."),
    ]
    snatch = [
        dict(name="Swoop and tick", line="A rush of air, the item plucked", made=[mix([(hiss(k + 200, 0.35, 3000, 1200), 0, 0.6), (speed(tick, r), 0.22, 1)], 0.6, 0.2) for k, r in enumerate((1.0, 1.2))], source="a rush made here from noise; item_tick.ogg (Kenney, Interface Sounds), the hopper tick today", licence=CC0, note="Made here: the same tick as an item arriving, so the player hears one taken. Two takes."),
        dict(name="Flap and grab", line="A wing beat, then a small pickup", made=[mix([(c, 0, 0.8), (item, 0.12, 0.8)], 0.6, 0.2) for c in cloth], source=f"{kenney} (cloth); {rubber} (item)", licence=CC0, note="Made here. Two takes."),
        dict(name="Grab and squawk", line="A pickup, then a short cry", made=[mix([(book, 0, 0.7), (speed(scream[k], 1.5), 0.1, 0.5)], 0.7, 0.25) for k in range(2)], source=f"{kenney} (book placed); {c1_src} (scream, played faster)", licence=CC0, note="Made here. Two takes."),
    ]
    bite = [
        dict(name="Chomp", line="A wet, heavy chomp", made=[mix([(eat[1], 0, 1), (eat[0], 0.04, 0.6)], 0.5, 0.2), mix([(eat[1], 0, 1), (eat[2], 0.03, 0.6)], 0.5, 0.2)], source=f"{c1_src} (eat)", licence=CC0, note="Made here. Two takes."),
        dict(name="Snap", line="A quick jaw snap", made=[mix([(snap, 0, 1), (s, 0.02, 0.5)], 0.4, 0.15) for s in slime], source=f"{c2_src} (attack, slime)", licence=CC0, note="Made here. The shortest. Two takes."),
        dict(name="Slimy bite", line="A slither and a bite", made=[mix([(wet, 0, 0.7), (eat[k], 0.12, 1)], 0.6, 0.2) for k in (0, 2)], source=f"{rubber} (creature slime); {c1_src} (eat)", licence=CC0, note="Made here. Two takes."),
    ]
    splashes = [
        dict(name="Splash", line="A plain splash", files=[sfx / "splash_01.ogg", sfx / "splash_02.ogg"], seconds=0.6, fade=0.2, source=hundred, licence=CC0, note="Two takes."),
        dict(name="Deep splash", line="Something heavy breaks the water", made=[mix([(speed(s, 0.7), 0, 1), (plop, 0, 0.5)], 0.9, 0.3) for s in splash], source=f"{hundred} (splash played slower, plop)", licence=CC0, note="Made here. Two takes."),
        dict(name="Splash and slither", line="Out of the water, a wet slide", made=[mix([(s, 0, 1), (wet, 0.2, 0.5)], 0.8, 0.25) for s in splash], source=f"{hundred} (splash); {rubber} (creature slime)", licence=CC0, note="Made here: the eel coming ashore. Two takes."),
    ]
    archer = [
        dict(name="Bow and bones", line="A lighter bow, bones clicking", made=[mix([(speed(b, 1.15), 0, 1)] + rattle(k + 210, 2, 0.03, 0.2), 0.6, 0.2) for k, b in enumerate(bow)], source=f"{longbow}, played higher; AntumDeluge, Bones 2, and congusbongus, Bones rattle", licence=CC0, note="Made here: higher than the arrow tower so the two never mix up. Three takes."),
        dict(name="Creak and loose", line="A creaky draw, a thin snap", made=[mix([(speed(creak, 1.8), 0, 0.5), (s, 0.15, 1)], 0.6, 0.2) for s in shot], source=f"{kenney} (creak, played faster); {hundred} (shot)", licence=CC0, note="Made here: an old dry bow. Two takes."),
        dict(name="Swish and rattle", line="The old arrow swish, a bone rattle", made=[mix([(release, 0, 1)] + rattle(k + 220, 2, 0.0, 0.15), 0.5, 0.2) for k in range(2)], source=f"shot_arrow_release.wav (artisticdude, Swishes Sound Pack); AntumDeluge, Bones 2, and congusbongus, Bones rattle", licence=CC0, note="Made here. Two takes."),
    ]
    block = [
        dict(name="Wood shield", line="A solid thunk on a wooden shield", made=[mix([(impact_wood, 0, 1), (w, 0, 0.6)], 0.5, 0.2) for w in wood[:2]], source=f"qubodup, Impact (wood); {indep}", licence=CC0, note="Made here. Two takes."),
        dict(name="Iron clang", line="A ringing hit on metal", made=[mix([(impact_metal, 0, 1), (metal_rpg, 0, 0.6)], 0.5, 0.2), mix([(metal_low, 0, 1), (impact_metal, 0, 0.5)], 0.5, 0.2)], source=f"qubodup, Impact (metal); {rubber} and {hundred} (metal)", licence=CC0, note="Made here. Brightest, easy to hear in a fight. Two takes."),
        dict(name="Dull thud", line="A soft hide-covered thud", made=[mix([(leather, 0, 1), (wooden, 0, 0.7)], 0.4, 0.15)], source=f"{kenney} (drop leather); {hundred} (wooden)", licence=CC0, note="Made here. One take."),
    ]
    drowned = [
        dict(name="Burble and groan", line="Bubbles, then a low groan", made=[mix([(burble, 0, 0.8), (speed(g, 0.7), 0.35, 1)], 1.3, 0.4) for g in groan], source=f"{c1_src} (burble); {c2_src} (monster, die), played slower", licence=CC0, note="Made here. Two takes."),
        dict(name="Splash and gasp", line="It breaks the water, a wet breath", made=[mix([(speed(s, 0.8), 0, 0.9), (speed(breath, 0.75), 0.25, 1)], 1.0, 0.3) for s in splash], source=f"{hundred} (splash, played slower); {c1_src} (breath, played slower)", licence=CC0, note="Made here. Two takes."),
        dict(name="Slow rise", line="Dripping, a long moan", made=[mix([(slime[k], 0, 0.6), (plop, 0.2, 0.5), (speed(groan[1], 0.6), 0.3, 1)], 1.3, 0.4) for k in range(2)], source=f"{c2_src} (slime, die played slower); {hundred} (plop)", licence=CC0, note="Made here. The eeriest. Two takes."),
    ]
    groups = [
        ("B", "The ballista looses a bolt", ballista),
        ("H", "The harpoon pier shoots", harpoon),
        ("R", "A skimming barrel bursts", barrel),
        ("K", "The carrion kite screeches", screech),
        ("S", "A kite snatches an item", snatch),
        ("E", "The eel bites", bite),
        ("W", "The eel splashes", splashes),
        ("A", "A bone archer looses", archer),
        ("D", "A shield husk blocks", block),
        ("U", "A drowned rises", drowned),
    ]
    for key, _, cards in groups:
        for k in PICKED.get(key, ()):
            cards[k]["line"] += PICK
    sub = "The sounds for the second wave (8 Nov 2026): two new towers, the barrel, and the new enemies. Picked by Yassine on 8 Nov 2026: B2 H1 R1 K0, marked picked, cut into game clips by build_second_wave_picks.py. The other rows are still to pick. Press a card: a short muted clip of the game moment plays, and the sound lands when the moment does (clips by shift-feel from the game; none yet for the barrel). All CC0, made from packs already credited. The words on the cards come from the pack names and from measuring each sound, since the page was made without listening. Hover or tap a name for the source."
    then = [
        ("All CC0", "Every sound here is CC0, free with no credit line, from packs already in CREDITS.md. No new download."),
        ("Towers at tower level", "The ballista and harpoon shots play at -20 dB like every tower shot; the enemy sounds sit a little under."),
        ("Bone archer is higher", "The bone archer's bow is kept apart from the arrow tower, so the player can tell whose arrow it is."),
        ("Snatch is one per item", "The kite plays its snatch once per item taken (the ItemLost event), at most one at a time."),
        ("Phones lose the deep parts", "Low spring, Deep splash and Burble and groan are mostly low; a phone plays less of them."),
    ]
    moments = {g: (f"moments/{name}", at) for g, (name, at) in MOMENTS.items() if (bc.HERE / "moments" / name).exists()}
    return dict(title="Second wave sounds", sub=sub, seconds=0.8, fade=0.2, then=then, groups=groups, moments=moments)


def main():
    bc.build(page(), "second-wave.html")


if __name__ == "__main__":
    main()
