"""Copies the content tables and maps of one COMMIT into sim-tests/fixtures/content-freeze.

The safety net tests (sim-tests/Game/RefactorNet*.cs) read that copy, never the live content folder, so a price
edit cannot turn them red and a refactor is judged on fixed data. Taken from a commit, not from the working tree,
so a half written edit never gets frozen.

    python3 -I docs/tools/architecture/freeze_content.py            freeze HEAD
    python3 -I docs/tools/architecture/freeze_content.py <commit>   freeze that commit

After a new freeze the golden files must be written again:  HT_NET_WRITE=1 dotnet test sim-tests --filter "Suite=Regression"
"""
import io
import os
import subprocess
import sys
import tarfile

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
OUT = os.path.join(ROOT, "sim-tests", "fixtures", "content-freeze")


def main():
    ref = sys.argv[1] if len(sys.argv) > 1 else "HEAD"
    sha = subprocess.check_output(["git", "-C", ROOT, "rev-parse", "--short", ref], text=True).strip()
    data = subprocess.check_output(["git", "-C", ROOT, "archive", ref, "content"])
    for d, _, fs in os.walk(OUT, topdown=False):
        for f in fs:
            os.remove(os.path.join(d, f))
    n = 0
    with tarfile.open(fileobj=io.BytesIO(data)) as tar:
        for m in tar.getmembers():
            rel = m.name[len("content/"):]
            # The tables at the top and the maps: what the rules loader reads. Design files, pages and his bases stay out.
            top = "/" not in rel and rel.endswith(".json")
            a_map = rel.startswith("maps/") and rel.count("/") == 1 and rel.endswith(".json")
            if not m.isfile() or not (top or a_map):
                continue
            dest = os.path.join(OUT, rel)
            os.makedirs(os.path.dirname(dest), exist_ok=True)
            open(dest, "wb").write(tar.extractfile(m).read())
            n += 1
    open(os.path.join(OUT, "FROZEN_FROM"), "w").write(sha + "\n")
    print(f"{n} files of commit {sha} frozen into sim-tests/fixtures/content-freeze")


if __name__ == "__main__":
    main()
