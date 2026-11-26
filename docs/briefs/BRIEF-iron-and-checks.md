# Brief: iron step cheaper and tougher, and four checks from his 21:22 game (26 Nov)

His game log: /Users/yassineboujida/Library/Logs/hollowtide/runs/2026-11-25-212239-abbey.jsonl (build "quick", rules 122).

## iron-step (map): content/buildings.json, the tiers

His words: "the cost in iron of the turret upgrade are a little high. 80 iron is quite the number" and "I expected the iron tower to be way more resistant". He said yes to the prices.

- Iron in the iron step: arrow tower 40 to 25, volley tower 60 to 35, ballista 80 to 50, tesla 80 to 50, catapult 100 to 60. The rest of each price stays. Why: one forge gave him about 65 iron a day from day 5, and all his towers to iron cost 820.
- Life: the iron step of the arrow tower, volley tower and ballista writes "hpScale": 1.0, so an iron tower has the 400 life of a stone one. Set it to 2.0 (800). 2.0 is the brain's reading of "way more resistant"; he has not seen it yet.
- The calculator and its frozen rows follow as usual.

## rebuild-step (core): a rebuilt tower keeps its step

He thinks his iron towers came back plain after a rebuild ("maybe they don't come back as iron if I rebuild them"). By the code (World.Rebuild) the ruin keeps material, step and life, but no test says so and nobody looked at the picture.
- A rules test: wreck an iron tower, rebuild, it is iron with iron life and iron numbers.
- Look at what the screen shows while it rises at night (rules 101): if it reads as a plain tower or a bare site for the rest of the night, say so on the card; that is likely what he saw. Towers 1310730, 1310736 and 1310758 were iron, wrecked and rebuilt at night (ticks 38386 and 42040).

## replay-drift (fight): the replay of this game drifts from what he played

In his game tower 1310730 stood on day 7 (its upgrade at tick 32215 was refused for iron, not for being a ruin); in make his-bases on the same commit it is a ruin at dusk 7. Find where the replay and the quick build part ways.

## calc-log (pages): content/economy_time.py on his log

- It stops on his log: "tesla_tower has no feed wood". A tower with no wood feed must not stop it.
- --run does not read UpgradeBuilding orders nor what each tower shoots, so it counts every tower as plain. With plank steps and stone arrows typed by hand it still calls nights 5 to 8 overrun and 122 to 200 s long; his real nights 5 to 8 lasted 70, 85, 60 and 110 s. Read the steps and the ammunition from the log first, then say on the card what is left of the gap (it leaves out the hero, soldiers, walls, traps and splash by its own list).
