"""What the player reads must match what the game does (12 Nov, after a night of sentences that said one thing while
the game did another: "Tab gives the axe" on a sword, a fork that is a junction now). audit.py runs this; it can also
run alone: python3 -I content/words_audit.py

Four checks, each one line per failure:
11. claims: every number in a sentence the player reads (tutorial, building and tool cards, tech lines, the screen's
    hint, light and refusal words in the UI code) is checked against the row it describes. A number no rule knows
    fails too, so a new sentence with a number cannot slip past: teach CLAIMS about it.
12. names: a sentence names a building or item by its displayName (never its key, never a retired name such as fork,
    merge or core), and a key it names is the key the game binds to that action.
13. guided_pay: in every guided game, every step's kinds are open at the core level of that step, and the pile pays
    for what the step needs on the costliest sensible path (the longest belt the clear ring around the fire allows,
    no income the step does not promise). Mistakes cost nothing: taking a building down gives its whole cost back.
14. reasons: every refusal and warning code the sim returns has words on the screen, every word list entry still
    has a code, and every code is met in some sim test, or is listed in UNREACHED with the reason.

Sentences that live in the UI code belong to shift-ui: a failure there names the file, so the owner fixes it.
"""
import json
import os
import re
import sys

HERE = os.environ.get("CONTENT_DIR") or os.path.dirname(os.path.abspath(__file__))
REPO = os.environ.get("REPO_DIR") or os.path.dirname(HERE)
UI = os.path.join(REPO, "unity", "Assets", "Hollowtide", "UI", "Scripts")
SIM = os.path.join(REPO, "sim")
SIM_TESTS = os.path.join(REPO, "sim-tests")

# The UI files whose literal sentences the player reads (bar rows and cards come from content, not from these).
UI_SENTENCE_FILES = ["HintPlan.cs", "LightWords.cs", "ReasonWords.cs"]

NUMBER_WORDS = {"one": 1, "two": 2, "three": 3, "four": 4, "five": 5, "six": 6, "ten": 10, "twice": 2, "half": 0.5}
NUM = r"(\d+(?:\.\d+)?|one|two|three|four|five|six|ten|a)"

# The keys the game binds (UI/Scripts/UiInput.cs, HeroControls.cs, BarKeys.cs, CameraRig.cs), and what each does.
KEYS = {"tab": "switches bow and axe", "r": "turns", "h": "finds the hero", "space": "pauses", "c": "calls",
        "v": "releases", "e": "edits", "x": "takes down", "escape": "cancels", "home": "jumps to the alert"}
HERO_WEAPONS = {"bow", "axe"}

# Words the game no longer uses for a thing, with the name it has now.
RETIRED = {"fork": "junction (7 Nov)", "merge": "junction (7 Nov)", "splitter": "junction (7 Nov)", "core": "Hearthfire",
           "sword": "axe (the hero has a bow and an axe, Yassine 18 Nov)", "tesla tower": "Lightning tower", "holy tower": "Light tower"}

# Codes the sim may return that no sim test reaches yet, with why that is fine for now.
UNREACHED = {
    "guided_spot": "never returned since free building (12 Nov); the constant stays so ui keeps building (shift-sim)",
    "belt_in_the_way": "a constant nothing returns (shift-sim, 12 Nov)",
    "night_no_build": "a constant nothing returns (shift-sim, 12 Nov)",
    "not_on_belt": "an inner answer meaning place normally; Run never returns it (shift-sim, 12 Nov)",
    "no_stone": "the reinforce bill is in blocks, so a short pile says not_enough_block (shift-sim, 12 Nov)",
    "no_fit": "a tile would need feeders on all four sides, merges take on every side but their front (shift-sim 9bf7d39)",
    "already_linked": "reachable, test to come: a belt between two things already joined (shift-sim bb4b226)",
    "occupied": "every extractor in content works a circle (workRadius 8), so none occupies a node (shift-sim a08df40)",
    "internal_error": "the answer to a command that threw (Sim.Failed): a bug, never a correct command, so no test asks for it (FTT-495, 28 Nov)",
    "out_of_map": "World.TrapLine's check on a trap tile; Grid.CellX and CellY clamp every point to an edge tile first, so it never fires (FTT-495, 28 Nov)",
}

# Failures in shift-ui's files, sent to ui on 12 Nov: printed as "owed by ui" instead of failing, so make mac is not
# blocked. Remove a line when ui fixes it; a new failure in a ui file still fails.
OWED_BY_UI = []   # a code here: the sim sends it before ui has its words; printed as owed, a failure once the words exist

# Codes ui has words for before the sim sends them (13 Nov, design): printed as "expected soon", and a failure once the
# sim sends one, so the entry is taken out. The number in deposit_full's sentence is checked the same way.
EXPECTED_SOON = {}   # deposit_full and too_far_at_night arrived from the sim on 14 Nov


def num(s):
    s = s.lower()
    return 1.0 if s == "a" else float(NUMBER_WORDS[s]) if s in NUMBER_WORDS else float(s)


def load(name):
    with open(os.path.join(HERE, name)) as f:
        return json.load(f)


def read(path):
    try:
        with open(path) as f:
            return f.read()
    except OSError:
        return ""


def run(fail_hard, note):
    def fail(check, what):
        owed = next((o for o in OWED_BY_UI if o in what), None)
        if owed:
            note(f"known, owed by ui: {check}: {what}")
        else:
            fail_hard(check, what)

    buildings, items, tech, tutorial, words, hero = (load(n) for n in ("buildings.json", "items.json", "tech.json", "tutorial.json", "words.json", "hero.json"))
    item_names = {k: v["name"] for k, v in items.items()}
    by_name = {v.lower(): k for k, v in item_names.items()}

    # Every sentence the player reads, as (where, owner row or None, text).
    said = []
    for k, b in buildings.items():
        if isinstance(b, dict) and b.get("what"):
            said.append((f"buildings.json {k}", ("building", k), b["what"]))
    for k, w in buildings.get("walls", {}).items():
        if w.get("what"):
            said.append((f"buildings.json walls {k}", ("wall", k), w["what"]))
    for k, w in words.items():
        if k == "pictures":   # 1 Dec: ids of the pictures ui draws ("base": "hearthfire"), not words a player reads
            continue
        if k in ("alerts", "checklist"):   # plain lines the ui shows ({building}, {boss} filled in by ui; the checklist numbered by ui)
            for kk, line in w.items():
                said.append((f"words.json {k} {kk}", ("words", kk), line))
            continue
        for kk, ww in ([(k, w)] if "what" in w else w.items()):
            # a plain line in a group (19 Nov: ui's moon tile reads "moons": {"full": "...", "blood": "..."})
            said.append((f"words.json {kk}", ("words", kk), ww if isinstance(ww, str) else ww["what"]))
    for t in tech["techs"]:
        said.append((f"tech.json {t['id']}", ("tech", t), t["line"]))
    for g in tutorial["games"]:
        for s in g["steps"]:
            where = f"tutorial.json {g['id']} {s['id']}"
            for key in ("text", "touchText", "mission"):
                if s.get(key):
                    said.append((where, ("step", g, s), s[key]))
            for part in ("helper", "then"):
                for key in ("text", "touchText"):
                    if (s.get(part) or {}).get(key):
                        said.append((where, ("step", g, s), s[part][key]))
    for f in UI_SENTENCE_FILES:
        for line in read(os.path.join(UI, f)).splitlines():
            code = line.split("//")[0]
            for lit in re.findall(r'"([^"]{8,})"', code):
                if " " in lit and re.match(r"[A-Z]", lit) and not re.search(r"[()+?=&<>]", lit):
                    said.append((f"UI {f}", ("ui", f), lit))

    check_claims(said, buildings, tech, hero, words, fail)
    check_names(said, buildings, item_names, fail)
    check_guided_pay(tutorial, buildings, fail)
    check_reasons(fail, note)


# 11. claims --------------------------------------------------------------------------------------------------------

def recipe_says(buildings, a, ia, b, ib):
    """True when some refiner turns a of item ia into b of item ib."""
    for row in buildings.values():
        for r in (row.get("recipes") or []) if isinstance(row, dict) else []:
            if r["in"].get(ia) == a and r["out"].get(ib) == b:
                return True
    return False


def item_of(word, by_name):
    w = word.lower().rstrip("s")
    w = {"arrow": "arrow"}.get(w, w)
    return by_name.get(w) or by_name.get(word.lower())


def check_claims(said, buildings, tech, hero, words, fail):
    items_re = "|".join(sorted({re.escape(n) for n in [v["name"] for v in load("items.json").values()]}, key=len, reverse=True))
    by_name = {v["name"].lower(): k for k, v in load("items.json").items()}
    for where, owner, text in said:
        low = text.lower()
        covered = []   # spans of numbers a rule has checked

        def ok(m, good, what):
            covered.extend([m.span()])
            if not good:
                fail("claims", f"{where}: \"{text}\" says {what}")

        # "2 wood into 1 plank", "Two wood in, one plank out", "2 wood for 1 plank"
        for m in re.finditer(rf"{NUM} ({items_re})s? (?:in,|into|for|in) {NUM} ({items_re})s?(?: out)?", low):
            a, ia, b, ib = num(m.group(1)), by_name[m.group(2)], num(m.group(3)), by_name[m.group(4)]
            ok(m, recipe_says(buildings, a, ia, b, ib), f"{m.group(0)}, but no recipe turns {a:g} {ia} into {b:g} {ib}")
        # Two things in, one out (15 Nov, the combiner on wood): "2 wood and a stone make a stone arrow", "2 wood and an iron two iron arrows".
        for m in re.finditer(rf"{NUM} ({items_re}) and (an?|\d+) ({items_re})(?: make)? {NUM} ({items_re})s?", low):
            a, ia = num(m.group(1)), by_name[m.group(2)]
            b, ib = (1.0 if m.group(3) in ("a", "an") else float(m.group(3))), by_name[m.group(4)]
            c, ic = num(m.group(5)), by_name[m.group(6)]
            good = any(r["in"] == {ia: a, ib: b} and r["out"] == {ic: c}
                       for row in buildings.values() if isinstance(row, dict) for r in row.get("recipes") or [] if "out" in r)
            ok(m, good, f"{m.group(0)}, but no recipe takes {a:g} {ia} and {b:g} {ib} for {c:g} {ic}")
        # 19 Nov evening, the Tutorial's ammo step: "Better ammo hits harder: {wood} 4, {stone_arrow} 16, {iron_arrow} 20 a shot ...
        # {arrow_tower}": each "{item} N" is the damage a shot of that item does from the tower the line names.
        towers = [k for k in re.findall(r"\{(\w+)\}", text) if isinstance(buildings.get(k), dict) and buildings[k].get("feeds")]
        if towers and "a shot" in low:
            feeds = buildings[towers[-1]]["feeds"]
            for m in re.finditer(r"\{(\w+)\} (\d+)", low):
                dmg = (feeds.get(m.group(1)) or {}).get("damage")
                ok(m, dmg == int(m.group(2)), f"{m.group(0)} a shot, the {towers[-1]} row says {dmg}")
        # "Feed the Hearthfire 30 wood to raise it to level 2"
        for m in re.finditer(rf"{NUM} ({items_re}) to raise it to level (\d)", low):
            lvl = int(m.group(3))
            step = next((s for s in buildings["hearthfire"]["levels"] if s["level"] == lvl - 1), {})
            need = {x["item"]: x["count"] for x in step.get("toNext", [])}
            ok(m, need == {by_name[m.group(2)]: num(m.group(1))}, f"{m.group(0)}, the core asks {need} for level {lvl}")
        # A tower card: "<item>, 1 = 30" or "1 plank is 5 bolts"; the item is the last one named before it.
        if owner[0] == "building" and buildings[owner[1]].get("feeds"):
            feeds = buildings[owner[1]]["feeds"]
            for m in re.finditer(r"1 (?:= |(" + items_re + r") is )(\d+)", low):
                before = m.group(1) or ([x for x in re.findall(items_re, low[:m.start()])] or [None])[-1]
                item = by_name.get(before) if before else None
                per = (feeds.get(item) or {}).get("shotsPerItem")
                ok(m, per == int(m.group(2)), f"{m.group(0)} for {before}, the {owner[1]} row says {per}")
            # 19 Nov night (sim rules 73): "impales up to 5 in its line (iron 7)": the stone arrow's and the named item's pierceAir.
            for m in re.finditer(r"impales up to (\d+)", low):
                ok(m, (feeds.get("stone_arrow") or {}).get("pierceAir") == int(m.group(1)), f"{m.group(0)}, the stone arrow's pierceAir is {(feeds.get('stone_arrow') or {}).get('pierceAir')}")
            for m in re.finditer(r"\((" + items_re + r") (\d+)\)", low):
                item = by_name.get(m.group(1))
                ok(m, (feeds.get(item) or {}).get("pierceAir") == int(m.group(2)), f"{m.group(0)}, its pierceAir is {(feeds.get(item) or {}).get('pierceAir')}")
            for m in re.finditer(r"hit (\d+|twice) times? as hard|hit twice as hard", low):
                n = num(m.group(1) or "twice")
                named = re.findall(items_re, low[:m.start()])
                arrow = feeds.get(by_name.get(named[-1])) if named else None
                base = feeds.get("wood")
                good = arrow and base and arrow["damage"] / base["damage"] == n
                ok(m, good, f"{m.group(0)}, the row's damage is {arrow and arrow['damage']} against {base and base['damage']}")
        # "Stone arrows hit 4 times as hard" in a step: stone arrows against wood on the arrow tower (planks until 15 Nov).
        if owner[0] == "step":
            feeds = buildings["arrow_tower"]["feeds"]
            for m in re.finditer(r"they hit (\d+) times as hard", low):
                n = int(m.group(1))
                ok(m, feeds["stone_arrow"]["damage"] / feeds["wood"]["damage"] == n,
                   f"{m.group(0)}, stone arrows do {feeds['stone_arrow']['damage']} and wood {feeds['wood']['damage']}")
            g, s = owner[1], owner[2]
            for m in re.finditer(r"level (\d)", low):
                ok(m, s["pass"]["trigger"] == "coreLevel" and s["pass"]["count"] == int(m.group(1)) or g["id"] != "guided-stone",
                   f"{m.group(0)}, the step waits for level {s['pass'].get('count')}")
            for m in re.finditer(r"build (\d+) towers", low):
                counted = [x for x in g["steps"] if x.get("mission") == s.get("mission") and x.get("missionCounts")]
                ok(m, len(counted) == int(m.group(1)) and counted[-1]["pass"].get("count") == int(m.group(1)),
                   f"{m.group(0)}, the mission counts {len(counted)} steps")
            for m in re.finditer(r"chops (one|\d+) wood a second", low):
                ok(m, 1 / hero["gatherSecondsPerItem"] == num(m.group(1)), f"{m.group(0)}, the hero gathers one every {hero['gatherSecondsPerItem']} s")
        # A water belt: "2 wood, half a block and an iron a tile".
        if owner == ("building", "belt_water"):
            for m in re.finditer(r"(a|half a|\d+) (wood|block|iron)", low):
                want = 0.5 if m.group(1) == "half a" else 1 if m.group(1) == "a" else int(m.group(1))
                ok(m, buildings["belt_water"]["costPerTile"].get(m.group(2)) == want, f"{m.group(0)} a tile, the row costs {buildings['belt_water']['costPerTile']}")
        # A tech line against its effect and amount.
        if owner[0] == "tech":
            t = owner[1]
            for m in re.finditer(r"(\d+) percent", low):
                ok(m, t["effect"].endswith("Pct") and t["amount"] == int(m.group(1)), f"{m.group(0)}, the effect is {t['effect']} {t['amount']}")
            for m in re.finditer(r"twice as (hard|fast)", low):
                want = 0.5 if "Respawn" in t["effect"] else 2
                ok(m, t["effect"].endswith("Mul") and t["amount"] == want, f"{m.group(0)}, the effect is {t['effect']} {t['amount']}")
            for m in re.finditer(r"(\d+) m further", low):
                ok(m, t["effect"] == "towerRangeAdd" and t["amount"] == int(m.group(1)), f"{m.group(0)}, the effect is {t['effect']} {t['amount']}")
            for m in re.finditer(r"carries (\d+) instead of (\d+)", low):
                ok(m, t["amount"] == int(m.group(1)) and hero["stackMax"] == int(m.group(2)), f"{m.group(0)}, the effect is {t['amount']} and the hero carries {hero['stackMax']}")
            for m in re.finditer(r"fires (two|\d+) bolts a shot", low):
                ok(m, t["amount"] == num(m.group(1)), f"{m.group(0)}, the effect is {t['amount']}")
            # 18 Nov, the ember tree: any other number in a tech line is the row's amount ("reaches 12 m", "twice the ammo").
            for m in re.finditer(r"\b(\d+(?:\.\d+)?|twice|half)\b", low):
                if any(a <= m.start() < b for a, b in covered):
                    continue
                v = {"twice": 2.0, "half": 0.5}.get(m.group(1)) or float(m.group(1))
                ok(m, v == t["amount"], f"{m.group(0)}, the row's amount is {t['amount']}")
        # One off rules, each against the number it repeats.
        lights = read(os.path.join(SIM, "Core", "World.Lights.cs")) + read(os.path.join(SIM, "Core", "Basics.cs"))
        consts = {k: float(v.rstrip("f")) for k, v in re.findall(r"(\w+) = (\d+(?:\.\d+)?f?)", lights)}
        for m in re.finditer(r"nothing arrived for (\d+) s", low):
            ok(m, consts.get("LightWindowTicks", 0) / consts.get("TicksPerSecond", 1) == int(m.group(1)),
               f"{m.group(0)}, the sim's window is {consts.get('LightWindowTicks')} ticks at {consts.get('TicksPerSecond')} a second")
        for m in re.finditer(r"(?:core|hearthfire|main base) half broken", low):
            ok(m, consts.get("LightGoalLow") == 0.5, f"{m.group(0)}, the sim warns at {consts.get('LightGoalLow')}")
        for m in re.finditer(r"within (\d+) m of the hero fire (\d+) percent faster", low):   # 18 Nov: the hero's aura
            ok(m, hero.get("auraRadius") == int(m.group(1)) and round(hero.get("auraSpeedBonus", 0) * 100) == int(m.group(2)),
               f"{m.group(0)}, hero.json says {hero.get('auraRadius')} m and {hero.get('auraSpeedBonus')}")
        for m in re.finditer(r"already has (\d+) mines", low):
            cap = load("limits.json").get("minesPerDeposit", 4)   # the sim's default is 4
            ok(m, int(m.group(1)) == cap, f"{m.group(0)}, limits.json minesPerDeposit is {cap}")
        for m in re.finditer(r"trap row is (\d+) tiles", low):   # 17 Nov: every trap's maxTiles (the sim's default is 4)
            longest = {b.get("maxTiles", 4) for b in buildings.values() if isinstance(b, dict) and b.get("kind") == "trap"}
            ok(m, longest == {int(m.group(1))}, f"{m.group(0)}, the traps' maxTiles are {sorted(longest)}")
        # 19 Nov (the first day checklist): "stone at level 2" is the item's opening level; "4 lumber camps" is the guided opening's count.
        items_all = load("items.json")
        for m in re.finditer(r"([a-z_ ]+?) at level (\d)", low):
            name = m.group(1).split()[-1]
            if name in items_all:
                ok(m, items_all[name].get("level", 1) == int(m.group(2)), f"{m.group(0)}, items.json opens {name} at level {items_all[name].get('level', 1)}")
        for m in re.finditer(r"(\d+) lumber camps", low):
            if owner == ("words", "camps"):   # 25 Nov: the first day checklist ticks at limits.json firstDayCamps (the rules and the early_camps advice read it too)
                camps = load("limits.json").get("firstDayCamps", 0)
                ok(m, camps == int(m.group(1)), f"{m.group(0)}, limits.json firstDayCamps is {camps}")
                continue
            camps = max([s["pass"].get("count", 1) for g in load("tutorial.json")["games"] if g["id"] == "guided-wood"
                         for s in g["steps"] if s["pass"].get("kind") == "lumber_camp" and s["pass"]["trigger"] == "buildingPlaced"] or [0])
            ok(m, camps == int(m.group(1)), f"{m.group(0)}, the guided opening asks for {camps}")
        # Rules with no number: taking down gives the whole cost back (sim World.Remove refunds 1, a ruin 0.5).
        # 21 Nov: since rules 94 (his 20 Nov call, refund-upgrades) the refund is the building's worth, its upgrades included.
        if owner == ("words", "dismantle"):
            sim = read(os.path.join(SIM, "Core", "World.Remove.cs"))
            refund = "Refund(Rules >= RulesRefundWorth ? Worth(b) : PriceAt(b.Kind, b.Pos), b.Wrecked ? 0.5f : 1f"
            if "everything it cost" in low and refund not in sim:
                fail("claims", f"{where}: says everything comes back, the sim's Remove no longer refunds the whole cost")
            if "everything it cost" in low and "upgrades" not in low:
                fail("claims", f"{where}: taking down refunds the upgrades too (rules 94); say so")
            for m in re.finditer(r"\bhalf\b", low):
                ok(m, "0.5f" in refund and refund in sim, f"{m.group(0)}, a wrecked building refunds {refund.split('?')[-1]}")

        # Any number no rule looked at.
        for m in re.finditer(r"\b(\d+(?:\.\d+)?|twice|half)\b", low):
            if not any(a <= m.start() < b for a, b in covered) and not unchecked_ok(low, m):
                fail("claims", f"{where}: \"{text}\" has a number no check knows ({m.group(0)}): teach words_audit.py CLAIMS about it")


def unchecked_ok(low, m):
    """Numbers that are not claims about the game: the key 1 to 9 in a sentence about keys, a percent filled in at run time."""
    return False


# 12. names ---------------------------------------------------------------------------------------------------------

def check_names(said, buildings, item_names, fail):
    keys_spelled = {k.replace("_", " "): b["displayName"] for k, b in buildings.items()
                    if isinstance(b, dict) and b.get("displayName") and k.replace("_", " ") != b["displayName"].lower()}
    for where, owner, text in said:
        # 19 Nov (ui): {id} is an item, building or enemy drawn as its icon, hover for its name; read it as that name
        text = re.sub(r"\{(\w+)\}", lambda mt: str((buildings.get(mt.group(1)) or {}).get("displayName") if isinstance(buildings.get(mt.group(1)), dict) else item_names.get(mt.group(1), mt.group(1).replace("_", " "))), text)
        low = text.lower()
        for old, now in RETIRED.items():
            if re.search(rf"\b{old}s?\b", low):
                fail("names", f"{where}: \"{text}\" says {old}, the game calls it {now}")
        for key, name in keys_spelled.items():
            if re.search(rf"\b{key}s?\b", low) and name.lower() not in low:
                fail("names", f"{where}: \"{text}\" says {key}, its name on screen is {name}")
        if "_" in text:
            fail("names", f"{where}: \"{text}\" shows a raw key with an underscore")
        # A key the sentence names must do what the sentence says.
        for m in re.finditer(r"\b(?:press|key)\s+([A-Z][a-z]*)\b|\(([A-Z])\)|\b(Tab)\b", text):
            k = (m.group(1) or m.group(2) or m.group(3)).lower()
            if k == "act":
                continue   # the touch button, not a key
            if k not in KEYS:
                fail("names", f"{where}: \"{text}\" names the key {k.upper()}, the game binds nothing to it")
        if re.search(r"\btab\b", low):
            weapons = set(re.findall(r"\b(bow|sword|axe|spear|dagger)\b", low))
            if weapons - HERO_WEAPONS:
                fail("names", f"{where}: \"{text}\": Tab switches the hero's bow and axe, not {', '.join(sorted(weapons - HERO_WEAPONS))}")


# 13. guided_pay ----------------------------------------------------------------------------------------------------

BELT_TILES = 24        # the longest belt a guided step sensibly needs: across the clear ring around the fire (22 m)


def cost_of(buildings, kind):
    row = buildings.get(kind) or buildings["walls"].get(kind) or {}
    return dict(row.get("cost") or {})


def check_guided_pay(tutorial, buildings, fail):
    belt = buildings["belt"]["costPerTile"]
    levels = {s["level"]: s for s in buildings["hearthfire"]["levels"]}
    for g in tutorial["games"]:
        if "stepShowSeconds" not in g:
            continue   # First Night has its own checks
        m = load(os.path.join("maps", g["map"] + ".json"))
        pile = dict(g.get("startPile") or m.get("startPile") or {})
        have = {}
        for b in ((m.get("prebuilt") or {}).get("buildings") or []):
            have[b["kind"]] = have.get(b["kind"], 0) + 1
        level = 1
        flowing = set()   # items a wait step started: they keep coming, so a later price in them is only a short wait

        def spend(cost, why, where):
            for item, n in cost.items():
                pile[item] = pile.get(item, 0) - n
                if pile[item] < 0 and item in flowing:
                    pile[item] = 0
                elif pile[item] < 0:
                    fail("guided_pay", f"{where}: the pile is {-pile[item]:g} {item} short for {why} on the costliest path")
                    pile[item] = 0

        def belts(n, where):
            spend({k: v * BELT_TILES * n for k, v in belt.items()}, f"{n} belt{'s' if n > 1 else ''} of {BELT_TILES} tiles", where)

        def build(kind, n, where):
            if n <= 0:
                return
            if buildings.get(kind, {}).get("level", 1) > level:
                fail("guided_pay", f"{where}: needs a {kind}, open at level {buildings[kind]['level']}, the core is level {level}")
            for _ in range(n):
                spend(cost_of(buildings, kind), f"a {kind}", where)
            have[kind] = have.get(kind, 0) + n

        for s in g["steps"]:
            where = f"tutorial.json {g['id']} {s['id']}"
            for a in s["allow"]:
                if a.startswith("place:") and buildings.get(a[6:], {}).get("level", 1) > level and not any(
                        x["pass"]["trigger"] == "coreLevel" for x in g["steps"][:g["steps"].index(s) + 1]):
                    fail("guided_pay", f"{where}: allows {a[6:]}, open at level {buildings[a[6:]]['level']}, the core is level {level}")
            p = s["pass"]
            t, kind = p["trigger"], p.get("kind")
            if t == "buildingPlaced":
                build(kind, p.get("count", have.get(kind, 0) + 1) - have.get(kind, 0), where)
            elif t in ("itemsArrived", "itemsMade"):
                build(kind, 1 - have.get(kind, 0), where)
                belts(1, where)
                if t == "itemsArrived" and kind == "hearthfire":
                    pile[p["item"]] = pile.get(p["item"], 0) + p["count"]   # the step itself promises this much in
                    flowing.add(p["item"])   # 20 Nov: and a belt now brings more while he plays on
            elif t == "buildingLight":
                spend(cost_of(buildings, "belt_junction"), "a junction", where)
                belts(1, where)
            elif t == "pileReached":   # 19 Nov: the step waits for the camps, so it promises this much
                for item, n in p["items"].items():   # 20 Nov (his words): "3 planks passing, cause the rest will follow"
                    pile[item] = max(pile.get(item, 0), n)
                    flowing.add(item)
            elif t == "towerCovers":
                build(kind, p.get("count", 1) - have.get(kind, 0), where)
            elif t in ("towerFed", "towerHolding", "towerLinked"):
                n = p["count"]
                new = n - have.get(kind + "_fed", 0)
                build(kind, n - have.get(kind, 0), where)
                for _ in range(max(new, 0)):
                    spend(cost_of(buildings, "belt_junction"), "a junction", where)
                belts(max(new, 0), where)
                have[kind + "_fed"] = n
            elif t == "coreLevel":
                while level < p["count"]:
                    spend({x["item"]: x["count"] for x in levels[level].get("toNext", [])}, f"core level {level + 1}", where)
                    level += 1


# 14. reasons -------------------------------------------------------------------------------------------------------

def sim_codes():
    """Every refusal or warning code the sim can give, and nothing else (13 Nov: kill source names such as hero_bow in
    Game/SourceCounter.cs are not refusals): the constants of the Reasons class, any other constant the sim hands out as a
    refusal (why = CannotHitAir), and the literal codes the command and placement code fails with (World*.cs, Sim.Commands*.cs)."""
    src, said = "", ""
    for root, _, files in os.walk(SIM):
        for f in files:
            if f.endswith(".cs"):
                text = read(os.path.join(root, f))
                src += text + "\n"
                if f.startswith(("World", "Sim.Commands", "Commands", "Sim.Gates")):   # 19 Nov: MakeGate's codes live in Sim.Gates.cs
                    said += text + "\n"
    body = re.search(r"public static class Reasons\s*\{(.*?)\n    \}", src, re.S)
    body = body.group(1) if body else ""
    codes = set(re.findall(r'\w+ = "([a-z_]+)"', body))
    for name, code in re.findall(r'public const string (\w+) = "([a-z_]+)"', src):
        if re.search(rf"(?:\bwhy|\breason|\bReason|\bWarning) = [^;]*\b{name}\b|Fail\([^;]*\b{name}\b", src):
            codes.add(code)
    codes |= set(re.findall(r'(?:return|Fail\(|Reason = |Warning = |new Result\(false, )\s*"([a-z][a-z_]+)"', said))
    for call in re.findall(r'(?:Fail\(|reason = |(?:return|=>) [^;]*?\? )([^;]*)', said):   # every code inside a choice too: Fail(x == "a" ? "no_stone" : lack)
        codes |= set(re.findall(r'"([a-z][a-z_]+[a-z])"(?! *\+)', call))
    prefixes = set(re.findall(r'Fail\("([a-z_]+_)" *\+', src)) | {"locked_"}
    return codes, prefixes, src, None


def check_reasons(fail, note):
    codes, prefixes, src, _ = sim_codes()
    names = set(load("buildings.json")) | set(load("buildings.json")["walls"]) | set(load("items.json")) | set(load("nodes.json"))
    codes -= names | {"none", "dev", "drill", "building", "fork", "belt_only", "no_tutorial", "ring"}
    words = read(os.path.join(UI, "ReasonWords.cs"))
    lights = read(os.path.join(UI, "LightWords.cs"))
    has_words = set(re.findall(r'\["([a-z_]+)"\] = "', words)) | set(re.findall(r'reason == "([a-z_]+)"', words))
    has_words |= set(load("words.json").get("reasons", {}))   # 28 Nov, FTT-480: a sentence content writes (words.json "reasons", read by ReasonWords.HandContent)
    handled_prefix = set(re.findall(r'StartsWith\("([a-z_]+)"\)', words))
    light_codes = set(re.findall(r'\{ "([A-Za-z_]+)", "', lights))
    tests = ""
    for root, _, files in os.walk(SIM_TESTS):
        for f in files:
            if f.endswith(".cs"):
                tests += read(os.path.join(root, f)) + "\n"
    const_of = {c: n for n, c in re.findall(r'public const string (\w+) = "([a-z_]+)"', src)}
    const_of.update({c: n for n, c in re.findall(r', (\w+) = "([a-z_]+)"', src)})
    internal = {"belt_water", "full", "unchecked", "no_input", "no_output"}   # not a refusal code (a kind name), or worded by Route()
    unmet = []
    for c in sorted(codes - internal):
        camel = "".join(w.capitalize() for w in c.split("_"))
        if c in light_codes or camel in light_codes or not re.fullmatch(r"[a-z]+(_[a-z]+)*", c):
            continue
        if c not in has_words and not any(c.startswith(p) for p in handled_prefix):
            fail("reasons", f"the sim can answer {c}, the screen has no words for it (UI/Scripts/ReasonWords.cs)")
        met = f'"{c}"' in tests or (c in const_of and re.search(rf"\.{const_of[c]}\b", tests) is not None)   # Reasons.X or Sim.X
        if not met and c not in UNREACHED:
            unmet.append(c)
    if unmet:
        note(f"reasons: no sim test reaches these codes yet, listed for shift-sim: {', '.join(unmet)}")
    for p in sorted(prefixes):
        if p not in handled_prefix and p.rstrip("_") not in handled_prefix:
            fail("reasons", f"the sim answers {p}..., the screen has no words for that family")
    for c in OWED_BY_UI:
        if c in has_words:
            # Written with spaces, so the owed match above does not soften this failure too.
            fail("reasons", f"ui now has words for {c.replace('_', ' ')}: take it out of OWED_BY_UI in content/words_audit.py")
    for c in sorted(EXPECTED_SOON):
        if c in codes:
            fail("reasons", f"the sim now gives {c}: take it out of EXPECTED_SOON in content/words_audit.py")
        else:
            note(f"reasons: expected soon from the sim, ui's words are ready: {c} ({EXPECTED_SOON[c]})")
    for c in sorted(has_words - codes - set(EXPECTED_SOON)):
        if not any(c.startswith(p.rstrip("_")) for p in prefixes) and c not in ("same_or_better",):
            note(f"reasons: ReasonWords.cs has words for {c}, a code the sim no longer gives")


if __name__ == "__main__":
    out = []
    run(lambda check, what: out.append(f"{check}: {what}"), lambda line: print(line))
    for line in out:
        print(line)
    print(f"words: {len(out)} failure{'s' if len(out) != 1 else ''}" if out else "words: all checks passed")
    sys.exit(1 if out else 0)
