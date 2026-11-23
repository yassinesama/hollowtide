"""The brain's part of docs/bot-training.html: every input it reads with a plain name and a tooltip, its real weights drawn as
lines as thick as the weight, and a reading of each hidden unit.

Everything comes from files, nothing is typed twice: the weights from the newest saved state under tools/concept-learner/out
(their names are "choice|input", "hN<input" and "choice|hN"), the inputs the code defines but the saved brain has not met yet
from tools/headless (PlanBot.Facts.cs, PlanBot.Cover.cs, PlanBot.Needs.cs). The plain words for each family of inputs are below.
"""
import html
import json
import pathlib
import re

import reward
from kit import DOWN, ECON, FACTS, NET, SCRIPT, UP, chip, chips, tabs, tip

HERE = pathlib.Path(__file__).resolve().parent
ROOT = HERE.parents[2]
OUT = ROOT / "tools/concept-learner/out"
HEADLESS = ROOT / "tools/headless"

SQ = " The brain gets it squeezed between 0 and 1 (1 reads as 0.5, 9 as 0.9), so one huge number cannot drown the others."
NEW = " NEW: the code now measures it, but the saved brain was trained before it existed, so it has no weight for it yet."

ITEMS = {"wood": "wood", "stone": "stone", "iron_ore": "iron ore", "coal": "coal", "copper": "copper", "silver": "silver", "iron": "iron",
         "plank": "planks", "block": "stone blocks", "arrow": "arrows", "skull": "skulls", "stone_arrow": "stone arrows",
         "iron_arrow": "iron arrows", "stick": "sticks", "stone_point": "stone points", "arrow_bundle": "arrow bundles"}

# what the brain can choose: the base's needs, then the hero's choices. name -> (plain name, what the script then does)
NEEDS = {
    "towers": ("Build towers", "Put up towers for the coming night, on a supply line that still has wood to spare, on the spot that covers the most of the monsters' road."),
    "supply": ("Feed a starving line", "Give a supply line whose towers use more than its camps make one more lumber camp near its start."),
    "walls": ("Build a wall", "A wall across the road where the most towers can shoot, with a gate once planks allow."),
    "income": ("Add a lumber camp", "One more lumber camp for the base, on a safe spot with 4 trees of its own."),
    "planks": ("Build a sawmill", "A sawmill beside a belt that carries wood to the base, so planks start coming."),
    "repair": ("Repair", "Mend buildings that are hurt."),
    "rebuild": ("Rebuild", "Put back buildings that were destroyed."),
    "grow": ("Grow the fire", "Pay to raise the fire's level, which unlocks more buildings and more lumber camps."),
    "upgrade": ("Upgrade", "Upgrade a building that already stands."),
}
HERO_DO = {
    "stand": ("Hero: stand behind the wall", "Stand on the road 5 m inside the innermost wall and fight from there."),
    "guard": ("Hero: guard the fire", "Stand between the fire and the monster nearest it, once one is past the walls."),
    "back": ("Hero: step back", "Go to the far side of the fire, out of the crowd's way."),
    "forward": ("Hero: go out on the road", "Go out toward the rift, past the reach of the outermost tower, to hit monsters before the towers do. No wall protects him there."),
    "wall": ("Hero: fight at the wall", "Stand right behind the wall piece where the most monsters are piled, inside his sword's reach."),
    "carry": ("Hero: carry to a tower", "Take what he holds to the emptiest tower."),
    "gather": ("Hero: gather wood by hand", "Collect wood from the nearest trees and bring it to the pile."),
    "sword": ("Hero: take the sword", "Switch to the sword, which hits every monster inside its arc."),
    "bow": ("Hero: take the bow", "Switch to the bow, which hits one monster from afar."),
}
PLACES = {
    "stand": ("behind the wall", "on the road 5 m inside the innermost wall"),
    "wall": ("at the wall", "right behind the wall piece where the most monsters are piled"),
    "guard": ("guarding the fire", "between the fire and the monster nearest it"),
    "back": ("behind the fire", "on the far side of the fire, out of the crowd's way"),
    "forward": ("out on the road", "on the monsters' road past the reach of the outermost tower, with no wall to protect him"),
}
PLACE_MEASURES = {
    "in-sword": ("monsters in sword reach", "How many monsters his sword could hit if he stood {where}, counted from where the monsters are right now. Example: 6 monsters piled against the wall read 6."),
    "in-bow": ("monsters in bow reach", "How many monsters his bow could reach if he stood {where}."),
    "dps-sword": ("sword damage a second", "The damage a second his sword would deal {where}: one swing's damage times the monsters inside its arc. Worked out exactly, so the brain compares places instead of guessing."),
    "dps-bow": ("bow damage a second", "The damage a second his bow would deal {where}. The bow hits one monster at a time."),
    "taken": ("damage he would take", "The damage a second he would take {where}. A monster that hits by hand does not count when a standing wall is between them. Archers always count."),
}
ITEM_MEASURES = {
    "pile": ("in the pile", "How much {item} is in the pile, on a scale that grows slowly: 0 reads 0, 30 reads about 0.5, 1,000 reads 1. So going from 0 to 50 matters more than going from 900 to 950."),
    "supply": ("made against used", "What the makers of {item} produce a minute, divided by what the towers use while shooting. 1 means balanced, or nobody makes or uses it. 2 means twice what is needed. 0.5 means the towers will run dry." + SQ),
    "projected": ("made against used, later", "The same balance for {item}, once everything already ordered is built: camps and towers still rising are counted. It stops the brain from ordering the same fix twice." + SQ),
    "lands": ("minutes until orders stand", "How many minutes until what was ordered for {item} is finished building. 0 when nothing is on its way." + SQ),
    "covers": ("minutes the pile lasts", "How many minutes the pile of {item} can pay for what the towers use beyond what the makers give. 99 means there is no shortfall." + SQ),
}
COVER_KINDS = {"single": "one target", "blast": "a blast on a crowd", "air": "flyers"}

SINGLES = {
    # the moment
    "always": ("moment", "Its own leaning", "Always 1. Its weight is how much a choice wants to act before reading anything else, like a starting mood. Example: +1.0 under Build towers means it leans toward towers from the start."),
    "night": ("moment", "Which night it is", "The day number, 1 to 10, given as 0.1 to 1. Day 3 reads 0.3. It lets the brain act differently early and late in the year."),
    "to night": ("moment", "Time left before the night", "Seconds until the night starts, dusk included. 10 minutes counts as 1, and it is 0 during the night. With 150 seconds left it reads 0.25."),
    "dusk": ("moment", "Minutes to the next dusk", "Minutes until the sky turns to dusk. 0 at dusk and at night." + SQ),
    "nightfall": ("moment", "Seconds to nightfall", "Seconds until the monsters come. 0 during the night." + SQ),
    "fire": ("moment", "The fire's life", "The fire's life left over its full life. 1 is untouched, 0.5 is half gone."),
    "hurt": ("moment", "Buildings badly hurt", "How many buildings are under 60 percent of their life. 5 or more counts as 1, so 2 hurt buildings read 0.4."),
    # what comes
    "runners": ("coming", "A crowd of fast small monsters tonight", "1 when tonight's wave holds a crowd of runners, else 0. Read from the wave list of the night."),
    "tank": ("coming", "A tank by the next night", "1 when a monster that only a big bolt beats comes tonight or tomorrow, else 0."),
    "burners": ("coming", "Wood burners from tomorrow", "1 from the day before the first monsters that burn wood, else 0. A hint that stone walls will matter."),
    "boss": ("coming", "A boss tonight", "1 when tonight's wave holds a boss, else 0."),
    "crowd": ("coming", "How many monsters tonight", "All of tonight's monsters counted together, 50 or more as 1. 30 monsters read 0.6."),
    "towers:ask": ("coming", "Towers tonight asks for (rough)", "A rough head count: one tower for every 8 monsters, 2 at least. It knows nothing of tower kinds or damage. It is being replaced by the gap in damage, in the last group below." + SQ),
    # towers and lines
    "towers": ("towers", "Towers standing", "How many towers stand, fed or not." + SQ),
    "towers:ready": ("towers", "Towers holding shots", "How many towers have something to shoot with right now. A tower with an empty store does not count." + SQ),
    "towers:fighting": ("towers", "Towers shooting now", "How many towers hold shots and have a monster in reach this second." + SQ),
    "towers:firstshot": ("towers", "Seconds until a new tower could shoot", "If a tower were asked now: the hero's walk, the build time, then the wood's trip along the belt, added up. 0 when no supply line has room. It tells the brain when it is too late to build." + SQ),
    "lines": ("towers", "Supply lines standing", "A supply line is one belt that carries wood from lumber camps to several towers. This counts them." + SQ),
    "line:balance:worst": ("towers", "Worst line: made against used", "On the weakest supply line, what its camps make divided by what its towers use. Under 1, that line's towers will run dry." + SQ),
    "line:balance:mean": ("towers", "Average line: made against used", "The same balance, averaged over all supply lines." + SQ),
    "line:full:worst": ("towers", "Worst line: share of towers full", "On the weakest line, the share of towers whose store of shots is full. 1 means all full." + SQ),
    "line:full:mean": ("towers", "Average line: share of towers full", "The share of towers with a full store, averaged over the lines." + SQ),
    "line:stuck:worst": ("towers", "Worst line: share of makers blocked", "On the weakest line, the share of camps and makers standing idle because their output has nowhere to go." + SQ),
    "line:stuck:mean": ("towers", "Average line: share of makers blocked", "The share of idle, blocked makers, averaged over the lines." + SQ),
    # last night
    "night:empty:worst": ("lastnight", "Longest a tower stood empty", "During this night or the last one: the most seconds any tower spent with nothing to shoot." + SQ),
    "night:empty:mean": ("lastnight", "Average time towers stood empty", "The same, averaged over all towers." + SQ),
    "night:ammo": ("lastnight", "Shots the towers used", "How many items the towers shot this night or the last." + SQ),
    "night:dealt": ("lastnight", "Damage the towers dealt", "The damage all towers dealt this night or the last." + SQ),
    "night:walls:taken": ("lastnight", "Damage the walls took", "The damage the walls took this night or the last." + SQ),
    "night:walls:lost": ("lastnight", "Wall pieces lost", "How many wall pieces were destroyed this night or the last." + SQ),
    "night:repair": ("lastnight", "What repairs cost", "What the day's repairs cost before this night: wood, planks and stone added." + SQ),
    "night:hero:dealt": ("lastnight", "Damage the hero dealt", "The damage the hero dealt this night or the last." + SQ),
    # the planner
    "plan:camps": ("plan", "Camps still worth adding today", "A script plays the rest of the day forward for 0 to 5 more camps and keeps the plan with the most fed towers at nightfall. This is how many camps that plan adds." + SQ),
    "plan:camp:net": ("plan", "What one more camp nets before the night", "The wood one more camp built now brings in before nightfall, minus its price and its belt. Negative means it is too late to pay back today." + SQ),
    "plan:towers:best": ("plan", "Fed towers reachable with the best plan", "How many towers could stand fed at nightfall if the best plan is followed." + SQ),
    "plan:towers:none": ("plan", "Fed towers reachable with no more camps", "The same count if no camp is added. The difference with the line above is what more camps are worth." + SQ),
    # the hero now
    "hero:life": ("hero", "The hero's life", "His life points left." + SQ),
    "hero:sword": ("hero", "Sword in hand", "1 when he holds the sword, 0 when he holds the bow."),
    "hero:in-sword": ("hero", "Monsters in his sword's reach", "How many monsters his sword can hit from where he stands now." + SQ),
    "hero:in-bow": ("hero", "Monsters in his bow's reach", "How many monsters his bow can reach from where he stands now." + SQ),
    "hero:nearest-to-fire": ("hero", "How close a monster is to the fire", "Metres between the fire and the monster nearest it. 99 when there is none." + SQ),
    "hero:to-nearest": ("hero", "His distance to that monster", "Metres between the hero and the monster nearest the fire. 99 when there is none." + SQ),
    "hero:to-fire": ("hero", "His distance to the fire", "Metres between the hero and the fire." + SQ),
    "hero:dps:sword": ("hero", "Sword damage a second, here", "What the sword would deal each second where the monsters stand now: one swing's damage times the monsters in its arc." + SQ),
    "hero:dps:bow": ("hero", "Bow damage a second, here", "What the bow would deal each second from here, on one monster." + SQ),
    "hero:past-wall": ("hero", "A monster is past the wall", "1 when a monster on foot has got past the innermost wall, else 0."),
    "hero:carrying": ("hero", "Items in his hands", "How many items the hero carries now." + SQ),
    "hero:room": ("hero", "Room left in his hands", "How many more items he can pick up before his hands are full." + SQ),
    "tower:emptiest:shots": ("hero", "Shots in the emptiest tower", "How many shots the emptiest tower holds. 0 when no tower stands. Low means carrying wood there is worth it." + SQ),
    "tower:emptiest:walk": ("hero", "His walk to the emptiest tower", "Seconds the hero needs to walk to the emptiest tower. 99 when there is none." + SQ),
    "wood:near:walk": ("hero", "His walk to the nearest wood", "Seconds the hero needs to walk to the nearest wood he can gather by hand. 99 when there is none." + SQ),
}

GROUPS = [
    ("moment", "The moment", "timing"),
    ("coming", "What comes tonight", "what comes tonight"),
    ("items", "Materials: stock and supply of every item", "stock and supply"),
    ("towers", "Towers and supply lines", "towers and lines"),
    ("lastnight", "How last night went", "how last night went"),
    ("plan", "The economy planner's answers", "the economy plan"),
    ("hero", "The hero right now", "the hero's fight"),
    ("places", "The hero's five places", "where the hero could stand"),
    ("heroacted", "What the hero already did tonight", "what the hero already did"),
    ("needs", "The base's choices: how far done, acted, room left", "what is already done"),
    ("cover", "The night's gap, in damage", "the gap in damage"),
    ("other", "Others", "other facts"),
]
THEME = {g[0]: g[2] for g in GROUPS}


def out_words(name):
    """Plain name and what it does, for a choice such as need:towers or hero:wall."""
    kind, _, key = name.partition(":")
    table = NEEDS if kind == "need" else HERO_DO
    return table.get(key, (name.replace(":", " "), "A choice the brain can rank."))


def describe(name, code_words=None):
    """(group, plain name, tooltip, row label or None) for one input."""
    if name in SINGLES:
        g, label, tipt = SINGLES[name]
        return g, label, tipt, None
    head, _, rest = name.partition(":")
    if head in ITEM_MEASURES and rest:
        item = ITEMS.get(rest, rest.replace("_", " "))
        label, tipt = ITEM_MEASURES[head]
        return "items", f"{item}: {label}", tipt.format(item=item), item
    m = re.fullmatch(r"hero:at:(\w+):([\w-]+)", name)
    if m and m.group(1) in PLACES and m.group(2) in PLACE_MEASURES:
        short, where = PLACES[m.group(1)]
        label, tipt = PLACE_MEASURES[m.group(2)]
        return "places", f"hero {short}: {label}", tipt.format(where=where), f"Hero {short}"
    if name.startswith("acted:hero:"):
        what = out_words(name[6:])[0].replace("Hero: ", "")
        return "heroacted", f"already did: {what}", f"1 when the hero already chose this tonight ({what}), else 0. It lets the brain learn orders such as first the bow, then the sword once they reach the wall.", None
    for prefix, label, tipt in (
            ("need:", "how far done", "How far this need is already answered, things on order counted. 1 or more means it is met, 0.5 means half." + SQ),
            ("acted:need:", "acted today", "1 when this choice already acted today, else 0. It lets the brain learn orders such as camps first, towers after."),
            ("spots:", "room left", "How many more times this choice could act right now. 0 means its script says no (no spot, no money, nothing to mend), and the brain is then not even asked about it." + SQ)):
        if name.startswith(prefix):
            key = name[len(prefix):]
            plain = NEEDS.get(key, (key, ""))[0]
            return "needs", f"{plain}: {label}", tipt, plain
    m = re.fullmatch(r"cover:(tonight|next):(.+)", name)
    if m:
        night = "tonight" if m.group(1) == "tonight" else "the night after"
        row, label, tipt = cover_words(night, m.group(2))
        kind = m.group(2).partition(":")[0]
        of = f"{COVER_KINDS.get(kind, kind)}, " if row.endswith(COVER_KINDS.get(kind, kind)) else ""   # the same four measures exist per kind of damage: name the kind
        return "cover", f"{night}, {of}{label}", tipt, row
    words = html.escape((code_words or {}).get(name, "A fact the scripts measure."))
    return "other", name.replace(":", " "), f"In the code's own words: {words}.", None


def cover_words(night, rest):
    """(row label, plain name, tooltip) for one input of the gap in damage."""
    whole = {
        "need": ("damage a second needed", f"The damage a second that the hardest group of {night} needs: the group's total life divided by the time it gives before reaching the fire, never less than 30 seconds. Example: a group with 1,500 life in all arriving over 30 seconds needs 50 damage a second."),
        "have": ("damage a second the base can deal", "What the towers that stand AND hold shots can deal to that group each second. Read from each tower's damage in the game's rows, so it stays right when a number changes."),
        "gap": ("damage a second missing", "Needed minus what the base can deal. 0 means the night is covered. 20 means 20 damage a second is missing, however many towers that takes."),
        "gap-hero": ("missing, once the hero helps", "The gap that is left after the hero adds his better weapon."),
        "hero:bow": ("what the hero's bow adds", "The damage a second the hero's bow deals to that group."),
        "hero:sword": ("what the hero's sword adds", "The damage a second the hero's sword deals to that group, every monster in its arc counted. On a crowd it is worth part of a tower."),
        "payable": ("can it be paid", "1 when the wood expected by nightfall plus the planks in the pile pay for what closes every gap, else 0."),
    }
    if rest in whole:
        label, tipt = whole[rest]
        return f"{night.capitalize()}, all together", label, tipt + SQ
    kind, _, what = rest.partition(":")
    kw = COVER_KINDS.get(kind, kind)
    per = {
        "need": ("needed", f"The damage a second of the kind {kw} that the hardest such group of {night} needs. 0 when no such group comes."),
        "have": ("the base can deal", f"The damage a second of the kind {kw} that the standing, fed towers deal to that group."),
        "share": ("share covered", "What the base can deal divided by what is needed. 1 means covered, or that nothing of this kind comes. 0.5 means half is missing. It means the same on night 2 and on night 9."),
        "gap": ("missing", "Needed minus what the base can deal, for this kind of damage. 0 means covered."),
    }
    label, tipt = per.get(what, (what, "A number of the gap in damage."))
    return f"{night.capitalize()}, {kw}", label, tipt + SQ


# ---------------- reading the files ----------------

class Model:
    """The saved weights, split by layer: input to choice, input to hidden unit, hidden unit to choice."""

    def __init__(self, path, d):
        self.path, self.round = path, d.get("generation", "?")
        self.direct, self.hin, self.hout = {}, {}, {}
        self.outs, self.ins, self.hidden = [], [], []
        for k, v in d["mean"].items():
            if "|" not in k:
                h, i = k.split("<", 1)
                self.hin[(h, i)] = v
                continue
            o, i = k.split("|", 1)
            if o not in self.outs:
                self.outs.append(o)
            if re.fullmatch(r"h\d+", i):
                self.hout[(o, i)] = v
                if i not in self.hidden:
                    self.hidden.append(i)
            else:
                self.direct[(o, i)] = v
                if i not in self.ins:
                    self.ins.append(i)
        self.ruler = max(abs(v) for v in list(self.direct.values()) + list(self.hout.values()))
        self.ruler_in = max((abs(v) for v in self.hin.values()), default=1.0)
        lean = {i: sum(abs(self.direct[(o, i)]) for o in self.outs) for i in self.ins}
        low, top = min(lean.values()), max(lean.values())
        self.lean = {i: (v - low) / ((top - low) or 1.0) for i, v in lean.items()}


def load_model():
    """The newest saved state of the brain, or None."""
    files = sorted(list(OUT.glob("proof-*.json")) + list(OUT.glob("state.json")), key=lambda p: p.stat().st_mtime, reverse=True)
    for p in files:
        d = json.loads(p.read_text())
        if isinstance(d, dict) and "mean" in d:
            return Model(p, d)
    return None


def code_inputs():
    """Inputs the scripts define now: (name, the code's own words). Plain names from the list in the code, then the gap in damage, which the code builds in loops."""
    src = (HEADLESS / "PlanBot.Facts.cs").read_text() if (HEADLESS / "PlanBot.Facts.cs").exists() else ""
    found = [(n, w) for n, w in re.findall(r'names\.Add\(\("([^"{]+)",\s*"([^"]*)"\)\)', src)]
    if "cover:{when}" in src:
        cover = (HEADLESS / "PlanBot.Cover.cs").read_text() if (HEADLESS / "PlanBot.Cover.cs").exists() else ""
        m = re.search(r"DamageKinds\s*=\s*\{([^}]*)\}", cover)
        kinds = re.findall(r'"(\w+)"', m.group(1)) if m else list(COVER_KINDS)
        for when in ("tonight", "next"):
            found += [(f"cover:{when}:{x}", "") for x in ("need", "have", "gap", "gap-hero", "hero:bow", "hero:sword")]
            found += [(f"cover:{when}:{k}:{x}", "") for k in kinds for x in ("need", "have", "share", "gap")]
            found.append((f"cover:{when}:payable", ""))
    return found


def code_hero_choices():
    src = (HEADLESS / "PlanBot.Needs.cs").read_text() if (HEADLESS / "PlanBot.Needs.cs").exists() else ""
    return re.findall(r'\("(hero:[a-z]+)",\s*"', src)


# ---------------- tab 1: everything it reads ----------------

def input_chip(model, name, words, short=False):
    g, label, _, _ = describe(name, words)
    known = name in model.lean
    colour = f"rgba(75,143,201,{0.15 + 0.85 * model.lean[name]:.2f})" if known else "#5b6470"
    shown = label.split(": ", 1)[1] if short and ": " in label else label
    if g == "cover" and short:
        shown = cover_words(*re.fullmatch(r"cover:(tonight|next):(.+)", name).groups())[1]
    return chip(shown + ("" if known else " (new)"), in_pop(name, words, "" if known else NEW), "", colour)


def inputs_panel(model, arriving, words):
    names = model.ins + [n for n in arriving]
    by_group = {}
    for n in names:
        g, _, _, row = describe(n, words)
        by_group.setdefault(g, {}).setdefault(row, []).append(n)
    s = ""
    for g, title, _ in GROUPS:
        if g not in by_group:
            continue
        rows = by_group[g]
        count = sum(len(v) for v in rows.values())
        s += f'<h4 class="fam">{title} <span class="cnt">{count} inputs</span></h4>'
        if list(rows) == [None]:
            s += '<div class="chips">' + "".join(input_chip(model, n, words) for n in rows[None]) + "</div>"
        else:
            s += '<div class="grp fam">' + "".join(
                f'<b>{row}</b><div class="chips">' + "".join(input_chip(model, n, words, short=True) for n in ns) + "</div>" for row, ns in rows.items()) + "</div>"
    legend = chips([
        ("One input, one number", "Each chip below is one number the brain reads, many times a minute. Wood, planks and stone are separate inputs, never a sum."),
        ("Brighter blue: it leans on it more", "The square's brightness adds up how hard this input pushes all the choices in the saved brain. Dim means the brain mostly ignores it for now.", FACTS),
        *([("Grey with (new)", "The scripts now measure it, but the saved brain was trained before it existed. It gets its weights at the next training.", "#5b6470")] if arriving else []),
        ("Facts and computed answers", "Some inputs are plain facts (wood in the pile). Others are answers a script works out exactly (what one more camp nets before the night). The brain keeps the judgment, not the arithmetic."),
    ])
    return legend + s


# ---------------- tab 2 and 3: the weights as lines ----------------

# The big drawing: one block per group of inputs, real page elements for the nodes (so the tooltips work on a tap) and the lines behind them.
ROW, CHOICE_ROW, BLOCK_MAX = 26, 25, 27          # pixels per input, pixels per choice, most inputs in one block
IX, HX, OX = 36, 60, 74                          # where the three columns of nodes stand, in percent of the block's width


def blocks_of(model, words):
    """[(group, group title, part of it, [inputs])]: a long group is cut between two of its rows, so the choices stay beside its inputs."""
    out = []
    for g, title, _ in GROUPS:
        rows = {}
        for n in model.ins:
            d = describe(n, words)
            if d[0] == g:
                rows.setdefault(d[3], []).append(n)
        parts, names = [[]], [[]]
        for row, ns in rows.items():
            if parts[-1] and (len(parts[-1]) + len(ns) > BLOCK_MAX or g == "cover" and row.split(",")[0] != names[-1][-1].split(",")[0]):
                parts.append([])
                names.append([])
            parts[-1] += ns
            names[-1].append(row)
        for part, nm in zip(parts, names):
            if part:
                out.append((g, title, "" if len(parts) == 1 else nm[0].split(",")[0].lower() if g == "cover" else f"{nm[0]} to {nm[-1]}", part))
    return out


def wire(x1, y1, x2, y2, w, ruler, dash=False):
    """One weight as a line: as wide as the weight, green up, red down, faint when weak."""
    share = min(1.0, abs(w) / ruler)
    return (f'<path class="{"u" if w >= 0 else "d"}{" k" if dash else ""}" d="M{x1 * 10} {y1:.0f}L{x2 * 10} {y2:.0f}" '
            f'stroke-width="{max(0.4, 9 * share):.1f}" stroke-opacity="{0.05 + 0.95 * share * share:.2f}"/>')


def wires(inner, height):
    return f'<svg viewBox="0 0 1000 {height}" preserveAspectRatio="none" style="height:{height}px" aria-hidden="true">{inner}</svg>'


def in_pop(i, words, extra=""):
    """The tooltip of an input, the same on every tab: what it is, its weight here, the reward attached to it."""
    return describe(i, words)[2] + extra + reward.lines_of(i)


def out_pop(o, extra=""):
    return out_words(o)[1] + extra + reward.lines_of(o)


def unit_pop(model, h, extra=""):
    u = read_unit(model, h)
    mirror = " Its lines have the opposite colours: the guess reads the unit in its mirror, which means the same." if u["sign"] < 0 else ""
    return f"{h}, a guess: {u['nick']}. {u['guess']}{mirror}{extra}"


def node(cls, y, name, pop, colour, coin="", nid=""):
    """A node and its name: one element with the tooltip."""
    dot = f'<i style="background:{colour}"></i>'
    inner = f"{coin}<b>{name}</b>{dot}" if cls == "ni" else f"{dot}<b>{name}</b>{coin}"
    anchor = f' id="{nid}"' if nid else ""
    return f'<span class="tip {cls}"{anchor} tabindex="0" style="top:{y - 12:.0f}px">{inner}<span class="pop">{pop}</span></span>'


def block(model, words, ins, first=False):
    height = max(len(ins) * ROW, len(model.outs) * CHOICE_ROW) + 10
    ys = lambda n: [5 + (k + 0.5) * (height - 10) / n for k in range(n)]
    hy, oy = dict(zip(model.hidden, ys(len(model.hidden)))), dict(zip(model.outs, ys(len(model.outs))))
    s = ""
    for h in model.hidden:
        lines = "".join(wire(HX, hy[h], OX, oy[o], model.hout[(o, h)], model.ruler, True) for o in model.outs)
        s += f'<div class="n1">{wires(lines, height)}{node("nh", hy[h], h, unit_pop(model, h), NET)}</div>'
    start = 5 + (height - 10 - len(ins) * ROW) / 2
    for k, i in enumerate(ins):
        y = start + (k + 0.5) * ROW
        lines = "".join(wire(IX, y, HX, hy[h], model.hin[(h, i)], model.ruler, True) for h in model.hidden)
        lines += "".join(wire(IX, y, OX, oy[o], model.direct[(o, i)], model.ruler) for o in model.outs)
        best = ", ".join(f"{out_words(o)[0]} {w:+.2f}" for o, w in strongest([(o, model.direct[(o, i)]) for o in model.outs], 3))
        name = describe(i, words)[1]
        s += f'<div class="n1">{wires(lines, height)}{node("ni", y, name, in_pop(i, words, f" Its strongest direct weights: {best}."), FACTS, reward.coin(i), reward.node_id(i, "in"))}</div>'
    for o in model.outs:
        s += node("no right", oy[o], out_words(o)[0], out_pop(o), SCRIPT, reward.coin(o), reward.node_id(o, "ch") if first else "")
    return f'<div class="net" style="height:{height}px">{s}</div>'


def big_picture(model, words):
    """Every input a node, under its group; the hidden units and the choices stand again beside each group, so they are always in view."""
    blocks, jump, body, last = blocks_of(model, words), "", "", None
    for n, (g, title, part, ins) in enumerate(blocks):
        short = title.split(":")[0]
        bid = f"net-{g}" if g != last else f"net-{g}-{n}"
        if g != last:
            count = sum(len(b[3]) for b in blocks if b[0] == g)
            jump += f'<a href="#{bid}">{short} <small>{count}</small></a>'
        last = g
        body += (f'<div class="nhead" id="{bid}"><h4>{title}{f": {part}" if part else ""} <span class="cnt">{len(ins)} inputs</span></h4><a href="#net-list">list of groups</a></div>'
                 f'<div class="cap"><span style="color:{FACTS}">what it reads</span><span style="color:{NET}">hidden</span><span style="color:{SCRIPT}">choices</span></div>'
                 + block(model, words, ins, n == 0))
    return f'<nav class="jump net-list" id="net-list">{jump}</nav>{body}'


def strongest(pairs, n):
    return sorted(pairs, key=lambda kv: -abs(kv[1]))[:n]


def choice_panel(model, o, words):
    """One choice: the 12 inputs that push it hardest and the hidden units, each line as wide as its weight."""
    plain, does = out_words(o)
    ins = strongest([(i, model.direct[(o, i)]) for i in model.ins], 12)
    height, oy = 440, 220
    ys = lambda n: [10 + (k + 0.5) * (height - 20) / n for k in range(n)]
    num = lambda w: f'<small style="color:{"#5cc98a" if w >= 0 else "#f0806f"}">{w:+.2f}</small>'
    push = lambda w: "pushes it up" if w >= 0 else "pushes it down"
    s = ""
    for (i, w), y in zip(ins, ys(len(ins))):
        s += (f'<div class="n1">{wires(wire(IX, y, OX, oy, w, model.ruler), height)}'
              f'{node("ni", y, f"{describe(i, words)[1]} {num(w)}", in_pop(i, words, f" Its weight on this choice: {w:+.2f} ({push(w)})."), FACTS, reward.coin(i))}</div>')
    for h, y in zip(model.hidden, ys(len(model.hidden))):
        w = model.hout[(o, h)]
        s += (f'<div class="n1">{wires(wire(HX, y, OX, oy, w, model.ruler, True), height)}'
              f'{node("nh", y, f"{h} {num(w)}", unit_pop(model, h, f" Its weight on this choice: {w:+.2f}."), NET)}</div>')
    s += node("no right", oy, plain, out_pop(o), SCRIPT, reward.coin(o))
    more = [describe(i, words)[1] for i, w in ins if w > 0][:3]
    less = [describe(i, words)[1] for i, w in ins if w < 0][:3]
    read = f'<p class="sub"><b>{plain}.</b> {does} Read as advice: it wants this more when <b>{"; ".join(more) or "nothing stands out"}</b> is high, and less when <b>{"; ".join(less) or "nothing stands out"}</b> is high.</p>'
    return read + f'<div class="net" style="height:{height}px">{s}</div>'


# ---------------- tab 4: a reading of each hidden unit ----------------

def read_unit(model, h):
    """A guess at what a hidden unit means, from its strongest weights: {hi, lo, up, down, nick, guess}."""
    outs = [(o, model.hout[(o, h)]) for o in model.outs]
    sign = 1 if strongest(outs, 1)[0][1] >= 0 else -1     # a unit and its mirror are the same thing: read it the way that pushes its main choice up
    ins = sorted(((i, sign * model.hin[(h, i)]) for i in model.ins), key=lambda kv: -kv[1])
    outs = sorted(((o, sign * w) for o, w in outs), key=lambda kv: -kv[1])
    hi, lo, up, down = ins[:4], ins[-4:][::-1], outs[:3], outs[-3:][::-1]
    name_of = lambda i: describe(i)[1]
    themes = []
    for i, _ in hi[:3]:
        t = THEME[describe(i)[0]]
        if t not in themes:
            themes.append(t)
    return {"sign": sign, "hi": hi, "lo": lo, "up": up, "down": down, "nick": f'{" and ".join(themes[:2])}, so: {out_words(up[0][0])[0].lower()}',
            "guess": f'My guess: when {name_of(hi[0][0])} and {name_of(hi[1][0])} are high while {name_of(lo[0][0])} is low, '
                     f'it leans toward {out_words(up[0][0])[0].lower()} and away from {out_words(down[0][0])[0].lower()}.'}


def hidden_panel(model, words):
    weight_of = {h: sum(abs(model.hout[(o, h)]) for o in model.outs) for h in model.hidden}
    top = max(weight_of.values()) or 1.0
    cards = ""
    name_of = lambda i: describe(i, words)[1]
    for h in sorted(model.hidden, key=lambda x: -weight_of[x]):
        u = read_unit(model, h)
        hi, lo, up, down, nick = u["hi"], u["lo"], u["up"], u["down"], u["nick"]
        share = weight_of[h] / top
        weak = '<span class="st prop">barely used yet</span>' if share < 0.4 else ""
        chip_row = lambda pairs, kind: '<div class="chips">' + "".join(
            chip(f"{html.escape(name_of(n) if kind == 'in' else out_words(n)[0])} {w:+.2f}",
                 (in_pop(n, words, f" Weight between it and {h}: {w:+.2f}.") if kind == "in" else out_pop(n, f" Weight between it and {h}: {w:+.2f}.")),
                 "", f"rgba({'47,163,90' if w >= 0 else '208,74,58'},{0.25 + 0.75 * min(1.0, abs(w) / (model.ruler_in if kind == 'in' else model.ruler)):.2f})")
            for n, w in pairs) + "</div>"
        cards += (f'<div class="col2"><div class="top"><h4>{tip(f"{h}: {nick}", unit_pop(model, h))}</h4>{weak}</div>'
                  f'<div class="meter"><i style="width:{100 * share:.0f}%"></i></div>'
                  f'<span class="lab">Lights up when these are high</span>{chip_row(hi, "in")}'
                  f'<span class="lab">and when these are low</span>{chip_row(lo, "in")}'
                  f'<span class="lab">Lit, it pushes up</span>{chip_row(up, "out")}'
                  f'<span class="lab">and holds back</span>{chip_row(down, "out")}'
                  f'<p class="sub">{u["guess"]}</p></div>')
    mean = lambda vals: sum(abs(v) for v in vals) / max(1, len(vals))
    legend = chips([
        ("What a hidden unit is", "A small switch between the inputs and the choices. It adds up many inputs, each times a weight, and lights up when the sum is high. It lets the brain learn that two things TOGETHER matter, which one weight per input cannot say.", NET),
        ("The title is my guess", "Nobody tells a hidden unit what to mean. The title and the last sentence are a reading of its strongest weights, written by the page. Treat them as a hint, not a fact."),
        ("The bar: how much it matters", f"All its weights toward the choices, added up, against the busiest unit. Today the hidden weights are small: on average {mean(model.hout.values()):.2f} against {mean(model.direct.values()):.2f} for the direct weights, so most of the deciding is still done by the direct lines."),
        ("Green and red", "Green: a high value pushes up. Red: a high value pushes down. A stronger colour is a bigger weight.", UP),
    ])
    note = (f'<p class="sub">Today the hidden units carry little: their weights toward the choices average {mean(model.hout.values()):.2f}, against {mean(model.direct.values()):.2f} '
            f'for the direct lines. So read the titles below as weak guesses about a part of the brain that has barely started to learn.</p>')
    return legend + note + f'<div class="cols">{cards}</div>'


# ---------------- the whole section ----------------

CSS = """
.tabs > input { position:absolute; opacity:0; pointer-events:none; } .tabs > .panel { display:none; }
.tabs > label { display:inline-block; margin:0 6px 8px 0; padding:6px 12px; border-radius:16px; background:#2a313b; color:#e6e8eb; font-weight:700; font-size:14px; cursor:pointer; }
.tabs .tabs > label { font-size:13px; padding:4px 10px; font-weight:600; }
h4.fam { margin:14px 0 4px; font-size:15px; } .cnt { color:#aab2bc; font-weight:400; font-size:12px; margin-left:6px; }
.grp.fam { margin-top:2px; gap:2px 10px; font-size:13px; } .net small { font-size:0.92em; }
.meter { height:6px; border-radius:3px; background:#2a313b; margin:4px 0 8px; } .meter i { display:block; height:6px; border-radius:3px; background:#d9822b; }
.net { position:relative; margin:0 0 10px; } .net svg { position:absolute; left:0; top:0; width:100%; pointer-events:none; }
.net path { fill:none; vector-effect:non-scaling-stroke; } .net .u { stroke:#2fa35a; } .net .d { stroke:#d04a3a; } .net .k { stroke-dasharray:6 4; }
.net .tip { position:absolute; height:24px; font-size:13px; line-height:1.1; gap:6px; box-sizing:border-box; } .net .tip > b { font-weight:600; } .net .tip > i { flex:none; width:13px; height:13px; border-radius:50%; }
.net .ni { right:calc(64% - 6px); max-width:calc(36% + 6px); text-align:right; } .net .no { left:calc(74% - 6px); max-width:calc(26% + 6px); } .net .nh { left:calc(60% - 6px); } .net .nh > b { position:absolute; white-space:nowrap; left:15px; font-size:11px; color:#d9dde3; background:#1c2128; border-radius:4px; padding:0 2px; }
.net:has(.n1 .tip:hover) svg, .net:has(.n1 .tip:focus) svg { opacity:0.06; }
.net .n1:has(.tip:hover) svg, .net .n1:has(.tip:focus) svg { opacity:1; } .n1:has(.tip:hover) path, .n1:has(.tip:focus) path { stroke-opacity:0.95; } .net .tip:hover > b, .net .tip:focus > b { color:#fff; text-decoration:underline; }
.net .tip:hover, .net .tip:focus { z-index:30; } .net .no > .pop { left:auto; right:0; } .net .ni > .pop { left:auto; right:0; } .net .pop { width:300px; line-height:1.4; }
.nhead { display:flex; gap:12px; align-items:baseline; justify-content:space-between; margin:26px 0 4px; border-top:2px solid #39414c; padding-top:10px; scroll-margin-top:6px; } .nhead h4 { margin:0; font-size:18px; } .nhead a { color:#8fbfe8; font-size:13px; white-space:nowrap; }
.cap { position:sticky; top:0; z-index:5; background:#1c2128; height:24px; font-size:13px; font-weight:700; } .cap span { position:absolute; } .cap span:nth-child(1) { right:64%; } .cap span:nth-child(2) { left:58%; } .cap span:nth-child(3) { left:74%; white-space:nowrap; }
.net-list a { font-size:13px; padding:4px 11px; } .net-list small { opacity:0.8; }
@media (max-width:1000px) { .net .tip { font-size:9.5px; gap:3px; line-height:1; letter-spacing:-0.1px; } .net .tip > i { width:11px; height:11px; } .net .ni { right:calc(64% - 5px); max-width:calc(36% + 5px); } .net .pop { font-size:15px; } .net .ni > .pop, .net .no > .pop { left:12px; right:12px; width:auto; } .cap { font-size:11px; } }
.col2 .top { display:flex; gap:8px; align-items:baseline; flex-wrap:wrap; } .col2 .lab { display:block; font-size:12px; color:#aab2bc; margin-top:6px; }
"""


def reward_band():
    """The reward's lines, with chips that jump to this brain's nodes."""
    model = load_model()
    known = set(model.ins) | set(model.outs) if model else set()
    plain = lambda n: out_words(n)[0] if n in (model.outs if model else []) else describe(n)[1]
    return reward.band_rows(known, plain)


def brain_section():
    """(html, css) for the page, or a short note when no saved brain is there."""
    model = load_model()
    if model is None:
        return "<p class=\"sub\">No saved brain found under tools/concept-learner/out.</p>", ""
    found = code_inputs()
    words = {n: w for n, w in found if w}
    arriving = [n for n, _ in found if n not in model.ins]
    new_choices = [c for c in code_hero_choices() if c not in model.outs]
    choice_tabs, css_choices = tabs("bc", [(out_words(o)[0], choice_panel(model, o, words)) for o in model.outs])
    ruler = chips([
        ("A line's width is the weight", f"Every line is drawn with the same ruler on every tab: the biggest weight in this brain ({model.ruler:.2f}) gets the widest line. A weight is a multiplier: the input's value times the weight is added to the choice's score.", FACTS),
        ("Green pushes up, red pushes down", "Green: the higher the input, the more the brain wants that choice. Red: the higher the input, the less it wants it.", UP),
        ("Dashed: through a hidden unit", "Dashed lines pass through one of the hidden units, the small switches that react to several inputs together. Two reds in a row push up: the input holds the unit down, and the unit was holding the choice down.", NET),
        ("The highest score acts first", "Each choice gets a score: all inputs times their weights, added up. The choice with the highest score above zero acts first, through its script. A choice that cannot act right now is not even asked."),
    ])
    coin_note = chips([("Yellow coin: the reward looks at it", "A term of the reward measures the same thing as this input, or moves with this choice. The tooltip lists the terms and their points.", ECON)]) if reward.REWARD["terms"] else ""
    whole = (ruler + coin_note + f'<p class="sub">Every input is one node: {len(model.direct) + len(model.hin):,} lines leave them. Point at one to light only its lines; on a phone, tap it.</p>'
             + big_picture(model, words))
    new_note = ""
    if new_choices:
        new_note = '<p class="sub">Choices the scripts now offer that this saved brain has not met yet: ' + ", ".join(f"<b>{out_words(c)[0]}</b>" for c in new_choices) + ".</p>"
    panels = [
        (f"What it reads ({len(model.ins) + len(arriving)})", inputs_panel(model, arriving, words)),
        ("The weights, all at once", whole),
        ("The weights, one choice at a time", ruler + new_note + choice_tabs),
        (f"The {len(model.hidden)} hidden units, read", hidden_panel(model, words)),
    ]
    body, css_tabs = tabs("bt", panels)
    total = len(model.direct) + len(model.hin) + len(model.hout)
    head = (f'<p class="sub">The saved brain: <b>{len(model.ins)} inputs</b>, <b>{len(model.hidden)} hidden units</b>, <b>{len(model.outs)} choices</b>, '
            f'{total:,} weights. Snapshot: {model.path.name}, after round {model.round}. ' + (f'{len(arriving)} more inputs are measured by the scripts and waiting for the next training.' if arriving else 'Every input the scripts measure has its weights.') + '</p>')
    return head + f'<div class="wide">{body}</div>', CSS + reward.CSS + css_tabs + css_choices
