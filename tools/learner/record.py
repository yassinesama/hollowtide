"""Reads an eval's lines on stdin ("seed 3: fire out on night 5 ..." or "seed 3: held all 9 nights") and keeps, per test game, the night it
falls on (10 when it held all 9). A new record is a game falling later than ever before: it prints "RECORD falls on nights 5, 5, 6, 6" and
writes out/record.json; otherwise it prints "same falls on ...". Exit 0 on a record, 1 otherwise, so night.sh can film only on a record.
Usage: ... | python3 -I record.py <out folder> <nights>"""
import json
import re
import sys
from pathlib import Path


def main(out: Path, nights: int) -> int:
    falls = {}
    for line in sys.stdin:
        m = re.match(r"seed (\d+): (?:fire out on night (\d+)|held all)", line)
        if m:
            falls[int(m.group(1))] = int(m.group(2)) if m.group(2) else nights + 1
    if not falls:
        print("no eval lines")
        return 1
    path = out / "record.json"
    best = {int(k): v for k, v in json.loads(path.read_text()).items()} if path.exists() else {}
    words = ", ".join(str(falls[s]) if falls[s] <= nights else "never" for s in sorted(falls))
    beaten = [s for s in falls if falls[s] > best.get(s, 0)]
    for s in falls:
        best[s] = max(best.get(s, 0), falls[s])
    path.write_text(json.dumps({str(k): v for k, v in sorted(best.items())}) + "\n")
    print(("RECORD" if beaten else "same") + f" falls on nights {words}")
    return 0 if beaten else 1


if __name__ == "__main__":
    sys.exit(main(Path(sys.argv[1]), int(sys.argv[2])))
