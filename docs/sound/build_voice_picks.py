"""Cut Yassine's picked unit voices into the files the game loads: <kind>_<moment>_<n>.wav, mono, 44.1 kHz.

Usage: build_voice_picks.py <folder of lines spoken by speak.py> <empty output folder> [<folder of the voices in the game now>]
The same steps as the voices page (silence trimmed, pitch, small room, see build_voices.py), then each line is brought
to the loudness of the lines it replaces: UnitVoice.cs plays every line at volume 0.8, so matching the old files keeps
the voices where shift-feel set them in the mix. With no third folder the target is LEVEL_DB below.
The files go in the output folder; copying them over unity/.../Art/Feel/Resources/Voices keeps the .meta files there.
"""
import json
import pathlib
import subprocess
import sys

import numpy as np

from build_footsteps import loudest_tenth
from build_steps import even
from build_voices import UNITS, pitch, room, tidy
from measure_steps import RATE, load

PICKED = {"knight": "A", "archer": "C", "pyromancer": "A", "hero": "A"}   # Yassine, 10 Nov 2026: K1 A3 Y1 H1
LEVEL_DB = -14.0
SPEC = json.loads((pathlib.Path(__file__).resolve().parent / "voice_lines.json").read_text())


def to_wav(x, path):
    subprocess.run(["ffmpeg", "-v", "error", "-y", "-f", "f32le", "-ar", str(RATE), "-ac", "1", "-i", "-", "-c:a", "pcm_s16le", str(path)],
                   input=x.astype(np.float32).tobytes(), check=True)


ALERTS = {"spotted": ("alert_enemy_spotted", (1, 2, 3)), "under_attack": ("alert_under_attack", (1,))}   # Yassine, 10 Nov 2026: S0 S1 S2 and U0
ALERT_DB = -14.0   # played by SoundPlayer at row volume 1.0: a touch over the unit lines (about -15 after UnitVoice's 0.8), clear over a fight


def alerts(spoken, out):
    """The hero's alert calls go through the sound table (rows Alert.EnemySpotted and Alert.UnderAttack), so they are
    .ogg clips with a .meta for unity/.../Art/Audio, not Resources/Voices files."""
    from build_steps import write_clip
    a = SPEC["alerts"]
    v = SPEC["units"][a["voice"]["unit"]]["voices"][a["voice"]["letter"]]
    for kind, (name, picks) in ALERTS.items():
        for j, n in enumerate(picks, 1):
            x = room(pitch(tidy(load(spoken / f"alert_{kind}_{n}.wav")), v["pitch"]), 30 + n)
            path = out / (f"{name}_{j}.ogg" if len(picks) > 1 else f"{name}.ogg")
            back = write_clip(x, path, ALERT_DB)
            print(f"{path.name:28} {len(back) / RATE:4.2f} s at {ALERT_DB} dB  \"{a['lines'][kind][n - 1]}\"", flush=True)


def main():
    spoken, out = pathlib.Path(sys.argv[1]), pathlib.Path(sys.argv[2])
    if "--alerts" in sys.argv:
        alerts(spoken, out)
        return
    now = pathlib.Path(sys.argv[3]) if len(sys.argv) > 3 else None
    target = LEVEL_DB
    if now:
        olds = [20 * np.log10(loudest_tenth(load(f))) for f in sorted(now.glob("*.wav"))]
        target = float(np.median(olds))
        print(f"lines in the game now: loudness {min(olds):.1f} to {max(olds):.1f} dB, median {target:.1f} dB, the new lines match the median", flush=True)
    for n, (key, unit, _) in enumerate(UNITS):
        letter = PICKED[unit]
        v = SPEC["units"][unit]["voices"][letter]
        index = list(SPEC["units"][unit]["voices"]).index(letter)
        for moment in SPEC["moments"]:
            for i, line in enumerate(SPEC["units"][unit]["lines"][moment], 1):
                x = room(pitch(tidy(load(spoken / f"{unit}_{letter}_{moment}_{i}.wav")), v["pitch"]), index + 7 * i)
                x = even(x, target)
                path = out / f"{unit}_{moment}_{i}.wav"
                to_wav(x, path)
                peak = 20 * np.log10(np.abs(x).max())
                print(f"{path.name:24} {len(x) / RATE:4.2f} s  peak {peak:5.1f} dB  \"{line}\" ({key}, voice {letter}, {v['speaker']})", flush=True)


if __name__ == "__main__":
    main()
