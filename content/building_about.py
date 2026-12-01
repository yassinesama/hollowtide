"""Each building's description on its card (1 Dec, his ask: "when i click on storehouse, I would like to see a description ... And that for
each and every building"; then "bullet points so the data is formated with beginner friendly bits and use icon instead of words so people can
hover and see more").

Writes the "what" of each row in content/buildings.json as lines: the first is the one sentence summary (the bar's tooltip and the Book show
only it); each next line is "<tag>: <fact>", drawn on the card as an icon whose hover shows the fact (UI/Scripts/AboutPlan.cs reads them).
Tags: in, out, place, hero, night, limit, range, targets, tip. Every fact was checked against the rules code on 1 Dec (an agent read sim/;
the old texts said a lumber camp goes on a tree, that the sawmill takes belts on any side, and more that the rules refuse).

  python3 -I content/building_about.py      rewrites the "what" lines, nothing else
"""
import json
import os

HERE = os.path.dirname(os.path.abspath(__file__))

ABOUT = {
    "arrow_tower": ["A cheap, quick tower that shoots one monster at a time, on the ground or in the air.",
                    "in: Wood, or stone, iron, fire and stun arrows from the arrow maker.",
                    "range: The longest reach of the arrow towers.",
                    "targets: Hits flyers. Strong on archers and exploders, weak on shield carriers.",
                    "hero: Your hero can carry wood or arrows to it by hand.",
                    "tip: Run a belt past the side of your towers: each grabs what it needs and the rest rolls on to the next."],
    "volley_tower": ["Drops a rain of arrows on the thickest part of a crowd.",
                     "in: Wood, or stone, iron, fire and stun arrows.",
                     "targets: Crowds. Cannot hit flyers. Weak on one big monster.",
                     "tip: Put it where the monster road narrows, so whole packs walk under its rain."],
    "ballista_mast": ["A slow, heavy bolt thrower for the big monsters, on the ground and in the air.",
                      "in: Wood, or stone, iron, fire and stun arrows: each one is one bolt.",
                      "range: Short: about the length of a small wall.",
                      "targets: Rams, giants and dragons. Its bolt goes through a shield dome. Poor on small fast monsters.",
                      "tip: Its reach is short: place it right beside the road, behind a wall."],
    "catapult": ["Throws big rocks very far; they hurt everything where they land.",
                 "in: Stone only.",
                 "range: The longest reach of all, but it cannot hit monsters right next to it.",
                 "targets: Ground only, never flyers. Strong on rams, armour and archers.",
                 "limit: Holds very little stone, so it needs a steady belt.",
                 "tip: Keep it well behind your walls: monsters that reach it are in its blind spot."],
    "tesla_tower": ["Lightning that jumps from one monster to the next and stuns them for a moment.",
                    "in: Copper, or silver (jumps to more monsters and stuns longer).",
                    "targets: Flyers and tight groups, through shield domes. Weak on armour and lone giants.",
                    "night: Also zaps falling rocks and meteors out of the air.",
                    "tip: Put it near what enemy catapults aim at: it shoots their stones down."],
    "barracks": ["Trains soldiers who wait inside by day and run out to fight at night.",
                 "in: Wood for warriors and archers, coal for fire mages. Iron turns a warrior into a knight.",
                 "limit: A few warriors, archers and fire mages, not an army.",
                 "night: They attack the monsters near the barracks.",
                 "hero: Your hero can carry wood, coal or iron to it.",
                 "tip: A lost soldier is trained again by itself: keep wood coming after each night."],
    "stake_trap": ["A row of sharp stakes that hurts monsters and holds them a moment.",
                   "in: Planks, for each tile of the row.",
                   "place: Drag a straight line on open, flat ground.",
                   "limit: Each tile takes a few hits, then it is used up.",
                   "targets: Walkers only: flyers pass over it.",
                   "night: Enemy fire archers burn it down.",
                   "tip: Lay it in front of a wall, where walkers bunch up."],
    "lumber_camp": ["Cuts wood from the trees around it and puts it on a belt.",
                    "place: Next to trees, never on top of one.",
                    "out: Wood, onto a belt drawn from it.",
                    "limit: With no belt it stops and waits.",
                    "tip: Put it in a big forest: when a tree is bare it moves to the next, and the bare one grows back."],
    "mine": ["Digs stone or ore from a rock next to it and puts it on a belt.",
             "place: Next to a rock, never on top of it.",
             "out: Stone; later iron ore, coal, copper or silver, once your main base is bigger.",
             "limit: Rocks never run out.",
             "tip: Far ores are easier with an outpost beside them first."],
    "fishery": ["Catches fish from a pond nearby and puts them on a belt.",
                "place: On dry ground, near a pond.",
                "limit: Nothing uses fish yet."],
    "sawmill": ["Turns wood into planks.",
                "in: Wood, two for each plank. Belts come in at its back tile only.",
                "out: Planks, out of the front (the blue arrow).",
                "limit: Anything that is not wood blocks its belt.",
                "tip: Line it up so your wood belt runs straight into its back."],
    "mason": ["Turns stone into blocks, for the strong things.",
              "in: Stone, two for each block. Belts come in at its back tile only.",
              "out: Blocks, out of the front (the blue arrow).",
              "limit: Anything that is not stone blocks its belt.",
              "tip: On a mixed belt, put a filter before it."],
    "forge": ["Melts iron ore with coal into iron.",
              "in: Iron ore and coal together. Belts come in on the back and both sides.",
              "out: Iron, out of the front (the blue arrow).",
              "tip: Bring ore and coal on two belts, one per side."],
    "combiner": ["Turns wood plus a mineral into strong arrows for your towers.",
                 "in: Wood plus stone, iron, coal or silver. Belts come in on the back and both sides.",
                 "out: Stone, iron, fire or stun arrows at the blue arrow. It makes the strongest first.",
                 "hero: Your hero can carry wood and minerals into it.",
                 "tip: Send its arrows on a belt that runs past your towers: they all take them."],
    "storehouse": ["A small store that holds one kind of thing and can send it back out on a belt.",
                   "in: Takes the first kind that arrives, then only that kind until it is empty.",
                   "limit: Upgrades let it hold more.",
                   "out: Only on a belt drawn out of it.",
                   "hero: Your hero can take what it holds, or add more of the same kind.",
                   "tip: Put one as a cache in front of a tower: it fills up by day and empties at night."],
    "unloader": ["Puts one thing you pick from the main base's stock onto a belt.",
                 "place: Touching the main base, a storehouse or an outpost.",
                 "in: Takes from the main base's stock only, never from a storehouse's own.",
                 "out: A steady line of the thing you picked.",
                 "tip: Put it against the main base and pick stone to feed a far catapult."],
    "outpost": ["A small camp far out that lights up the land.",
                "range: Lights a wide circle around it.",
                "place: You can build inside its circle even when your hero is away.",
                "night: Shows what a rift nearby sends tonight.",
                "tip: Build one beside a rift: you see its wave coming and can build towers there."],
    "hearthfire": ["Your home: everything you gather is kept here. If monsters break it, the run is over.",
                   "in: Takes anything from belts at its doors, or from your hero.",
                   "out: Press Grow to make it bigger; the price is paid at once from your stock.",
                   "limit: It can never be repaired.",
                   "hero: Heals your hero and soldiers standing near it.",
                   "tip: Defend it first: a hit on it never heals."],
    "belt": ["Carries things from one building to the next.",
             "in: A little wood per tile.",
             "out: Into the building at its end, and into towers beside it as it passes.",
             "tip: Start the drag on the building that makes, end it on the one you feed."],
    "belt_bridge": ["Lifts one belt over another so they cross without mixing.",
                    "place: Laid by itself when you drag a belt across another.",
                    "limit: Towers beside a bridge do not take from it."],
    "belt_elevator": ["Carries a belt up or down a cliff.",
                      "place: Laid by itself when you drag a belt over a cliff edge."],
    "belt_water": ["A belt on posts that crosses rivers and lakes.",
                   "place: Only over water.",
                   "in: Wood, blocks and iron for each tile."],
    "belt_junction": ["A crossroads for belts that shares things out evenly.",
                      "in: Belts come in on any side.",
                      "out: Things leave by the other sides in turn.",
                      "tip: Use one to split a wood belt between two sawmills."],
    "belt_overflow": ["Sends things one way first; only the extra goes elsewhere.",
                      "out: The yellow arrow is fed first. When that belt is full, the rest goes out the other sides.",
                      "place: Turn it with R when placing, or Edit then R.",
                      "tip: Feed your towers first and send the extra to a storehouse."],
    "belt_gate": ["A door on a belt that you open or close.",
                  "out: Open, everything passes out the front; closed, the belt waits.",
                  "place: A watcher right next to it opens it for you.",
                  "tip: With a watcher, the gate opens only when the belt the watcher looks at runs empty."],
    "belt_filter": ["Pulls one kind of thing out of a mixed belt.",
                    "out: Your pick turns out at the yellow arrow; everything else goes straight on.",
                    "limit: If the yellow side is full, the belt stops.",
                    "tip: Put one before each maker on a mixed belt."],
    "watcher": ["Watches the belt in front of it and turns on when that belt is empty.",
                "limit: Turns on once the belt has been empty for a moment.",
                "out: A belt gate touching it opens while it is on.",
                "tip: Watch the belt into a tower, and let it open a gate from your storehouse."],
}


def main():
    path = os.path.join(HERE, "buildings.json")
    text = open(path, encoding="utf-8").read()
    rows = json.loads(text)
    for kind, lines in ABOUT.items():
        # In place, the one string: the file keeps its own layout.
        old = [f'"what": {json.dumps(rows[kind]["what"], ensure_ascii=a)}' for a in (False, True)]
        hit = [o for o in old if text.count(o) == 1]
        if not hit:
            raise SystemExit(f"building about: {kind}: its what is not found once in buildings.json")
        new = json.dumps("\n".join(lines), ensure_ascii=False)
        text = text.replace(hit[0], '"what": ' + new)
    open(path, "w", encoding="utf-8").write(text)
    print(f"building about: {len(ABOUT)} descriptions written into content/buildings.json", flush=True)


if __name__ == "__main__":
    main()
