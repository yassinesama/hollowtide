# Brief: upgrades, mine limit, depot (25 Nov). His words: the last entry of docs/DESIGN.md

Order: after steps A, B of BRIEF-stone-decisions.md. 1 and 2 go into the build he plays next; 3 and 4 are side tracks that must not hold it up.

## 1. feed-the-towers-core (Opus): two small rules, each with its test first
a. A tier's stock: one field on the tier (a scale of the store, 1 when absent by the load rule). CHANGED 25 Nov: it differs per step (plank x1.2, stone x1.5, iron x2, each against the plain tower, never multiplied together). Rounded down, never under one item's shots; where the load rule refuses storeMax < shotsPerItem it uses the scaled value. Check that a tier can also scale damage, rate, life and range against the plain tower; add what is missing the same way.
b. Stone mine limit per fire level: extend the camps' maxByLevel so a limit can count only the mines on one kind of node. CHANGED: stone 4 at level 2, 8 at level 3 (level 1 as today). Coal, iron, copper, silver never counted. Refusal words like the camps'. It is a stand in: in the end no limit, the map limits. Build nothing else on it.
No numbers typed in code. One commit each.

## 2. feed-the-towers-map (Sonnet): the rows, after 1. REPLACED 25 Nov, his words are the last entry of docs/DESIGN.md
a. Steps, each against the plain tower, the same on arrow, volley, ballista (Braced becomes the arrow tower's plank step):
   plank: damage x1.2, rate x1.15, stock x1.2, life x1.25
   stone: damage x1.4, rate x1.3, stock x1.5, life x2, fire does a tenth, range x1.1
   iron: damage x1.6, rate x1.5, stock x2, range x1.2
   Firepower 1.4, 1.8, 2.4 times plain, wood per kill 0.83, 0.71, 0.63. Iron keeps stone's life and fire rule unless that cannot be done (say so). Rule and content check: damage grows at least as much as rate at every step. Stock is rounded down on small stocks: report the stock each tower really gets.
b. Price rule (buildings, upgrades, the fire): level 1 wood and planks; level 2 wood, planks, blocks; level 3 wood, planks, blocks, iron. Upgrade steps: plank wood and planks, stone adds blocks, iron adds iron. Land now: the three towers' steps, and planks on the fire's 2 to 3. Every other row: write the proposed table in docs/briefs/RESULT-prices.md (row, today, proposed, only what changes) and send me the short version; do NOT land those before his yes. A thing needed to make the first plank (camp, sawmill, first belts) or the first block, iron cannot ask for it: list these as exceptions with the reason. The content check that refuses a price missing a resource of its level lands with the table (exceptions named in the rows, not typed in the check).
c. Mine limit rows 4 and 8. The calculator confirms them against the target: stone dug and stone needed, nights 3 to 9, at 3, 4 and 5 mines.
d. The target: content/economy_time.py on nights 1 to 9. The well built base (upgrades, stone arrows where armour asks, tier stock) never over 1.0, about 0.85 on nights 5 to 8; the base of 2 plain towers for 1 upgrade passes 1.0 unless it adds camps, mines, belts. Both bases as --base lines in the result. At most three tuning rounds; report what is out of reach rather than force it. Nights 1 to 3 easy, 4 to 6 wood short, wood only fails on 7. Step C's waves are read again with it. Other buildings' upgrade steps: not now.

## 3. feed-the-towers-art (Opus, his yes): the models
Arrow, volley, ballista with a plank step that reads different from plain and from stone, plus iron where missing: real Blender models in the project's style (see STATE-art.md, existing tier looks in Looks.json). Arrow first. Other buildings: the cheapest readable look (tint or material) and only after the towers. A picture of each on the card, no build by you. Files: models and look rows; nothing under content/.

## 4. feed-the-towers-core, after 1: the depot (design note first)
A belt piece: belt in, belt out, one kind of thing (the first in), its own stock, no link to the pile, no unloader; passes on when the belt after it has room, fills when not. Upgrades raise what it holds: 60, 100, 150, 250, price about a quarter of a storehouse. Extend what exists (belt buffer, storehouse, junction) rather than a second way to store: write the five lines why note (docs/why) and the shape you pick, send it to the lead, WAIT for shift-audit's yes before code. Then the hollowtide-add-to-game steps: row, look, icon, key, card text (map, art, screens as needed, through the lead). Its name is for him to choose; until then "Depot".

## 5. feed-the-towers-core, before 4: armour never brings a hit to 0 (his words: last entry of docs/DESIGN.md)
A physical hit that armour brings under 1 does 1, never more than the hit did before armour. Immune, shield and dome still do 0 (a hit that is 0 before armour stays 0). The armour step is written three times in sim/Core/World.Towers.cs (247, 412, 597): one shared function, so the real hit and the expected hit cannot differ. The 1 is a content row number, not typed. Test first: armour 3 against a small hit gives 1, immune gives 0, a big hit is unchanged. Then content/economy.py follows (map, with step C: the waves are read with it).
