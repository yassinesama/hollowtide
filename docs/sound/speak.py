"""Say every voice line in every candidate voice with the Kokoro speech model, one wav per line.

Usage: speak.py <folder with kokoro-v1.0.onnx and voices-v1.0.bin> <empty output folder> [--only refusals|alerts|units]
Run it with a Python that has kokoro-onnx and soundfile installed (a separate scratch environment is fine).
It reads voice_lines.json next to this file and writes <unit>_<voice letter>_<moment>_<n>.wav, 24 kHz, as spoken:
no pitch change, no level; build_voices.py does those. Kokoro-82M and its voices are Apache 2.0, so what it says
can ship in the game; the credit line is in CREDITS.md.
"""
import json
import pathlib
import sys

import soundfile as sf
from kokoro_onnx import Kokoro

HERE = pathlib.Path(__file__).resolve().parent
model, out = pathlib.Path(sys.argv[1]), pathlib.Path(sys.argv[2])
only = sys.argv[sys.argv.index("--only") + 1] if "--only" in sys.argv else None   # say one block only, so a new block does not respeak the rest
spec = json.loads((HERE / "voice_lines.json").read_text())
tts = Kokoro(str(model / "kokoro-v1.0.onnx"), str(model / "voices-v1.0.bin"))
for unit, u in (spec["units"].items() if only in (None, "units") else ()):
    for letter, v in u["voices"].items():
        lang = "en-gb" if v["speaker"][0] == "b" else "en-us"
        for moment in spec["moments"]:
            for n, line in enumerate(u["lines"][moment], 1):
                audio, rate = tts.create(line, voice=v["speaker"], speed=v["speed"], lang=lang)
                path = out / f"{unit}_{letter}_{moment}_{n}.wav"
                sf.write(path, audio, rate)
                print(path.name, f"{len(audio) / rate:.2f} s", flush=True)
alerts = spec.get("alerts")
if alerts and only in (None, "alerts"):   # the hero's alert calls, in the hero voice picked on the page: alert_<kind>_<n>.wav
    v = spec["units"][alerts["voice"]["unit"]]["voices"][alerts["voice"]["letter"]]
    lang = "en-gb" if v["speaker"][0] == "b" else "en-us"
    for kind, lines in alerts["lines"].items():
        for n, line in enumerate(lines, 1):
            audio, rate = tts.create(line, voice=v["speaker"], speed=v["speed"], lang=lang)
            path = out / f"alert_{kind}_{n}.wav"
            sf.write(path, audio, rate)
            print(path.name, f"{len(audio) / rate:.2f} s", flush=True)
refusals = spec.get("refusals")
if refusals and only in (None, "refusals"):   # the hero's refusal lines (14 Nov): refusal_<kind>_<n>.wav
    v = spec["units"][refusals["voice"]["unit"]]["voices"][refusals["voice"]["letter"]]
    lang = "en-gb" if v["speaker"][0] == "b" else "en-us"
    for kind, lines in refusals["lines"].items():
        for n, line in enumerate(lines, 1):
            audio, rate = tts.create(line, voice=v["speaker"], speed=v["speed"], lang=lang)
            path = out / f"refusal_{kind}_{n}.wav"
            sf.write(path, audio, rate)
            print(path.name, f"{len(audio) / rate:.2f} s", flush=True)
