"""Print a built map's nights and days row by row, read from a file or a commit (24 Nov: read the committed file back before
saying done). Usage: python3 -I content/show_nights.py <map.json or commit:path> <night> [night ...]"""
import json
import subprocess
import sys


def load(ref):
    if ":" in ref and not ref.startswith("/"):
        return json.loads(subprocess.run(["git", "show", ref], capture_output=True, text=True, check=True).stdout)
    with open(ref) as f:
        return json.load(f)


def rows_of(rows):
    return "; ".join(" ".join(f"{k}={v}" for k, v in r.items() if k != "enemy").join([r["enemy"] + " ", ""]) for r in rows)


def main():
    m = load(sys.argv[1])
    want = {int(n) for n in sys.argv[2:]}
    for n in m["waves"]["nights"]:
        if n["night"] not in want:
            continue
        for rid, rows in n["byRift"].items():
            print(f"night {n['night']} {rid}: {rows_of(rows) or '-'}")
        print(f"night {n['night']} bosses: {n.get('bosses', '-')}")
        for rid, rows in n.get("day", {}).get("byRift", {}).items():
            print(f"day {n['night']} {rid}: {rows_of(rows) or '-'}")


if __name__ == "__main__":
    main()
