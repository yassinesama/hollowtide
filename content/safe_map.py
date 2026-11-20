"""Build a hand map without ever leaving a broken one in the game's folder (19 Nov: an abbey that the sim refused to load sat in
content/maps while he played, and the game fell back to another map). The map is built into a copy of content, the copy must pass
check.py and the sim's own load of every map (tools/headless check-maps), and only then is the one file swapped into content/maps.
Usage: python3 -I content/safe_map.py <stem>...   (check.py rebuilds tools/headless from the current sim and loads every map)"""
import os
import shutil
import subprocess
import sys
import tempfile

HERE = os.path.dirname(os.path.abspath(__file__))


def main(stems):
    stem = " ".join(stems)
    tmp = tempfile.mkdtemp(prefix="safe-map-")
    copy = os.path.join(tmp, "content")
    shutil.copytree(HERE, copy, ignore=shutil.ignore_patterns("__pycache__"))
    # counters.py reads the fights measured in the sim from ../tools/headless beside its content folder: the copy gets that file
    # too (20 Nov: without it the copy's counters lost every measured pair and were swapped in over the real ones)
    measured = os.path.join(HERE, "..", "tools", "headless", "counters-sim.json")
    if os.path.exists(measured):
        os.makedirs(os.path.join(tmp, "tools", "headless"))
        shutil.copyfile(measured, os.path.join(tmp, "tools", "headless", "counters-sim.json"))
    env = dict(os.environ, HAND_MAPS_OUT=os.path.join(copy, "maps"))
    print(f"building {stem} into {copy}", flush=True)
    if subprocess.run([sys.executable, "-I", os.path.join(HERE, "hand_maps.py")] + stems, env=env).returncode:
        sys.exit(f"{stem}: the build failed; content/maps untouched")
    # the counters are made from the numbers the map carries: remade in the copy, swapped in with the map
    subprocess.run([sys.executable, "-I", os.path.join(copy, "counters.py")], capture_output=True, text=True)
    out = subprocess.run([sys.executable, "-I", os.path.join(HERE, "check.py"), copy], capture_output=True, text=True)
    last = out.stdout.strip().splitlines()[-1] if out.stdout.strip() else out.stderr
    if out.returncode or "all content checks passed" not in last:
        print(out.stdout[-3000:])
        sys.exit(f"{stem}: check failed on the copy; content/maps untouched")
    # check.py has loaded every map of the copy in the sim just now, with tools/headless rebuilt from the current sim
    for rel in [os.path.join("maps", f"{s}.json") for s in stems] + ["counters.json", "counters-page.json"]:
        src, dst = os.path.join(copy, rel), os.path.join(HERE, rel)
        if os.path.exists(src) and (not os.path.exists(dst) or open(src, "rb").read() != open(dst, "rb").read()):
            shutil.copyfile(src, dst + ".tmp")
            os.replace(dst + ".tmp", dst)
            print(f"wrote {dst}")
    shutil.rmtree(tmp)
    print(f"{stem}: checked and loaded by the sim")


if __name__ == "__main__":
    main(sys.argv[1:])
