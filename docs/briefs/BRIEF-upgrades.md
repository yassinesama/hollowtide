# Brief: upgrades, mine limit, depot (25 Nov). His words: the last entry of docs/DESIGN.md

Order: after steps A, B of BRIEF-stone-decisions.md. 1 and 2 go into the build he plays next; 3 and 4 are side tracks that must not hold it up.

## 1. feed-the-towers-core (Opus): two small rules, each with its test first
a. A tier's stock: one field on the tier (a scale of the store, 1 when absent by the load rule of BRIEF-numbers-into-rows), any upgraded tower holds +50% once, not per step. Rounded down, and never under one item's shots. Where the load rule refuses storeMax < shotsPerItem it uses the scaled value.
b. Stone mine limit per fire level: extend the camps' maxByLevel (read it first) so a limit can count only the mines on one kind of node: stone 3 at level 2, 5 at level 3 (level 1 as today). Coal, iron, copper, silver never counted. Refusal words like the camps'.
No numbers typed in code. Both in the live rows only as the fields you need (the numbers are map's). One commit each.

## 2. feed-the-towers-map (Sonnet): the rows, after 1
Towers: plank, stone, iron for arrow, volley, ballista, each with price, damage, rate, range, life, the +50% stock. Today: arrow has only Braced (planks, damage x1.25, rate x1.4), volley and ballista stone and iron. An upgrade hits harder rather than fires faster: plank step about x1.5 firepower (damage x rate) at about 0.8 of the wood per kill, with rate staying at 1.0 to 1.1 at most (Braced is brought in line). Stone keeps what it has (life x2, fire does a tenth). Mine limit rows. The well built base target: content/economy_time.py on nights 1 to 9 with upgrades, stone arrows where armour asks and tier stock: never over 1.0, about 0.85 on the tight nights 5 to 8; the plain 2-towers-for-1-upgrade base passes 1.0 unless it adds camps, mines, belts. Build both bases as --base lines and write them in the result: this is the figure he judges by. Start numbers, tune at most three rounds, report what is out of reach rather than force it. The shape stays: nights 1 to 3 easy, 4 to 6 wood short, wood only fails on 7.
Then step C's waves are re-read with it (the same commit as C if C is not landed). Other buildings' upgrade steps: not now.

## 3. feed-the-towers-art (Opus, his yes): the models
Arrow, volley, ballista with a plank step that reads different from plain and from stone, plus iron where missing: real Blender models in the project's style (see STATE-art.md, existing tier looks in Looks.json). Arrow first. Other buildings: the cheapest readable look (tint or material) and only after the towers. A picture of each on the card, no build by you. Files: models and look rows; nothing under content/.

## 4. feed-the-towers-core, after 1: the depot (design note first)
A belt piece: belt in, belt out, one kind of thing (the first in), its own stock, no link to the pile, no unloader; passes on when the belt after it has room, fills when not. Upgrades raise what it holds: 60, 100, 150, 250, price about a quarter of a storehouse. Extend what exists (belt buffer, storehouse, junction) rather than a second way to store: write the five lines why note (docs/why) and the shape you pick, send it to the lead, WAIT for shift-audit's yes before code. Then the hollowtide-add-to-game steps: row, look, icon, key, card text (map, art, screens as needed, through the lead). Its name is for him to choose; until then "Depot".
