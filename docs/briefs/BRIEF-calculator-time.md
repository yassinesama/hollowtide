# Brief: the calculator gets a clock (feed-the-towers-pages, 25 Nov)

His words: end of docs/DESIGN.md. File: content/economy.py (a second module beside it is fine). Plain Python, every number from rows, no heavy run, no game run. Read STATE-pages.md, RESULT-economy.md.

Per night, from the rows: each group's count, delaySeconds, secondsApart, follows; road length per rift (one number per rift from the map) and each monster's speed give when it reaches the towers. Steps of about 10 s. Base: --base counts, --tier, --item per tower kind. Three answers per night, each a share where 1.0 is the limit:
1. Pay: total need over made (exists; keep, stone included).
2. Kill: the most life arriving in any 20 s against what the base removes in 20 s at full fire (rate x damage x vs, tiers, armour).
3. Deliver: second by second, each tower kind's stock, minus what it fires, plus its share of the belts; the second each kind runs dry and for how long. --cut-from T --cut-for N: the feed is cut (burnt belt), so a bigger stock shows its worth.
Then one table of choices at today's prices: one more tower of each kind, each tier of each tower, a camp, a mine: cost in wood and stone, what it adds to answers 1, 2 and 3 (read what a tier changes: stock, rate, damage).
What-ifs on the command line: --set (exists), --tempo 0.5 (every delaySeconds halved), a night count multiplier (--count 1.5 or per night). Content untouched.
Say where the model is weak: single target, every tower sees every monster. One line per table on what it says, for a beginner.
Proof: his game ~/Library/Logs/hollowtide/runs/2026-11-25-182344-abbey.jsonl (read his orders from it to get the base at each dusk: towers built and lost, camps, unloaders, belts; wood only, no upgrades, content 1ac41246, held nights 1 to 8 and lost 9). Answer 3 must show his base running dry on night 8 and not before night 7. If it does not, say so with the numbers; never tune the model to fit. The road length and belt shares are the likely suspects.
A short "how to read it" at the top of RESULT-economy.md. Commit by explicit path, STATE-pages.md, flow.d2 if a box changes. Card calculator-time. One line to the lead.
Map is landing rows (stone counts, recipe, armour, waves): use an exported commit for --content until told otherwise.
