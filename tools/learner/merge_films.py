"""Merge two film folders (each *.film plus index.json) into a third: the installed films without any older learner film, then the learner's.
Usage: python3 -I merge_films.py <installed folder> <learner folder> <out folder>"""
import json
import shutil
import sys
from pathlib import Path


def main(installed: Path, learner: Path, out: Path) -> None:
    entries = []
    if (installed / "index.json").exists():
        for e in json.loads((installed / "index.json").read_text()):
            if e["id"].startswith("learner-") or not (installed / e["file"]).exists():
                continue
            shutil.copy2(installed / e["file"], out / e["file"])
            entries.append(e)
    for e in json.loads((learner / "index.json").read_text()):
        shutil.copy2(learner / e["file"], out / e["file"])
        entries.append(e)
    (out / "index.json").write_text("[\n" + ",\n".join(json.dumps(e, separators=(",", ":")) for e in entries) + "\n]\n")
    print(f"merge films: {len(entries)} films, {sum(1 for e in entries if e['id'].startswith('learner-'))} of them the learner's")


if __name__ == "__main__":
    main(Path(sys.argv[1]), Path(sys.argv[2]), Path(sys.argv[3]))
