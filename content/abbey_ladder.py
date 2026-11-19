"""The abbey's night ladder, kept in the repo (19 Nov: the scratch scripts that built it were lost in the 12:06 reset).

The nights live in content/maps/abbey-waves-design.json (one source; hand_maps.py turns it into abbey.json). This tool edits
that file's rows and plays nights on his bases, always on a COPY of content (his game reads the repo's content at start).

  python3 -I content/abbey_ladder.py crowds <design.json> '{"3": 3, "6": 4}'
      multiplies each night's runner crowds (rift rows of runners that follow nothing); specials and bosses stay as written.
  python3 -I content/abbey_ladder.py beats <design.json>
      prints each night's beats on one line: when, what, how many.
  python3 -I content/abbey_ladder.py play <content copy> <nights, comma separated> [base.json] [ammo]
      plays each night with tools/headless style-night on the copy's abbey.json; the base is content/his-bases/n<N>.json
      (nights 1 and 2 on n1, a beginner's base) unless one is given; ammo is the item the towers are kept full of
      (stone_arrow by default, wood for an opening). Needs the headless tool built to $HEADLESS (a Hollowtide.Headless path).
"""
import json
import os
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
RUNNER = "runner"


def crowds(path, mults):
    d = json.load(open(path))
    for w in d["waves"]:
        m = float(mults.get(str(w["night"]), 1.0))
        if m == 1.0:
            continue
        for rift in ("rift_a", "rift_b"):
            for r in w.get(rift, []):
                if r["enemy"] == RUNNER and not r.get("follows") and "hpScale" not in r:
                    r["count"] = max(1, round(r["count"] * m))
                    r["groups"], r["secondsApart"] = 1, 0   # 19 Nov afternoon (Yassine: "I want many many"): a beat is one crowd
    open(path, "w").write(json.dumps(d, indent=1) + "\n")


def beats(path):
    d = json.load(open(path))
    for w in sorted(d["waves"], key=lambda w: w["night"]):
        at, boss = {}, []
        for r in w.get("rift_b", []) + w.get("rift_a", []):
            if "hpScale" in r:
                boss.append(f"{r['enemy']} x{r['hpScale']}")
                continue
            g = r.get("groups", 1)
            tag = f"{r['count']} {r['enemy']}" + (f" in {g}" if g > 1 else "") + (" (escort)" if r.get("follows") else "")
            at.setdefault(r.get("delaySeconds", 0), []).append(tag)
        total = sum(r["count"] for r in w.get("rift_b", []) + w.get("rift_a", []) if "hpScale" not in r)
        day = w.get("day", {})
        scouts = ", ".join(f"{r['count']} {r['enemy']}" for rift in ("rift_a", "rift_b") for r in day.get(rift, []))
        line = " | ".join(f"{t}s: " + ", ".join(v) for t, v in sorted(at.items()))
        print(f"night {w['night']} ({total}): {line}" + (f" | boss {', '.join(boss)}" if boss else "") + (f" || day: {scouts}" if scouts else ""))


def play(content, nights, base=None, ammo=None):
    tool = os.environ.get("HEADLESS")
    if not tool:
        sys.exit("set HEADLESS to the built Hollowtide.Headless")
    abbey = json.load(open(os.path.join(content, "maps", "abbey.json")))
    if abbey.pop("opening", None):   # the first day's steps hold day 1; a night jumped to is past them (writes the copy only)
        abbey["opensAtNight"] = True   # the style tool counts nights from a game that opens at night (measured 19 Nov: night 4 fell without it)
        json.dump(abbey, open(os.path.join(content, "maps", "abbey.json"), "w"))
    rows = {w["night"]: w for w in abbey["waves"]["nights"]}
    env = dict(os.environ, DOTNET_ROOT=os.path.expanduser("~/.dotnet"))
    if ammo:
        env["STYLE_AMMO"] = ammo
    out_dir = os.path.join(content, "..", "nights")
    os.makedirs(out_dir, exist_ok=True)
    for n in nights:
        night = dict(rows[n])
        night.pop("day", None)
        wf = os.path.join(out_dir, f"style{n}.json")
        json.dump(night, open(wf, "w"))
        b = base or os.path.join(os.environ.get("BASES") or os.path.join(HERE, "his-bases"), f"n{1 if n <= 2 else n}.json")   # BASES: another set (his-bases-priced)
        out = subprocess.run([tool, "style-night", os.path.join(content, "maps", "abbey.json"), b, wf, "--content", content],
                             capture_output=True, text=True, env=env).stdout
        keep = [l.strip() for l in out.splitlines() if l.strip().startswith(("result", "walls:", "archers", "wave refused", "FAILED", "damage"))]
        print(f"night {n} (base {os.path.basename(b)}): " + (" | ".join(keep) if keep else out[-300:]), flush=True)


if __name__ == "__main__":
    cmd = sys.argv[1]
    if cmd == "crowds":
        crowds(sys.argv[2], json.loads(sys.argv[3]))
    elif cmd == "beats":
        beats(sys.argv[2])
    elif cmd == "play":
        play(sys.argv[2], [int(x) for x in sys.argv[3].split(",")], sys.argv[4] if len(sys.argv) > 4 and sys.argv[4] != "-" else None,
             sys.argv[5] if len(sys.argv) > 5 else None)
