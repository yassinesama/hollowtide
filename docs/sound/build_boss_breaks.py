"""Build docs/sound/boss-breaks.html: choices for how each boss breaks a basic base (DESIGN.md, 8 Nov 2026).

Usage: build_boss_breaks.py <folder with the boss packs> <folder with the fire packs>
The boss packs are the ones build_bosses.py reads. The fire packs are listed in CREDITS.md, all CC0 on OpenGameArt.
Groups: the dragon's fire breath, wood burning, a burnt thing falling, the ox's charge, the ox bursting a wall,
and a bigger smash for the grown colossus. Several cards are layers made here, as on the boss page.
"""
import pathlib
import sys

import numpy as np

import build_choices as bc
from build_bosses import BONES, PICK, WOOD, crackles, hiss, mix, rattle, speed
from build_bosses import page as boss_page
from measure_steps import RATE, load

P = pathlib.Path(sys.argv[1])
F = pathlib.Path(sys.argv[2])
AUDIO = bc.AUDIO
CC0 = bc.CC0
PICKED = {"D": (1,), "F": (3,), "C": (3,), "O": (2,), "W": (2,), "S": (1,)}   # Yassine, 8 Nov 2026


def piece(x, first, seconds):
    """A piece of a long recording, from first for seconds."""
    return x[int(first * RATE):int((first + seconds) * RATE)]


def hooves(hits, seed, seconds, first_gap=0.17, last_gap=0.09, gain=0.8, clicks=(), click_gain=0.35):
    """Hoof thunder: single hoof hits coming faster and louder, a big beast speeding up.
    clicks: short bright knocks laid on each hoof, so a phone speaker, which drops the deep thud, still hears the beat."""
    rng = np.random.default_rng(seed)
    layers, t = [], 0.0
    while t < seconds - 0.15:
        share = t / seconds
        loud = (0.55 + 0.45 * share) * float(rng.uniform(0.8, 1.0))
        hit = hits[int(rng.integers(len(hits)))]
        layers.append((speed(hit, float(rng.uniform(0.85, 1.15))), t, gain * loud))
        if clicks:
            click = clicks[int(rng.integers(len(clicks)))]
            layers.append((speed(click, float(rng.uniform(0.7, 0.9))), t, click_gain * loud))
        gap = first_gap + (last_gap - first_gap) * share
        t += gap * float(rng.uniform(0.75, 1.25))
    return layers


def debris(seed, count, first, last, pool, low=0.15, high=0.35):
    """Small pieces landing after a crash."""
    rng = np.random.default_rng(seed)
    return [(pool[int(rng.integers(len(pool)))], float(t), float(rng.uniform(low, high))) for t in np.sort(rng.uniform(first, last, count))]


def page():
    rpg = F / "rpg"
    fire = [load(rpg / f"spell_fire_0{i}.ogg") for i in (3, 4, 5)]
    roar = load(P / "creature2/roar_06.ogg")
    stomp = load(P / "creature2/stomp_01.ogg")
    flame = load(AUDIO / "shot_flame.ogg")
    fireball = load(F / "fireball/fireball.wav")
    crackling = load(F / "crackling/crackling.wav")
    fireplace = load(F / "fireplace/fireplace.wav")
    synthfire = load(F / "synthfire/synthfire.mp3")
    catching = load(F / "catching/catching.ogg")
    wood = [load(WOOD / f"impactwood{i:02d}.mp3.flac") for i in (2, 3, 7, 24)]
    splinter = [load(WOOD / f"crack{i:02d}.mp3.flac") for i in (7, 9, 10)]
    stone = load(P / "impact/qubodupImpact/qubodupImpactStone.flac")
    crash = load(P / "crash/qubodup-crash.ogg")
    wall = load(F / "cannonwall/cannonwall.ogg")
    boom = load(F / "synthboom/synthboom.flac")
    muffled = load(F / "muffled/muffled.ogg")
    stones = [load(rpg / f"stones_0{i}.ogg") for i in (1, 2, 3)]
    knocks = [load(rpg / n) for n in ("wood_03.ogg", "wood_05.ogg", "item_stone_01.ogg")]
    trot = bc.slices(F / "trot/trot.ogg", 8, 0.3, 0.08)
    smash = boss_page()["groups"][0][2][2]["made"]   # card S2 of the boss page, the smash picked on 7 Nov, made from its packs
    rubber = "rubberduck, 80 CC0 RPG SFX"
    creature = "rubberduck, 80 CC0 creature SFX 2"
    indep = "Independent.nu, 35 wooden cracks, hits and destructions"
    bones = "AntumDeluge, Bones 2, and congusbongus, Bones rattle"
    antum = "AntumDeluge, Fire crackling"

    breath = [
        dict(name="Flame tower today", line="The flame tower's breath, for comparison", files=[AUDIO / "shot_flame.ogg"], seconds=1.2, fade=0.3, source="shot_flame.ogg, rubberduck, 80 CC0 creature SFX 2, the flame tower shot today", licence=CC0),
        dict(name="Fire spells", line="A rushing burst of flame, 3 takes", files=[rpg / f"spell_fire_0{i}.ogg" for i in (3, 4, 5)], seconds=1.4, fade=0.3, source=rubber, licence=CC0),
        dict(name="Roar into flames", line="A short roar that turns into fire", made=[mix([(speed(roar, 0.85), 0, 0.8), (f, 0.25, 1)], 1.6, 0.4) for f in fire], source=f"{creature}, played a bit slower; {rubber}", licence=CC0, note="Made here: the dragon roars, then the fire comes out 0.25 s later. Three takes."),
        dict(name="Deep fireball", line="A rounder, deeper whoosh", made=[mix([(speed(fireball, r), 0, 1)], 1.6, 0.4) for r in (0.8, 0.7)], source="Julien Matthey, Fireball 1, played slower", licence=CC0),
        dict(name="Long roaring breath", line="A steady roar of fire that sweeps the cone", made=[mix([(hiss(k + 60, 1.7, 700, 1600), 0, 1), (f, 0.05, 0.7), (piece(fireplace, 10.0 + 3 * k, 1.7), 0, 0.6)] + crackles(k + 70, 3, 1.0, 1.6), 1.9, 0.5) for k, f in enumerate(fire[:2])], source=f"Made here from noise, with {rubber} and PagDev, Fireplace sound loop on top, and small cracks from shot_frost.ogg (Kenney, CC0)", licence=CC0, note="The sweep is the cone moving across the base, about 1.7 s. Two takes."),
    ]
    burning = [
        dict(name="Fire today", line="The Hearthfire crackle, for comparison", files=[AUDIO / "hearthfire_crackle.ogg"], seconds=2.5, fade=0.4, source="hearthfire_crackle.ogg, AntumDeluge, Fire crackling, the Hearthfire loop today", licence=CC0),
        dict(name="Catches fire", line="A soft whoomp, then crackling", made=[mix([(catching, 0, 1), (piece(crackling, k * 0.7, 2.0), 0.15, 0.7)], 2.2, 0.6) for k in range(3)], source=f"themightyglider, Catching fire; {antum}", licence=CC0, note="Made here: one sound each time a wooden thing catches. Three takes."),
        dict(name="Crackling wood", line="Dry wood popping, close", made=[mix([(piece(crackling, k * 0.8, 2.4), 0, 1)], 2.4, 0.5) for k in range(2)], source=antum, licence=CC0),
        dict(name="Roaring fireplace", line="A fuller burn, more roar than pops", made=[mix([(piece(fireplace, s, 2.6), 0, 1)], 2.6, 0.5) for s in (4.0, 15.0)], source="PagDev, Fireplace sound loop", licence=CC0, note="This one is a 29 s loop, so it could also play as a quiet loop near burning things, like the belt hum."),
        dict(name="Thin flames", line="Lighter and hissier, cuts through a fight", made=[mix([(piece(synthfire, 0.2, 2.4), 0, 1)], 2.4, 0.5)], source="Spring Spring, Synthesized fire sound effect", licence=CC0),
    ]
    collapse = [
        dict(name="Today", line="What a broken building plays now", files=[AUDIO / "die_big.wav"], source="die_big.wav, the BuildingDestroyed sound today, for comparison", licence=CC0),
        dict(name="Burnt crash", line="Wood gives way, then the fire settles", made=[mix([(w, 0, 1), (piece(crackling, 0.5 + k * 0.6, 1.2), 0.2, 0.5)], 1.5, 0.5) for k, w in enumerate(wood[:3])], source=f"{indep}; {antum}", licence=CC0, note="Made here. Three takes."),
        dict(name="Snap and hiss", line="Brittle charred planks, a hiss", made=[mix([(s, 0, 1), (hiss(k + 80, 0.9, 3000, 1200), 0.05, 0.45)], 1.1, 0.3) for k, s in enumerate(splinter)], source=f"{indep}; made here from noise", licence=CC0, note="Lighter than the others, so it does not bury the fight when many things burn at once."),
        dict(name="Heavy fall", line="A burning tower comes down", made=[mix([(stomp, 0, 0.7), (crash, 0.03, 0.8), (w, 0.06, 0.8), (piece(fireplace, 6.0, 1.0), 0.25, 0.5)], 1.6, 0.5) for w in wood[2:]], source=f"{creature} (stomp); qubodup, Crash collision; {indep}; PagDev, Fireplace sound loop", licence=CC0, note="Made here from four layers. Two takes."),
    ]
    charge = [
        dict(name="Ox roar today", line="The rift ox roar, for comparison", files=[AUDIO / "roar_rift_ox.ogg"], seconds=1.3, fade=0.3, source="roar_rift_ox.ogg, picked on 7 Nov 2026", licence=CC0),
        dict(name="Hoof thunder", line="Hooves speeding up, a big beast", made=[mix(hooves(trot, k + 90, 1.6, clicks=knocks), 1.7, 0.3) for k in range(3)], source=f"EZduzziteh, Horse trotting: single hoof hits, laid out faster and faster, with a small knock from {rubber} on each", licence=CC0, note="Made here: about 12 hooves in 1.6 s, each louder than the last. The hoof thud is very deep, so the small knock on each one is what a phone speaker plays. Three takes."),
        dict(name="Stomping charge", line="Heavier, deeper feet", made=[mix(hooves([speed(stomp, 1.4)], k + 100, 1.6, 0.2, 0.11), 1.7, 0.3) for k in range(3)], source=f"{creature} (stomp, played faster), laid out faster and faster", licence=CC0, note="Mostly under 250 Hz, so a phone speaker keeps little of it."),
        dict(name="Snort and thunder", line="A short bellow, then the hooves", made=[mix([(speed(load(P / "creature2/roar_05.ogg"), 0.8), 0, 0.7)] + [(x, t + 0.35, g) for x, t, g in hooves(trot + [speed(stomp, 1.4)], k + 110, 1.4, clicks=knocks)], 1.9, 0.3) for k in range(2)], source=f"{creature}, played slower; EZduzziteh, Horse trotting; {creature} (stomp); {rubber} (knocks)", licence=CC0, note="Made here. Two takes."),
    ]
    burst = [
        dict(name="Wall today", line="What a broken wall plays now", made=[mix([(speed(load(AUDIO / "crack.ogg"), 0.8), 0, 1)], 0.8, 0.2)], source="crack.ogg played at 0.8, the WallDestroyed sound today, for comparison", licence=CC0),
        dict(name="Cannon on wall", line="A blast against a wall, rubble", made=[mix([(wall, 0, 1)], 1.6, 0.5)], source="Thimras, Battle at sea (cannon hit on a wall)", licence=CC0),
        dict(name="Horns through wood", line="A heavy thud and planks flying", made=[mix([(stomp, 0, 0.8), (w, 0.02, 1), (s, 0.1, 0.6)], 1.3, 0.4) for w, s in zip(wood[:3], splinter)], source=f"{creature} (stomp); {indep}", licence=CC0, note="Made here. Three takes."),
        dict(name="Burst and stones", line="Thud, crash, stones scatter", made=[mix([(speed(stone, 0.75), 0, 1), (w, 0.03, 0.8)] + debris(k + 120, 4, 0.2, 0.8, stones), 1.3, 0.4) for k, w in enumerate(wood[1:3])], source=f"qubodup, Impact (stone, played deeper); {indep}; {rubber} (stones)", licence=CC0, note="Made here. The stones say a stone wall piece took the blow. Two takes."),
    ]
    crush = [
        dict(name="Smash today", line="The S2 smash picked on 7 Nov", made=smash[1:2], source="card S2 of the boss page, picked on 7 Nov 2026 (it was boss_smash_2.ogg in the game)", licence=CC0),
        dict(name="Deeper smash", line="The same smash, slower, a boom under it", made=[mix([(speed(s, 0.8), 0, 1), (boom, 0, 0.6)], 1.9, 0.5) for s in smash[:3]], source=f"the S2 smash of the boss page ({indep}; {bones}), played slower; qubodup, Synthesized explosion", licence=CC0, note="Made here: bigger body, bigger sound. Three takes."),
        dict(name="Ground crush", line="A boom, wood, bones, falling stones", made=[mix([(muffled, 0, 0.9), (w, 0.04, 0.9), (BONES, 0.15, 0.5)] + debris(k + 130, 5, 0.3, 1.4, stones) + rattle(k + 140, 3, 0.2, 0.8), 1.9, 0.5) for k, w in enumerate(wood[:3])], source=f"NenadSimic, Muffled distant explosion; {indep}; {bones}; {rubber} (stones)", licence=CC0, note="Made here: the bones are the units in reach dying. Three takes."),
        dict(name="Stomp and smash", line="A huge foot, then the S2 smash", made=[mix([(speed(stomp, 0.8), 0, 1), (s, 0.05, 0.9)] + debris(k + 150, 4, 0.4, 1.3, stones), 1.9, 0.5) for k, s in enumerate(smash[:2])], source=f"{creature} (stomp, played slower); the S2 smash of the boss page; {rubber} (stones)", licence=CC0, note="Mostly the S2 sound you picked, with a deeper hit in front. Two takes."),
    ]
    for cards, keys in ((breath, PICKED.get("D", ())), (burning, PICKED.get("F", ())), (collapse, PICKED.get("C", ())), (charge, PICKED.get("O", ())), (burst, PICKED.get("W", ())), (crush, PICKED.get("S", ()))):
        for k in keys:
            cards[k]["line"] += PICK
    sub = "New boss rule of 8 Nov 2026: each boss breaks a basic base its own way. Picked by Yassine on 8 Nov 2026: D1, F3, C3, O2, W2 and S1, marked picked, cut into game clips by build_boss_break_picks.py. The belt freeze sound goes away with the old rule. The words on the cards come from the pack names and from measuring each sound, since the page was made without listening. Hover or tap a name for the source."
    then = [
        ("All CC0", "Every pack here is CC0, free with no credit line. Read on each pack page on 8 Nov 2026."),
        ("Many fires at once", "The dragon can light a whole row of walls. The game should play the burning sound for only a few of them at a time, or as one quiet loop near burning things."),
        ("Phones lose the deep parts", "Cards that are mostly under 250 Hz (Deep fireball, the fire rows, Stomping charge) sound thin on a phone, much like the Hearthfire crackle today. Thin flames and Snap and hiss are the bright ones."),
        ("The game needs new events", "The sim names the charge and the burning events first; then the picks become rows in the sound table."),
    ]
    return dict(title="Boss breaks", sub=sub, seconds=1.0, fade=0.2, then=then, groups=[
        ("D", "The bone dragon breathes fire", breath),
        ("F", "Wood burning", burning),
        ("C", "A burnt thing falls apart", collapse),
        ("O", "The rift ox charges", charge),
        ("W", "The ox bursts through a wall", burst),
        ("S", "The bigger colossus crushes the ground", crush),
    ])


def main():
    bc.build(page(), "boss-breaks.html")


if __name__ == "__main__":
    main()
