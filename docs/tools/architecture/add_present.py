"""Writes the "present" block (how a posed monster is shown: move cycle, wind up, strike, height) into a pose table,
in BOTH copies: the source (docs/art/enemies/poses/<kind>.json) and the game's copy
(unity/Assets/Hollowtide/World/Resources/World/Poses/<kind>.json). One writer, so the two cannot drift.

    python3 -I docs/tools/architecture/add_present.py                 write every block listed below
    python3 -I docs/tools/architecture/add_present.py --check         exit 1 if a table's block differs from the list

The block is inserted as text right after the opening brace, so the rest of the file keeps its layout and its diff stays small.
The numbers below were read from the six hand written presenter files on 19 Nov (WorldGame.Clogger.cs and the others); see
unity/Assets/Hollowtide/World/Game/PosedPresenter.cs for what each field means.
"""
import json
import os
import re
import sys

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
FOLDERS = [os.path.join(ROOT, "docs", "art", "enemies", "poses"),
           os.path.join(ROOT, "unity", "Assets", "Hollowtide", "World", "Resources", "World", "Poses")]

PRESENT = {
    "bone_clogger": {
        "cycle": {"poses": "walk_", "metres": 2.08},
        "phaseSeed": 0.29, "offset": "world",
        "windup": {"from": "@cycle", "keys": [["throw_reaches", 0.54], ["throw_winds", 1.0]]},
        "strike": {"on": ["ShotFired", "JunkThrown"], "from": "throw_winds",
                   "keys": [["throw_lobs", 0.12], ["throw_follows", 0.42], ["@cycle", 0.72]]},
    },
    "skeleton_catapult": {
        "cycle": {"poses": "push_", "metres": 0.72},
        "outline": 1,
        "windup": {"from": "throw_stop", "keys": [["throw_stop", 0.3], ["throw_pulled_back", 1.0]]},
        "strike": {"on": ["ShotFired"], "from": "throw_pulled_back",
                   "keys": [["throw_swing", 0.1], ["throw_thrown", 0.18], ["throw_stop", 1.38]]},
        "wheels": {"parts": ["skeleton_catapult_wheel_fl", "skeleton_catapult_wheel_fr", "skeleton_catapult_wheel_bl", "skeleton_catapult_wheel_br"], "radius": 0.38},
        "hide": {"part": "skeleton_catapult_rock", "untilStrike": 1.28},
        "mesh": {"part": "skeleton_catapult_rock", "from": "skull_rock"},
    },
    "bone_drakeling": {
        "cycle": {"poses": "fly_", "seconds": 0.9},
        "phaseSeed": 0.37, "flies": True, "height": 2.6, "bob": 0.1, "drop": 1.2, "scale": 0.55, "offset": "turned",
        "strike": {"on": ["AttackWindup"], "from": "@cycle",
                   "keys": [["attack_hovers", 0.3, 0], ["attack_dives", 0.65, 1], ["attack_bites", 0.77, 1], ["@cycle", 1.07, 0]]},
    },
    "bat": {
        "cycle": {"poses": "fly_", "seconds": 0.42},
        "phaseSeed": 0.37, "flies": True, "height": 2.2, "bob": 0.1, "drop": 1.0, "scale": 0.62, "offset": "turned",
        "strike": {"on": ["AttackWindup"], "from": "@cycle",
                   "keys": [["attack_hovers", 0.25, 0], ["attack_dives", 0.55, 1], ["attack_bites", 0.65, 1], ["@cycle", 0.9, 0]]},
    },
    "ram_carrier": {
        "cycle": {"poses": "walk_", "metres": 1.5},
        "smooth": "attack", "glow": [1.0, 0.5, 0.3, 1.4, 0.5, 0.2],
        "windup": {"from": "blow_rest", "keys": [["blow_step_back", 0.35], ["blow_ram_back", 0.7], ["blow_run_in", 1.0]], "min": 0.2, "hold": -1},
        "strike": {"on": ["EnemyStruck"], "needsWindup": True, "from": "blow_run_in",
                   "keys": [["blow_head_lands", 0.08], ["blow_recoil", 0.3], ["blow_rest", 0.7]]},
        "reach": {"ahead": 2.6, "wallHalf": 0.25, "within": 0.9},
        "impact": {"part": "ram_carrier_ram", "at": [0, 0, 2.11], "spark": [0.8, 1.0, 0.85, 0.5, 0.25], "shake": [0.12, 0.25]},
    },
    "shield_husk": {
        "cycle": {"poses": "walk_", "metres": 2.64},
        "smooth": "always", "body": "creature_palette", "offset": "world",
        "windup": {"from": "@cycle", "keys": [["smash_wind_up", 0.75], ["smash_over_the_head", 1.0]], "hold": -1},
        "strike": {"on": ["EnemyStruck"], "needsWindup": True, "from": "smash_over_the_head",
                   "keys": [["smash_lands_on_the_wall", 0.12], ["smash_recovers", 0.5], ["@cycle", 0.9]]},
        "impact": {"part": "shield_husk_club", "at": [0, 1.9, 0.45], "spark": [0.9, 1.2, 0.9, 0.5, 0.25], "shake": [0.12, 0.25], "shakeThere": True, "dust": True},
        "layer": {"parts": ["_arm_l", "_forearm_l", "_shield", "_shield_glow"], "on": "DomeUp", "off": "DomeDown",
                  "up": {"from": "@cycle", "keys": [["raise_plants_lifts", 0.35], ["raise_held_high", 0.7]]},
                  "down": {"from": "raise_held_high", "keys": [["raise_lowers", 0.4], ["@cycle", 0.8]]},
                  "wholeBody": [0.35, 0.7], "glowPart": "shield_glow", "glowTimes": 2.6,
                  "hidePart": "shield_husk_shield", "hideWhen": "ShieldGone"},
    },
}


def block(spec):
    return '  "present": ' + json.dumps(spec) + ",\n"


def main():
    check = "--check" in sys.argv
    wrong = 0
    for kind, spec in PRESENT.items():
        for folder in FOLDERS:
            path = os.path.join(folder, kind + ".json")
            if not os.path.exists(path):
                print("missing:", os.path.relpath(path, ROOT))
                wrong += 1
                continue
            text = open(path).read()
            have = json.loads(text).get("present")
            if have == spec:
                continue
            wrong += 1
            if check:
                print("differs:", os.path.relpath(path, ROOT))
                continue
            text = re.sub(r'^  "present": .*,\n', "", text, count=1, flags=re.M)
            brace = text.index("{") + 1
            rest = text[brace:]
            if not rest.startswith("\n"):
                rest = "\n" + rest
            text = text[:brace] + "\n" + block(spec) + rest.lstrip("\n")
            json.loads(text)
            open(path, "w").write(text)
            print("written:", os.path.relpath(path, ROOT))
    if check and wrong:
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
