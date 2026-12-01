#!/usr/bin/env python3
"""The tutorial game on the abbey (card FTT-520, his words 30 Nov: "a second Abbey map now called tutorial ... force the player to build
each things one by one ... just one step at a time and they can easily go back"). Writes the game "tutorial" into content/tutorial.json
and makes it the start game of the menu's Tutorial entry. The words are shift-game-design's (docs/tutorial-steps.html, his review), plus
two steps he asked for after it ("Maybe an example with the overflow belt and elevator"). The map is maps/abbey-tutorial.json
(hand_maps.abbey_tutorial: the abbey's ground with nothing built). Every check is one the rules already have (sim/Game/Tutorial.cs).

Usage: python3 -I content/tutorial_abbey.py   (from the repo root; rerun after any edit here)"""
import json
import os

HERE = os.path.dirname(os.path.abspath(__file__))

# Where things happen on the abbey (old tiles of the maker, as tutorial.json's other games): the fire, the stones the hero walks to,
# and the two rifts' mouths the monsters come from.
PLACES = {"core": {"pos": [0, 2]}, "stones": {"pos": [6, -6]}, "west": {"pos": [-44, 9]}, "east": {"pos": [43, -40]},
          "ahead": {"pos": [-30, 9], "radius": 6}, "base": {"pos": [0, 2], "radius": 45},
          "rightCliff": {"pos": [6, -6]},
          # 1 Dec (his words: "the first lumberjack should be more to the right ... closer to the cluster of trees so that the belt we build is
          # long and nice"): the far side of the nine trees east of the fire (map nodes woods_east, middle about 16, 6).
          "eastWoods": {"pos": [20, 6]}}   # the edge of the raised ground on the right of the fire (hook_plateau)

HERO = ["hero:gather", "hero:unload", "hero:weapon"]


def build(kind):
    return ["bar:" + kind, "place:" + kind]


def everything():
    """Every building the bar offers, its walls and gates, every card: his words 30 Nov, "Once you reach level 2 main base. You can let them
    build whatever they want. Let's just have that progress thingy as a way for them to discover everything." """
    rows = json.load(open(os.path.join(HERE, "buildings.json")))
    out = []
    for kind, row in rows.items():
        if not isinstance(row, dict) or row.get("group") in (None, "hidden") or row.get("level", 1) > 2:   # level 3 opens after the tutorial
            continue
        out += ["bar:" + kind, "place:" + kind, "select:" + kind]
    return out + ["wall:palisade", "card:makegate", "wall:repair", "card:unload"]


EVERYTHING = everything()


# One row per step: id, icon, mission (the chapter on the progress bar), the words, the hint, the pass check, what it adds to the
# allowed list, and optional extras (spots, a button, a wave sent when it passes).
STEPS = [
    # 1. Wood
    dict(id="look", icon="Buildings/hearthfire", mission="1. Wood",
         text="This is your abbey. The fire in the middle is your Hearthfire. If monsters put it out, you lose. Have a look around, then press Next.",
         hint="Move the view with W A S D, the arrow keys, or the cursor at the edge of the screen.",
         passes={"trigger": "buttonPressed", "button": "Next"}, button="Next", adds=[]),
    # 1 Dec (his words: "we need a step information early in the tutorial like AWSD to move the camera ... we have to tell them about Q and E
    # for rotation, good to place some things")
    dict(id="camera", icon="Buildings/hearthfire", mission="1. Wood",
         text="Move the camera with {key:W} {key:A} {key:S} {key:D}, the arrow keys, or the cursor at the edge of the screen. Turn it with {key:Q} and {key:E}: handy to see behind a building before you place something. The mouse wheel zooms in and out.",
         hint="Try W A S D, then Q and E, then press Next.",
         passes={"trigger": "buttonPressed", "button": "Next"}, button="Next", adds=[]),
    dict(id="walk", icon="Units/hero", mission="1. Wood",
         text="This is your hero. He is the only one you move by hand. Send him to the marked stones.",
         hint="Right click the ground to walk there.", helper={"kind": "arrowToPlace", "place": "stones"},
         passes={"trigger": "heroNear", "place": "stones"}, adds=[]),
    dict(id="chop", icon="Items/wood", mission="1. Wood",
         text="Wood pays for everything you build. Your hero can chop it himself. He carries up to 10 on his back.",
         hint="Right click a tree.", passes={"trigger": "heroCarrying", "item": "wood", "count": 5}, adds=["hero:gather"]),
    dict(id="home", icon="Buildings/hearthfire", mission="1. Wood",
         text="Carry the wood to the fire. What reaches the fire goes in your pile. You build with your pile.",
         hint="Right click the fire.", passes={"trigger": "handedToCore", "item": "wood", "count": 5}, adds=["hero:unload"]),
    dict(id="camp", icon="Buildings/lumber_camp", mission="1. Wood",
         text="Chopping by hand is slow. A {lumber_camp} cuts trees by itself: 1 wood every second. Build one on a gold spot, by the trees on the right.",
         hint="Click the Lumber camp button, then a gold spot.", spots="lumber_camp", spotsNear="eastWoods",
         passes={"trigger": "buildingPlaced", "kind": "lumber_camp", "count": 1}, adds=build("lumber_camp")),
    dict(id="belt", icon="Buildings/belt", mission="1. Wood",
         text="The camp has wood but no way to send it. A {belt} carries things from one place to another. Draw one from the camp to the fire.",
         hint="Press on the camp, drag to the fire, let go. A wrong piece: point at it and press {key:X} to take it down, {key:Shift} {key:X} for the whole line.",
         demo="belt", look="lumber_camp", demoTo="hearthfire", helper={"kind": "greenRoad", "to": "core"},
         passes={"trigger": "itemsArrived", "kind": "hearthfire", "item": "wood", "count": 10}, adds=["belt"]),
    dict(id="light", icon="Buildings/lumber_camp", mission="1. Wood",
         text="Every building has a light. Green works. Amber is slow. Red is stopped. Click the camp: its card tells you why.",
         hint="Click the Lumber camp itself.", look="lumber_camp", helper={"kind": "arrowToBuilding", "building": "lumber_camp"},
         passes={"trigger": "selected", "kind": "lumber_camp"}, adds=["select:lumber_camp"]),
    # his words 30 Nov: "Also mention space to pause. Can they read everything abt how things work when paused ? open cards to understand things"
    dict(id="pause", icon="Buildings/hearthfire", mission="1. Wood",
         text="Take your time. Press {key:Space} to pause the game, and again to play on. While paused you can still click anything and read its card: what it is, what it needs and why it stops.",
         hint="Press Space, click the camp and the fire, read their cards, then press Next.",
         helper={"kind": "arrowToCore"}, passes={"trigger": "buttonPressed", "button": "Next"}, button="Next", adds=["select:hearthfire"]),
    dict(id="sawmill", icon="Buildings/sawmill", mission="1. Wood",
         # 1 Dec (his words: "Then the sawmill can come in and we teach R to rotate")
         text="Wood alone is not enough. A {sawmill} cuts 2 wood into 1 plank. Strong towers and a bigger fire cost planks. Build one on a gold spot. Before you click, press {key:R} to turn it: its red arrow takes wood in, its blue arrow sends planks out.",
         hint="Click the Sawmill button, press R to turn it, then click a gold spot.", spots="sawmill",
         passes={"trigger": "buildingPlaced", "kind": "sawmill", "count": 1}, adds=build("sawmill") + ["select:sawmill"]),
    dict(id="camp2", icon="Buildings/lumber_camp", mission="1. Wood",
         text="The sawmill's light is red: it has no wood. Give it its own camp. Build a second {lumber_camp} on a gold spot.",
         hint="Click the Lumber camp button, then a gold spot.", spots="lumber_camp",
         passes={"trigger": "buildingPlaced", "kind": "lumber_camp", "count": 2}, adds=[]),
    dict(id="woodIn", icon="Items/wood", mission="1. Wood",
         text="Draw a belt from the new camp into a red arrow of the sawmill. On every building, red arrows go in and blue arrows come out.",
         hint="Press on the camp, drag to a red arrow, let go.", demo="belt", look="lumber_camp", demoTo="sawmill",
         passes={"trigger": "itemsMade", "kind": "sawmill", "item": "plank", "count": 3}, adds=[]),
    dict(id="planks", icon="Items/plank", mission="1. Wood",
         text="The sawmill holds 10 planks, then it stops. Send them home: draw a belt from its blue arrow to the fire.",
         hint="Press on the blue arrow, drag to the fire, let go.", demo="belt", look="sawmill", demoTo="hearthfire",
         passes={"trigger": "itemsArrived", "kind": "hearthfire", "item": "plank", "count": 3}, adds=[]),
    dict(id="bowReady", icon="Enemies/runner", mission="1. Wood",
         text="Monsters come out of a rift, a crack in the ground at the edge of the map. Your hero fights too. His bow shoots by itself at anything close. Press Ready: one Runner will come.",
         hint="When you are ready, press Ready.", passes={"trigger": "buttonPressed", "button": "Ready"}, button="Ready", adds=[],
         wave={"enemy": "runner", "count": 1, "groups": 1, "secondsApart": 0, "from": "west", "text": "One Runner comes from the left. Walk near it: the bow shoots by itself."}),
    dict(id="bow", icon="Enemies/runner", mission="1. Wood",
         text="Walk near the Runner. The hero shoots by himself.", hint="Right click the ground near it.",
         helper={"kind": "arrowToEnemy"}, passes={"trigger": "enemiesDead"}, adds=[]),
    dict(id="axe", icon="Units/hero", mission="1. Wood",
         text="The bow hits one monster at a time. For a crowd, take the axe: one swing hits everything in front of him.",
         hint="Press Tab to take the axe.", passes={"trigger": "heroWeapon", "weapon": "sword"}, adds=["hero:weapon"]),
    dict(id="axeReady", icon="Enemies/runner_baby", mission="1. Wood",
         text="Four small runners will come together. Walk into them with the axe. Press Ready.",
         hint="When you are ready, press Ready.", passes={"trigger": "buttonPressed", "button": "Ready"}, button="Ready", adds=[],
         wave={"enemy": "runner_baby", "count": 4, "groups": 1, "secondsApart": 0, "from": "west", "text": "Four small runners. Walk into them with the axe."}),
    dict(id="axeFight", icon="Enemies/runner_baby", mission="1. Wood",
         text="Walk into the pack with the axe. Press Tab again for the bow.", hint="Right click near them.",
         helper={"kind": "arrowToEnemy"}, passes={"trigger": "enemiesDead"}, adds=[]),
    # 2. Two arrow towers
    dict(id="tower", icon="Buildings/arrow_tower", mission="2. Two arrow towers",
         # 1 Dec (his words: "you say to build the tower on high ground and you show the path of the left rift. Which has no high ground around ...
         # So we have to build it on the road for this one")
         text="Your hero cannot be everywhere. A tower guards a spot day and night. The {arrow_tower} is cheap and shoots far. The left rift's road has no high ground around it, so build this one right by the road, on it if you like. Where there is high ground, use it: from up there a tower shoots further.",
         hint="Pick the Arrow tower: green on the ground is the road it reaches. Any spot that turns the road green works.", helper={"kind": "coverRoad"},
         passes={"trigger": "towerCovers", "kind": "arrow_tower", "count": 1}, adds=build("arrow_tower") + ["select:arrow_tower"]),
    dict(id="byHand", icon="Items/wood", mission="2. Two arrow towers",
         text="The tower is empty. A tower shoots only what you feed it. Chop some wood and carry it to the tower. The fire takes wood into your pile. A tower takes wood as ammo: 1 wood makes 3 arrows.",
         hint="Right click a tree, then right click the tower.", helper={"kind": "arrowToBuilding", "building": "arrow_tower"},
         passes={"trigger": "towerHolding", "kind": "arrow_tower", "item": "wood", "count": 1}, adds=[]),
    # 1 Dec (his words: "step 20, propose to create a new lumber jack and link it to turret"): the tower gets its own camp, no junction to learn here.
    dict(id="towerCamp", icon="Buildings/lumber_camp", mission="2. Two arrow towers",
         text="Carrying by hand works, but the tower will run dry while you are busy. Give it its own {lumber_camp}: build a third one on a gold spot near the tower.",
         hint="Click the Lumber camp button, then a gold spot.", spots="lumber_camp",
         passes={"trigger": "buildingPlaced", "kind": "lumber_camp", "count": 3}, adds=build("belt_junction")),
    dict(id="feed", icon="Items/wood", mission="2. Two arrow towers",
         text="Draw a belt from the new camp to the tower. The wood rolls straight in: the tower shoots it.",
         hint="Press on the camp, drag to the tower, let go.", demo="belt", look="lumber_camp", demoTo="arrow_tower",
         passes={"trigger": "itemsArrived", "kind": "arrow_tower", "item": "wood", "count": 3}, adds=[]),
    dict(id="overflow", icon="Buildings/belt_overflow", mission="2. Two arrow towers",
         text="One belt can feed two places. A {belt_junction} on a belt shares half and half. An {belt_overflow} serves one side first: the tower fills up, and only when it is full does the rest go on to the fire (the yellow arrow). Build a second Arrow tower and feed it through an overflow belt on the fire's belt.",
         hint="A tower, then an overflow belt on a wood belt, then a belt from it to the tower.",
         passes={"trigger": "buildingPlaced", "kind": "belt_overflow", "count": 1}, adds=build("belt_overflow")),
    dict(id="tower2", icon="Buildings/arrow_tower", mission="2. Two arrow towers",
         text="Two towers shoot twice as fast as one. Make sure both towers hold wood.",
         hint="Click a tower: its card shows what it holds.",
         passes={"trigger": "towerHolding", "kind": "arrow_tower", "item": "wood", "count": 2}, adds=[]),
    dict(id="wave1Ready", icon="Enemies/runner_baby", mission="2. Two arrow towers",
         text="Small monsters are coming to put out your fire. Your towers shoot by themselves. When you are ready, press Ready.",
         hint="When you are ready, press Ready.", passes={"trigger": "buttonPressed", "button": "Ready"}, button="Ready", adds=[],
         wave={"enemy": "runner_baby", "count": 6, "groups": 2, "secondsApart": 10, "from": "west", "text": "Small runners. Watch your towers."}),
    dict(id="wave1", icon="Enemies/runner_baby", mission="2. Two arrow towers",
         text="Watch the towers. Your hero can help.", hint="Walk your hero near them to help.",
         helper={"kind": "arrowToEnemy"}, passes={"trigger": "enemiesDead"}, adds=[]),
    # 3. The ballista
    dict(id="ballista", icon="Buildings/ballista_mast", mission="3. The ballista",
         text="Some monsters wear armour: a wood arrow does almost nothing to them. The {ballista_mast} shoots one heavy bolt every 3 seconds. It reaches half as far as an Arrow tower: build it on high ground close to the road, never on the road.",
         hint="Pick the Ballista mast: green on the ground is the road it reaches. Pick a spot on the high ground.", helper={"kind": "coverRoad"},
         passes={"trigger": "towerCovers", "kind": "ballista_mast", "count": 1}, adds=build("ballista_mast") + ["select:ballista_mast"]),
    dict(id="feedBallista", icon="Items/wood", mission="3. The ballista",
         text="Feed it like the others: a junction or an overflow belt, then a belt. 1 wood makes 1 bolt.",
         hint="A junction on a wood belt, then a belt to the mast.",
         passes={"trigger": "towerHolding", "kind": "ballista_mast", "item": "wood", "count": 1}, adds=[]),
    dict(id="armourReady", icon="Enemies/husk", mission="3. The ballista",
         text="Armoured husks are coming. They are slow and tough. Watch: arrows bounce off them, the ballista brings them down. Press Ready.",
         hint="When you are ready, press Ready.", passes={"trigger": "buttonPressed", "button": "Ready"}, button="Ready", adds=[],
         wave={"enemy": "husk", "count": 3, "groups": 3, "secondsApart": 12, "from": "west", "text": "Armoured husks. The ballista brings them down."}),
    dict(id="armour", icon="Enemies/husk", mission="3. The ballista",
         text="Click a husk to see its life. Your hero's bow hurts them too.", hint="Watch the ballista.",
         helper={"kind": "arrowToEnemy"}, passes={"trigger": "enemiesDead"}, adds=[]),
    # 4. The volley
    dict(id="volley", icon="Buildings/volley_tower", mission="4. The volley",
         text="A crowd is too many for single arrows. The {volley_tower} rains 12 arrows at once on the thickest part of a crowd. It is weak against one big monster. Build it on high ground close to the road, never on the road.",
         hint="Pick the Volley tower: green on the ground is the road it reaches. Pick a spot on the high ground.", helper={"kind": "coverRoad"},
         passes={"trigger": "towerCovers", "kind": "volley_tower", "count": 1}, adds=build("volley_tower") + ["select:volley_tower"]),
    dict(id="feedVolley", icon="Items/wood", mission="4. The volley",
         text="A junction, then a belt. 1 wood makes 2 volleys.", hint="A junction on a wood belt, then a belt to the tower.",
         passes={"trigger": "towerHolding", "kind": "volley_tower", "item": "wood", "count": 1}, adds=[]),
    dict(id="swarmReady", icon="Enemies/scamp", mission="4. The volley",
         text="Scamps are coming, a lot of them. Each one is weak. Together they are dangerous. Watch the rain of arrows. Press Ready.",
         hint="When you are ready, press Ready.", passes={"trigger": "buttonPressed", "button": "Ready"}, button="Ready", adds=[],
         wave={"enemy": "scamp", "count": 30, "groups": 3, "secondsApart": 8, "from": "west", "text": "A swarm of scamps. Watch the volley."}),
    dict(id="swarm", icon="Enemies/scamp", mission="4. The volley",
         text="Take the axe with Tab if some get through.", hint="Walk your hero near them to help.",
         helper={"kind": "arrowToEnemy"}, passes={"trigger": "enemiesDead"}, adds=[]),
    # 4b. Walls, and building further out (his words 30 Nov: "they should know about building walls", "So they can place things more
    # further from the base", "feeding a tower that is ahead")
    dict(id="wall", icon="Buildings/palisade", mission="5. Walls and further out",
         text="Monsters walk the road to your fire. A {palisade} stops them: they must break it first, while your towers shoot them. Drag a wall across the road on the left.",
         hint="Click the Wooden wall button, then drag across the road.",
         passes={"trigger": "wallEdges", "kind": "palisade", "count": 4}, adds=["bar:palisade", "wall:palisade", "select:palisade"]),
    dict(id="gate", icon="Buildings/gate", mission="5. Walls and further out",
         text="Your hero and your belts still need a way out. Click a piece of the wall, then Make gate: your people and your belts pass, monsters do not.",
         hint="Click a wall piece, then Make gate on its card.",
         passes={"trigger": "wallEdges", "kind": "gate", "count": 1}, adds=["card:makegate"]),
    dict(id="walkOut", icon="Units/hero", mission="5. Walls and further out",
         text="You can only build near your fire or near your hero. To build further out, walk your hero there. Take him through the gate, up the road.",
         hint="Right click the road beyond the gate.", helper={"kind": "arrowToPlace", "place": "ahead"},
         passes={"trigger": "heroNear", "place": "ahead"}, adds=[]),
    dict(id="towerAhead", icon="Buildings/arrow_tower", mission="5. Walls and further out",
         text="A tower out ahead hits the monsters long before they reach your wall. Build an Arrow tower out here, on the high ground beside the road.",
         hint="Pick the Arrow tower: green on the ground is the road it reaches. Pick a spot on the high ground.", helper={"kind": "coverRoad", "place": "ahead"},
         passes={"trigger": "towerCovers", "kind": "arrow_tower", "count": 3}, adds=[]),
    dict(id="feedAhead", icon="Items/wood", mission="5. Walls and further out",
         text="Feed it with a long belt: a junction on a wood belt, then a belt to the tower. A belt passes through a gate, never through a wall.",
         hint="Draw the belt through the gate.", demo="belt", demoTo="arrow_tower",
         passes={"trigger": "towerHolding", "kind": "arrow_tower", "item": "wood", "count": 3}, adds=[]),
    # 6. Bigger fire, stone, arrows
    dict(id="grow", icon="Buildings/hearthfire", mission="6. Bigger fire, stone, arrows",
         text="Your fire has levels. A bigger fire opens new buildings. Click the fire, then Grow. It pays from your pile.",
         hint="Click the fire, then the Grow button.", helper={"kind": "arrowToCore"},
         passes={"trigger": "coreLevel", "count": 2}, adds=["core:grow", "select:hearthfire"] + EVERYTHING),
    dict(id="mine", icon="Buildings/mine", mission="6. Bigger fire, stone, arrows",
         text="Stone is your second resource. A {mine} digs it out of grey rock. Build one on a gold spot, beside the rocks.",
         hint="Click the Mine button, then a gold spot.", spots="mine",
         passes={"trigger": "buildingPlaced", "kind": "mine", "count": 1}, adds=build("mine") + ["select:mine"]),
    dict(id="mason", icon="Buildings/mason", mission="6. Bigger fire, stone, arrows",
         text="A {mason} cuts 2 stone into 1 block. Blocks build the strong things: stone walls and stone towers. Build one on a gold spot.",
         hint="Click the Mason button, then a gold spot.", spots="mason",
         passes={"trigger": "buildingPlaced", "kind": "mason", "count": 1}, adds=build("mason") + ["select:mason"]),
    dict(id="stoneIn", icon="Items/stone", mission="6. Bigger fire, stone, arrows",
         text="Same as the sawmill: draw a belt from the mine into a red arrow of the mason.",
         hint="Press on the mine, drag to a red arrow, let go.", demo="belt", look="mine", demoTo="mason",
         passes={"trigger": "itemsMade", "kind": "mason", "item": "block", "count": 1}, adds=[]),
    dict(id="blocks", icon="Items/block", mission="6. Bigger fire, stone, arrows",
         text="Draw a belt from the mason's blue arrow to the fire. The blocks wait in your pile for later.",
         hint="Press on the blue arrow, drag to the fire, let go.", demo="belt", look="mason", demoTo="hearthfire",
         passes={"trigger": "itemsArrived", "kind": "hearthfire", "item": "block", "count": 2}, adds=[]),
    dict(id="elevator", icon="Buildings/belt_elevator", mission="6. Bigger fire, stone, arrows",
         text="Belts can climb. Drag a belt across a cliff edge, from low ground to high ground: a {belt_elevator} appears on the edge by itself and carries the things up. Try it on the raised ground on the right of the fire, then press Next.",
         hint="Drag a belt from beside the fire up onto the raised ground on the right.",
         helper={"kind": "arrowToPlace", "place": "rightCliff"}, button="Next", passes={"trigger": "buttonPressed", "button": "Next"}, adds=[]),   # the elevator is laid by a belt, never from the bar: no build check fits, Next when tried
    dict(id="maker", icon="Buildings/combiner", mission="6. Bigger fire, stone, arrows",
         text="Wood arrows are weak. The {combiner} turns 3 wood and 1 stone into 3 stone arrows. A stone arrow hits 3 times harder. Build one on a gold spot.",
         hint="Click the Arrow maker button, then a gold spot.", spots="combiner",
         passes={"trigger": "buildingPlaced", "kind": "combiner", "count": 1}, adds=build("combiner") + ["select:combiner"]),
    dict(id="makerStone", icon="Items/stone", mission="6. Bigger fire, stone, arrows",
         text="The arrow maker needs its own stone. Build a second Mine and draw a belt from it into a red arrow of the arrow maker.",
         hint="A mine beside grey rocks, with room for its belt to reach the arrow maker, then a belt to a red arrow.", helper={"kind": "arrowToBar", "building": "mine"},   # FTT-521: the gold spots check placing, not a belt's way in
         passes={"trigger": "itemsArrived", "kind": "combiner", "item": "stone", "count": 1}, adds=[]),
    dict(id="makerWood", icon="Items/wood", mission="6. Bigger fire, stone, arrows",
         text="It needs wood too. Put a junction on a wood belt and draw a belt into another red arrow of the arrow maker.",
         hint="A junction on a wood belt, then a belt to a red arrow.",
         passes={"trigger": "itemsMade", "kind": "combiner", "item": "stone_arrow", "count": 3}, adds=[]),
    dict(id="ammo", icon="Items/stone_arrow", mission="6. Bigger fire, stone, arrows",
         text="Draw a belt from the arrow maker's blue arrow to an Arrow tower. A tower always shoots its best ammo first. Click the tower: its card shows the damage, 4 with wood, 12 with stone arrows.",
         hint="Press on the blue arrow, drag to the tower, let go.", demo="belt", look="combiner", demoTo="arrow_tower",
         passes={"trigger": "ammoChanged", "kind": "arrow_tower"}, adds=[]),
    # his words 30 Nov: "Let them the 3 first time decide when the night comes once they reached the arrow ammo in a turret. After that, the
    # normal night picks up. Start from normal game night 2"
    dict(id="night1Ready", icon="Enemies/runner", mission="7. Your first nights",
         text="Until now it was always day. Monsters are strongest at night. Check your base: every light green, every tower fed. Press Ready to let the first night fall.",
         hint="Click anything amber or red and read its card.", passes={"trigger": "buttonPressed", "button": "Ready"}, button="Ready", adds=[],
         night={"enemy": "runner", "count": 12, "groups": 2, "secondsApart": 10, "from": "west", "text": "Night. Runners come from the left."}),
    dict(id="night1", icon="Enemies/runner", mission="7. Your first nights",
         text="Night. Your towers shoot by themselves. Your hero can help.", hint="Walk the hero near them to help.",
         passes={"trigger": "enemiesDead"}, adds=[], dawn="Dawn. The first night is behind you."),
    dict(id="store", icon="Buildings/storehouse", mission="7. Your first nights",
         text="Big waves empty a tower fast. A Storehouse keeps a stock of one thing. Fill one with stone arrows during the day: it fills slowly, and a belt out of it feeds your towers when the big wave comes.",
         hint="Build a Storehouse, then a belt of stone arrows into it.", spots="storehouse",
         passes={"trigger": "itemsArrived", "kind": "storehouse", "item": "stone_arrow", "count": 3}, adds=[]),   # FTT-521: 6 took up to 106 s
    dict(id="night2Ready", icon="Enemies/scamp", mission="7. Your first nights",
         text="The second night brings a swarm. This is what the Volley tower is for. Press Ready when your base is set.",
         hint="Press Ready when you are set.", passes={"trigger": "buttonPressed", "button": "Ready"}, button="Ready", adds=[],
         night={"enemy": "scamp", "count": 24, "groups": 3, "secondsApart": 8, "from": "west", "text": "A swarm of scamps."}),
    dict(id="night2", icon="Enemies/scamp", mission="7. Your first nights",
         text="A swarm. Take the axe with Tab if some get through.", hint="Walk the hero near them to help.",
         passes={"trigger": "enemiesDead"}, adds=[], dawn="Dawn. The swarm is gone."),
    # his words 30 Nov: "explain that winter wood is rare so introduce unloader to use what we've saved during the summer", then "Winter: not in a
    # storehouse, in the main": what reached the fire is in its pile; an unloader against the fire puts it back on a belt (rules 164).
    dict(id="unloader", icon="Buildings/unloader", mission="7. Your first nights",
         text="In winter the trees give very little wood. Everything you brought to the fire in summer is still in its pile. An Unloader beside your storehouse takes wood from that pile and puts it on a belt: your towers eat what you saved.",
         hint="Build the Unloader on a gold spot touching a storehouse, click it, pick wood, then a belt to a tower.", spots="unloader",
         passes={"trigger": "buildingPlaced", "kind": "unloader", "count": 1}, adds=[]),   # FTT-521: the tower's wood passed it with no unloader
    dict(id="night3Ready", icon="Enemies/husk", mission="7. Your first nights",
         text="The third night brings armour. The ballista and your stone arrows do the work. Press Ready when your base is set.",
         hint="Press Ready when you are set.", passes={"trigger": "buttonPressed", "button": "Ready"}, button="Ready", adds=[],
         night={"enemy": "husk", "count": 4, "groups": 4, "secondsApart": 10, "from": "west", "text": "Armour comes."}),
    dict(id="night3", icon="Enemies/husk", mission="7. Your first nights",
         text="Armour. Watch the tower on stone arrows: it hurts them, wood does not.", hint="Walk the hero near them to help.",
         passes={"trigger": "enemiesDead"}, adds=[], dawn="Dawn. You held three nights."),
    dict(id="free", icon="Buildings/hearthfire", mission="7. Your first nights",
         text="You know how to gather, build, link, feed and defend. From now on the nights come by themselves, as in the real abbey, starting with its night 2. Build what you like.",
         hint="Press Play to go on.", passes={"trigger": "buttonPressed", "button": "Play"}, button="Play", adds=[], free=2),

]

KEYS = ("icon", "text", "mission", "spots", "spotsNear", "demo", "look", "demoTo", "button")

# 30 Nov (his words: "everytime you mention a resources, I want to see the logo. Everytime the text mention a building, same thing (It
# should show the icon + shortcut"): the first time a step's words name a building or a thing, the name becomes its {id}, which the
# screen draws as the icon, the name and, for a building, its keys. Longest names first; a name already in braces is left alone.
NAMES = [("Arrow maker", "combiner"), ("Arrow tower", "arrow_tower"), ("Ballista mast", "ballista_mast"), ("Volley tower", "volley_tower"),
         ("Lumber camp", "lumber_camp"), ("Overflow belt", "belt_overflow"), ("stone arrows", "stone_arrow"), ("Storehouse", "storehouse"),
         ("Unloader", "unloader"), ("Junction", "belt_junction"), ("Sawmill", "sawmill"), ("Mason", "mason"), ("Mine", "mine"),
         ("Hearthfire", "hearthfire"), ("planks", "plank"), ("plank", "plank"), ("blocks", "block"), ("block", "block"),
         ("stone", "stone"), ("wood", "wood"), ("Wood", "wood"), ("belt", "belt")]


def icons(text):
    import re
    seen = set()
    for name, kid in NAMES:
        if kid in seen or "{" + kid + "}" in text:
            seen.add(kid)
            continue
        m = re.search(r"(?<![{\w])" + re.escape(name) + r"(?![\w}])", text)
        if m:
            text = text[:m.start()] + "{" + kid + "}" + text[m.end():]
            seen.add(kid)
    return text


def pointer(s):
    """Where the step's arrow points when the row names none: the bar button it brings in, else the building it feeds, else the fire."""
    bar = next((a[4:] for a in s["adds"] if a.startswith("bar:")), None)
    if s.get("spots") or bar:
        return {"kind": "arrowToBar", "building": s.get("spots") or bar}
    if s.get("demoTo") and s["demoTo"] != "hearthfire":
        return {"kind": "arrowToBuilding", "building": s["demoTo"]}
    if s["passes"]["trigger"] == "enemiesDead":
        return {"kind": "arrowToEnemy"}
    return {"kind": "arrowToCore"}


def steps():
    allow, out = [], []
    for s in STEPS:
        allow = allow + [a for a in s["adds"] if a not in allow]
        row = {"id": s["id"]}
        row.update({k: s[k] for k in KEYS if k in s})
        row["text"] = icons(s["text"])
        row["pass"] = s["passes"]
        helper = dict(s.get("helper") or pointer(s))
        helper["text"] = icons(s["hint"])
        row["helper"] = helper
        if "wave" in s:
            row["then"] = dict({"do": "wave"}, **s["wave"])
        elif "night" in s:
            row["then"] = dict({"do": "night"}, **s["night"])
        elif "dawn" in s:
            row["then"] = {"do": "dawn", "text": s["dawn"]}
        elif s.get("free"):
            row["then"] = {"do": "freePlay", "count": s["free"]}
        elif s.get("last"):
            row["then"] = {"do": "openRealGame"}
        else:
            row["then"] = {"do": "next"}
        if s["passes"]["trigger"] == "buttonPressed":
            row["doneSeconds"] = 0   # 1 Dec (his words: "When i press ready it takes few seconds ... directly accept the call"): a button acts at once
        row["allow"] = list(allow)
        out.append(row)
    return out


def game():
    return {"id": "tutorial", "name": "Tutorial", "map": "abbey-tutorial", "textMax": 320, "standalone": True, "ring": 2, "sightTiles": 40,
            "startPile": {"wood": 150},
            # 30 Nov (FTT-521, the tutorial bot: the grow waited 80 to 100 s on every seed, about 5 minutes for a player who only follows the
            # steps): the pile never drops under the fire's level 2 price, so the grow is never a wait.
            "pileFloor": {"wood": 200, "plank": 50},
            "alwaysAllow": ["hero:move"],
            "clock": {"dayWaitsForThePlayer": True, "nightMaxSeconds": 240, "dawnSeconds": 3},
            "rules": {"coreCanDie": False, "heroRespawnSeconds": 3, "wavesFromFile": False, "stallSeconds": 20},
            # 1 Dec (his words: "always have a button next ... sometimes I pass the thing but the game don't notice"): every step without a
            # button of its own shows Next, which skips it.
            "skipButton": "Next",
            "places": PLACES, "steps": steps(), "stepShowSeconds": 3}


def main():
    path = os.path.join(HERE, "tutorial.json")
    t = json.load(open(path))
    t["games"] = [game()] + [g for g in t["games"] if g.get("id") != "tutorial"]   # first: the guided chapters keep their order after it
    t["start"] = "tutorial"
    with open(path, "w") as f:
        json.dump(t, f, indent=1)
        f.write("\n")
    print(f"tutorial: {len(STEPS)} steps written into content/tutorial.json, start game tutorial")


if __name__ == "__main__":
    main()
