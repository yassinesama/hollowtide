"""One picture of a bot's game at one moment (21 Nov, night6-jump: "show him what the bot does wrong, a picture of the exact spot").

    python3 -I tools/headless/bot_why_shots.py <moment.json> <out.png> "<caption line>" ["<caption line>" ...] [--box x0,y0,x1,y1] [--mark x,y,words]...

The moment is one file of make bots-play MOMENTS=<dir> (the board at that second: the base, the monsters, the hero, the fire, the pile,
each tower's shots). Drawn on map_shot's map with the rules' own tower sight; on top: every monster (small red dot: runner, big
purple dot with its name: a boss, orange: anything else), the hero (blue ring), a black cross on each burnt tower, an orange ring on
each standing tower with no shots, and any --mark as a yellow ring with its words.
"""
import json
import os
import sys
import tempfile

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "..", "docs", "map"))
import map_shot  # noqa: E402

BOSSES = {"bone_dragon", "rift_ox", "rift_mother", "bone_hound", "skull_colossus"}


def main():
    args = sys.argv[1:]
    box, marks, words = None, [], []
    i = 0
    while i < len(args):
        if args[i] == "--box":
            box = tuple(float(v) for v in args[i + 1].split(","))
            i += 2
        elif args[i] == "--mark":
            x, y, w = args[i + 1].split(",", 2)
            marks.append((float(x), float(y), w))
            i += 2
        else:
            words.append(args[i])
            i += 1
    moment, out, captions = words[0], words[1], words[2:]
    mo = json.load(open(moment))
    with tempfile.NamedTemporaryFile("w", suffix=".json", delete=False) as f:
        json.dump(mo["base"], f)
        base_file = f.name
    m = json.load(open(os.path.join(map_shot.REPO, "content", "maps", "abbey.json")))
    data = map_shot.ask_sight("abbey", base_file)
    os.remove(base_file)
    m["prebuilt"] = {"buildings": [{"kind": o["kind"], "pos": [o["x"], o["y"]], "rotation": o.get("rot", 0)} for o in mo["base"].get("others", [])]}
    hw, hh = m["width"] / 2, m["height"] / 2
    box = box or (-hw, -hh, hw, hh)
    px = map_shot.WHOLE_PX if box[2] - box[0] > 60 else map_shot.SPOT_PX // 2
    cv = map_shot.draw(m, box, px, fine_grid=box[2] - box[0] <= 60)
    map_shot.draw_sight(cv, data)
    for t in mo["towers"]:
        p = (t["x"], t["y"])
        if t["wrecked"]:
            (ax, ay), (bx, by) = cv.at(p[0] - 1.2, p[1] + 1.2), cv.at(p[0] + 1.2, p[1] - 1.2)
            cv.d.line([ax, ay, bx, by], fill=(0, 0, 0), width=max(4, px // 4))
            cv.d.line([ax, by, bx, ay], fill=(0, 0, 0), width=max(4, px // 4))
        elif t["shots"] == 0:
            x, y = cv.at(*p)
            r = 1.8 * px
            cv.d.ellipse([x - r, y - r, x + r, y + r], outline=(240, 120, 0), width=max(3, px // 5))
    for x, y, kind in mo["monsters"]:
        if kind in BOSSES:
            cv.dot((x, y), 1.2, (150, 40, 170), (0, 0, 0))
            cv.text((x, y - 2.2), kind.replace("_", " "), max(12, px // 2))
        else:
            cv.dot((x, y), 0.4, (220, 20, 20) if kind == "runner" else (240, 140, 0), (0, 0, 0))
    hx, hy = cv.at(*mo["hero"])
    r = 1.0 * px
    cv.d.ellipse([hx - r, hy - r, hx + r, hy + r], outline=(20, 80, 230), width=max(4, px // 4))
    cv.text((mo["hero"][0], mo["hero"][1] + 1.9), "hero", max(12, px // 2))
    for x, y, w in marks:
        mx, my = cv.at(x, y)
        r = 2.6 * px
        cv.d.ellipse([mx - r, my - r, mx + r, my + r], outline=(250, 210, 0), width=max(4, px // 4))
        cv.text((x, y - 3.4), w, max(12, px // 2))
    pile = ", ".join(f"{v} {k}" for k, v in mo["pile"].items())
    head = f"day {mo['day']} {mo['phase'].lower()}, {mo['seconds']} s into the game: fire {mo['fire']:.0f} of {mo['fireMax']:.0f}, pile {pile}"
    key = "red dot: runner   purple: a boss   blue ring: hero   black cross: a burnt tower   orange ring: a tower with no shots   ring: tower reach"
    map_shot._label(cv, captions + [head, key])
    print(map_shot.save(cv.img, out))


if __name__ == "__main__":
    main()
