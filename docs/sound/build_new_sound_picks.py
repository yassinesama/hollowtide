"""Cut Yassine's picks from the new sounds page (10 Nov 2026) into game clips, each takes its own file.

Usage: build_new_sound_picks.py <first folder of build_new_sounds.py> <second folder> <empty output folder>
Each pick is the same takes the page plays, levelled to the dB below and written as .ogg with a fresh .meta, so the
folder can be copied straight into unity/.../Art/Audio. The game level is the clip's loudness times the row volume,
and every row here uses volume 1.0, so the level is baked into the clip. Levels, against clips already in the game:
the dusk horn is -13.1 and a boss death (die_big at volume 1) -6.9; a fire arrow and a burning shield sit a little
over the tower shots (-20) at -18; the raise is one call per raise at -15; the necromancer's death -10, a boss but
under die_big; the rift call -14, by the dusk horn; the dry click -24, over the UI click (-30.8) so it nags but stays small.
"""
import sys

out = __import__("pathlib").Path(sys.argv.pop())   # the output folder is the last argument; the page builder reads the first two

import build_choices as bc
import build_new_sounds as ns
from build_steps import write_clip

CLIPS = {   # page group: (card, game clip base name, target dB)
    "F": (2, "fire_arrow", -18.0),     # second pass, 11 Nov: F2 Fireball hit replaces F1
    "S": (2, "shield_burnt", -18.0),   # second pass, 11 Nov: S2 Catch, crack, thud replaces S0
    "R": (1, "corpse_raise", -15.0),
    "N": (2, "necromancer_death", -10.0),
    "W": (3, "rift_woke", -14.0),
    "E": (2, "tower_dry", -24.0),
}


LOOPS = {   # name: target dB. The working loops play at 0.6 of the row volume when the camera is right over the building (SoundPlayer.WorkingSoft),
    # so a clip at -27.6 is heard at about -32 there: under the night wind bed (-34 to -32), "not too noisy" (Yassine, 10 Nov)
    "work_sawmill": -27.6,
    "work_forge": -27.6,   # O0, 11 Nov; the same rule as the sawmill, measured on the loudest strike, so the ringing between strikes sits lower still
    "work_kiln": -27.6,    # C2, 11 Nov
}


def sawmill_loop(seconds=3.4, blend=0.4):
    """G1, water-driven, as a seamless loop: water, a paddle knock every 0.85 s (four per loop), the blade whirr taken
    from the steady middle of a long one. Made blend seconds long too, and the extra end is faded into the start."""
    import numpy as np
    from build_bosses import norm
    from measure_steps import load as ld
    rate = bc.RATE
    n, b = int(seconds * rate), int(blend * rate)
    water = ld(ns.P / "30-cc0-sfx-loops/sfx_loops/water_flowing.ogg")
    water = norm(np.tile(water, (n + b) // len(water) + 1)[: n + b])
    wooden = [norm(ld(ns.P / f"100-cc0-sfx/100-CC0-SFX_0/wooden_0{i}.ogg")) for i in (1, 2, 3)]
    whirr = norm(ns.whirr(161, 12.0, 1800, 30)[int(0.3 * rate): int(0.3 * rate) + n + b])
    out = 0.5 * water + 0.6 * whirr
    for j in range(5):
        at = int((0.15 + 0.85 * j) * rate)
        k = wooden[j % 3][: max(0, n + b - at)]
        out[at:at + len(k)] += 0.45 * k
    head = out[:b].copy()
    fade = np.linspace(0, 1, b)
    out[:b] = head * fade + out[n:n + b] * (1 - fade)
    return out[:n].astype(np.float32)


def forge_loop():
    """O0, Hammer on anvil, as a loop: the whole 2.45 s recording (four strikes, then the ring dies away), so in the
    game the smith strikes again every 2.45 s. The last 50 ms fade out and the first 10 ms fade in so the seam does not click."""
    import numpy as np
    from measure_steps import load as ld
    x = ld(ns.S / "hammer-on-anvil/forger.ogg").copy()
    a, b = int(0.01 * bc.RATE), int(0.05 * bc.RATE)
    x[:a] *= np.linspace(0, 1, a)
    x[-b:] *= np.linspace(1, 0, b)
    return x.astype(np.float32)


def kiln_loop(seconds=6.0, blend=0.5):
    """C2, Fireplace, as a seamless loop: the steadiest 6 s of the recording (the page plays 3 s parts of it, a 6 s loop
    repeats less often), made blend seconds longer, and the extra end faded into the start."""
    import numpy as np
    from measure_steps import load as ld
    n, b = int(seconds * bc.RATE), int(blend * bc.RATE)
    x = ns.steady(ld(ns.S / "fireplace-sound-loop/fire.wav"), seconds + blend, 1)[0]
    fade = np.linspace(0, 1, b)
    x[:b] = x[:b] * fade + x[n:n + b] * (1 - fade)
    return x[:n].astype(np.float32)


def main():
    made = {"work_sawmill": ("G1", sawmill_loop), "work_forge": ("O0", forge_loop), "work_kiln": ("C2", kiln_loop)}
    for name, db in LOOPS.items():
        card, make = made[name]
        back = write_clip(make(), out / f"{name}.ogg", db)
        print(f"{card} {name}.ogg (loop) {len(back) / bc.RATE:4.2f} s at {db} dB", flush=True)
    if "--loops-only" in sys.argv:
        return
    page = ns.page()
    groups = {key: cards for key, _, cards in page["groups"]}
    for key, (card, name, db) in CLIPS.items():
        takes = bc.takes(groups[key][card], page)
        for i, x in enumerate(takes, 1):
            path = out / (f"{name}_{i}.ogg" if len(takes) > 1 else f"{name}.ogg")
            back = write_clip(x, path, db)
            print(f"{key}{card} {path.name:28} {len(back) / bc.RATE:4.2f} s at {db} dB", flush=True)


if __name__ == "__main__":
    main()
