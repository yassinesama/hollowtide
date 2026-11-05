"""Copy the picked sounds into the Unity project under clear role names, and write their LICENSES.md.

Usage: python3 -I import_audio.py <vendor audio folder> <unity Art/Audio folder>

The table below is the audio shortlist: one row per sound the game plays, the file it comes from,
and the page it came from. Every source is CC0 (public domain). Run again after changing a row:
it overwrites the copies and rewrites LICENSES.md.
"""

import os
import shutil
import sys

KENNEY_RPG = ("Kenney, RPG Audio (50 RPG sound effects)", "https://opengameart.org/content/50-rpg-sound-effects")
KENNEY_UI = ("Kenney, Interface Sounds", "https://opengameart.org/content/interface-sounds")
KENNEY_DIGI = ("Kenney, 63 Digital sound effects", "https://opengameart.org/content/63-digital-sound-effects-lasers-phasers-space-etc")
CREATURE = ("rubberduck, 80 CC0 creature SFX #2", "https://opengameart.org/content/80-cc0-creture-sfx-2")
BONES = ("congusbongus, Bones rattle", "https://opengameart.org/content/bones-rattle")
GHOST = ("Ghost", "https://opengameart.org/content/ghost")
ZAPS = ("Electric zap set, OpenGameArt node 150369", "https://opengameart.org/node/150369")
BUZZ = ("Electric Buzz, OpenGameArt node 108273", "https://opengameart.org/node/108273")
FIRE = ("AntumDeluge, Fire Crackling", "https://opengameart.org/content/fire-crackling")
HORN = ("StumpyStrust, Their Coming (generic horn sound)", "https://opengameart.org/content/their-coming-generic-horn-sound")
WIND = ("Sketchman3, wind whoosh loop", "https://opengameart.org/content/wind-whoosh-loop")
INN = ("RandomMind, Medieval: The Old Tower Inn", "https://opengameart.org/content/medieval-the-old-tower-inn")
CRICKETS = ("Wolfgang_, Crickets Ambient Noise (loopable)", "https://opengameart.org/content/crickets-ambient-noise-loopable")
SWISH = ("artisticdude, Swishes Sound Pack", "https://opengameart.org/content/swishes-sound-pack")
JINGLES = ("Kenney, 85 Short music jingles", "https://opengameart.org/node/22000")
CREATURE1 = ("rubberduck, 80 CC0 creature SFX", "https://opengameart.org/content/80-cc0-creature-sfx")

# role file name in Unity | source path under the vendor audio folder | source | what it is for
PICKS = [
    ("belt_hum.ogg", "108273/buzz_0.ogg", BUZZ, "loop under a running belt, pitched low"),
    ("item_tick.ogg", "interface-sounds/Audio/tick_001.ogg", KENNEY_UI, "an item enters a hopper or the hero's stack"),
    ("item_arrive.ogg", "kenney-rpg/files/OGG/metalClick.ogg", KENNEY_RPG, "an item reaches a building over a belt"),
    ("hero_chop.ogg", "kenney-rpg/files/OGG/chop.ogg", KENNEY_RPG, "hand gathering a tree or a rock"),
    ("hero_step.ogg", "kenney-rpg/files/OGG/footstep00.ogg", KENNEY_RPG, "hero footsteps"),
    ("hero_unload.ogg", "kenney-rpg/files/OGG/dropLeather.ogg", KENNEY_RPG, "the stack lands in a building"),
    ("place_building.ogg", "interface-sounds/Audio/drop_002.ogg", KENNEY_UI, "a building appears"),
    ("ui_click.ogg", "interface-sounds/Audio/click_001.ogg", KENNEY_UI, "bottom bar clicks"),
    ("hopper_empty_alarm.ogg", "interface-sounds/Audio/error_004.ogg", KENNEY_UI, "a tower runs dry at night"),
    ("shot_arrow.ogg", "kenney-rpg/files/OGG/drawKnife1.ogg", KENNEY_RPG, "arrow tower and archers: a quick swish (stand in for a bow)"),
    ("shot_flame.ogg", "80-cc0-creture-sfx-2/breath_02.ogg", CREATURE, "flame tower: a breath of fire"),
    ("shot_frost.ogg", "interface-sounds/Audio/glass_002.ogg", KENNEY_UI, "frost tower: a glassy ice crack"),
    ("shot_tesla.mp3", "63-digital-sound-effects-lasers-phasers-space-etc/zap1.mp3", KENNEY_DIGI, "tesla tower: an electric zap"),
    ("tesla_crackle_loop.wav", "150369/crackleelectricityloop.wav", ZAPS, "a fed tesla tower idling"),
    ("shot_holy.ogg", "interface-sounds/Audio/confirmation_002.ogg", KENNEY_UI, "holy tower: a bright chime"),
    ("shot_catapult_hit.wav", "150369/groundhit.wav", ZAPS, "catapult stone lands"),
    ("die_runner.ogg", "bones-rattle/0.ogg", BONES, "a skeleton falls apart"),
    ("die_generic_1.ogg", "80-cc0-creture-sfx-2/die_01.ogg", CREATURE, "enemy death, varied by pitch"),
    ("die_generic_2.ogg", "80-cc0-creture-sfx-2/die_02.ogg", CREATURE, "enemy death, second take"),
    ("die_ghost.wav", "ghost/ghost.wav", GHOST, "a ghost fades"),
    ("die_big.wav", "150369/deathboom.wav", ZAPS, "golem or rift mother dies"),
    ("boss_roar.ogg", "80-cc0-creture-sfx-2/roar_04.ogg", CREATURE, "the rift mother arrives"),
    ("dusk_horn.ogg", "their-coming-generic-horn-sound/theircoming_0.ogg", HORN, "dusk: they are coming"),
    ("winter_wind_loop.ogg", "wind-whoosh-loop/wind woosh loop_0.ogg", WIND, "winter ambience, a steady wind"),
    ("hearthfire_crackle.ogg", "fire-crackling/fire-1_0.ogg", FIRE, "the Hearthfire, looped"),
    # Second batch, for the sound plan: music by day, no music at night, an event sound for everything.
    ("music_day_loop.wav", "medieval-the-old-tower-inn/Loop_The_Old_Tower_Inn.wav", INN, "day music, a calm 50 s lute loop"),
    ("night_crickets_loop.mp3", "crickets-ambient-noise-loopable/crickets_1.mp3", CRICKETS, "night ambience bed, 11 s loop"),
    ("night_howl.ogg", "80-cc0-creature-sfx/howl.ogg", CREATURE1, "a distant howl now and then at night, pitched down"),
    ("shot_arrow_release.wav", "swishes-sound-pack/swishes/swish-2.wav", SWISH, "arrow leaving the bow, a light swish (no CC0 bow twang found)"),
    ("shot_frost_whoosh.wav", "swishes-sound-pack/swishes/swish-10.wav", SWISH, "frost blast whoosh, played with shot_frost"),
    ("dismantle.ogg", "kenney-rpg/files/OGG/creak1.ogg", KENNEY_RPG, "a building taken down by the player"),
    ("fire_hit.wav", "150369/shieldhit.wav", ZAPS, "the Hearthfire takes a hit"),
    ("fire_grow.ogg", "22000/OGG/jingles_STEEL/jingles_STEEL12.ogg", JINGLES, "the Hearthfire reaches a new level (rising)"),
    ("dawn.ogg", "22000/OGG/jingles_STEEL/jingles_STEEL10.ogg", JINGLES, "dawn, the night is survived (rising)"),
    ("won.ogg", "22000/OGG/jingles_STEEL/jingles_STEEL02.ogg", JINGLES, "the run is won (rising)"),
    ("lost.ogg", "22000/OGG/jingles_STEEL/jingles_STEEL04.ogg", JINGLES, "the run is lost (falling)"),
    # Third batch: the events shift-world found without a sound.
    ("building_hit.ogg", "kenney-rpg/files/OGG/doorClose_1.ogg", KENNEY_RPG, "a building or wall takes a hit, a wood thud"),
    ("crack.ogg", "kenney-rpg/files/OGG/creak3.ogg", KENNEY_RPG, "a belt piece or a wall breaks"),
    ("ruin_loot.ogg", "kenney-rpg/files/OGG/handleCoins.ogg", KENNEY_RPG, "the hero loots a ruin"),
    ("unit_made.ogg", "22000/OGG/jingles_STEEL/jingles_STEEL00.ogg", JINGLES, "a barracks makes a unit, a short flat call"),
]


def main():
    src_root, dst = sys.argv[1:3]
    os.makedirs(dst, exist_ok=True)
    lines = [
        "# Audio licences",
        "",
        "Every sound in this folder is CC0 1.0 (public domain, https://creativecommons.org/publicdomain/zero/1.0/). No credit is required; the authors are thanked here and on the itch page anyway. Written by /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/art/import_audio.py, do not edit by hand.",
        "",
        "| File | Used for | Source | Page |",
        "|---|---|---|---|",
    ]
    for name, rel, (who, page), use in PICKS:
        src = os.path.join(src_root, rel)
        shutil.copyfile(src, os.path.join(dst, name))
        lines.append(f"| {name} | {use} | {who} | {page} |")
        print(f"copied {name} ({os.path.getsize(src) // 1024} KB)")
    with open(os.path.join(dst, "LICENSES.md"), "w") as f:
        f.write("\n".join(lines) + "\n")
    print(f"wrote {os.path.join(dst, 'LICENSES.md')}")


if __name__ == "__main__":
    main()
