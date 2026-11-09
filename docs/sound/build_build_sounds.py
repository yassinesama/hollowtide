"""Build docs/sound/build-sounds.html: choices for the sounds of today's building changes (8 Nov 2026).

Usage: build_build_sounds.py <folder with the boss packs> <folder with the fire packs> <folder with the night packs>
The boss packs (rubberduck 75 breaking sounds and 100 CC0 SFX, qubodup Impact and Crash) are the ones build_bosses.py
reads; the fire packs give rubberduck 80 CC0 RPG SFX; the night packs give Kenney 50 RPG sound effects. All CC0,
listed in CREDITS.md. No new download.
Groups: a wall upgraded wood to plank, then plank to stone; a building placed over belts; a stone building hit, then
broken; the catapult throwing; a building's banner light changing colour; pause and unpause.
Most cards are layers made here, since the packs have the parts but not the whole sound.
"""
import pathlib
import sys

import numpy as np

import build_choices as bc
from build_bosses import PICK, hiss, mix, speed
from measure_steps import load

P = pathlib.Path(sys.argv[1])
F = pathlib.Path(sys.argv[2])
N = pathlib.Path(sys.argv[3])
AUDIO = bc.AUDIO
CC0 = bc.CC0
PICKED = {"U": (1,), "V": (1,), "B": (3,), "H": (1,), "X": (2,), "C": (1,), "F": (1,), "P": (2,)}   # Yassine, 8 Nov 2026
MOMENTS = {   # group: (game moment clip from shift-feel in docs/sound/moments, second the moment lands, from feel's moment.txt at 10 frames a second); a row shows it only once the file is there; the banner clip shows it turning to working, the hungry one comes with feel's next retake; pause (P) is a button, no clip
    "U": ("buildingupgraded_plank.webm", 0.3),
    "V": ("buildingupgraded_stone.webm", 0.2),
    "H": ("buildingdamaged_stone.webm", 0.3),
    "X": ("buildingdestroyed_stone.webm", 0.3),
    "C": ("shotfired_rock.webm", 0.2),
    "B": ("beltsrefunded.webm", 0.2),
    "F": ("bannerchanged.webm", 0.2),
}


def scatter(seed, count, first, last, pool, low=0.2, high=0.4):
    """Small pieces landing one after another between two times."""
    rng = np.random.default_rng(seed)
    return [(pool[int(rng.integers(len(pool)))], float(t), float(rng.uniform(low, high))) for t in np.sort(rng.uniform(first, last, count))]


def page():
    rpg = F / "rpg"
    sfx = P / "sfx100"
    brk = P / "breaking"
    ken = N / "kenneyrpg/OGG"
    knock = [load(rpg / f"wood_0{i}.ogg") for i in (1, 2, 4)]
    plank = [load(rpg / f"item_wood_0{i}.ogg") for i in (1, 2, 3)]
    wooden = [load(sfx / f"wooden_0{i}.ogg") for i in (1, 2, 3)]
    tools = [load(sfx / f"tools_0{i}.ogg") for i in (2, 5)]
    creak = load(ken / "creak1.ogg")
    stone_set = [load(rpg / f"item_stone_0{i}.ogg") for i in (2, 3, 4)]
    stones = [load(rpg / f"stones_0{i}.ogg") for i in (1, 2, 3, 4)]
    impact = load(P / "impact/qubodupImpact/qubodupImpactStone.flac")
    crash = load(P / "crash/qubodup-crash.ogg")
    rock_hit = load(brk / "bfh1_rock_hit_01.ogg")
    rock_break = [load(brk / f"bfh1_rock_breaking_0{i}.ogg") for i in (1, 2, 3)]
    rock_fall = [load(brk / f"bfh1_rock_falling_0{i}.ogg") for i in (1, 3, 5, 7)]
    thud = load(sfx / "hit_03.ogg")
    slam = load(sfx / "slam_03.ogg")
    wood_hit = load(brk / "bfh1_wood_hit_01.ogg")
    coins = [load(rpg / f"item_coins_0{i}.ogg") for i in (1, 3)]
    coin_small = load(ken / "handleCoins2.ogg")
    gem = load(rpg / "item_gem_01.ogg")
    book = [load(ken / f"bookPlace{i}.ogg") for i in (1, 2, 3)]
    cloth = [load(ken / f"cloth{i}.ogg") for i in (1, 2, 3, 4)]
    switch = [load(sfx / f"switch_0{i}.ogg") for i in (1, 2)]
    latch = load(ken / "metalLatch.ogg")
    lock = load(rpg / "lock_02.ogg")
    whoosh = load(AUDIO / "shot_frost_whoosh.wav")
    rubber = "rubberduck, 80 CC0 RPG SFX"
    hundred = "rubberduck, 100 CC0 SFX"
    breaking = "rubberduck, 75 CC0 breaking, falling and hit sfx"
    kenney = "Kenney, 50 RPG sound effects"
    impact_src = "qubodup, Impact (stone)"

    to_plank = [
        dict(name="Placing today", line="What placing a building plays now", files=[AUDIO / "place_building.ogg"], seconds=0.8, fade=0.2, source="place_building.ogg, the BuildingPlaced sound today, for comparison", licence=CC0),
        dict(name="Three hammer taps", line="Tap tap tap, quick and light", made=[mix([(knock[(k + j) % 3], 0.13 * j, 0.9 - 0.1 * j) for j in range(3)] + [(plank[k], 0.42, 0.6)], 0.8, 0.2) for k in range(3)], source=rubber, licence=CC0, note="Made here: three small wood knocks, then a plank laid down. Three takes."),
        dict(name="Plank knock", line="Two deeper knocks on a board", made=[mix([(wooden[k], 0, 1), (wooden[(k + 1) % 3], 0.18, 0.8)], 0.6, 0.2) for k in range(3)], source=hundred, licence=CC0, note="Made here. Deeper than the taps, closer to the building sounds. Three takes."),
        dict(name="Saw and knock", line="A short tool rasp, then a knock", made=[mix([(t, 0, 0.6), (wooden[k], 0.3, 1)], 0.8, 0.2) for k, t in enumerate(tools)], source=hundred, licence=CC0, note="Made here. Two takes."),
    ]
    to_stone = [
        dict(name="Stone set", line="A stone put down, a small settle", made=[mix([(s, 0, 1), (stones[k], 0.08, 0.5)], 0.6, 0.2) for k, s in enumerate(stone_set)], source=rubber, licence=CC0, note="Made here. Light and bright. Three takes."),
        dict(name="Heavy block", line="A deep stone thunk and grit", made=[mix([(speed(impact, r), 0, 1), (stones[k], 0.05, 0.4)], 0.8, 0.25) for k, r in enumerate((0.9, 1.0, 1.1))], source=f"{impact_src}, at three speeds; {rubber} (stones)", licence=CC0, note="Made here. The thunk is fuller than Stone set. Three takes."),
        dict(name="Taps then stone", line="Two hammer taps, then the stone", made=[mix([(knock[k], 0, 0.7), (knock[(k + 1) % 3], 0.13, 0.6), (stone_set[k], 0.3, 1), (stones[k], 0.36, 0.4)], 0.9, 0.25) for k in range(3)], source=rubber, licence=CC0, note="Made here: the plank wall is taken down a little before the stone goes in. Three takes."),
    ]
    belts = [
        dict(name="Removing today", line="What removing a building plays now", files=[AUDIO / "dismantle.ogg"], seconds=0.8, fade=0.2, source="dismantle.ogg, the Dismantled sound today, for comparison", licence=CC0),
        dict(name="Planks up, coins", line="Wood pieces lift, a coin clink", made=[mix([(plank[k], 0, 0.8), (plank[(k + 1) % 3], 0.1, 0.6), (coins[k % 2], 0.28, 0.7)], 0.9, 0.25) for k in range(3)], source=rubber, licence=CC0, note="Made here: two belt pieces come up, then the refund. Three takes."),
        dict(name="Creak and clink", line="A board pried up, small coins", made=[mix([(speed(creak, r), 0, 0.7), (coin_small, 0.3, 0.8)], 0.9, 0.25) for r in (1.3, 1.5)], source=f"{kenney} (creak played faster, coins)", licence=CC0, note="Made here. Two takes."),
        dict(name="Rattle and ting", line="Pieces clatter, one bright ting", made=[mix(scatter(k + 10, 3, 0, 0.2, book, 0.5, 0.8) + [(gem, 0.3, 0.6)], 0.8, 0.25) for k in range(3)], source=f"{kenney} (book placed); {rubber} (gem)", licence=CC0, note="Made here. The ting is softer than coins, a refund without a shop feel. Three takes."),
    ]
    hit = [
        dict(name="Hit today", line="What any building hit plays now", files=[AUDIO / "building_hit.ogg"], seconds=0.6, fade=0.2, source="building_hit.ogg, the BuildingDamaged sound today, for comparison", licence=CC0),
        dict(name="Stone knock", line="A hard, short knock on stone", made=[mix([(thud, 0, 0.8), (rock_hit, 0.005, 1), (stones[k], 0.04, 0.35)], 0.5, 0.15) for k in range(3)], source=f"{hundred} (knock); {breaking} (rock hit); {rubber} (stones)", licence=CC0, note="Made here. Three takes."),
        dict(name="Thunk and chips", line="A deeper thunk, chips falling", made=[mix([(speed(impact, r), 0, 1)] + scatter(k + 20, 2, 0.08, 0.3, stone_set, 0.2, 0.35), 0.6, 0.2) for k, r in enumerate((1.1, 1.25))], source=f"{impact_src}, played faster; {rubber} (stones)", licence=CC0, note="Made here. Two takes."),
        dict(name="Bright chip", line="Mostly the sharp chip, little body", made=[mix([(s, 0, 1), (rock_hit, 0, 0.6)], 0.4, 0.15) for s in stones[:3]], source=f"{rubber} (stones); {breaking} (rock hit)", licence=CC0, note="The lightest: many hits in a fight never stack into noise. Three takes."),
    ]
    broken = [
        dict(name="Broken today", line="What a broken building plays now", files=[AUDIO / "die_big.wav"], seconds=1.0, fade=0.2, source="die_big.wav, the BuildingDestroyed sound today, for comparison", licence=CC0),
        dict(name="Stone cracks", line="A stone breaks apart", files=[brk / f"bfh1_rock_breaking_0{i}.ogg" for i in (1, 2, 3)], seconds=0.9, fade=0.2, source=breaking, licence=CC0),
        dict(name="Crack and rubble", line="It breaks, then blocks tumble", made=[mix([(r, 0, 1), (rock_fall[k], 0.2, 0.7)] + scatter(k + 30, 3, 0.4, 0.9, stones, 0.15, 0.3), 1.2, 0.35) for k, r in enumerate(rock_break)], source=f"{breaking} (breaking, falling); {rubber} (stones)", licence=CC0, note="Made here. Three takes."),
        dict(name="Heavy collapse", line="A deep crash, a wall coming down", made=[mix([(crash, 0, 0.8), (speed(impact, 0.8), 0, 0.8), (rock_fall[k + 1], 0.15, 0.6)] + scatter(k + 40, 4, 0.3, 1.1, stones, 0.15, 0.3), 1.4, 0.4) for k in range(2)], source=f"qubodup, Crash collision; {impact_src}, played deeper; {breaking}; {rubber} (stones)", licence=CC0, note="Made here. The biggest one, for a big building. Two takes."),
    ]
    catapult = [
        dict(name="Throw today", line="The catapult shot now: a short swish only", made=[mix([(speed(whoosh, 0.6), 0, 1)], 1.0, 0.3)], source="shot_frost_whoosh.wav played at 0.6, the ShotFired.rock sound today, for comparison", licence=CC0),
        dict(name="Thump and whoosh", line="The arm hits its stop, the stone flies", made=[mix([(slam, 0, 1), (speed(whoosh, r), 0.05, 0.8)], 1.0, 0.3) for r in (0.6, 0.7)], source=f"{hundred} (slam); shot_frost_whoosh.wav (artisticdude, Swishes Sound Pack, CC0), played slower", licence=CC0, note="Made here: today's whoosh with a wooden thump in front. Two takes."),
        dict(name="Creak, thump, rush", line="The arm creaks back, snaps, the stone rushes", made=[mix([(speed(creak, 1.6), 0, 0.4), (wood_hit, 0.18, 1), (wooden[k], 0.18, 0.6), (hiss(k + 50, 0.7, 1800, 600), 0.22, 0.5)], 1.0, 0.3) for k in range(2)], source=f"{kenney} (creak); {breaking} (wood hit); {hundred} (wooden); a low rush made here from noise", licence=CC0, note="Made here. The rush is deeper than today's whoosh. Two takes."),
        dict(name="Deep thump only", line="Just the arm, no whoosh", made=[mix([(wood_hit, 0, 1), (slam, 0, 0.5)], 0.5, 0.2), mix([(wooden[0], 0, 1), (slam, 0, 0.6)], 0.5, 0.2)], source=f"{breaking} (wood hit); {hundred} (slam, wooden)", licence=CC0, note="If many catapults fire at once, a whoosh each piles up; a short thump does not. Two takes."),
    ]
    banner = [
        dict(name="Cloth snap", line="One quick flap of cloth", files=[ken / f"cloth{i}.ogg" for i in (4, 2)], seconds=0.5, fade=0.15, source=kenney, licence=CC0, note="Two takes."),
        dict(name="Double flap", line="The banner catches the wind twice", made=[mix([(cloth[k], 0, 1), (cloth[(k + 1) % 4], 0.14, 0.7)], 0.6, 0.2) for k in (3, 1)], source=kenney, licence=CC0, note="Made here. Two takes."),
        dict(name="Flap and ting", line="A flap with a small bright ting", made=[mix([(cloth[k], 0, 1), (speed(gem, r), 0.05, 0.35)], 0.7, 0.25) for k, r in ((3, 1.0), (1, 1.2))], source=f"{kenney} (cloth); {rubber} (gem)", licence=CC0, note="Made here: the ting says the light changed. Two takes."),
    ]
    pause = [
        dict(name="Click today", line="The button click the game has now", files=[AUDIO / "ui_click.ogg"], seconds=0.4, fade=0.1, source="ui_click.ogg, the UiClick sound today, for comparison", licence=CC0),
        dict(name="Switch", line="A small switch: down to pause, up to go", made=[mix([(speed(switch[0], 0.85), 0, 1)], 0.3, 0.1), mix([(speed(switch[1], 1.15), 0, 1)], 0.3, 0.1)], source=hundred, licence=CC0, note="Take 1 pause (lower), take 2 unpause (higher)."),
        dict(name="Latch", line="A metal latch, shut then open", made=[mix([(speed(latch, 0.9), 0, 1)], 0.3, 0.1), mix([(speed(lock, 1.1), 0, 1)], 0.3, 0.1)], source=f"{kenney} (latch); {rubber} (lock)", licence=CC0, note="Take 1 pause, take 2 unpause."),
        dict(name="Wood knock", line="A soft knock, lower then higher", made=[mix([(speed(wooden[1], 0.9), 0, 1)], 0.3, 0.1), mix([(speed(wooden[2], 1.15), 0, 1)], 0.3, 0.1)], source=hundred, licence=CC0, note="The warmest of the three, fits the wood buttons. Take 1 pause, take 2 unpause."),
    ]
    groups = [
        ("U", "A wall upgraded: wood to plank", to_plank),
        ("V", "A wall upgraded: plank to stone", to_stone),
        ("B", "A building placed on a belt line: it splices in, the pieces under it come up, a small refund", belts),
        ("H", "A stone building is hit", hit),
        ("X", "A stone building is broken", broken),
        ("C", "The catapult throws", catapult),
        ("F", "A building's banner light changes colour (the clip: banner turns to working, the hungry moment comes next)", banner),
        ("P", "Pause and unpause", pause),
    ]
    for key, _, cards in groups:
        for k in PICKED.get(key, ()):
            cards[k]["line"] += PICK
    sub = "The sounds for today's building changes (8 Nov 2026): wall upgrades, a building placed on a belt line, stone buildings, the catapult arm, the banner lights and pause. Picked by Yassine on 8 Nov 2026: U1 V1 B3 H1 X2 C1 F1 P2, marked picked, cut into game clips by build_build_sound_picks.py. All CC0, made from packs already credited. The words on the cards come from the pack names and from measuring each sound, since the page was made without listening. Hover or tap a name for the source. On rows with a short muted game clip, each button plays the clip and the sound lands at the moment it happens in the game."
    then = [
        ("All CC0", "Every sound here is CC0, free with no credit line, from packs already in CREDITS.md. No new download."),
        ("Wood keeps today's hits", "Wood and plank buildings keep building_hit.ogg and the burnt and cracked sounds; H and X are only for stone ones. The game needs to tell the sound which material was hit."),
        ("Upgrades are their own sound", "Today an upgrade would play the placing sound. U and V play instead, by the material the wall becomes."),
        ("Belts refund", "B plays once per building placed on a belt line, not once per belt piece, so a long belt does not rattle."),
        ("Pause has two takes", "On the P cards, take 1 is pause and take 2 is unpause."),
        ("Catapult volume", "The C cards sit at tower level, -20 dB, like every tower shot."),
    ]
    moments = {g: (f"moments/{name}", at) for g, (name, at) in MOMENTS.items() if (bc.HERE / "moments" / name).exists()}
    return dict(title="Build sounds", sub=sub, seconds=0.8, fade=0.2, then=then, groups=groups, moments=moments)


def main():
    bc.build(page(), "build-sounds.html")


if __name__ == "__main__":
    main()
