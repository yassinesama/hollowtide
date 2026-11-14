#!/usr/bin/env python3
"""Build docs/sound/refusals.html: Yassine's 14 Nov answers. An arrow hitting an enemy that resists it ("like an arrow that breaks"),
one refusal sound for any action that does not work, and the hero's own lines when the reason is him (too far, or down).

Usage: build_refusals.py <folder from fetch_oga.py with the combat packs> <folder with interface-sounds and gui-sound-effects> <folder of lines from speak.py --only refusals>
Combat packs: impact, 100-cc0-sfx, 75-cc0-breaking-falling-hit-sfx (as for build_combat_sounds.py). Interface: interface-sounds
(Kenney), gui-sound-effects (LokiF, its .7z unpacked with bsdtar). All CC0, in CREDITS.md. The hero lines are Kokoro-82M (Apache 2.0),
speaker am_adam, the hero's picked voice H1, with the same pitch and small room as his alerts (build_voices.py).
Nobody listened: the words come from the pack names and from describe_clips.py.
"""
import json
import pathlib
import sys

import build_choices as bc
from build_combat_sounds import mix, speed
from build_voices import pitch, room, tidy
from measure_steps import load

P, UI, SPOKEN = (pathlib.Path(a) for a in sys.argv[1:4])
CC0 = bc.CC0
SPEC = json.loads((bc.HERE / "voice_lines.json").read_text())
KOKORO = ("Apache 2.0: free, the credit line is already in the game for the other voices", "Apache 2.0")


def page():
    qubo = P / "impact/qubodupImpact"
    brk = P / "75-cc0-breaking-falling-hit-sfx/sfx_breaking_and_falling"
    sfx = P / "100-cc0-sfx/100-CC0-SFX_0"
    ken = UI / "interface-sounds/kenney_interfaceSounds/Audio"
    loki = UI / "gui-sound-effects/GUI_Sound_Effects_by_Lokif"
    stone = load(qubo / "qubodupImpactStone.flac")
    snap = [load(brk / f"bfh1_wood_breaking_0{i}.ogg") for i in (1, 2, 4)]
    breaking = "rubberduck, 75 CC0 breaking, falling and hit sfx"
    resist = [
        dict(name="Plain hit, today", line="The arrow hit you picked (A1), what a golem would get", files=[bc.AUDIO / f"enemy_hit_arrow_{i}.ogg" for i in (1, 2, 3, 4)], seconds=0.3, fade=0.08, source="enemy_hit_arrow, for comparison", licence=CC0),
        dict(name="Arrow snap", line="The shaft snaps, short and dry", files=[brk / f"bfh1_wood_breaking_0{i}.ogg" for i in (1, 2, 4)], seconds=0.3, fade=0.08, source=breaking, licence=CC0, note="Three takes."),
        dict(name="Stone clack", line="A dull clack on stone, nothing gets in", made=[mix([(speed(stone, r), 0, 1)], 0.25, 0.08) for r in (0.95, 1.05, 1.15)] + [mix([(load(brk / "bfh1_rock_hit_01.ogg"), 0, 1)], 0.25, 0.08)], source=f"qubodup, Impact (stone), at three speeds; {breaking} (rock hit)", licence=CC0, note="Golems are stone. Four takes."),
        dict(name="Clack and snap", line="It strikes stone, then the shaft breaks", made=[mix([(speed(stone, r), 0, 0.8), (snap[k], 0.03, 0.6)], 0.3, 0.08) for k, r in enumerate((0.95, 1.05, 1.15))], source=f"qubodup, Impact (stone); {breaking} (wood breaking)", licence=CC0, note="Made here. Three takes."),
        dict(name="Glance", line="A light tick, the arrow bounces off", files=[brk / f"bfh1_hit_{i:02d}.ogg" for i in (5, 9, 11)], seconds=0.2, fade=0.06, source=breaking, licence=CC0, note="The smallest one. Three takes."),
    ]
    refuse = [
        dict(name="Today", line="What a refusal plays now: the plain click", files=[bc.AUDIO / "ui_click.ogg"], seconds=0.3, fade=0.05, source="ui_click.ogg, for comparison", licence=CC0),
        dict(name="Soft error tone", line="A short, low, dull tone", files=[ken / f"error_00{i}.ogg" for i in (4, 5, 8)], seconds=0.3, fade=0.05, source="Kenney, Interface sounds (error)", licence=CC0, note="The three dullest error sounds of the pack. Three takes."),
        dict(name="Bright error blip", line="A clearer blip, easier to notice", files=[ken / f"error_00{i}.ogg" for i in (1, 2)], seconds=0.3, fade=0.05, source="Kenney, Interface sounds (error)", licence=CC0, note="Two takes."),
        dict(name="Wooden double knock", line="Two soft knocks on wood, no beep", made=[mix([(speed(load(sfx / f"wooden_0{a}.ogg"), 1.1), 0, 1), (speed(load(sfx / f"wooden_0{b}.ogg"), 0.95), 0.09, 0.8)], 0.35, 0.08) for a, b in ((1, 2), (2, 3), (3, 1))],
             source="rubberduck, 100 CC0 SFX (wooden)", licence=CC0, note="Made here, to fit a medieval game better than a beep. Three takes."),
        dict(name="Low thud", line="One short falling thud", files=[loki / "negative_2.wav"], seconds=0.35, fade=0.08, source="LokiF, GUI sound effects (negative)", licence=CC0),
    ]
    v = SPEC["units"]["hero"]["voices"][SPEC["refusals"]["voice"]["letter"]]

    def said(kind):
        return [dict(name=f"“{line}”", line="The hero, in his picked voice", made=[room(pitch(tidy(load(SPOKEN / f"refusal_{kind}_{n}.wav")), v["pitch"]), 40 + n)],
                     source="Kokoro-82M by hexgrad, speaker am_adam, one semitone lower and a small room, as his alerts", licence=KOKORO)
                for n, line in enumerate(SPEC["refusals"]["lines"][kind], 1)]

    groups = [
        ("B", "An arrow hits an enemy that resists it (a golem): \"like an arrow that breaks\"", resist),
        ("R", "Any action that does not work (short, heard many times)", refuse),
        ("F", "The hero is too far: pick one line or several, the game says one at random", said("far")),
        ("D", "The hero is down: pick one line or several", said("down")),
    ]
    sub = ("Your answers of 14 Nov: a different hit when an arrow does little to an enemy, one sound for every refusal, and the hero speaking when he is the reason. "
           "Pick one card in B and R, and one or more lines in F and D. The second button plays the card four times in a row, a little different each time, to hear it repeated. "
           "Nobody has listened: the words come from the pack names and from measuring each sound. Hover or tap a name for the source.")
    then = [
        ("Refusal plus voice", "When the hero is the reason he says his line at most once every 4 s; inside those 4 s each click plays the refusal sound instead, so every click still answers and he never repeats himself (world, 14 Nov)."),
        ("Ready to wire", "The refusal events already exist (ui, 14 Nov): refused, refused_far, refused_hero_down. Your picks only need rows in the sound table."),
        ("Resisted hit", "Your B pick plays when an arrow hits an enemy that resists it (world's key EnemyHit.resisted, live once the rules mark such hits); other arrow hits keep A1."),
        ("Licences", "B and R are CC0. The lines are Kokoro-82M, Apache 2.0, the same voice model as the alerts already in the game."),
    ]
    run = {"count": 4, "gap": 0.6, "loose": 0.0, "jitter": 0.04, "vol": 0.2, "label": "4 in a row"}
    return dict(title="Refusals and resisted hits", sub=sub, seconds=0.3, fade=0.06, then=then, groups=groups, run=run)


def main():
    bc.build(page(), "refusals.html")


if __name__ == "__main__":
    main()
