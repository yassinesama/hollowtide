# Brief: economy calculator (feed-the-towers-pages, 25 Nov)

**Moved to feed-the-towers-pages, part 1 only.** feed-the-towers-map lands the ammunition rows at the same time (part 2 below is void; after its commit, run the four tables on the new rows too and add them to the result). You write only content/economy.py, docs/briefs/RESULT-economy.md, docs/briefs/STATE-pages.md, tmp/economy/. The working content/buildings.json is being edited by map: read rows from an exported commit (--content), never the live folder, until map's commit is in. No heavy run until the lead says the build is done: plain Python and reading logs need none. tmp/economy/campprobe and campprobe.log are map's measure of his seven camps (the trees near them end with about 1 wood of 40, regrow 0.25: look whether regrowth is the limit). Where it says STATE-map.md at the end, write STATE-pages.md.

**Goal, his words.** "I just want pure ideal economy numbers to have an idea." "When you design a wave it would be great to kind of have an approximation of the wood necessary. And then how the wood is spent through the type of turrets." "1 ballista ammo = 1 wood, for the volley maybe 2 volley ammo = 1 wood and 3 for the arrow turret. And reduce by a lot the stock they each can have so it really becomes a supply game."

**Target the tables should help reach.** Nights 1 to 3 easy; nights 4 to 6 wood production short; then supply (belts, unloaders) short; wood only strained on night 5 and failing on night 7; a beginner reaches night 4 with the fire hit.

**Read.** docs/briefs/STATE-map.md (Wood experiments), docs/briefs/RESULT-wood-experiments.md (A, and the Lead's check), content/counters.py (how it loads rows; check its formulas against sim/ where it matters). Training stopped, no subagents, do not push. Heavy runs only through `bash unity/tools/with-lock.sh --no-grant ...` or a make target, one at a time.

## Part 1: content/economy.py

Every number comes from the content rows, none typed in the code. `--content <folder>` picks another set of rows (needed: run A is content b41e48cf in unity/build/content-export, today's rows differ). Command line overrides change any row for a what-if. No map, no positions. Where a rule lives only in sim/ and not in a row, read it from sim/, name file and line in a comment, and list it in the result as "not a row". It prints four tables:

1. Per tower kind and feed: wood per minute at full fire, seconds its own stock lasts, damage per wood against each monster class. Splash, cone and pierce: single target numbers, and say so. A feed that is made from wood and something else (stone arrows): count the wood in its recipe and name the rest.
2. Per monster kind: wood per kill by each tower kind (life divided by damage with the class multiplier and armour as sim does it, rounded up to whole shots, divided by shots per wood), and the cheapest tower. A tower that cannot hurt it or cannot aim at it (flyers) says "cannot".
3. Per night of the abbey map: wood need with the cheapest tower for each monster (ideal) and arrow towers only (worst), split by tower kind. Beside it the wood the player can make in that day plus dusk plus night (camps allowed at each fire level times the real cutting rate, season counted), and need over made. Night scaling of life or count, splits and summons are counted if sim does them; say what is left out. State the fire level assumed on each night.
4. Supply for a base given as counts (arrow, volley, ballista, camps, unloaders, belts): wood per second eaten at a firing share, what camps and unloaders give, belts needed (belt speed over spacing, winter counted), and the second each tower kind runs dry.

**Check.** On content b41e48cf with his base (29 arrow, 19 volley, 15 ballista):
- Run A's shots must give A's ammunition wood (2,081) within a few percent.
- The wood made by his camps from dusk 5 to dawn 9 must come near 4,580, per day and per night too, not only the total. This check is worthless if the rate is fitted to the same 4,580: first predict it from camps times the row rate with everything sim does to it, print that gap, and explain it from sim/ (why 6 to 7 wood a second by day, 4.6 on winter night 8, when a row says 1 a second). Camps he owned: read them from the save. If a measured rate is still needed, take it from nights 5 and 6 and test it on 7 and 8, and say so.
- Third check: take the waves of nights 5 to 8, print table 3's ideal and worst beside what A really fired each night (the result file has it). No pass mark; the ratio tells us how much real play wastes or saves, and that is the number a wave designer needs.

Write tables and gaps to docs/briefs/RESULT-economy.md (plain words, one line under each table: what it says). Commit economy.py, RESULT-economy.md by explicit path. Then send feed-the-towers-lead one line and go on with part 2.

## Part 2: target balance on a copy. Nothing under content/ changes, nothing is built

Make the copy with a small script (like tmp/wood-experiments/mkcontent.py) from TODAY's rows, in tmp/economy/: ballista wood feed 6 to 1 shots per wood (volley stays 2, arrow 3), tower stocks cut to about 20 seconds of fire (arrow 30 shots, volley 8, ballista 6; the same 20 seconds for every other feed; list each old and new value). Look first how a stock is counted (shots or items) and what one carried load or one belt item does with a small stock: if an item is refused or lost when the stock has less room than it gives, say it.

Then: (a) the four tables on these numbers; (b) the guided tutorial games (`make ui-newcomer-guided`) and the content check on a COPY of the repo's files in tmp, never on the live rows, at today's numbers and then at the new ones, three seeds each, and say per step what got slower or stuck on nights 1 to 3. Monster life per night is NOT decided: do not touch it. Add both to RESULT-economy.md, write docs/briefs/STATE-map.md, commit, tell the lead one line.

**Board.** Card economy-calculator: start, ping every 15 minutes, one note when both parts are done, stop. The lead moves the card.
