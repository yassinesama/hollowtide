#!/usr/bin/env python3
"""Prints docs/tutorial-steps.html (card FTT-520): the tutorial map's steps and words, for review.
Usage: python3 -I tutorial_page.py <repo root> <icon scratch folder> > page.html
The data is the STEPS list below; numbers were read from content/*.json on 30 Nov."""
import base64, html, os, subprocess, sys

ROOT, SCRATCH = sys.argv[1], sys.argv[2]
ICONS = os.path.join(ROOT, "unity/Assets/Hollowtide/UI/Resources/Icons")
_cache = {}


def icon(path, cls="ic", alt=""):
    if path not in _cache:
        src = os.path.join(ICONS, path + ".png")
        out = os.path.join(SCRATCH, path.replace("/", "_") + ".png")
        subprocess.run(["sips", "-Z", "64", src, "--out", out], check=True, capture_output=True)
        _cache[path] = base64.b64encode(open(out, "rb").read()).decode()
    return '<img class="%s" alt="%s" src="data:image/png;base64,%s">' % (cls, html.escape(alt), _cache[path])


def tip(shown, pop, cls=""):
    return '<span class="tip %s" tabindex="0">%s<span class="pop">%s</span></span>' % (cls, shown, pop)


import json
_rows = json.load(open(os.path.join(ROOT, "content/enemies.json")))
# monsters used: icon, name, life, all read from the monster's own row; the dot takes the row's colour and size
E = {k: ("Enemies/" + k, _rows[k]["displayName"], int(_rows[k]["hp"])) for k in ("runner", "runner_baby", "scamp", "husk")}


def dot(k):
    d = round(14 * _rows[k]["size"])
    return '<i class="dot" style="background:%s;width:%dpx;height:%dpx"></i>' % (_rows[k]["colour"], d, d)

CHAPTERS = [
    ("1", "Wood", "#4f8a3c", "Look, walk, chop, camp, belt, planks, and the hero's two weapons."),
    ("2", "Two arrow towers", "#2f6fb5", "Build a tower, feed it by belt, hold a first small wave."),
    ("3", "The ballista", "#8a57c4", "A heavy tower for armoured monsters that arrows cannot hurt."),
    ("4", "The volley", "#1f8f8f", "A tower that rains arrows on a crowd."),
    ("5", "Bigger fire, stone, arrows", "#7c838c", "Grow the fire, dig stone, make blocks and stone arrows."),
    ("6", "The night", "#b5832a", "Ready, then the first night: three waves."),
]

# check kinds: (words, existing check name or None when it must be written)
def S(ch, title, ic, say, hint, do, check, checkname, opens, cost=None, wave=None, added=None, more=None):
    return dict(ch=ch, title=title, ic=ic, say=say, hint=hint, do=do, check=check, checkname=checkname,
                opens=opens, cost=cost, wave=wave, added=added, more=more)


def W(enemy, count, groups, apart, why, ready="Ready"):
    return dict(enemy=enemy, count=count, groups=groups, apart=apart, why=why, ready=ready)


STEPS = [
    # chapter 1
    S("1", "Look around", "Controls/eye",
      "This is your abbey. The fire in the middle is your Hearthfire. If monsters put it out, you lose. Have a look around.",
      "Move the view with W A S D, the arrow keys, or the cursor at the edge of the screen.",
      "Move the view", "The view moved for 2 seconds", None, "Walking the hero",
      more="Nothing can be built or clicked yet. The player only looks."),
    S("1", "Walk", "Units/hero",
      "This is your hero. He is the only one you move by hand. Send him to the marked stones.",
      "Right click the ground to walk there.",
      "Walk the hero to the marked stones", "The hero stands on the stones", "heroNear", "Chopping trees"),
    S("1", "Chop wood by hand", "Items/wood",
      "Wood pays for everything you build. Your hero can chop it himself. He carries up to 10 on his back.",
      "Right click a tree.",
      "Chop a tree", "The hero carries 5 wood", "heroCarrying", "Unloading at the fire",
      more="By hand he chops 1 wood every half second and carries 10 at most (hero.json: gatherSecondsPerItem 0.5, stackMax 10)."),
    S("1", "Bring it home", "Buildings/hearthfire",
      "Carry the wood to the fire. What reaches the fire goes in your pile. You build with your pile.",
      "Right click the fire.",
      "Unload at the fire", "5 wood handed to the fire", "handedToCore", "Lumber camp",
      more="The pile is the stock shown at the top of the screen. Every price is paid from it."),
    S("1", "Lumber camp", "Buildings/lumber_camp",
      "Chopping by hand is slow. A Lumber camp cuts trees by itself: 1 wood every second. Build one on the gold spot, beside the trees.",
      "Click the Lumber camp button, then the gold spot.",
      "Build 1 Lumber camp", "1 Lumber camp stands", "buildingPlaced", "Belt", cost="45 wood",
      more="Only the Lumber camp button is lit. Every other button stays locked."),
    S("1", "Belt", "Buildings/belt",
      "The camp has wood but no way to send it. A Belt carries things from one place to another. Draw one from the camp to the fire.",
      "Press on the camp, drag to the fire, let go.",
      "Link the camp to the fire", "10 wood reached the fire by belt", "itemsArrived", "Clicking a building", cost="1 wood per 4 tiles",
      more="A gold ghost belt shows the way, as in the current guided chapters."),
    S("1", "Read the light", "Buildings/lumber_camp",
      "Every building has a light. Green works. Amber is slow. Red is stopped. Click the camp: its card tells you why.",
      "Click the Lumber camp itself.",
      "Click the camp", "The camp is selected", "selected", "Sawmill",
      more="This is the habit for the whole game: when something looks wrong, click it and read its card."),
    S("1", "Sawmill", "Buildings/sawmill",
      "Wood alone is not enough. A Sawmill cuts 2 wood into 1 plank. Strong towers and a bigger fire cost planks. Build one on the gold spot.",
      "Click the Sawmill button, then the gold spot.",
      "Build 1 Sawmill", "1 Sawmill stands", "buildingPlaced", "A second Lumber camp", cost="45 wood",
      more="2 wood in, 1 plank out, every 2 seconds."),
    S("1", "A second camp", "Buildings/lumber_camp",
      "The sawmill's light is red. Click it: it has no wood. Give it its own camp. Build a second Lumber camp on the gold spot.",
      "Click the Lumber camp button, then the gold spot.",
      "Build a 2nd Lumber camp", "2 Lumber camps stand", "buildingPlaced", "Belt", cost="45 wood",
      more="The red light here is on purpose: the player sees the lesson of the step before at work."),
    S("1", "Wood into the sawmill", "Items/plank",
      "Draw a belt from the new camp into a red arrow of the sawmill. On every building, red arrows go in and blue arrows come out.",
      "Press on the camp, drag to a red arrow, let go.",
      "Link camp 2 to the sawmill", "The sawmill made 3 planks", "itemsMade", "Belt out of the sawmill"),
    S("1", "Planks to the fire", "Items/plank",
      "The sawmill holds 10 planks, then it stops. Send them home: draw a belt from its blue arrow to the fire.",
      "Press on the blue arrow, drag to the fire, let go.",
      "Link the sawmill to the fire", "3 planks reached the fire", "itemsArrived", "The Ready button",
      more="Now everything is linked: camp 1 to the fire, camp 2 to the sawmill, the sawmill to the fire."),
    S("1", "The hero's bow", "Units/hero",
      "Monsters come out of a rift, a crack in the ground at the edge of the map. Your hero fights too. His bow shoots by itself at anything close. Press Ready: one Runner will come.",
      "Walk near the Runner. The hero shoots by himself.",
      "Press Ready, then kill the Runner", "The Runner is dead", "enemiesDead", "Changing weapon",
      wave=W("runner", 1, 1, 0, "One plain Runner, 60 life. The bow does 20 a shot, so 3 arrows, about 2 seconds."),
      more="If the hero falls he is back at the fire after 3 seconds, as in the current guided chapters."),
    S("1", "The hero's axe", "Units/hero_sword",
      "The bow hits one monster at a time. For a crowd, press Tab to take the axe: one swing hits everything in front of him. Take the axe, then press Ready.",
      "Press Tab. Then walk into the crowd.",
      "Take the axe, press Ready, kill all 4", "The axe is in hand, then all 4 are dead", "heroWeapon, then enemiesDead", "Arrow tower",
      wave=W("runner_baby", 4, 1, 0, "Four Baby runners in one pack, 20 life each. One axe swing does 38 to all in front, so one swing can drop the pack.")),
    # chapter 2
    S("2", "Arrow tower", "Buildings/arrow_tower",
      "Your hero cannot be everywhere. A tower guards a spot day and night. The Arrow tower is cheap and shoots far. Build one where the green on the ground touches the road.",
      "Pick the Arrow tower: green on the ground is the road it reaches.",
      "Build 1 Arrow tower that reaches the road", "1 Arrow tower reaches the road", "towerCovers", "Feeding it by hand", cost="80 wood",
      more="It reaches 20 tiles, the longest of the three towers taught here."),
    S("2", "Feed it by hand", "Units/hero",
      "The tower is empty. A tower shoots only what you feed it. Chop some wood and carry it to the tower. The fire takes wood into your pile. A tower takes wood as ammo: 1 wood makes 3 arrows.",
      "Right click a tree, then right click the tower.",
      "Carry wood to the tower by hand", "The tower holds 5 wood", "towerHolding", "Junction",
      added="His note of 30 Nov: the hero should once carry wood to the fire or to a tower, so the player knows he can. Steps 1.3 and 1.4 do the fire; this step does the tower.",
      more="The hero unloads into any building that accepts what he carries. Handy in a real night when a tower runs dry and no belt reaches it."),
    S("2", "Junction", "Buildings/belt_junction",
      "Carrying by hand works, but the tower will run dry while you are busy. A belt feeds it for you. One belt can serve two places: put a Junction on the belt that goes to the fire.",
      "Click the Junction button, then a tile of the belt.",
      "Put 1 Junction on the fire's belt", "1 Junction sits on a belt", "buildingPlaced", "Belts out of a junction", cost="2 wood",
      more="A junction takes belts in on any side and shares what arrives fairly between the belts going out."),
    S("2", "Feed the tower", "Items/wood",
      "Draw a belt from the junction to the tower. The junction shares the wood: half to the fire, half to the tower. 1 wood makes 3 arrows.",
      "Press on the junction, drag to the tower, let go.",
      "Link the junction to the tower", "The tower holds wood", "towerHolding", "A second Arrow tower",
      more="A wood arrow does 4 damage. The tower shoots 3 arrows every 2 seconds and keeps 10 wood in store."),
    S("2", "Second tower", "Buildings/arrow_tower",
      "Two towers shoot twice as fast as one. Build a second Arrow tower and feed it the same way: a junction, then a belt.",
      "Tower first, then a junction on a wood belt, then a belt to the tower.",
      "Build and feed a 2nd Arrow tower", "2 Arrow towers hold wood", "towerHolding", "The Ready button", cost="82 wood",
      more="The same three moves as before, this time without being held by the hand. The ghost belt still shows if the player waits."),
    S("2", "First wave", "Enemies/runner_baby",
      "Small monsters are coming to put out your fire. Your towers shoot by themselves. When you are ready, press Ready.",
      "Watch the towers. Your hero can help.",
      "Press Ready, hold the wave", "All 6 are dead", "enemiesDead", "Ballista mast",
      wave=W("runner_baby", 6, 2, 10, "Baby runner: the weakest monster in the game, 20 life and no armour. A wood arrow does 4, so 5 arrows kill one. Two packs of 3, 10 seconds apart, so the player watches the towers win twice.")),
    # chapter 3
    S("3", "Ballista mast", "Buildings/ballista_mast",
      "Some monsters wear armour. A wood arrow does only 1 damage to them. The Ballista mast shoots one heavy bolt every 3 seconds. One bolt hits as hard as 17 wood arrows. It reaches half as far as an Arrow tower, so build it close to the road.",
      "Pick the Ballista mast: green on the ground is the road it reaches.",
      "Build 1 Ballista mast that reaches the road", "1 Ballista mast reaches the road", "towerCovers", "Nothing new", cost="90 wood, 8 planks",
      more="Bolt 70 damage, wood arrow 4. Reach 10 tiles against 20. First building that costs planks: this is why the sawmill came first."),
    S("3", "Feed the ballista", "Items/wood",
      "Feed it like the others: a junction, then a belt. 1 wood makes 1 bolt. It keeps 6.",
      "A junction on a wood belt, then a belt to the mast.",
      "Link wood to the ballista", "The ballista holds wood", "towerHolding", "The Ready button", cost="2 wood"),
    S("3", "Armoured wave", "Enemies/husk",
      "Armoured husks are coming. They are slow and tough. Watch: arrows bounce off them, the ballista brings them down. Press Ready.",
      "Click a husk to see its life. Your hero's bow hurts them too.",
      "Press Ready, hold the wave", "All 3 are dead", "enemiesDead", "Volley tower",
      wave=W("husk", 3, 3, 12, "Armoured husk: armour 3, 300 life, the slowest walker (1.5 tiles a second). Armour takes 3 off every plain hit, so a wood arrow (4) does 1: 300 arrows for one husk. A bolt does about 134 to it, so 3 bolts. They come one at a time, 12 seconds apart, so one ballista keeps up.")),
    # chapter 4
    S("4", "Volley tower", "Buildings/volley_tower",
      "A crowd is too many for single arrows. The Volley tower rains 12 arrows at once on the thickest part of a crowd. It is weak against one big monster. Build one close to the road.",
      "Pick the Volley tower: green on the ground is the road it reaches.",
      "Build 1 Volley tower that reaches the road", "1 Volley tower reaches the road", "towerCovers", "Nothing new", cost="95 wood, 8 planks",
      more="Reach 11 tiles. One volley every 2.5 seconds. It cannot hit flyers; none come in this tutorial."),
    S("4", "Feed the volley", "Items/wood",
      "A junction, then a belt. 1 wood makes 2 volleys.",
      "A junction on a wood belt, then a belt to the tower.",
      "Link wood to the Volley tower", "The Volley tower holds wood", "towerHolding", "The Ready button", cost="2 wood"),
    S("4", "The swarm", "Enemies/scamp",
      "Scamps are coming, a lot of them. Each one is weak. Together they are dangerous. Watch the rain of arrows. Press Ready.",
      "Take the axe with Tab if some get through.",
      "Press Ready, hold the wave", "All 30 are dead", "enemiesDead", "Growing the fire",
      wave=W("scamp", 30, 3, 8, "Scamp: the small quick runner made for swarms, 40 life, no armour. They run in tight packs, so one volley lands on many at once, which single arrows cannot do. Three packs of 10, 8 seconds apart. The other choice is the Baby runner (20 life); it is already used in chapter 2, so the Scamp shows a new face.")),
    # chapter 5
    S("5", "Grow the fire", "Buildings/hearthfire",
      "Your fire has levels. A bigger fire opens new buildings. Level 2 costs 200 wood and 50 planks from your pile. Click the fire, then Grow.",
      "Click the fire, then the Grow button.",
      "Grow the fire to level 2", "The fire is level 2", "coreLevel", "Mine", cost="200 wood, 50 planks",
      more="Level 2 opens the Mine, the Mason and the Arrow maker in the real game. Here they light up one at a time."),
    S("5", "Mine", "Buildings/mine",
      "Stone is your second resource. A Mine digs it out of grey rock: 1 stone every 6 seconds. Build one on the gold spot, on the rocks.",
      "Click the Mine button, then the gold spot.",
      "Build 1 Mine", "1 Mine stands", "buildingPlaced", "Mason", cost="35 wood, 5 planks"),
    S("5", "Mason", "Buildings/mason",
      "A Mason cuts 2 stone into 1 block. Blocks build the strong things: stone walls and stone towers. Build one on the gold spot.",
      "Click the Mason button, then the gold spot.",
      "Build 1 Mason", "1 Mason stands", "buildingPlaced", "Belt", cost="60 wood, 5 planks"),
    S("5", "Stone into the mason", "Items/stone",
      "Same as the sawmill: draw a belt from the mine into a red arrow of the mason.",
      "Press on the mine, drag to a red arrow, let go.",
      "Link the mine to the mason", "The mason made 1 block", "itemsMade", "Belt out of the mason",
      more="A block takes 2 stone, so about 12 seconds with one mine."),
    S("5", "Blocks to the fire", "Items/block",
      "Draw a belt from the mason's blue arrow to the fire. The blocks wait in your pile for later.",
      "Press on the blue arrow, drag to the fire, let go.",
      "Link the mason to the fire", "2 blocks reached the fire", "itemsArrived", "Arrow maker"),
    S("5", "Arrow maker", "Buildings/combiner",
      "Wood arrows are weak. The Arrow maker turns 3 wood and 1 stone into 3 stone arrows. A stone arrow hits 3 times harder. Build one on the gold spot.",
      "Click the Arrow maker button, then the gold spot.",
      "Build 1 Arrow maker", "1 Arrow maker stands", "buildingPlaced", "A second Mine", cost="60 wood, 10 planks",
      more="Wood arrow 4 damage, stone arrow 12."),
    S("5", "Stone for the arrows", "Buildings/mine",
      "The arrow maker needs its own stone. Build a second Mine and draw a belt from it into a red arrow of the arrow maker.",
      "Mine on the gold spot, then a belt to a red arrow.",
      "Build a 2nd Mine and link it", "Stone reached the arrow maker", "itemsArrived", "Nothing new", cost="35 wood, 5 planks",
      added="His words name one mine. One mine gives 1 stone every 6 seconds and the mason alone eats 2 a block, so the arrow maker would starve. A second mine is simpler for a beginner than splitting one belt, and it is the same move as the second lumber camp."),
    S("5", "Wood for the arrows", "Items/wood",
      "It needs wood too. Put a junction on a wood belt and draw a belt into another red arrow of the arrow maker.",
      "A junction on a wood belt, then a belt to a red arrow.",
      "Link wood to the arrow maker", "The arrow maker made 3 stone arrows", "itemsMade", "Belt out of the arrow maker", cost="2 wood"),
    S("5", "Better arrows in the tower", "Items/stone_arrow",
      "Draw a belt from the arrow maker's blue arrow to an Arrow tower. A tower always shoots its best ammo first. Click the tower: its card shows the damage. 4 with wood, 12 with stone arrows.",
      "Press on the blue arrow, drag to the tower, let go.",
      "Feed stone arrows to 1 Arrow tower", "An Arrow tower now shoots stone arrows", "ammoChanged", "The Ready button",
      more="The second Arrow tower stays on wood on purpose: in the last wave the player sees the difference between the two."),
    # chapter 6
    S("6", "Check your base", "Controls/sun",
      "Until now it was always day. Monsters are strongest at night. Walk around your base first: every light green, every tower fed. Then press Ready to let the night fall.",
      "Click anything amber or red and read its card.",
      "Check the base, press Ready", "Ready pressed", "buttonPressed", "The night",
      more="The day never ends by itself. The night starts only on this button."),
    S("6", "Night: runners", "Enemies/runner",
      "Night. Runners come first. Your towers shoot by themselves. Your hero can help.",
      "Walk the hero near them to help.",
      "Hold the wave", "All 12 are dead", "enemiesDead", "Next wave",
      wave=W("runner", 12, 2, 10, "Plain Runners, 60 life, the game's everyday monster. Two packs of 6, 10 seconds apart. No button here: the night began on Ready.", ready=None)),
    S("6", "Night: the swarm", "Enemies/scamp",
      "A swarm. This is what the Volley tower is for.",
      "Take the axe with Tab if some get through.",
      "Hold the wave", "All 24 are dead", "enemiesDead", "Next wave",
      wave=W("scamp", 24, 3, 8, "The crowd from chapter 4 again: three packs of 8 Scamps, 8 seconds apart.", ready=None)),
    S("6", "Night: armour", "Enemies/husk",
      "Armour. The ballista and your stone arrows do the work.",
      "Watch the two Arrow towers: the one on stone arrows hurts them, the other does not.",
      "Hold the wave", "All 4 are dead", "enemiesDead", "Dawn",
      wave=W("husk", 4, 4, 10, "Four Armoured husks, one every 10 seconds. A stone arrow does 12, less 3 of armour, so 9 a hit against 1 for wood: the reason to make stone arrows, seen with the eyes.", ready=None)),
    S("6", "Dawn", "Controls/moon",
      "Dawn. Your fire still burns. You know how to gather, build, link, feed and defend. The real abbey is waiting.",
      "",
      "Press Play", "Play pressed", "buttonPressed", "The real game",
      more="Play opens the real abbey map, as the last guided chapter does today."),
]

QUESTIONS = [
    ("Which tank for the ballista?", ["Armoured husk", "Shield giant"],
     "Works today with the game as it is.",
     "You said tanks only the ballista can reach. Armoured husk (my pick): wood arrows do 1 damage to it, the ballista kills it in 3 bolts; it works with today's rules. Shield giant: truly ONLY the ballista hurts it, because its blue dome stops arrows, but it has 1800 life, 13 bolts, about 40 seconds for one ballista. It would need a weaker tutorial copy, which is new work."),
    ("Top up the pile so nobody waits?", ["Yes", "No"],
     "A step never starts with too little to pay for it.",
     "Yes (my pick): when a step opens and the pile is short of its price, the tutorial fills the gap, the way the current guided chapters do. Example: the fire asks 50 planks and the player has 38, so 12 are given. No: the player waits for the camps and the sawmill, about 2 seconds a plank."),
    ("Can the fire die in the tutorial?", ["No", "Yes"],
     "A lost fire would send a beginner back to step 1.",
     "No (my pick): monsters can hurt buildings but the fire cannot go out, as in the current guided chapters. Yes: a real loss is possible and the player starts the chapter again."),
    ("Add walls and a gate?", ["Leave out", "Add"],
     "You did not name them. They add 2 steps.",
     "Leave out (my pick): the tutorial stays on your list. Add: 2 steps before the first wave (drag a wooden wall across the road, then make a gate in it), words already written in the current guided chapter."),
    ("What happens to the 3 guided chapters?", ["Keep both", "Replace"],
     "Keep them until you have played this one.",
     "Today the menu has three guided chapters (the hero, wood and towers, stone and arrows). Keep both (my pick): the new tutorial is added beside them and you choose after playing it. Replace: the three leave the menu as soon as this one is built."),
]

NEW_WORK = [
    ("The tutorial map", "A copy of the abbey with gold spots for each building, grey rocks near the fire, and one road from the south rift."),
    ("The progress bar", "The bar at the top of this page, in the game: chapters, one dot per step, the finished ones clickable to read again. New screen piece."),
    ("Ready before a wave", "The button exists (Next, Play); a step that waits for Ready then sends a wave by day is the same machinery."),
    ("The view moved", "Step 1.1 needs a new check: nothing in the rules reads the camera today."),
    ("Everything else", "38 of the 39 steps pass with checks the rules already have (the name is in each check's tooltip)."),
]
LEFT_OUT = ["Walls, gate, repair", "Storehouse and unloader", "Barracks and soldiers", "Bats and other flyers",
            "Focus first", "Plank, stone and iron upgrades", "Digging stone by hand", "Catapult, lightning tower", "Iron, coal, copper"]


def wave_dots(w):
    per = w["count"] // w["groups"]
    packs = []
    for _ in range(w["groups"]):
        packs.append('<span class="pack">' + dot(w["enemy"]) * per + "</span>")
    return "".join(packs)


def wave_words(w):
    ic, name, life = E[w["enemy"]]
    if w["groups"] == 1:
        how = "all at once"
    elif w["count"] == w["groups"]:
        how = "one every %d s" % w["apart"]
    else:
        how = "%d packs of %d, %d s apart" % (w["groups"], w["count"] // w["groups"], w["apart"])
    return ic, name, life, how


def card(num, s, colour):
    h = ['<article class="st" id="s%s" style="border-top-color:%s">' % (num.replace(".", "-"), colour)]
    chips = ""
    if s["cost"]:
        chips += tip('<b class="chip cost">%s</b>' % s["cost"], "The price, paid from the pile. Read from content/buildings.json.")
    if s["added"]:
        chips += tip('<b class="chip ask">added by design</b>', html.escape(s["added"]))
    h.append('<div class="top"><span class="n" style="background:%s">%s</span>%s<b class="t">%s</b>%s</div>'
             % (colour, num, icon(s["ic"]), html.escape(s["title"]), ""))
    if chips:
        h.append('<div class="row" style="margin:0 0 8px">%s</div>' % chips)
    h.append('<div class="say">%s</div>' % html.escape(s["say"]))
    if s["hint"]:
        h.append('<div class="hint">%s</div>' % html.escape(s["hint"]))
    more = ('<span class="pop">%s</span>' % html.escape(s["more"])) if s["more"] else ""
    do = html.escape(s["do"])
    h.append('<div class="row"><i class="lab do">DO</i>%s</div>'
             % (tip("<span>%s</span> <u>?</u>" % do, html.escape(s["more"])) if s["more"] else do))
    if s["checkname"]:
        ck = tip("<span>%s</span>" % html.escape(s["check"]), "The rules already have this check: %s." % s["checkname"])
    else:
        ck = tip('<span>%s</span> <b class="chip new">new check</b>' % html.escape(s["check"]),
                 "Nothing in the rules reads this today. It has to be written.")
    h.append('<div class="row"><i class="lab ck">CHECK</i>%s</div>' % ck)
    w = s["wave"]
    if w:
        ic, name, life, how = wave_words(w)
        ready = '<b class="ready">Ready</b>' if w["ready"] else '<b class="auto">follows</b>'
        body = '%s%s<b class="x">%d</b><span class="wn">%s</span><span class="how">%s</span>' % (ready, icon(ic, "ic sm"), w["count"], name, how)
        h.append('<div class="row wave"><i class="lab wv">WAVE</i>%s</div>'
                 % tip(body, "%s, %d life. From the south rift. %s The counts are a first proposal: the play bot tunes them when the map exists." % (name, life, html.escape(w["why"]))))
    h.append('<div class="row"><i class="lab op">OPENS</i>%s</div>' % html.escape(s["opens"]))
    h.append("</article>")
    return "\n".join(h)


out = []
out.append("""<!doctype html>
<html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
<title>Tutorial map: steps and words</title>
<link rel="stylesheet" href="review.css">
<style>
body { margin:0; background:#14171c; color:#e6e8eb; font:16px/1.45 -apple-system, "Segoe UI", Helvetica, Arial, sans-serif; }
main { max-width:1280px; margin:0 auto; padding:18px 16px 60px; }
h1 { font-size:26px; margin:0 0 4px; } h2 { font-size:19px; margin:34px 0 10px; }
.sub { color:#aeb6c0; margin:0 0 14px; }
.state { display:inline-block; background:#5a4512; color:#f3d58a; font-weight:700; border-radius:10px; padding:2px 10px; font-size:13px; margin-left:8px; vertical-align:middle; }
.rules { display:flex; flex-wrap:wrap; gap:8px; margin:0 0 16px; }
.rule { background:#20252c; border-radius:10px; padding:7px 12px; font-weight:600; font-size:14px; display:inline-flex; align-items:center; gap:7px; }
.rule img { width:22px; height:22px; }
.bar { display:flex; gap:6px; margin:6px 0 4px; flex-wrap:wrap; }
.seg { flex:1 1 150px; border-radius:10px; padding:8px 10px 10px; text-decoration:none; color:#fff; }
.seg b { display:block; font-size:14px; margin-bottom:7px; white-space:nowrap; }
.seg .dots { display:flex; flex-wrap:wrap; gap:5px; }
.seg a.d { width:22px; height:22px; border-radius:50%; background:#14171c; color:#fff; font-size:11px; font-weight:700; display:flex; align-items:center; justify-content:center; text-decoration:none; }
.seg a.d.w { background:#b8433a; }
.barnote { color:#aeb6c0; font-size:14px; margin:0 0 6px; }
.chhead { display:flex; align-items:baseline; gap:12px; margin:36px 0 12px; padding:10px 14px; border-radius:10px; color:#fff; flex-wrap:wrap; }
.chhead .big { font-size:26px; font-weight:800; } .chhead .nm { font-size:20px; font-weight:700; } .chhead .ln { font-size:15px; opacity:.92; }
.grid { display:grid; grid-template-columns:repeat(auto-fill, minmax(330px, 1fr)); gap:12px; }
.st { background:#1d2229; border-radius:10px; border-top:5px solid #555; padding:11px 13px 12px; }
.top { display:flex; align-items:center; gap:8px; flex-wrap:wrap; margin-bottom:8px; }
.n { color:#fff; font-weight:800; font-size:13px; border-radius:8px; padding:2px 7px; }
.ic { width:34px; height:34px; object-fit:contain; } .ic.sm { width:26px; height:26px; }
.t { font-size:17px; flex:1 1 auto; }
.chip.cost { background:#3a2f1c; color:#e9c98a; } .chip.new { background:#5b2f6b; color:#f0d2fb; }
.say { background:#f1ead8; color:#1b1d21; border-radius:8px; padding:9px 11px; font-size:15.5px; font-weight:500; }
.hint { color:#c9d2dc; font-size:14px; border-left:3px solid #4b5563; padding:1px 0 1px 9px; margin:7px 0 2px; }
.row { display:flex; align-items:center; gap:8px; margin-top:7px; font-size:14.5px; flex-wrap:wrap; }
.lab { font-style:normal; font-weight:800; font-size:11px; letter-spacing:.5px; border-radius:6px; padding:2px 0; width:54px; text-align:center; flex:0 0 54px; }
.lab.do { background:#2d5fa0; color:#fff; } .lab.ck { background:#2f8f52; color:#fff; } .lab.wv { background:#b8433a; color:#fff; } .lab.op { background:#4b5563; color:#fff; }
.row u { text-decoration:none; background:#2d343d; border-radius:50%; width:17px; height:17px; display:inline-flex; align-items:center; justify-content:center; font-size:11px; font-weight:700; margin-left:5px; }
.row.wave .tip { gap:7px; flex-wrap:wrap; }
.ready { background:#2fa35a; color:#fff; border-radius:8px; padding:2px 9px; font-size:13px; } .auto { background:#3b424c; color:#d5dae0; border-radius:8px; padding:2px 9px; font-size:13px; }
.x { font-size:17px; } .wn { font-weight:600; } .how { color:#aeb6c0; font-size:13px; }
.waves { background:#1d2229; border-radius:10px; padding:10px 14px; }
.wrow { display:flex; align-items:center; gap:10px; padding:5px 0; border-bottom:1px solid #2a3038; flex-wrap:wrap; }
.wrow:last-child { border-bottom:0; }
.wrow .wl { flex:0 0 250px; display:flex; align-items:center; gap:8px; font-size:14.5px; }
.pack { display:inline-flex; flex-wrap:wrap; align-items:center; gap:3px; margin-right:14px; max-width:230px; }
.dot { width:11px; height:11px; border-radius:50%; display:inline-block; }
.key { display:flex; gap:14px; flex-wrap:wrap; font-size:13.5px; color:#c9d2dc; margin-bottom:6px; } .key span { display:inline-flex; align-items:center; gap:5px; }
.cards { display:grid; grid-template-columns:repeat(auto-fill, minmax(250px, 1fr)); gap:12px; }
.q { background:#2a2413; border:1px solid #6b5518; border-radius:10px; padding:11px 13px; display:flex; flex-direction:column; align-items:flex-start; gap:7px; }
.q .qt { font-size:16px; } .q .ql { color:#d8cfae; font-size:14px; }
.pill { display:inline-block; border-radius:10px; padding:2px 10px; background:#3b424c; font-weight:700; font-size:13px; margin-right:6px; } .pill.on { background:#2fa35a; color:#fff; }
details { background:#1d2229; border-radius:10px; padding:10px 14px; margin-top:12px; } summary { cursor:pointer; font-weight:700; }
details li { margin:5px 0; } details ul { margin:8px 0 2px; padding-left:20px; }
.lo { display:flex; flex-wrap:wrap; gap:7px; margin-top:9px; }
@media (max-width:700px) { .grid { grid-template-columns:1fr; } .wrow .wl { flex-basis:100%; } h1 { font-size:22px; } }
</style></head><body><main>
""")
out.append('<h1>Tutorial map: steps and words <span class="state">proposal, nothing built</span></h1>')
out.append('<p class="sub">39 steps in 6 chapters, on a second abbey map called Tutorial. The cream box on each card is what the player reads. Hover or tap anything underlined by a ? or coloured for the detail. 5 questions for you are <a href="#questions" style="color:#f3d58a">at the bottom</a>.</p>')
rules = [
    ("Controls/sun", "Always day", "The day never ends by itself. Night falls once, in chapter 6, when the player presses Ready."),
    ("Controls/lock", "One step at a time", "Only the button of the current step is lit. Every other building stays locked until the game has checked the step."),
    ("Enemies/runner", "Monsters only on Ready", "No monster walks before the player presses Ready. In the night of chapter 6 the three waves follow each other."),
    ("Controls/map", "Go back and reread", "Every finished step stays on the progress bar. A click on it shows its words again."),
    ("Items/wood", "Start: 150 wood", "A proposal. The real abbey starts with 110. 150 pays for the first camp, its belt, the sawmill and the second camp."),
]
out.append('<div class="rules">' + "".join(tip('<span class="rule">%s%s</span>' % (icon(i), n), p) for i, n, p in rules) + "</div>")

# progress bar
out.append('<p class="barnote">The progress bar the player sees. One dot per step, red dots send monsters. Click a dot to jump to its card.</p><div class="bar">')
numbers = []
count = {}
for s in STEPS:
    count[s["ch"]] = count.get(s["ch"], 0) + 1
    numbers.append("%s.%d" % (s["ch"], count[s["ch"]]))
for ch, name, colour, line in CHAPTERS:
    dots = ""
    for num, s in zip(numbers, STEPS):
        if s["ch"] != ch:
            continue
        dots += '<a class="d%s" href="#s%s" title="%s">%s</a>' % (" w" if s["wave"] else "", num.replace(".", "-"), html.escape(s["title"]), num.split(".")[1])
    out.append('<div class="seg" style="background:%s"><b>%s. %s</b><div class="dots">%s</div></div>' % (colour, ch, name, dots))
out.append("</div>")

for ch, name, colour, line in CHAPTERS:
    out.append('<div class="chhead" id="ch%s" style="background:%s"><span class="big">%s</span><span class="nm">%s</span><span class="ln">%s</span></div><div class="grid">' % (ch, colour, ch, name, line))
    for num, s in zip(numbers, STEPS):
        if s["ch"] == ch:
            out.append(card(num, s, colour))
    out.append("</div>")

# all waves
out.append('<h2>Every wave, side by side</h2><div class="key">' + "".join('<span>%s%s, %d life</span>' % (dot(k), E[k][1], E[k][2]) for k in ("runner_baby", "scamp", "runner", "husk")) + '<span>one dot is one monster, bigger dot is a bigger monster, a gap is a pause</span></div><div class="waves">')
for num, s in zip(numbers, STEPS):
    w = s["wave"]
    if not w:
        continue
    ic, name, life, how = wave_words(w)
    out.append('<div class="wrow"><span class="wl">%s<b>%s</b> %d %s</span>%s</div>'
               % (icon(ic, "ic sm"), num, w["count"], name, tip(wave_dots(w), "%s: %s. %s" % (html.escape(s["title"]), how, html.escape(w["why"])))))
out.append("</div>")

out.append('<h2 id="questions">5 questions for you</h2><div class="cards">')
for i, (q, opts, line, pop) in enumerate(QUESTIONS, 1):
    pills = "".join('<span class="pill%s">%s</span>' % (" on" if j == 0 else "", o) for j, o in enumerate(opts))
    out.append(tip('<span class="q"><b class="qt">%d. %s</b><span>%s</span><span class="ql">%s Green is my pick.</span></span>' % (i, html.escape(q), pills, html.escape(line)), html.escape(pop)))
out.append("</div>")

out.append("<details><summary>What would have to be built after your yes</summary><ul>" + "".join("<li><b>%s.</b> %s</li>" % (a, html.escape(b)) for a, b in NEW_WORK) + "</ul></details>")
out.append('<details><summary>Left out on purpose (the real game teaches them)</summary><div class="lo">' + "".join('<b class="chip">%s</b>' % x for x in LEFT_OUT) + "</div></details>")
out.append("<details><summary>Where the numbers come from</summary><ul><li>Prices, reach, damage: content/buildings.json</li><li>Monsters: content/enemies.json</li><li>Hero: content/hero.json</li><li>Armour takes its number off a plain hit, never under 1: content/limits.json</li><li>Checks and words already in the game: content/tutorial.json</li><li>Wave sizes and the start pile are my proposal, nothing was played.</li></ul></details>")
out.append('</main><script src="review.js"></script></body></html>')
sys.stdout.write("\n".join(out))
