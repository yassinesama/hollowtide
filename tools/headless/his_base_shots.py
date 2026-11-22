"""Pictures of his base at each dusk (22 Nov, card bot-rules, his "look at the lanes of belt and towers I make").

    python3 -I tools/headless/his_base_shots.py <bases.jsonl> [map]
The bases are what make his-bases writes (one his-layout line per dusk save: towers, walls, belts, camps, pile).
One picture per dusk beside the file, dusk<N>.png: the map around the fire, belts in yellow, towers coloured by kind
with their reach, walls grey, camps and makers as boxes, the pile and a count of what stands in the corner.
"""
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "..", "docs", "map"))
import map_shot  # noqa: E402

PX = 22
HALF = 42   # metres around the fire
TOWER = {"arrow_tower": (40, 110, 230), "volley_tower": (230, 120, 20), "ballista_mast": (200, 30, 160), "catapult": (120, 70, 20), "tesla_tower": (30, 200, 220)}
BOX = {"lumber_camp": (30, 140, 40), "sawmill": (150, 100, 40), "quarry": (130, 130, 130), "stonecutter": (100, 100, 110)}


def reach_of():
    rows = json.load(open(os.path.join(map_shot.REPO, "content", "buildings.json")))
    return {k: r.get("range", 0) for k, r in rows.items() if isinstance(r, dict)}


def shoot(base, m, reach, out):
    fx, fy = base["fire"]
    m = dict(m)
    m["prebuilt"] = {}
    cv = map_shot.draw(m, (fx - HALF, fy - HALF, fx + HALF, fy + HALF), PX, fine_grid=False)
    for t in base["towers"]:
        r = reach.get(t["kind"], 0)
        if r:
            x, y = cv.at(t["x"], t["y"])
            rr = r * PX
            cv.d.ellipse([x - rr, y - rr, x + rr, y + rr], outline=TOWER.get(t["kind"], (255, 255, 255)), width=1)
    for b in base.get("belts", []):
        cv.line([(b[0], b[1]), (b[2], b[3])], (59, 59, 59), max(3, PX // 3))
        cv.line([(b[0], b[1]), (b[2], b[3])], (240, 215, 90), max(1, PX // 8))
    for w in base["walls"]:
        cv.line([tuple(w["from"]), tuple(w["to"])], (240, 192, 64) if "gate" in w["kind"] else (70, 70, 70), max(3, PX // 3))
    for o in base["others"]:
        x, y = cv.at(o["x"], o["y"])
        s = PX * 0.9
        cv.d.rectangle([x - s, y - s, x + s, y + s], fill=BOX.get(o["kind"], (160, 160, 160)), outline=(10, 10, 10), width=2)
    for t in base["towers"]:
        cv.dot((t["x"], t["y"]), 0.9, TOWER.get(t["kind"], (255, 255, 255)), (10, 10, 10))
    x, y = cv.at(fx, fy)
    cv.d.rectangle([x - 2 * PX, y - 2 * PX, x + 2 * PX, y + 2 * PX], fill=(200, 60, 20), outline=(10, 10, 10), width=3)
    kinds = {}
    for t in base["towers"]:
        kinds[t["kind"]] = kinds.get(t["kind"], 0) + 1
    for o in base["others"]:
        kinds[o["kind"]] = kinds.get(o["kind"], 0) + 1
    pile = base.get("pile", {})
    lines = [f"his base at dusk {base['night']}: fire level {base['level']}, {len(base.get('belts', []))} belt pieces, {len(base['walls'])} wall pieces",
             ", ".join(f"{k.replace('_', ' ')} {v}" for k, v in sorted(kinds.items())),
             "pile: " + ", ".join(f"{k} {v}" for k, v in sorted(pile.items(), key=lambda kv: -kv[1])[:8]),
             "blue arrow tower, orange volley, purple ballista; green box lumber camp, brown sawmill; yellow belts; rings: reach"]
    map_shot._label(cv, lines)
    return map_shot.save(cv.img, out)


def main():
    src = sys.argv[1]
    name = sys.argv[2] if len(sys.argv) > 2 else "abbey"
    m = json.load(open(os.path.join(map_shot.REPO, "content", "maps", name + ".json")))
    reach = reach_of()
    for line in open(src):
        line = line.strip()
        if not line.startswith("{"):
            continue
        base = json.loads(line)
        print(shoot(base, m, reach, os.path.join(os.path.dirname(src), f"dusk{base['night']}.png")))


if __name__ == "__main__":
    main()
