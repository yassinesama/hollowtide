#!/usr/bin/env python3
"""One launch set of windowed -uishot pictures from the Mac app, one launch after another.

Usage (one grant, one set): unity/tools/with-lock.sh python3 -I unity/tools/shot_set.py <list file> <out folder>

Each line of the list file is: <picture name> <seconds> <shot steps...>, then any more app arguments
(-map maps/equilibrium.json, -corestage 3, -switch camera=0_0_12); blank lines and # lines are skipped. Every launch is muted by the -uishot rule (Bridge/TestRun.cs). Writes <name>.png and <name>.log
into the folder, and ui-shot-lines.txt with every "ui shot:" line by picture.
"""
import subprocess
import sys
import time
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
APP = ROOT / "unity/build/mac/Hollowtide.app/Contents/MacOS/Hollowtide"


def main():
    if len(sys.argv) != 3:
        raise SystemExit(__doc__)
    runs = [line.split() for line in Path(sys.argv[1]).read_text().splitlines() if line.strip() and not line.startswith("#")]
    out = Path(sys.argv[2]).resolve()
    out.mkdir(parents=True, exist_ok=True)
    summary = out / "ui-shot-lines.txt"
    summary.write_text("")
    failed = 0
    for i, (name, seconds, *steps) in enumerate(runs, 1):
        if subprocess.run(["bash", str(ROOT / "tools/one-game.sh")]).returncode != 0:
            raise SystemExit("shots stopped")
        png, log = out / f"{name}.png", out / f"{name}.log"
        png.unlink(missing_ok=True)
        print(f"{time.strftime('%H:%M:%S')} shot {i} of {len(runs)}: {name} {' '.join(steps)}", flush=True)
        cmd = [str(APP), "-screen-fullscreen", "0", "-screen-width", "1280", "-screen-height", "720",
               "-ApplePersistenceIgnoreState", "YES", "-logFile", str(log), "-uishot", str(png), seconds, *steps]
        try:
            code = subprocess.run(cmd, timeout=float(seconds) + 60, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL).returncode
        except subprocess.TimeoutExpired:
            code = "timed out"
        text = log.read_text(errors="replace") if log.exists() else ""
        lines = [x for x in text.splitlines() if x.startswith("ui shot:")]
        bad = [x for x in text.splitlines() if "Exception" in x]
        with summary.open("a") as f:
            f.write(f"== {name}: {' '.join(steps)}\n")
            f.writelines(x + "\n" for x in lines + bad)
        ok = png.exists() and code == 0
        failed += 0 if ok else 1
        print(f"  picture {'saved' if png.exists() else 'MISSING'}, exit {code}, {len(lines)} ui shot lines, {len(bad)} exception lines", flush=True)
    print(f"{len(runs) - failed} of {len(runs)} pictures saved in {out}")
    raise SystemExit(1 if failed else 0)


if __name__ == "__main__":
    main()
