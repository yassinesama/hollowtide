# Why the content numbers are what they are

JSON has no comments, so the reasons live here. Every number is a starting value (assumed, not measured). Balance runs through tools/headless in week 3 will move them; when a number moves, write the new value and the reason here under a dated line.

Run the content check before every commit:

```
python3 -I /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/content/check.py /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/content
```

It checks that every item, enemy and unit named anywhere exists, that every map node purity is 0.5, 1 or 2, that the counter matrix of /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/DESIGN.md section 4 is literally true, and it prints the rates per minute. Once sim-tests exists, `dotnet test` also runs (the shape check shift-sim owns).

## The one rule behind the rates: everything divides by 30

Satisfactory's lesson (research/satisfactory/FACTORY.md): rates that divide cleanly let a beginner do the factory maths in their head. Here everything is 30 or 60 items per minute.

- A drill on a normal node makes 60 a minute (one item a second). A poor node (0.5x) makes 30, a rich one (2x) makes 120.
- A belt carries 120 a minute (speed 1.5 metres a second, one item every 0.75 metres). So one belt carries exactly two normal drills, or one rich drill.
- A forge eats 30 ore and makes 30 iron. One drill feeds two forges.
- A fletcher eats 30 wood and makes 60 arrows. One arrow tower at full fire eats 60 arrows. So one fletcher feeds one arrow tower, and one wood drill feeds two fletchers.
- Iron arrows: 30 wood plus 30 iron makes 60 iron arrows. One forge plus half a wood drill feeds one arrow tower on iron arrows.
- Fire arrows: 60 arrows plus 60 coal makes 60 fire arrows. One fletcher of arrows, one coal drill, a second fletcher, one tower.
- Kiln and pot maker make 30 a minute; the towers that eat their output (frost on crystal, catapult on anything, flame on fire pots) fire 0.5 shots a second, which is 30 a minute. One refiner feeds one tower.
- Copper and lapis and coal towers fire once a second: one drill feeds one tower.
- Silver: one normal node gives 60, the tesla on silver eats 30 and the holy tower eats 30. So one silver node feeds exactly one of each, and the second node is the choice.

Every tower: one item is one shot. A tower at night with nothing to shoot eats nothing. Hopper of 10 everywhere, so a hopper is ten seconds of fire at 1 shot a second.

## Towers

- Arrow tower fires 1 a second (the contract example said 1.5; 1 gives the clean 60 a minute).
- Plain arrows are `physical`, iron arrows `pierce`, fire arrows `fire`. That is what makes "husks shrug plain arrows but die to iron arrows" true.
- Catapult has a minimum range of 5 metres so it cannot defend itself; it wants a wall and an arrow tower in front.
- Fire pots hit as `fire`, ice pots as `frost`, stone as `rock`. The first try had all three as rock and the check caught that fire elementals then did not care about ice pots.
- The holy tower's `wallRepairPerSecond` is the "mends walls near it a little" line of DESIGN.md.

## Enemies and the counter matrix

The words in DESIGN.md section 4 became numbers like this: "dies to" means a weakness of at least 1.5x for that damage kind; "shrugs off" means immune (0x) or the tower cannot reach it (a ground only tower against a flyer). check.py prints the whole table.

- Bats are immune to rock and frost on top of flying, so "shrugs catapult and frost" stays true even if a later tower hits air.
- Husks are immune to physical and fire. So plain arrows tink off and flame does nothing, as written.
- Ghosts are immune to physical, pierce, rock and lightning, weak to holy (2x) and fire (1.5x).
- Golem one hit does 140, a stone wall piece has 400 hp, so three hits break it ("breaks any wall in three hits").
- The rift mother resists small arms (physical at 0.25x, pierce at 0.5x) and takes 1.5x from rock and holy. 2500 hp. She spawns one runner every 3 seconds while walking.
- Extra fields the sim needs for the specials: `targets` (the bat goes for extractors), `ignitesOnTouch` (fire elemental), `freezesTowerSeconds` (ice elemental, 10 s), `spawns` (boss), `boss`, `size` (for picking and drawing).

Golems die to catapult and tesla; DESIGN.md sections 3 and 4 agree on that since 2026-11-03.

## Waves

Counts are written out per night already grown (32, 40, 48, 48, 60, 80 runners since 6 Nov, four times the first list). `nightlyGrowth` is only for nights after the list, if an endless mode ever exists. Each count is per rift, so night 1 is 64 runners in total on a two rift map. `spawnOverSeconds` spreads a rift's wave over the first minute of the night. Boss on night 3 from the west rift (index 0) and night 6 from the east rift (index 1), so both lanes get one boss.

The ring 1 enemy list is runners, bats, fire and ice elementals. Nights 3 to 6 also name husks, ghosts and the golem (rings 2 and 3); every enemy has a `ring` field, so a ring 1 build can drop rows above its ring.

Winter (nights 4 to 6) moves the mix to husks, ice elementals, ghosts and golems as DESIGN.md section 8 says; runners stay as filler.

## The Hearthfire

Five levels. `woodToReach` is a step, not a running total: it is what the Grow button takes from the pile to go from the level before to this one (the sim reads it that way, Sim.Commands.cs GrowHearthfire). So 30, 60, 120, 240, which is 450 wood from level 1 to 5 (doubling, so the fire is a steady wood sink). Each level gives 5 more unit room and pushes the light out by 6 metres: 20, 26, 32, 38, 44 m. At 3 m a level the review found the growth invisible; 6 m is about one tower range per two levels, and it reaches the second ring of nodes at level 4.

Watch: level 5 asks 240 wood at once while one camp makes 60 a minute (4 minutes of a camp). If Yassine finds level 4 to 5 a wall, halve that last step to 120.

The Hearthfire is the base storehouse: anything a belt or the hero brings joins the pile (no `accepts` list; the sim treats it as a storehouse).

## Seasons

As in DESIGN.md: summer 2 minutes of day and 2 of night, winter 1 min 30 of day and 2 min 30 of night. Woods regrow 7.5 wood a minute per tree in summer and half that in winter (6 Nov, build 7).

## Hero

Speed 6 metres a second: faster than every unit (the fastest is 3.5) and faster than every enemy (the bat is 5), so the hero can always reach the tower that runs dry. Fields beyond the contract list: `bowShotsPerSecond`, `swordHitsPerSecond`, the two damage kinds, `loadSecondsPerItem` (0.2 s, a full stack of 10 in two seconds) and `revealRadius` (10 m).

## Map "First light" (content/maps/first.json)

Picture: /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/map/first.png (drawn by docs/map/draw_map.py from the JSON).

- 200 by 140 metres. Positions are metres with the Hearthfire at (0, 0), x east, y north, so x runs from minus 100 to 100.
- Inside the 20 metre start light: six woods (two added 6 Nov, build 7), two quarries, one poor iron seam, one coal seam, one lapis vein on the lake side. That is everything ring 1 towers eat.
- Halfway (40 to 55 m): a normal iron seam, copper west and copper south east, a rich quarry and a rich lapis vein on the north shore of the lake, a far woods.
- Far, in the fog (70 m and more): both silver veins (one rich), a rich coal seam, a rich iron seam. Every rich node is out in the fog, so pushing out is worth it.
- The lake sits between the keep and the east rift. In summer the east road bends north around it; in winter it freezes and the east road goes straight across, so a wall built on the north shore is suddenly beside the road instead of on it.
- Rifts at 88 metres east and west. A runner (4 m/s) needs about 22 seconds straight to the keep, more around the lake.
- Two ruins: south west (20 iron, 20 coal), north (20 copper, 10 silver, a taste of silver before the veins are reached).
- Node amounts are small near the keep (250 to 400) so the near nodes run dry around day 4 and the factory has to creep outward, as DESIGN.md wants.
- `startPile` is 40 wood and 20 stone (asked by shift-game-design). The real opening, since the Hearthfire is the storehouse and the drill costs 15 wood: a lumber camp on the nearest woods (15) and a belt of about 12 m to the fire (6 wood at 0.5 a metre) leave 19 wood. One arrow tower (10 wood, 10 stone) right away; the fletcher (15) and the second tower (10 wood, 10 stone) come from the first minute of the camp plus the hero chopping by hand (1 s a wood). So both towers stand before dusk of day 1 without waiting.
- The `id` on every node, rift, ruin and water polygon is extra to the contract, to let tests and logs name them.

## Tuning 2026-11-03, after the first headless run

The first honest run with the sim's bot (`make headless`, ring 3) was lost on night 3: bats flew to the two drills on night 2 and killed them, and the 2500 hp rift mother had no answer with arrow, flame and frost only. Changes:

- **resist now means the share of damage removed**, the way the sim reads it (resist 0.25 = takes 75 percent). I had written it the other way round. The rift mother's numbers were flipped to keep the intent: physical 0.5 removed (takes half), pierce 0.25 removed. The golem's holy 0.5 is the same either way. check.py uses the sim's meaning now.
- **Bats first come on night 3** (2 per rift), not night 2, so the first two nights teach the ground lane before anything flies.
- **Drill hp 100 to 250**, so two bats need about 30 seconds to kill one: enough time to see it and walk an arrow tower or the hero over.
- **Rift mother 2500 to 600 hp, speed 0.8 to 0.6, one runner every 5 s instead of 3.** A ring 1 build only has arrow, flame and frost; she takes full damage from flame and frost and half from plain arrows. Slower means longer under fire. When the catapult and the holy tower land (ring 2 and 3), raise her back toward 2500; check.py already proves catapult and holy hurt her 1.5x.
- **Husks on night 3 cut from 4 to 2 per rift** (they only appear in a ring 2 build anyway, which drops them in ring 1). Winter husk counts lowered by one each night.
- **New enemy rift_warden** (ring 2): 1500 hp, stationary, targets nothing, guards its rift; killing it closes the rift. No weakness on purpose: the expedition (hero plus called units) is the answer, not a tower.

Result with `--ring 1`: nights 1 and 2 clean, night 3 with the boss survived with the fire at 427 of 500. The bot then loses on the morning of day 4 to two leftover enemies, with one of its two towers starved and its drills not rebuilt. The bot only ever builds two plain arrow towers and leaves 200+ wood unspent, so the remaining loss is the bot, not the numbers: a human line of arrow, flame and frost covering the drills should hold. Asked shift-sim for a bot that spends the pile on a flame and a frost tower to prove it.

## Ring 0, the smallest slice (2026-11-03)

Asked by Yassine through shift-game-design: the first thing he plays is one tower and only what feeds it. Ring 0 rows: items wood and arrow; buildings drill (on woods it is the lumber camp), belt, splitter, fletcher, storehouse, arrow tower, palisade, Hearthfire; enemy runner. The sim drops every recipe and tower feed that uses an item above the build's ring, so the fletcher only makes plain arrows and the arrow tower only shoots them. Waves are filtered by the enemies' ring, so nights 1 to 3 are 8, 10, 12 runners per rift and nothing else.

- Drill cost 10 wood plus 5 stone became 15 wood, and the splitter 5 wood plus 2 iron became 8 wood, so the ring 0 factory runs on wood alone (ring 1 pays a little more wood and no stone for them).
- The arrow tower keeps 10 wood plus 10 stone on purpose: no stone can be mined at ring 0, so the start pile's 20 stone buys exactly two arrow towers. Two towers is the ring 0 cap without a new field.

Result with `--ring 0`: the bot builds its two arrow towers in the first minute and wins all six nights, killing 162 runners. It loses no building and the Hearthfire never takes a hit. So ring 0 is easy, which suits a first play. If it should bite, add runners to nights 2 and 3 rather than making runners stronger.

### Yassine's ring 0 numbers (content/rings.json)

A row in the normal files holds one value for every ring, so numbers that are for ring 0 only live in content/rings.json: per ring, a patch per file. Objects merge key by key, anything else (a number, a list) is replaced whole. content/ring_view.py writes the merged view a ring sees, for checking and for headless until the sim merges it itself.

- Fletcher at ring 0: 1 wood makes 10 arrows (2 s), 300 a minute. This is Yassine's explicit choice: "1 wood = 10 arrows and the tower fires faster". At ring 0 one maker feeds two towers through a belt fork, which is the lesson the fork is for, and the belt (120 a minute) is the limit per tower, not the wood. Our "one maker per tower" rule holds from ring 1 up only. On 2026-11-04 Codex's review (docs/reviews/codex-C-world-content-2026-11-04.md) flagged the 300 against a tower's 120. I changed it to 1 wood to 4 arrows (ring 0 still won 18 of 18), then reverted it the same day on shift-game-design's word, since the number is Yassine's. check.py now runs every check on each ring's merged view as well; the one maker per tower rule lists ring 0 as a named exception with this reason.
- Arrow tower at ring 0: 2 shots a second (ring 1 keeps 1).
- Runner at ring 0: 16 hp and no weakness to physical, so a plain arrow (8) kills it in exactly 2 hits, and so does the hero's bow (10). Ring 1 keeps 30 hp and the 1.5x weakness.
- Ring 0 waves: 4, 6, 8 runners per rift on nights 1 to 3, then 10, 12, 14 (about 20 percent a night), written out because the sim only uses nightlyGrowth past the end of the list.
- Wood: unchanged and already easy. Four woods in the start light at 14 to 16 m (300, 300, 250, 250 wood), hand gathering 1 s an item, the lumber camp 60 a minute. Start pile unchanged (40 wood, 20 stone), so two arrow towers can be bought.

Result, headless `--ring 0` on the merged view: won all six nights, 108 runners killed with 271 shots, no building lost, the Hearthfire never hit.

- Ring 0 night 1 spawns over 60 s instead of 30 (2026-11-04, shift-game-design from the journeys walk): the hero's bow alone killed night 1's 8 runners within a minute, before any tower fired. Spread over a minute, a tower gets to fire on the first night. The count stays at 4 per rift. It is a per night "spawnOverSeconds" on the night 1 row in rings.json. The sim reads only the file level value today, so this waits on shift-sim to read the per night one; until then ring 0 plays as before (still 18 of 18 won). Live since shift-sim f69690b, which also brought working belt merges and towers that hold fire on enemies they cannot hurt. Rerun on f69690b, seeds 1 to 3:
- Ring 0: 18 of 18 won (first and gen-1 to gen-5).
- Full ring: first L5 L5 L6, gen-1 L4 L3 L3, gen-2 L5 L4 L5, gen-3 L3 L3 L3, gen-4 L3 L3 L3, gen-5 L4 L5 L5. The same as before, cell for cell. shift-sim's own table had first as L6 L5 L6, one day apart on seed 1, most likely a working tree difference.

### Second pass, same day

- Ring 0 nights 4 to 6 now bite a little: 22, 30, 37 runners per rift, spawned over 30 s instead of 60 (ring 0 only, through rings.json; the sim has one spawn window per waves file, not per night). With only two towers affordable, 40 on night 6 was a loss and 34 was untouched; at 37 the towers' hoppers drop to 65 and 88 percent on night 6 and the run is still won. That is the lesson: feed rate matters.
- Ring 0 ruins give wood and arrows (40 wood plus 60 arrows, 60 plus 60) instead of minerals nothing at ring 0 uses. rings.json patches maps under "maps/first".
- Bats, all rings: 1, 2, 2, 3 per rift on nights 3 to 6 (was 2, 3, 3, 4), and drills 400 hp (was 250). In the full ring run the drills now fall only at the very end of night 3. The run still ends at dawn on day 4: night 3 (the rift mother plus husks) takes the fire from 485 to 79. The next lever is the husks or the boss on night 3, or a bot that builds iron arrows. "Bats prefer units and towers" needs a sim change (today `targets` only knows "extractor" or not).

### Husks off night 3 (decided by shift-game-design, same day)

Husks now first come on night 4, the first winter night, so the night 3 boss is the whole lesson of that night and iron arrows are the night 4 answer (a reason to find iron on days 3 and 4). In the full ring run, night 3 now ends with the fire at 437 of 500 instead of 79. The run is still lost 22 seconds after dawn: the rift mother walks 0.6 m/s, reaches the keep just as the night ends, and burns the fire out in daylight.

I tried making her arrive mid-night (0.9 m/s), and then a weaker, faster boss (400 hp, 0.8 m/s). Both lost during night 3. The bot's boss lane has one arrow tower (she takes half from plain arrows) and a flame tower whose 5 m reach barely touches her path; its frost tower is on the other side of the keep. So the result measures the bot's tower placement, not her numbers. Back to 600 hp at 0.6 m/s. Two questions for the sim and the design: do enemies alive at dawn keep walking in daylight (today they do), and can the bot place its towers on the boss's lane, or print the boss's hp each second, so her numbers can really be tuned.

Answered by shift-game-design (assumed, Yassine may overrule): the Hollow cannot stand sunlight. Anything alive at dawn burns away in 5 seconds, boss included, and leaves no loot. So a night is also survived by holding until dawn, and a boss that arrives late is no longer a loss in daylight. The rift mother stays at 600 hp and 0.6 m/s until shift-sim's boss lane bot and the boss hp print (every 5 s) land; tune her then.

### The rift mother, tuned with the boss lane bot

shift-sim's `-- run --boss-lane` puts an arrow and a frost tower on her lane and prints her hp every 5 s. At 600 hp and 0.6 m/s she came into reach only for her last 12 m, just before dawn, and burned away at sunrise with 294 hp left: no fight at all. At 0.8 m/s she arrives about 30 s before dawn and the fight happens in the night. Tries at 0.8 m/s: 600 hp, the fire goes out with her at 103; 500 hp, the fire goes out with her at 3; **450 hp, she dies and the fire ends the night at 97 of 500**. That is a near miss for a bot whose lane frost tower stayed empty all night (the hero never got lapis into it). A player who feeds the frost tower wins it with room to spare. Set: 450 hp, 0.8 m/s.

After that the full ring run falls on night 5, carrying the 97 into day 4 and 92 into day 5: the fire never heals. Proposed to shift-game-design: the fire mends during the day (or when fed wood), so one close night does not doom the run.

### Everything can be hit

Yassine's rule: every building has hp, and the Hollow hit whatever is in reach on their way to the fire. Belt pieces now have 40 hp and splitters 60 (a runner at 5 a second cuts a belt piece in 8 seconds). Every other row already had hp: towers 200 to 250, drill 400, refiners 150, storehouse and barracks 300, outpost 250, Hearthfire 500, palisade 100, stone wall 400, gate 150. Enemies keep one `damage` number for units, buildings and walls alike; no separate building damage, since the golem's 140 already gives "breaks a wall in three hits". check.py now fails if any building, wall or enemy lacks these numbers.

### The fire mends by day, and walkers versus breakers

- Hearthfire `healPerSecondByDay` 2.75, in daylight only: a 2 minute summer day gives back 330 of 500 (about two thirds), a 90 second winter day 247. A bad night still costs the next one. Example: night 3 ends at 97, day 4 (winter) brings it to 344, not 500.
- Every enemy has `behaviour` (Yassine). A walker goes around and only attacks what fully blocks its path: runner, bat, fire and ice elementals, ghost. A breaker smashes the nearest wall or building on its way: husk, golem, rift mother. The rift warden is a walker, since it stands still and smashes nothing. check.py fails on any other value.

### Rerun after shift-sim 9f1323d (walkers and breakers, day heal, hand fed frost)

- Ring 0: unchanged and won, all six nights; the sim now merges rings.json itself (same result with and without my merged copy). Fire 500 at every dawn, night 6 hoppers at 64 and 88 percent.
- Full rings, boss lane bot: fire at dawn 500 (day 2), 485 (day 3), 472 (day 4), 396 (day 5); lost 52 s into night 5. Night 3 held: the boss broke the lane flame tower (breakers smash buildings) and fell to 36 hp before dawn burned her. Night 4 (first husks, breakers) smashed a frost tower, the storehouse, an arrow tower and four drills; the bot rebuilt one tower. Night 5 (32 per rift with ghosts, ice elementals, husks) found too few towers and no flame tower left.
- Night 3 lapis: 30 lapis in the pile at dusk plus the 10 in the hopper; the hero refilled the lane frost tower five times between 560 s and 632 s, and every piece was spent on the runners and fire elementals ahead of the boss (fire elementals are weak to frost, so it was not wasted). By the time she came into reach (665 s) hopper and pile were both empty.

### Ghosts move to night 6 (decided by shift-game-design)

Ghosts left night 5 and come on night 6 only, 2 per rift. Their only ring 1 answer is flame, so they are the boss night's twist, not a night 5 wall. Night 5 keeps runners, ice elementals, husks and bats. Rerun with the boss lane bot: dawn fire 500, 485, 472, 396 as before, and night 5 now lasts 108 s instead of 52 before the fire goes out (188 killed, 21 buildings lost over the run). The bot still enters night 5 with only three fed towers after night 4's husks, so the next loss should be read after shift-sim's bot rebuilds everything at dawn and keeps a flame tower on each lane.

### Near woods sized to run dry at the start of winter

The plan was always "the near nodes run dry around day 4". At 300 wood a lumber camp (60 a minute) emptied a 1x woods in 5 minutes, on day 2, and two camps finished all four near woods (1100 wood) early on day 3. Now: woods_n, woods_ne and woods_s hold 450 each, and woods_sw (the poor 0.5x one) 300, so 1650 wood in the start light. One camp empties a 1x woods in 7.5 minutes; two camps working the three 1x woods and then the poor one finish about 13.5 minutes in, which is the start of day 4, the first winter day, when woods also stop growing back. So the season shift and the push outward land together. The far woods (600 rich at 50 m, 400 at 44 m) are the next step.

Headless after the change: ring 0 still won. Full rings with the boss lane bot lost 2:40 into night 5, but the pile already held only 2 wood at dawn of day 4: the bot spends wood on the fire (level 4) and on rebuilding faster than two camps bring it in, and it never walks to the far woods. That is shift-sim's bot lesson in progress.

### Belts at half a wood per metre, near iron at 1x, night 4 husks at 2

- Belts cost 0.5 wood per metre (the sim rounds the total up per placed belt): a 70 m belt to a far woods costs 35 wood, earned back by one camp in 35 s. Reaching out should be cheap; defending the line is the price. Towers keep their cost, because the ring 0 rule "20 starting stone is exactly two arrow towers" depends on it. Ring 0 headless: won, and the pile now ends day 5 with 670 wood.
- With wood no longer short, night 4 was the wall: the fire went from 500 to 66. The husks (immune to plain arrows and fire) were answered by nothing, because iron arrows need iron and the only near iron was poor (0.5x, 30 a minute), so the pile held no iron after day 2. Now iron_near is 1x (60 a minute, enough for two forges and one tower on iron arrows) and night 4 has 2 husks per rift instead of 3. Night 4 now ends with the fire at 399 instead of 66.
- Night 5 still falls at the same moment (1168 s). At dawn of day 5 four of six towers are empty, with 548 coal and 200 wood idle in the pile: the answers exist (flame against ice elementals, iron arrows against husks), but the bot does not route coal to flame towers or iron into iron arrows. I would not shrink the winter waves yet.

### The rift warden fights back (decided by shift-game-design)

The warden now targets units, stays put, and reaches 4 m (`range`, which the sim does not read for enemies yet). It slams once every 15 s for 60, which kills an archer (60 hp) per slam. Six archers deal 48 a second, so its 1500 hp lasts about 31 s, about two slams: the expedition wins and loses one or two archers, as asked. If the archers stand at their full 8 m range they are out of its 4 m reach and lose nobody; then the reach or the archers' stand-off distance has to change, which is a sim question.

### Winter trimmed against a bot that feeds every tower (shift-sim 44fea3b)

With the bot feeding iron arrows, coal and lapis by belt, the full ring run fell about 83 s into night 4. The headless lines showed why: night 3 took the fire from 500 to 115 although the boss never reached it (the runners she spawns and the fillers did it), and night 4 started at 363 after the day heal. Cuts:
- Rift mother: one runner every 8 s instead of 5. Night 3 now ends with the fire at 426.
- Night 4: runners 14 to 12, ice elementals 4 to 2 per rift (each one freezes a tower for 10 s on touch). Night 4 now holds, fire 492 at dawn.
- Night 5: runners 17 to 15, ice elementals 5 to 3, husks 4 to 3 per rift. Night 5 now holds, fire 314 at dawn.
- Night 6, the last boss night, is untouched and is where the run now falls (1344 s). The finale should be the hardest night; tune it only after a human has played up to it.
- Rift warden: one 60 damage slam every 20 s (was every 15 s). shift-sim's expedition test lost 3 of 6 archers at every 15 s, and 0 at 40 damage (two 40 slams kill nobody with 60 hp); every 20 s gives one or two slams in the roughly 31 s fight.

Ring 0 is still won after all of this.

Keep an eye on: the night 3 lesson is "put a frost tower on the boss's lane and keep it fed", because the damage comes from the runners she spawns, not from her. That only works if the dusk preview of night 3 shows the boss icon clearly (shift-ui's part). If playtests show players losing night 3 without understanding why, raise everySeconds again (8 to 10) before touching her hp.

### Rules review of 2026-11-03 (docs/REVIEW-2026-11-03.md), the content items

- Hearthfire accepts anything (accepts list dropped), see The Hearthfire above.
- woodToReach is a step, see above.
- Dusk 20 s to 30 s, so a dusk re-route or a hero run has time to land (the review's belt latency point).
- Bats: a bat is a drill killer. One bat left alone must be able to kill one drill in one night. A night 3 bat spawns within the first 60 s and flies about 90 m at 5 m/s, so in the worst case it reaches a drill with about 40 s of a 120 s night left; 400 hp in 40 s needs 10 a second. Bat damage 4 to 10. Against units that is also a real threat (an archer in 6 s), which is fine for a flyer that only arrows and tesla can touch.
- Hearthfire light 6 m a level, see above.
- Review part 3 finding 2 (near woods dry on day 2) is closed by the 450 change above: near woods hold 1650, two camps finish them at dawn of day 4.
- Status effect numbers (burn, slow, freeze, stun): waiting for shift-sim's field names, then every feed and enemy that applies them gets its numbers.
- Stale note about golems and tesla removed.

### Rules review, second batch (DESIGN.md section 11b)

- `feedPriority` on every tower with more than one feed: when a hopper holds two kinds, the tower fires the first one in its list. The rule is "the refined item before the raw one", because the player spent a refiner and a second belt to make it and expects to see it used. Arrow tower: iron arrows, then fire arrows, then plain (iron arrows are the only answer to husks; fire arrows answer ice elementals but plain arrows still hit them). Flame tower: fire pots, then coal. Frost tower: frost crystal, then lapis. Tesla: silver, then copper. Catapult: ice pots, then fire pots, then stone (an ice pot freezes a whole pack and hurts husks, which shrug off fire; stone is the fallback that hits everything but ghosts). check.py fails if a list does not name exactly the tower's feeds.
- Winter belts run at 0.8 (`beltSpeedScale`), so winter touches the factory half too: a belt carries 96 a minute instead of 120.
- Hearthfire levels carry their own `healPerSecondByDay`, a quarter more per level: 2.75, 3.44, 4.13, 4.81, 5.5. A level 5 fire mends a full bar in a 90 s winter day. Light 6 m a level as above.
- Ice elemental `freezeAuraRadius` 3: it freezes towers within 3 m as it walks past, since walkers rarely touch a tower beside the lane.
- Ring 0 hand-gatherable quarry: waiting for shift-sim's field name.

Headless after both review batches (and shift-sim's own changes in the same hour):
- Ring 0 lost night 6 with 37 runners per rift (it was won before; the towers fired 456 shots against 508, the sim changed under it). Night 6 at ring 0 cut to 32 per rift: won again. Ring 0 is 4, 6, 8, 22, 30, 32 now.
- Full rings: with dusk at 30 s night 3 ends with the fire at 11; the same content with dusk at 20 s ends night 3 at 500 and falls on night 5 as before. Nothing else differs between those two runs, so the 10 extra seconds of dusk change what the bot does (it grew the fire on a different schedule), not the balance. Dusk stays at 30 as the review asked; asked shift-sim to look at the bot's dusk routine.
- Not the cause: winter belts at 0.8 (ring 0 lost the same with them at 1.0).

### Status effects get numbers (shift-sim's field names)

- Burn: fire arrows 3 a second for 3 s (9 on top of the 8 hit, so a fire arrow is worth about two plain ones against a pack); flame tower on coal 4 for 3 s; flame tower on fire pots 5 for 6 s (the long burn DESIGN.md promises); catapult fire pots 6 for 4 s; pyromancer 3 for 3 s. Burn is fire damage, so husks, golems and fire elementals ignore it.
- Slow: lapis 0.5 (half speed) for 2 s; a frost tower firing once a second keeps a pack at half speed while it is in range.
- Freeze: frost crystal 2 s, ice pot 2 s.
- Stun: tesla on silver 1 s, on each of its 6 chained targets.
- Fire elemental: a palisade it lights burns at 10 a second, so a 100 hp palisade piece is gone in 10 s unless the elemental dies first.
- check.py fails if an effect lacks its numbers.
- Ring 0 quarry: no field needed. The hero can hand-gather any node at any ring and the stone pays for towers. So at ring 0 the 20 starting stone buys two arrow towers and 10 seconds of hand mining at the quarry (16 m away) buys a third: the reward for walking the review asked for.

Headless: ring 0 won. Full rings with the boss lane: night 3 now ends with the fire at 470 (the bot's dusk issue looks fixed on shift-sim's side), lost about 75 s into night 4.

### Night 4 read with burn and slow in play

- Where it breaks: not night 4 itself. At 165 s the bot gives up its iron line ("belt stays blocked") and never makes iron again, so both arrow towers shoot plain arrows all run and the husks of night 4 meet nothing that hurts them. The pile also holds 1 to 5 wood from day 3 on, because the bot rebuilt belts 18 times during day 4. The east flame tower (14, 2) stays at "0% coal x5" the whole run (it never gets fed).
- Night 4 timeline: fire 500 at nightfall. Bats kill drills from 48 s, then husks (breakers) take the east frost tower at 61 s, a flame tower at 88 s and an arrow tower at 94 s; the fire goes out at 105 s.
- Burn against ice elementals: better than before. A coal flame shot hits 10, doubled to 20 by their fire weakness, then burns 4 a second for 3 s, also doubled, 24 more: 44 a shot instead of 20, so an 80 hp ice elemental dies in 2 shots instead of 4.
- The one cut I tried (1 husk per rift on night 4) lost sooner (923 s against 947), so husks are not the lever and I reverted it. No content change from this pass; the next fix is the bot's blocked iron belt and its belt rebuilding.

### Lines for the UI tooltips and the itch page

Plain names, as Yassine asked ("I understand nothing of the names"). Every row in buildings.json carries `displayName` and `what`; the ids stay as they are. The bar shows the name, the tooltip shows the what:

- Lumber camp: Put it on trees. Makes wood.
- Mine: Put it on rocks. Makes stone, iron, coal, copper, lapis or silver. (Lumber camp and Mine are one building, the drill, listed twice on the bar through `barEntries`; the sim picks the look by the node it stands on.)
- Belt: Carries things.
- Belt bridge: Carries a belt over another belt. Laid by itself when you drag across one.
- Belt fork: One belt in, two out.
- Arrow maker: Wood in, arrows out. Add iron for iron arrows, coal for fire arrows.
- Iron forge: Iron ore in, iron out.
- Crystal kiln: Lapis and coal in, frost crystal out.
- Pot maker: Stone and coal in, fire pots out. Stone and lapis in, ice pots out.
- Storehouse: Everything that arrives is yours to build with.
- Barracks: Feed it wood and it keeps a garrison: warriors, then archers, then fire mages. By day they wait inside, at night they run out and fight monsters near it. Fish keeps them out: one soldier per fish that came in during the last minute.
- Hearthfire: Your fire. If monsters put it out, the run is over. Feed it wood to grow it.
- Outpost: A small camp out in the dark. Lights a circle and shows what a nearby rift sends tonight.
- Arrow tower: Shoots arrows. Plain arrows for runners, iron arrows for husks, fire arrows for ghosts.
- Flame tower: Burns everything close to it. Feed it coal.
- Frost tower: Slows and freezes. Feed it lapis, or frost crystal to freeze.
- Lightning tower: Lightning that jumps between enemies. Feed it copper.
- Light tower: Hurts ghosts and mends walls near it. Feed it silver.
- Catapult: Throws big rocks far. Feed it stone, or pots of fire or ice.
- Wooden wall: Cheap. Burns. Monsters must break it or walk round. Mend it with wood.
- Stone wall: Strong. Monsters must break it or walk round. Mend it with stone.
- Gate: Your people pass, monsters do not. Mend it with wood.
- Take down: Removes a building. You get everything it cost back. (content/words.json, with the three target rules: Strongest, Furthest along, Weakest.)

Measured numbers a player can trust, to quote as written:
- Flame tower on coal against an ice elemental: 2 shots. Its fire weakness doubles both the hit (10 to 20) and the burn (4 a second for 3 s, 12 to 24), so each shot does 44 to an 80 hp elemental.
- Arrow tower at ring 0: a runner dies to exactly 2 plain arrows.
- Iron arrows are the only arrow that hurts a husk; plain and fire arrows bounce off.
- Ghost: "only fire and light hurt it". Immune to physical, pierce, rock and lightning; weak to fire (1.5x) and holy (2x). In ring 1 that gives two answers: the flame tower, and fire arrows in an arrow tower. A fire arrow does 12 on the hit and 13.5 of burn, about 25, so a 70 hp ghost falls to 3 fire arrows; plain and iron arrows do nothing.

### Night 6 read after shift-sim 4a93797 (no change proposed, night 6 is kept for Yassine)

- Ring 0 re-confirmed: won all six nights, fire 500 at every dawn, no building lost; on night 6 the second arrow tower ends at 78 percent fed with an empty hopper, so the last night still strains supply.
- Full rings, boss lane, in my run: falls on night 5, not night 6. Night 4 ruins the east frost tower and the west flame tower, and the bot does not rebuild them: they still read RUIN at nightfall 5. shift-game-design's run of the same build reached night 6, so the bot's rebuild of a ruin is not reliable yet.
- Night 6 seen through the run where the fire cannot go out (so only half a picture: four of six towers were already ruins):
  - First to arrive: bats on the drills at 39 s, then breakers on the storehouse and the fletcher at 62 to 64 s.
  - The boss comes from the east rift and walks straight over the frozen lake: 86 m in about 95 s. She reaches the fire with about 55 s of the 150 s winter night left. On night 3 (summer, lake open, 120 s night) she arrived with about 10 s left. So the night 6 boss is a much harder fight than the night 3 one with the same numbers, which is the review's point 8. Something to show Yassine, not to fix before he plays.
  - Two ghosts per rift against flame only: not measurable here, both flame towers were ruins. Read again from a clean night 6.

Second read, shift-sim 077cb8f, content fingerprint 966dff38895f944e, `-- run --seed 1 --boss-lane`: hash c05c96092209aeeb after 27841 ticks, same as shift-sim's (the earlier night 5 against night 6 difference was a content commit landing between the two runs, not the sim).
- At nightfall 6 the towers are not all full in this run: the east frost (18, 1) and east flame (14, 2) are still ruins, the west flame (-12, -4) is at 0 percent with 5 coal. Both arrow towers have iron arrows, the lane frost tower has lapis.
- The fire goes from 500 to out in 41 s, while the boss is still more than 30 m away. Ghosts fit that timing: they walk through walls, 88 m at 3 m/s is about 29 s, two per rift at 10 a second each eat 500 hp in about 12 s once they arrive, and they are immune to every arrow. Their only ring 1 answer is flame, and no flame tower was firing. So night 6 is decided by the ghosts before the boss arrives, as long as the flame towers are not fed.
- Not a clean night 6 yet (two ruins and a starved flame tower); the boss over the ice could not be read in this run because the fire was out first. Still no change to night 6.

### Fire arrows from wood plus coal (asked by shift-game-design)

The fire arrow recipe was arrows plus coal, which needed a second fletcher chained behind the first. Now it is 1 wood plus 1 coal makes 1 fire arrow in 1 s at the same fletcher (60 wood and 60 coal a minute make 60 fire arrows, one arrow tower at full fire). A fletcher fed only wood makes plain arrows; add an iron belt and it makes iron arrows; add a coal belt and it makes fire arrows. The bot does not make fire arrows yet, so the headless hash did not change.

### Clean night 6 read, shift-sim 0201c4e, fingerprint 5881a4dad67e65a4, hash d05c338030c12840 (still no change to night 6)

- At nightfall 6 every tower stands: both arrow towers on iron arrows (20 and 14 in the hopper), both flame towers full of coal (100 and 98 percent), both frost towers low (0 percent fed, 7 lapis each, 20 lapis in the pile). The fire starts the night at 397, not 500: night 5 took more than the winter day heals back.
- The fire goes out 52 s into the night. The boss is still more than 50 m away then, and the two golems per rift (1.2 m/s) are still far out too, so neither decides the night. What reaches the fire inside 52 s: runners (88 m in 22 s), bats, and ghosts (about 29 s, straight through the walls).
- Ghosts against filled flame towers: a flame shot does about 33 to a ghost (15 on the hit, 18 of burn, both raised by its fire weakness), so a ghost needs about 3 shots, 3 s in reach. A ghost walking straight at the fire passes within the 5 m reach of a flame tower for only about 3 s, so some get through. Arrow towers on iron arrows do nothing to them. Fire arrows would answer ghosts from 9 m, three shots each, but the bot does not make any.
- The boss over the ice (from the run where the fire cannot go out): she starts at 88 m and is still at 22 m with all 450 hp 86 s into the 150 s night, so she reaches the fire with about 50 s of night left and nothing has touched her on the way. By then the towers in that run are already down.
- Reading for later, not a proposal: night 6 is decided by three things arriving at once, a fire that starts at 397, ghosts that only flame and fire arrows hurt, and frost towers short of lapis. The boss and the golems come after the fire is already out.

### Why the frost towers start night 6 short of lapis

The node, not the belt. The near lapis vein (300 at (18, 6)) runs dry at 1216 s, the morning of day 6, after feeding one 53 m belt to the lane frost tower since 330 s and the east frost tower by hand. That is the intended push: the rich lapis (400, 2x) waits at (42, 31) on the north shore of the lake, about 50 m out. The bot sends the hero to look at it and then logs "no belt route from any lapis in sight", so it never gets there; that is a bot routing question for shift-sim, not a content one. The near drill also stood idle on nights 4, 5 and 6 ("waits: an enemy is near"), which is why the vein lasted until day 6 at all. No content change: 300 lapis lasting to the last morning is right for a mineral only two frost towers eat.

### Ice elementals stop a tower once, briefly

With the 3 m freeze aura, ice elementals froze both arrow towers and the east frost tower again and again on night 4 (10 s each), and the run fell 68 s into night 4. The lesson should be "an ice elemental stops a tower, kill it fast", not a chain freeze. Now `freezesTowerSeconds` 5 and `freezeOncePerTower` true: one elemental can freeze a given tower once, for 5 s; a freeze refreshes, it never stacks. The once-per-tower field needs shift-sim (not read yet), so the run below has the 5 s freeze only.

Headless, boss lane, sim 236a1ad and next, run 1 hash 9ad150794b76f9b8. Fire at nightfall, then at the dawn that ends the night:
- Night 4: 500, then 115. Held, but by a margin a player will feel.
- Night 5: 363, then 198. Held.
- Night 6: 445, out 82 s in (was 52).

Night 4 read again with once-per-tower in the sim (fingerprint bc83b8d37715f9a0, run 1 hash 6d576099da7f9942, the same as shift-sim's):
- Fire 500 at nightfall, 289 at dawn: 211 lost, against 385 with the 5 s freeze alone.
- Six freezes, 5 s each: the east frost tower (18, 1) at 26 s and 56 s, the arrow tower (11, -1) at 28 s and 58 s, the arrow tower (-4, -1) at 35 s and 66 s. Each lane tower is frozen exactly twice, once by each of the two elementals on its side. No chain.
- What else fell: the east frost tower to husks at 87 s, seven drills to bats, three palisade pieces.
- The 2 to 1 cut is not needed. A level 5 fire mends 5.5 a second, so a 90 s winter day gives back about 495, enough to start night 5 full. The player feels the first winter night without being carried into the next one.

### Stone at ring 0, rifts always visible at ring 0 (asked by shift-game-design after the UI check)

- Stone is ring 0 in items.json: the arrow tower costs it, the start pile holds it, the hero hand-mines it, so the admin panel can offer it too. Consequence: a drill on the quarry is now allowed at ring 0, so the "20 starting stone buys exactly two arrow towers" limit no longer holds; a player who builds a quarry drill can buy as many towers as stone allows. Ring 0 headless still won.
- `riftsAlwaysVisible`: false on the plain map, true for ring 0 through rings.json ("maps/first"). Ring 0 has no outposts, so without it the dusk banner said "No outpost sees a rift" every evening; now every rift's wave shows at dusk in the teaching ring.

## The equilibrium world (content/maps/equilibrium.json, DESIGN.md 11c)

Picture: /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/map/equilibrium.png (draw_map.py now draws prebuilt pieces; `python3 -I docs/map/draw_map.py <map> <svg> 9` for this one).

- Layout, made to read from the camera: one lane from rift west (-70, 0) to rift east (70, 0) through the Hearthfire. Each side of the fire has an arrow, a flame and a frost tower; the tesla, holy tower and catapult sit by the fire and cover both sides. Everything that feeds a north tower comes from the north, everything for a south tower from the south, each in a straight run from its node, so no belt crosses the lane or another belt. North: two woods plus two iron seams into two forges and two fletchers (iron arrows, one fletcher per arrow tower), copper straight down to the tesla, a quarry into a storehouse (stone for wall repairs). South: lapis plus coal into a kiln (frost crystal for the west frost tower), raw lapis for the east one, coal for each flame tower, silver for the holy tower, stone plus coal into the pot maker (fire pots for the catapult). Four stone walls flank the lane at 44 m, unbreakable (they take hits, never fall). Nodes hold a million so nothing runs dry.
- Starting rate: 20 a minute, the mix runner 6, bat 1, fire elemental 1, ice elemental 1, ghost 1, husk 1, breakerShare 0.05. Per kind that is about 1 husk a minute and, of the other 19, 11.4 runners and 1.9 each of bats, fire elementals, ice elementals and ghosts. Yassine raises any of them live with the admin sliders.
- Measured (`-- run --map maps/equilibrium.json --minutes 5`): 5 minutes, fire 500 throughout, 88 killed for 97 spawned, 11 to 14 alive at any moment, every tower kind 90 to 100 percent full from minute 2, no tower or wall lost. At 40 a minute the fire went out in minute 5.
- Fixes on the way: the west fletcher shared its wood with the storehouse through a splitter and starved; now the wood goes straight to the fletcher and the storehouse only takes stone. A fletcher makes exactly what one arrow tower fires (60 a minute), so under steady fire an arrow hopper reads near empty; that is supply matching demand, not a broken chain.

### Belts plug into sockets (2026-11-04, DESIGN.md 11e, shift-sim 4e3b637)

Every building row now says where a belt may plug in, as "inputs" and "outputs": lists of sides (north, east, south, west) when the building is not turned. Turning a building by 90 degrees turns them clockwise: a drill that gives south at 0 gives west at 90 and north at 180. The values are shift-sim's measured defaults, written out so nothing rests on a hidden rule: towers, storehouse, barracks, the Hearthfire and the outpost take on all four sides and give nothing; a drill gives at south; a refiner (forge, arrow maker, crystal kiln, pot maker) takes at north and south and gives at east and west. Why two in and two out: an arrow maker needs wood and iron, and one mixed belt jams once one hopper is full; and two outputs feed two towers without a belt fork (one output lost ring 0 on 4 of 4 seeds). Belts and the belt fork have no sides. check.py now fails a building with no inputs or outputs list, an unknown side, or a tower that gives something out.

Equilibrium broke on load under the new rule (15 belts started or ended on the wrong side). Fixed by turning the seven south drills by 180 (they give north, toward the towers), the coal drill by the pot maker by 90 (gives west), and rerouting the refiner belts: wood enters each arrow maker from the north, iron from the south (the forge gives iron out of its inner side, round to the south socket), arrows leave by the outer side and wrap down to the arrow tower; the kiln takes lapis from the south and coal round to the north, frost crystal leaves east and wraps to the frost tower's south side; the pot maker takes stone from the south and coal round to the north, pots leave west and wrap to the catapult's south side. No belt crosses another. `headless -- check-maps`: both maps load. 3 minute hold (`-- --map content/maps/equilibrium.json --minutes 3`): fire 500 throughout, 46 killed for 56 spawned, every tower kind 90 to 100 percent full by minute 3, no tower or wall lost, two runs match.

### One belt fork to watch (asked by shift-game-design for Yassine, same day)

The east coal drill (12, -26) now feeds both the east flame tower and the pot maker through one belt fork at (12, -16), 20 m south east of the fire. Items take turns at the fork: one goes north to the flame tower, the next west to the pot maker's north side. The pot maker's own coal drill and its node (8, -22) are gone, so the fork is doing real work. One drill makes 60 coal a minute; at full fire the flame tower eats 60 and the pot maker 30, so the fork shares a little less than both could eat, and neither tower ran short in the hold. The fork could not go on the west side: the kiln's frost crystal belt runs north at x = -13 and a fork to the kiln would cross it. Same 3 minute hold: fire 500 throughout, 46 killed for 56 spawned, every tower kind 90 to 100 percent full by minute 3, nothing lost, two runs match (hash 75f176bda26f557d).

## Mountains on the first map (2026-11-04, DESIGN.md section 7, asked by Yassine through shift-game-design)

Four rock ridges, two on each side, cut the map into a middle and two outer strips. The west ridges stand about 46 to 57 m from the fire and the east ridges about 58 to 68 m (the east ones sit behind the lake). Each side has one gap: west from y = -13 to 1, facing the west rift at (-88, -6); east from y = 2 to 16, facing the east rift at (88, 6). So each rift reaches the fire through exactly one pass, two lanes in all instead of a circle. The ridges run past the map edge (to y = ±72), so nothing walks round their ends. The lake stays inside the east ridge as the winter shortcut. In summer the east road goes through the pass and north round the lake; in winter it goes straight over the ice. No third way through a ridge.

Rich nodes in the passes, a reward and a risk: rich coal (2x, 600) sits in the west pass at (-51, -6), rich iron (2x, 800) in the east pass at (63, 9). Two silver nodes moved inside the ridges so they stay reachable by belt: silver_sw from (-58, -38) to (-40, -40), silver_ne from (60, 44) to (50, 44).

Map field: "mountains", a list of {"id", "passable": false, "polygon"} in the same shape as water. check.py walks every map on a 1 m grid. It checks:
- every corner is beyond 40 m from the fire;
- no node, rift or ruin is inside a ridge;
- each rift can reach the fire in summer (water solid) and in winter (lake frozen).

A throwaway test that plugs each pass with an extra rock confirms the check then reports that rift as cut off, which also proves each rift has only one way in.

Headless before shift-sim reads mountains (the sim ignores the field today, so enemies still walk straight through the ridges):
- Ring 0: won on day 6, same as before.
- Full game, honest run: lost one day earlier than the old map on both seeds tried. Seed 1 lost on day 5 against day 6; seed 2 lost on day 4 against day 5. The full run (fire cannot go out) wins on day 6 either way.
- Why the loss: when the near coal runs dry, the bot moves its coal mine to the new pass node (52 m away, where the old far coal was 73 m away). That puts a mine and a 50 m belt on the west rift's road, and the monsters wreck it.

This is the risk the pass is meant to carry, but the bot does not weigh it. The real lane test waits for shift-sim to make the ridges solid.

Rerun after shift-sim 1e97529 (mountains solid):
- check-maps counts one ground road per rift on the first map.
- A copy with the west pass sealed fails to load ("rift_west 0").
- The honest full run is unchanged, hash for hash. Both passes sit on the straight line from each rift to the fire, so walkers never had to go round anything; each rift's monsters already used its own pass. So the day-earlier loss comes only from the coal node moving into the pass (the bot builds a mine on the road). shift-game-design's call: tune the bot, not the map.

Ghosts changed in the same commit. They now walk a road of their own that goes through walls and buildings without breaking them, but round mountains and open water. Before, they floated straight over the lake. So in summer a ghost from the east rift goes round the lake like everyone else, and only takes the ice in winter.

## Map generator (content/mapgen.py, DESIGN.md section 7, asked by Yassine through shift-game-design)

`python3 -I content/mapgen.py 1 2 3` writes content/maps/gen-<seed>.json and its picture docs/map/gen-<seed>.png. The same seed always gives the same map. How a map is made, in order:
1. Two rifts on opposite sides, 85 m or more from the keep, each up to about 28 degrees off the east-west line.
2. A barrier between the keep and each rift, from map edge to map edge, 42 to 52 m out. Each barrier is a wavy band made of stretches of mountain (solid rock) and dense forest (a solid wall of trees, the new "forest" field, not the cuttable woods nodes). It has one gap, 9 to 13 m wide, facing its rift.
3. One or two plateaus (high ground, the new "plateaus" field) out to the sides: a cliff all round except at 4.5 m ramps. The first ramp faces the keep, and sometimes a second faces away. A rich node sits on top.
4. One lake between the keep and one rift, clear of the barrier, off the straight line so the summer road bends round it. It freezes, so in winter that rift gets a shortcut over the ice.
5. Nodes:
   - inside the 20 m start light: two woods, then stone, iron, coal and lapis;
   - 20 to 38 m out: more woods, stone and iron;
   - a rich (2x) node at each gap: one on the keep side, the other just outside, on the monsters' side;
   - a rich node on each plateau;
   - copper and silver 45 m or more out, plus one rich woods;
   - two ruins, giving wood or stone plus arrows (all ring 0 items, so every ring loads).

Before writing, the script walks the map on a 1 m grid (content/terrain.py, shared with check.py) and retries the seed on any failure. It proves:
- each rift reaches the keep in summer and in winter;
- plugging one rift's gap cuts that rift off and leaves the other alone, so there is exactly one gap per rift;
- both gaps are 30 m or more from the keep;
- every node and ruin can be reached on foot.

shift-sim's check-maps agrees: one road per rift on all five maps.

Field shapes agreed with shift-sim:
- "forest": [{"id", "polygon"}]. Solid like mountains, never freezes.
- "plateaus": [{"id", "polygon", "ramps": [[a, b], ...]}]. The edge is a cliff, crossed only within 1 m of a ramp; ramps lie on the edge and are at least 4 m long.
- Enemies get "climbs": true for golem and bat. A climber crosses cliffs anywhere, but not rock or forest.

check.py now runs the terrain walk on every map: rock and forest 30 m or more from the fire, nothing placed in rock, forest or water, every rift reaching the fire in both seasons, and every node and ruin reachable. Plateau ramps must lie on the edge and be at least 4 m long.

Knobs, so Yassine's taste can become a flag once he picks (asked by shift-game-design). Leaving them out gives byte-for-byte the same maps as before (checked against gen-1 to gen-5):
- `--barrier NEAR FAR`: how far out the barriers stand, 40 to 60 m (default 42 to 52). The lake moves in or out with it. At 36 m there was no room for a lake between the barrier and the start light, so 40 is the floor.
- `--forest-share S`: share of barrier stretches that are forest rather than rock (default about a third).
- `--plateaus FEWEST MOST`: 0 to 3 (default 1 to 2).
- `--plateau-size SMALL BIG`: radius 5 to 12 m (default 7 to 9.5).
- `--lake any|east|west`: which rift's side the lake sits on.
- `--name STEM`: so a knobbed map never overwrites a picked one.

Tried at the extremes: all forest with three big plateaus at 40 to 44 m, and all rock with no plateau at 55 to 60 m. Both came out proved.

### Fairness rule: the first nodes stay off the monsters' road (2026-11-04)

shift-sim's first table (bot be5deb3, towers on the real road, ring 0, seeds 1 to 3) had gen-3 lose every seed on day 3 and gen-5 every seed on day 4, while gen-1, gen-2 and gen-4 won like first.json. Asked by shift-game-design to find what makes a generated map unfair. The questions it raised, answered from the logs:
- Gaps too close? No, both are 42 m or more out.
- Start light short of a node? No.
- Woods cut off by forest or a plateau? No, there was wood to spare (about 300 at nightfall).
- Both lanes on one tower? No.

The cause: a start light woods sat on a rift's road into the fire, gen-3's at (-13, 2) and gen-5's at (-11, -6). So the bot's first wood belt ran along the lane. The bot then walls "in front of a belt the enemies walk over", rereads the road (which now bends round the new wall), and walls again a second later. That makes a 40 m palisade line at x = -17 that pushes the runners off the towers. The chain is a bot bug, reported to shift-sim. The node on the road is also bad for a player: their very first mine and belt sit in the monsters' path.

The rule, in mapgen.py: the generator works out the summer and winter roads before placing any node, and keeps every start light and mid node (the ones built on first) its radius plus 4 m off them, ignoring the last 6 m round the fire. The rich pass nodes stay on the road on purpose. prove() checks the same rule again. All five seeds changed their node spots; the terrain is the same.

Same table, ring 0, seeds 1 to 3, bot be5deb3 (old maps, then new):
- gen-1: W6 W6 W6, then L4 W6 L4
- gen-2: W6 W6 W6, then W6 W6 W6
- gen-3: L3 L3 L3, then W6 W6 W6
- gen-4: W6 W6 W6, then W6 W6 W6
- gen-5: L4 L4 L4, then L4 L4 L4

What is left is the bot, not the map:
- gen-5: the far woods it moves to on day 2 lie across a lane, and the wall chain starts on day 1 from a 40 m belt. With two lanes meeting at the fire, some belt must cross a road sooner or later.
- gen-1: seeds 1 and 3 lose on night 4, the first winter night, with both towers full. In winter the east road goes over the ice and comes in at another angle than the summer road the bot placed its towers on (already flagged to shift-sim).

The working tree's newer bot (towers inside the gaps, unfinished) loses on day 1 on old and new maps alike, so I measured with be5deb3 in a scratch copy.

After shift-sim fixed the wall chain (51df8fd: one lane wall per belt piece, none within 8 m of another), with these maps, seeds 1 to 3:
- Ring 0: W6 on every seed on all five generated maps and first.json, 18 of 18.
- Full ring: everything loses, first.json included (L5 L5 L6), so that says more about the bot than the maps.
- At the full ring, gen-3 and gen-4 are the hardest generated maps (day 3 on every seed), and gen-2 and gen-5 the easiest (days 4 to 5).

I have not changed the generator for that: it waits for a full ring bot that can win first.json.

Seeds 1 to 5 all came out good within 2 tries (seed 4 now takes 7 with the road rule). The bot cannot play them yet: its opening places drills at the first map's fixed spots. I asked shift-sim for an opening that picks the nearest node of each kind, plus `run --map`. Until then the generated maps are proved to load and route, not to be balanced.

## The Hearthfire's heal per level was ignored by the sim (found 2026-11-04)

Codex's review found that the sim read only the top level healPerSecondByDay (2.75) and ignored the per level values in "levels" (3.44, 4.13, 4.81, 5.5). So every full ring rerun in these notes up to 2026-11-04 healed the fire at 2.75 a second at every level. A level 5 fire healed half as fast as written, which made the later nights harder than the content says. shift-sim is fixing it. Once that is synced, rerun the full ring (first and gen-1 to gen-5) before reading any full ring result above as a balance verdict.

Rerun after shift-sim a7bc502 (heal per level read): full ring, seeds 1 to 3. The results are the same as before, cell for cell:
- first: L5 L5 L6
- gen-1: L4 L3 L3
- gen-2: L5 L4 L5
- gen-3: L3 L3 L3
- gen-4: L3 L3 L3
- gen-5: L4 L5 L5

The reason: in these runs the fire is back to 500 at every nightfall at either heal rate, and each loss happens inside one night, while healing only works by day. So the old results stand. The heal per level only matters once a night leaves the fire hurt but alive into the next day.

Boss lane, first.json, full ring, seeds 1 to 3, a7bc502 (asked by shift-game-design). Same runs with every level forced back to 2.75 in a scratch copy (the 2.75 era), against the real per level heal:

Fire at dawn, full run (the fire cannot go out):
- Seed 1: day 4 362, day 5 409, day 6 288. Honest run lost on day 6.
- Seed 2: day 4 500, day 5 479, day 6 0. Honest run lost on day 5.
- Seed 3: day 4 500, day 5 490, day 6 423. Honest run lost on day 6.

The 2.75 copy gives the same numbers to the hit point on every seed. The reason: a day lasts long enough that even 2.75 a second refills the worst dawn here (362) to the 500 cap before dusk (about 90 s of day at 2.75 is 247 hp). So both heal rates start every night at 500. Nights 4 to 6 did not move. Nothing now trivially holds or breaks, so no tuning.

## Decided 2026-11-03 by Yassine, relayed by shift-game-design

Dismantling refunds the full cost; a building destroyed by monsters refunds nothing. Node purity 0.5x, 1x, 2x. Stopped belt is a full belt. Clean rates with a fed percentage. Empty hopper alarm at night. None of these needs a content field beyond `purity` on the nodes.

## Towers shoot twice as far, the hero sees twice as far (2026-11-04, Yassine after the 05:05 build)

Tower range, in buildings.json (old to new, in metres): arrow 9 to 18, flame 5 to 10, frost 7 to 14, tesla 8 to 16, holy 6 to 12, catapult 16 to 32. The catapult's minimum range stays 5 m, since only "shoot further" was asked. The hero's sight (`revealRadius` in hero.json) goes from 10 to 20. No ring in rings.json patches a range or a sight, so every ring view carries the change as is.

Tower sight x3 is not in the content yet: no tower row has a sight field, and the sim reveals the map only around the fire, the hero, outposts and the start. Today a tower simply sees what its range covers, so "3 times further" would be 3 times the old range: arrow 27, flame 15, frost 21, tesla 24, holy 18, catapult 48. That needs a new field read by the sim, asked of shift-game-design for shift-sim.

Does a tower now reach a rift from where it starts? No, on any map. On first the rifts are 88 m from the fire; the farthest a tower can be built at the start is the 20 m start sight, plus 32 m for a catapult, so 52 m. On equilibrium the rifts are 70 m out and the prebuilt towers sit within 17 m of the fire; the closest one (the arrow tower at 12, 4) is 58 m from its rift against 18 m of range. One catch that was already true before: equilibrium starts with 60 m of the map visible, so a catapult built at the edge of that could reach a rift (60 plus 32, and before the change 60 plus 16, both past 70).

Checks: check.py passes (base files and ring 0 view), check-maps loads all 7 maps, sim-tests 171 of 171, ring 0 on first seeds 1 to 3 still W6 W6 W6.

Then the sight field (same day, shift-game-design): every building row may carry `revealRadius`, the same name as the hero's, which shift-sim reads for every building (a building without one reveals nothing; units default to 6). Values, in metres: arrow 27, flame 15, frost 21, tesla 24, holy 18, catapult 48 (3 times the old range); drill, forge, fletcher, kiln, pot maker, storehouse and barracks 8. The outpost keeps its 14. The Hearthfire gets no single value because it already has one per level (20, 26, 32, 38, 44), which is today's fire reveal. Belts, the splitter and walls get none. There are no camp rows in buildings.json; the drill is the closest thing and got 8.

Why ring 0 got worse after the range change (measured the same day). Ring 0 bot, gen-1 to gen-3, seeds 1 to 3: before the range change W6 on all 9; with only the range doubled L5 L5 L5, L5 L5 L5, L6 L6 L6; with only the hero's sight doubled W6 on all 9. On gen-1 seed 1 the full run took 414 shots for 204 kills before (2.03 a kill, a runner dies in 2 hits) and 519 after (2.54 a kill): a quarter of the arrows were wasted. The towers all picked the runner closest to the fire, and with longer range more arrows were in the air at once; when that runner died the rest landed on nothing. shift-sim fixed it in 878e342 (a tower skips a target already covered by shots in flight).

## Second batch, 2026-11-04 (Yassine, docs/DESIGN.md "Decided by Yassine, 2026-11-04, second batch")

Wood is arrow ammo (160e236). The arrow tower has a "wood" feed: same damage as the old arrow (8), `shotsPerItem` 10, so one wood is 10 shots, and the hopper holds 50 items (500 shots of wood). Ring 0 fires it at 2 shots a second (rings.json), so a tower at full fire eats 12 wood a minute, and one lumber camp (30 a minute) feeds two and a half towers. The arrow maker moved to ring 1 and only makes the better arrows: wood and iron to 2 iron arrows, wood and coal to a fire arrow. The plain "arrow" item and feed stay in the files for old saves and tests, but nothing makes it any more and the ruins give wood instead.

Cheap towers: arrow tower 10 wood (no stone); flame stone 5 and iron 5; frost stone 5 and lapis 5; tesla stone 8 and copper 5; holy stone 8 and silver 5; catapult wood 10, stone 10 and iron 5. Roughly a third of before, so a player builds many.

Belt density: one item every 3 belt pieces at belt speed. A piece is 1 m (shift-sim) and a belt moves 1.5 m a second, so a drill makes one item every 2.0 s (30 a minute, was 60).

The combiner (79e9543): two belts in at north and south, one out at east, ring 1, 15 stone like a refiner. Its recipes: iron ore to iron; wood and iron to 2 iron arrows; wood and coal to a fire arrow; lapis and coal to frost crystal; stone and coal to a fire pot; stone and lapis to an ice pot. The sim tries the recipes from the last to the first and takes the first whose inputs are all there, so one-input recipes are listed first; check.py now refuses a list where a later recipe needs only part of an earlier one's inputs. The old refiners stay on the bar.

Groves (647440e): every woods node is now one tree (radius 1 m), and trees come in groves of 3 to 6 a few metres apart (content/groves.py: 3 or 4 trees on a ring of 2.6 m; 5 or 6 trees, one in the middle and the rest on a ring of 3.2 m; trees are at least 3.5 m apart, so a 2 m drill on one tree never touches the next). Each tree holds a third of the old cluster, so a grove holds more: on the first map the four groves in the start light hold 2650 wood, against 1650 for the old clusters. On first and equilibrium each grove's first tree keeps the old id and spot (woods_n and so on). In mapgen.py a grove takes its tree count and turn from its own random stream, and is spaced with its full reach (4.2 m); gen-1 to gen-5 were made again (seeds 2 and 4 now land on tries 1 and 6). The map pictures label a grove once ("5 trees x 150, 1x") and list it once in the distances.

Spawn sliders: nothing to do in content. The sim lists every enemy kind in enemies.json on every map (shift-sim).

Ring 0 re-tune: waits for the bot to belt wood into the arrow towers (shift-sim).

Ring 0 on shift-sim a43531f (the bot belts wood straight into the towers), seeds 1 to 3: first, gen-1, gen-3 and gen-4 win 3 of 3, and the fire never loses a point (500 at every dawn, seed 1 checked on each, all three seeds on first). gen-2 and gen-5 lose on night 5, both for the same bot reason: the belt from the second tower's lumber camp starts at the camp's west side while the camp gives at its south, so it is dropped as no_output and that tower never gets a single wood; one fed tower holds until night 5. No content number changes: ring 0 is comfortable wherever both towers are fed. Full ring (shift-sim's table): lost on night 4 on gen-1, 2, 3 and 5, night 5 on gen-4, night 6 on first.

Correction from shift-sim (0d6849c): the gen-2 and gen-5 ring 0 losses were a sim check, not the bot's plan. The drill's output faced the tower but stood 1 m from the tower's corner, and the belt check only looked at the nearest building. Fixed there; ring 0 is 18 of 18.

Why the full ring fell on night 4 (sim 0d6849c, full ring, seeds 1 to 3, first and gen-1 to gen-5), each variant changing one thing in today's content:
- today: first L6 L6 L6, gen-1 L4 L4 L4, gen-2 L4 L4 L4, gen-3 L4 L4 L4, gen-4 L5 L5 L5, gen-5 L5 L6 L5
- wood arrows dealing pierce 14 (standing in for iron arrows): L6 on all 18
- drills back to one item a second: about the same as today
- the old tower ranges: worse (gen-3 and gen-5 lose night 1)
- the old maps, before the groves: about the same as today
So the cause is husks: they are immune to plain (physical) arrows, and with wood ammo the bot no longer builds an arrow maker, so the forge's iron piles up (381 unused by night 4 on gen-1) and no iron arrow is ever made. The fix is in the bot (build the ring 1 arrow maker or combiner on wood and the forge's iron); no content number moves. To re-measure when shift-sim has it.

## Wooded maps, 2026-11-04 (Yassine: "more than tripling", "trees almost everywhere")

content/clusters.py grows the woods, on every generated map (mapgen.py, knob --trees, default 0.33) and once on first and equilibrium:
- Kept clear: 22 m round the fire, 15 m round each rift, 3.5 m either side of every summer and winter monster road, 2.5 m either side of the hero's way to every resource and ruin (ruins a ring adds included), 2 m round every node and ruin, and every prebuilt piece on equilibrium.
- Dense clusters (ids woods_wood_k_i, trees 1.7 m apart on a honeycomb, 6 to 30 trees) grow everywhere else until trees cover a third of the open ground. A tree that would break the clear zones is dropped, so the woods hug the roads: lanes come out about 7 m wide.
- Loose groves (woods_loose_k_i) then fill until every open point outside the clearings and the lanes has a tree within 12 m. check.py now fails a map that breaks this.
- Result: about 3100 trees on each 200 by 140 m map (first 3071, gen-1 to gen-5 3063 to 3138), 1972 on equilibrium, against about 30 before. shift-sim raised the node cap from 1024 to 8192 (de909b7); a run is still well under a second.
- Trees block by the sim's rule (shift-sim 2e49f21): its path grid is 2 m, and a tree blocks the 2 m cell holding its centre plus any cell whose centre is within its radius, until it runs dry or a camp stands on it. content/terrain.py copies that. A lumber camp may stand over neighbouring trees (its placement ignores other woods nodes). The filler woods need not be reachable on foot (cut your way in); every resource, resource grove and ruin must be.
- Not done as separate pieces: clusters placed on purpose to split a lane, or to be cut for a shortcut. With woods everywhere every straight line is blocked anyway, so cutting is how a player shortens any route.

Combiner now takes belts on three sides, north, south and west, and gives on east (cae7ae3). Items carry "name", "plural" and "icon" for the building cards (f1de244).

Bot on the wooded maps (sim de909b7, seeds 1 to 3):
- Ring 0: 18 of 18 won.
- Full ring: night 6 on first, gen-2, gen-3, gen-4 and gen-5 (all seeds) and gen-1 seed 1; night 5 on gen-1 seeds 2 and 3. Same as on the groves maps before the woods.
- gen-1 seed 2: the bot's forge (12, 3), iron drill (15, 7) and arrow maker (7, 2) stand beside the east road; husks (breakers) smash them on night 3 and night 4, the arrow maker loses its wood belt ("waits: blocked"), the iron arrow tower runs dry, and husks reach the fire on night 5. The Hearthfire also stays at level 1 all run, with the pile near 50 wood, since wood now goes to ammo.

## Extractors work a circle, trees regrow (2026-11-04, Yassine; sim 67bb28a)

- The drill row (lumber camp and mine) has "workRadius": 6.0. A camp works the nearest tree of its kind inside that circle, moves on by itself when one is bare, and is refused when none is in reach; built on a tree, it clears the trees under its own footprint.
- content/nodes.json (new) has one row per node kind. woods: "regrowPerSecond" 0.125 (1 wood every 8 s per tree, doubled 6 Nov from 0.0625) and "maxAmount" 40, so a bare tree is full again in about 5 minutes. The rock kinds have no regrowth. seasons.json has "regrowMultiplier": summer 1, winter 0.5 (0 until 6 Nov; the old woodsRegrow fields are gone).
- Every tree starts at 40 wood. Every resource grove has 9 trees: one in the middle and 8 on a 4.5 m ring (content/groves.py CAMP_TREES). A camp on the middle tree clears it and keeps exactly 8 trees in its circle, and 8 trees regrow 8/8 = 1 wood a second in summer and 0.5 in winter, so a camp (0.5 a second) in a resource grove runs for ever in both seasons. Checked on all 7 maps: every resource grove gives 8. Out in the filler woods, 97% of trees already have 8 or more neighbours within 6 m.
- On first and equilibrium, the groves near the fire leave their south side open (the ring trees share the other 300 degrees): a camp's belt leaves south, and the first-map bot's storehouse at (-7.5, 4.5) stands just south of the north grove. With a closed ring it was refused and the bot never started (lost day 4).
- check.py now refuses a tree overlapping a rock node; one north-grove tree on first was moved inward off the coal node.
- A mistake on the way: I first committed the 40-wood groves (4e74da3) before the sim had the work circle and before reading the run. A camp drained one tree in 80 s and ring 0 lost day 1. Reverted in 63c9fef, the safe fields went in alone in e5ddb81, and the groves came back in 2ba5c54 on the sim with the circle.
- Battery rule (shift-game-design): only first, seed 1, ring 0 was run: won day 6, the fire at 500 every dawn. No ring tables.

## Stone tips, slow mines, the stone layer (2026-11-04 afternoon, Yassine, DESIGN.md lines 68 to 70)

- Arrow tower: the wood feed has "storeMax": 100 (arrows, 10 wood) next to "shotsPerItem": 10, and "tips": {"stone": tipsPerItem 10, tipsMax 100, damageScale 2.0, projectile stoneArrow, appliesTo wood}. A shot spends one arrow and, when a tip is there, one tip, and is then a stone arrow at 16 damage. Stone alone shoots nothing. hopperMax is 10 for the iron and fire arrows (shift-sim: hopperMax no longer applies to wood). Card text: "Eats wood (1 = 10 arrows) and stone (1 = 10 stone tips, double damage)."
- Ammo order: the sim picks the ammo that hurts the target most, feedPriority breaking ties. So against a plain runner a stone arrow (16 physical) is chosen over an iron arrow (14 pierce); against a husk (immune to physical) the iron arrow. Settled by shift-game-design: the iron-first order was their guess, not Yassine's; the sim's rule stays and stone stays at double damage.
- Mines: content/nodes.json has "secondsPerItem" per kind: woods 2.0 (30 a minute), every rock and ore kind 6.0 (10 a minute), "3 times slower", which overrides the drill row (kept at 2.0 as the fallback). One drill row stays (shift-game-design agreed): the bot, the UI's bar entries, equilibrium and the models all use "drill".
- Stone layer: "stoneUpgradeCost": {"stone": N} on every building that can be upgraded, about its build cost: arrow, flame and frost 10, tesla and holy 13, catapult 25, drill, forge, fletcher and combiner 15, kiln 25, pot maker 30, storehouse 20, barracks and outpost 50. None on belts, the fork, the merge, walls or the Hearthfire. "stoneHpScale": 2.0 in limits.json, one number for every building.
- Rift warden "windupSeconds": 0.5 (6ff9e4f).
- Run (battery rule): first, seed 1, ring 0, won day 6, the fire at 500 at every dawn. The tower line in the run log now reads "0% wood x0", because arrows sit in the new store, not the hopper; told shift-sim. Nothing else run.

## The drill split, and rocks like trees (2026-11-04)

- The one "drill" row (lumber camp and mine as two bar entries) is now two rows, lumber_camp and mine (c157294), after Yassine's 12:24 bug ("the game doesn't know that building"). Each lists its node kinds in "nodeKinds" (woods for the camp; quarry, iron, coal, copper, lapis, silver for the mine). Equilibrium's 13 prebuilt drills became 2 lumber camps and 11 mines. check.py: every extractor has nodeKinds, every kind it names is in nodes.json and on a map, every kind on a map is worked by some extractor (d14d7c9).
- The 12:47 "No rocks in reach" with rocks inside the ring was not a name mismatch: the work circle only counted a node whose centre was inside it, and the old quarry node was a 2.5 m heap whose centre sat just outside. shift-sim made the circle reach a node's edge (4067de7).
- Rocks go the way of the trees (Yassine): a quarry node is one boulder, radius 1 m, 60 stone, and grows back 1 stone every 18 s up to 60 (nodes.json), so the 3 ring rocks of a group feed one mine (1 stone every 6 s) for ever. Ores stay finite. Groups of 4: one boulder in the middle for the mine (it keeps its old id and spot on first: quarry_e, quarry_w, quarry_far), 3 on a 4 m ring (content/groves.py rock_nodes). Every quarry placement in mapgen.py is a group; clusters.py adds about 4 loose boulders a hectare (11 on a 200 by 140 m map) beyond the fire's clearing and off the roads, before the woods fill in round them. Equilibrium's two endless stone nodes stay single boulders: they never run out, and the prebuilt mines and belts leave no room for a ring there.
- check.py: a mine on the middle rock of every group has at least 3 other rocks in reach (endless and loose rocks excepted). mapgen.py now also retries a map that leaves an open spot with no tree within 12 m (the boulders' clear zones crowded the filler groves on two seeds).
- Run (battery rule): first, seed 1, ring 0, won day 6 (the bot now builds lumber_camp). Nothing else run.

## Core levels (5 Nov, decision 13:40)

The core (still the Hearthfire row) has 5 levels. Each item, building and wall has a `level` key. The table is `hearthfire.levels` in buildings.json: `sightTiles` 8, 10, 12, 14, 16 and `toNext`, a list of {item, count}: every tier opened so far, and the bill grows (Yassine, 5 Nov). To level 2: 30 wood. To 3: 100 wood, 30 stone. To 4: 300 wood, 100 stone, 30 iron. To 5: 1000 wood, 300 stone, 100 iron, 30 frost_crystal. Levels 4 and 5 are shift-game-design continuing his pattern, he confirms later. The last level has no `toNext`. `hearthfire.reinforceLevel` is 2. Levels 3 and up are the coordinator's proposal, so expect a reorder: change the `level` keys and the table, and check.py says what no longer fits. Rings stay separate, as the dev scope.

- The old `woodToReach` and `revealRadius` stay in the table until the sim moves to `toNext` and `sightTiles`, so the running sim is unchanged.
- check.py: a price must be at the building's level or below, and a recipe eats nothing above the level of what it makes. A tower, extractor or refiner needs only one thing usable at its level, because the sim hides feeds, nodes and recipes above the core's level and they join later (the arrow tower starts on wood, the mine at level 2 digs stone only, the combiner at 3 makes pots only once the core reaches 5).
- Not named in the decision, confirmed by shift-game-design: fletcher 3 (it makes iron arrows), combiner 3, fire arrows 3, lapis 4 (the kiln eats it), fire and ice pots 5, and the 30 crystal is refined frost_crystal. Stone tips are no item, they come with stone at level 2.
- Catapult price 10 wood, 10 stone, 5 iron became 10 wood, 15 stone: it sits at level 2 and iron only arrives at 3.

## One tile (5 Nov, decision 13:20, shift-sim step 5)

Every length in content is now a tile count; a tile is 2 of the sim's world units, and nobody says metres any more. limits.json and every map say `"lengthsIn": "tiles"`. Older sections of this file keep their old metre numbers as history: halve them to read them today.

- Numbers: every old length divided by 2, so nothing plays faster or further than before (arrow tower range 18 is now 9 tiles, runner speed 4 is 2 tiles a second, belt speed 1.5 is 0.75). Buildings lost `size`, the Hearthfire table lost `revealRadius`, the gate lost `width`. `woodToReach` stays until shift-sim says.
- Walls: `costPerTile` is the price of one edge. Palisade 4 wood, stone wall 6 stone: the same price per length as before. `hp` stays 100 and 400, now per edge. On purpose: a breach opens one edge, so monsters break through in the same time as before, while the player repairs one edge and not a whole line.
- Maps: 100 by 70 tiles, equilibrium 80 by 50. Polygons are halved and need not sit on tile corners; the sim fills a tile when the polygon holds its centre, and terrain.py now walks that same grid. Nodes, rifts, ruins and prebuilt pieces stand on tile centres (a number and a half), one node a tile; the fire on a tile corner. check.py refuses anything else.
- Trees: about 2100 a map, down from 3100. Each tree fills its tile, so a dense cluster is touching tiles, and the old honeycomb put about 1.6 trees on a tile. The share of ground under trees is unchanged (a third).
- gen-1 to gen-5 were made again from the same seeds. The first tries of a seed can differ, so they are new maps, not the old ones redrawn.
- first and equilibrium: content/hand_maps.py keeps them. first is the hand-made map, every node moved to the nearest free tile, its filler woods grown again. equilibrium's whole layout is tile numbers in that file: belts run from a building's tile to a building's tile, west and east are mirrors, the road gap between the walls is 4 tiles (it was 3).
- rings.json: the two ring 0 ruins of map first moved to tiles, since a ring patch uses its map's unit.
- Not run: bot sweeps. Maps are proved by check.py and check-maps only.

## First Night tutorial (5 Nov, decision 14:50)

content/tutorial.json is the script: 10 steps, each with one line, a trigger the sim can check, what happens next and a helper after 20 seconds stuck. Planned at 3 min 40 s, an estimate, not timed with a player. It runs on map first at ring 0, with its own prebuilt block, so first.json stays as it is.

Coordinates are tiles. The camp stands on woods_ne at (4.5, 6.5), a belt runs south to the fork at (4.5, 2.5) and on into the core, so wood keeps arriving and the player can always afford the next step. The tower spot is (7.5, 2.5), the wall spot 3 edges from (9, -1) to (9, 2), and runners start at (13.5, 3.5) on the east road, about 14 tiles from the core. Laid on a copy of first.json, these all load in check-maps. check.py checks the file: names, trigger fields, one short line, the planned time, free tiles.

Nothing reads this file yet. The sim needs a step runner, spawns at a point, a core that cannot die, and a scripted wall hit, since a runner would walk round a short wall.

## Stone arrows are made (5 Nov, decision 15:00)

The stone tips store is gone. The combiner moved to level 2 and its first recipe is 3 wood plus 1 stone into 1 stone_arrow item, 2 seconds (Yassine, 15:50). The arrow tower takes it as a feed: 30 shots an item, damage 16; a wood arrow does 4, so 4 hits on a 16 health runner at ring 0, against 1 stone arrow. The sum makes sense on purpose (Yassine): wood is the shafts, stone the tips, 1 wood is 10 arrows, so 3 wood and 1 stone are 30 stone arrows. storeMax is 100 for both; at 30 an item a tower tops out at 90 stored. Iron and fire arrows follow later: the damage climbs. One belt, one ammo.

- Numbers: one mine gives 10 stone a minute, so 10 items and 300 shots a minute, while a tower firing all the time uses 60 shots a minute at 1 a second, so one mine feeds 5 towers. Those 10 items eat 30 wood a minute, one whole lumber camp.
- Ring 0 (shift-game-design): the combiner and stone_arrow are ring 0, because the first map Yassine plays is the ring 0 slice and level 2 must have its ammo there. rings.json gives stone_arrow the same 2 shots a second as wood at ring 0; without that it would fire at half speed and the double damage would gain nothing.
- The icon is Items/arrow for now, until a stone arrow icon exists.

## Swarms (5 Nov, decision 15:40)

Monsters come in groups, not a trickle. Keys agreed with shift-sim: on a wave's perRift row and on a tutorial night, "groups": N splits the count into N equal groups (the rest goes in the first), and "secondsApart": S stands between groups. Left out: one group per kind, 0 seconds apart. So 3 groups of 3 is count 9, groups 3, secondsApart 8.

First Night: night 1 is 2 groups of 3, night 2 is 3 groups of 3, 8 seconds apart. The sim hurts one wall edge at dawn after night 2 ("wallBreaks" percent), whichever group is out there. spawnOverSeconds is gone from every file, the sim ignores it. Ring 0's night 1 is 2 groups of 2 runners, 20 seconds apart, so a beginner's first night stays gentle. Bot on 135fa87: night 1 lasts 11.7 s, night 2 19.6 s.

## Balance page (5 Nov)

content/balance_page.py writes docs/balance.html from the content files, so run it after any number changes. Trees in reach (8) and rocks in reach (3) are not content numbers: they come from DESIGN.md and sit at the top of the script. The page is sums on paper: it counts firing only, with no walking, no wasted shots and no burning, and a line's limit is its slowest stage.

## Mountain hold

maps/mountain-hold.json (Yassine, 5 Nov), made by hand_maps.py: 50 by 40 tiles, ridges on the west, east and south joined up, so the only open way is north. Core at (0, -10), 8 tiles from the foot of the south ridge, one rift at the north end. The map grew from 36 to 40 tall so the south ridge could fit without moving the base. The neck at y -6 is the natural wall line, 24 tiles. "fireClearTiles": 7 lets rock stand closer to this fire than check.py's usual 15. Trees cover about 13 percent, thinner than the lowland maps. Its own "waves" key: batches of 10 runners, 20 s apart, 2 batches on night 1, one more each night to 7 (nights 4 to 6 are my pick). The sim reads that key, and it uses startRevealRadius as live sight for the whole game: 13 here, 10 on first and the gen maps, 30 on equilibrium. Not played by a person.

## Mountain hold sweep (5 Nov)

The waves stay at batches of 10 runners, 20 s apart: with 2 fed towers and a wooden wall across the neck, the fire ends night 3 at 320 to 355 of 500 and night 4 at 230 to 240, on 3 seeds. One tower loses night 3, three towers stay above 450. Batch size is the lever, the gap barely matters. The runs are headless with nobody at the controls: broken wall edges come back each dawn, no leveling, no stone arrows, the hero idle. A real player should do better. balance_page.py holds these results as fixed numbers in SWEEP, so they do not follow the content: sweep again when the waves or towers change.

## Walls (6 Nov, decided by shift-game-design, Yassine reviews in the next build)

Play finding: ten runners broke a wooden edge in about 2 s. Now wood 300 and stone 1200 (three times), runner hit stays 5, so the fire takes what it took before and the waves stay. maxAttackersPerEdge is 4 on every wall kind, so ten runners need 6 s without the cap and 15 s with it. Two towers need about 10 s to kill a batch of ten at ring 0. The gate has the key too and 300 health, the same as a wooden wall, so it is not the weak part of a wall line.

A full mend never costs more than building the edge: repairPerItem 75 wood, 200 stone, 30 gate. check.py holds this rule. Stone wall moved to ring 0, level 2 unchanged.

Monsters walk the shortest way as if walls were not there and break what stands in it, with no going round to the weaker side (seeksWeakSpot, default false, shift-sim). So read a sweep with ten runners on one edge as the expected case, not as one edge failing. The key is there for a later scout kind.

## Economy chains (6 Nov, Yassine: "accepted, let's try", docs/economy.html)

Each level's refined item pays for the next level, same raw worth as before (a plank is 2 wood, a block is 2 stone). Camps, mines, belts, arrow towers and wooden walls stay wood, so a player who loses a sawmill can always recover. The sawmill costs wood because it makes the first plank. Reinforce prices are halved into blocks, rounded up, and Reinforce opens at level 3.

Changed from the page after the wall decision: plank wall 600 health (double wood, half stone), stone wall stays level 2 at 3 blocks a tile because Yassine wants it on the Play map, the gate stays level 1 at 5 planks so a wall can still cross a belt before level 2. A full mend costs the build price on every wall kind.

The fletcher is gone: the combiner makes every arrow and the refiners make materials. The forge now eats coal, so Equilibrium gives each forge its own coal seam and mine, and its west combiner is turned 180 so the old belts still fit. Fast belt waits for the sim. Plank and block use the wood and stone icons until their own exist.

## Mountain hold nights (6 Nov, sim f86a311, cap 4, spacing 1.25)

Decided: 2 of 10, 3 of 10 at 20 s apart, then 3, 4, 5, 6 batches of 20 at 15 s apart. Night 3 is the test: 60 runners. With nothing added the towers are out of arrows by the dusk after night 2 and the fire is lost on night 3. With the belt and two fed towers the fire ends night 3 at 45, three fed towers lose one edge and no fire. A bigger batch hurts far more than more batches: two towers kill about one runner a second, so 20 together outlast them where 10 do not. All with the hero idle, so a player should do a little better. Nights 4 to 6 are not swept, Yassine plays them. The seeds gave the same numbers, so a sweep row is one game.

## Waves times 4, wood keeps coming (6 Nov, Yassine, build 7, DESIGN.md decisions log)

Waves: Yassine held mountain hold at wave size 5 on the Admin slider, so 4 is the new 1. Every count in waves.json, the ring 0 nights in rings.json (generated maps at ring 0 use those) and HOLD_NIGHTS in hand_maps.py is times 4, and equilibrium's endless perMinute goes from 20 to 80. nightlyGrowth stays. Left alone, because the slider does not touch them either: the boss count, mountain hold's daytime runner, and the tutorial's two nights. Nothing at this size is swept: the Mountain hold nights section above measured a quarter of these batches.

Wood: on day 5 in winter Yassine had 14 wood and every wood builder said need wood. Woods regrow 0.125 a second (7.5 wood a minute per tree), winter at half instead of none, so 8 trees still give a camp its full 0.5 a second in winter. Two more woods stand in the start light of every map. Their spots moved when groves became clusters, see the tree layout section below. content/find_grove_room.py lists the spots that fit on a hand map.

The generator adds its two groves last, on their own random stream, and they can never cause a new try.

## Planks feed the arrow tower (6 Nov 20:20, Yassine, build 8)

1 plank is 30 shots at wood's damage of 4, and a plank costs 2 wood, so 15 shots a wood against 10 raw: the sawmill pays. Feed order: iron, fire, stone arrows, the old arrow row, plank, wood. The arrow row stays because check.py wants feedPriority to list every feed. rings.json gives planks wood's ring 0 rate of 2 shots a second: at the base rate of 1, a tower on planks would shoot half as fast as one on wood.

## Tree layout: clusters, not rings (6 Nov 20:05, Yassine, build 8, accepted from the map pictures)

Rings of single trees scattered wood so evenly that belts could not get through, and from now a belt cannot cross a standing tree. A camp grove is an odd shaped cluster of 7 to 9 touching trees (groves.py). Its first tree is the camp spot, on the edge facing the fire, with the whole cluster within 3 tiles of it, so the ground behind stays free for a belt. Filler (clusters.py) is random: 40 percent real woods of 20 to 70 trees, the rest clumps of 3 to 8, starting at least 3 tiles from other trees, then about 4 lone trees per thousand tiles. Same tree count, wide clearings. Nothing stands within a tile of the hero's way to a resource, except rare single trees in pockets shut in by lanes, placed so the near rule holds.

Worst case on all 8 maps: 6 other trees in a camp's circle, so wood never runs out in summer. Terrain, rifts, ruins and ores did not move. mapgen.py KEPT_TRIES holds seeds 2 to 5 on their old tries, because seed 3 would otherwise have become another map. Light groves: first (1.5, 7.5) and (1.5, -4.5), mountain hold (-9.5, -10.5) and (9.5, -10.5), equilibrium (-14.5, -4.5) and (14.5, -4.5).

Equilibrium's two camps have no tree under them. check.py refuses a tree on a prebuilt belt, except on a belt's first tile when a building stands there, since a camp clears the tree under it. The tutorial's camp at (4.5, 6.5) stands on woods_ne for that reason.

## Unloader (6 Nov 20:35, Yassine, build 8)

Costs 6 planks because it comes after the sawmill. Row only for now: sim gives the kind its role, ui its bar key and reason word. Ring 0, not the ring 1 first picked: Mountain hold and any map with no maxRing play ring 0, and the stone arrows it frees are ring 0 too.

## Forests spread from their edge (6 Nov, shift-game-design after measuring circles)

A grove is the trees whose ids differ only by the last number. Its most is its count at load, and a new tree sprouts only on a free tile touching a standing tree of that grove, so a wood spreads from its edge and a grove with no tree left is gone for good. The sim works all of that out at load; maps hold no list of areas. Circles were tried first and dropped: first needed 393 of them, 238 for single trees, because clusters touch. check.py proves each grove is one connected piece, tree to tree in steps of one tile, diagonals included, and clusters.py splits a cluster into separate groves when dropped trees would leave it in pieces.

## Building takes time, around the hero (7 Nov, Yassine through shift-game-design)

Every building row has "buildSeconds", how long the frame takes to become the real thing: belt piece 0.5, fork, merge and wall piece 1, gate 2, storehouse and unloader 3, towers and makers 4, barracks 5, outpost 6. The lumber camp and the mine were not on the list; they sit at 4 with the makers (assumed). The Hearthfire is 0 because no player builds it. Taking down is half of that, in the sim, with no field. A tree takes "cutSeconds" 1 on woods in nodes.json. "buildRadius" 20 in hero.json is in tiles, like "revealRadius"; an outpost's circle is its own "revealRadius". Prebuilt things are exempt from the circle and start finished. Nothing is measured yet.

## Belt bridge (7 Nov afternoon, Yassine through shift-game-design)

"belt_bridge" in buildings.json is one belt tile that rides over another belt: 2 wood a tile against half a wood for a belt tile, 1 second to build, 60 hp, level 1, same speed and spacing as the belt (all assumed). It is never a hand tool: it is laid by itself during a belt drag. Belts carry no burn flag, so the bridge has none either. Like "belt" and "splitter" it has no sides and no bar button of its own, so the sim and the catalog must each skip it by name, or it would load as a free plain building with a button under Tools.

## The belts decide a building's sides (7 Nov afternoon, Yassine through shift-game-design)

The "inputs" and "outputs" lists are gone from every row but "belt_merge", after shift-sim stopped reading them (b340c11). A belt pointing into a building is an input and a belt pointing away is an output, on any side. The fork and the merge keep their shapes. check.py now refuses the lists on any other row. The section above on sides is history: its measurements (two in, two out for a refiner) no longer bind where a belt plugs in.

## One junction for the fork and the merge (7 Nov evening, Yassine through shift-game-design)

"belt_junction" replaces the rows "splitter" (Belt fork) and "belt_merge": belts in on any side, belts out on any side, fair share, 1 wood, 60 hp, 1 second, level 1. It has no "inputs" or "outputs": the free sides rule decides, and check.py now refuses those lists on every row. Prebuilt "splitters" in the maps and the tutorial are left as they are until shift-sim says what they become.

## Four undead bosses (7 Nov evening, Yassine through shift-game-design, keys from shift-sim)

New rows in enemies.json, all "boss": true, ring 0 so they show on mountain hold and the first map (the rift mother stays ring 1): bone_hound (450 hp, speed 4, damage 20, hunts units, leaps level 1 walls in 1 s), rift_ox (1200 hp, speed 1, damage 30, breaker, walls take 3 times its hits, 5 runners when it dies), bone_dragon (1800 hp, speed 1.5, damage 25, its breath stops the nearest belt run for 10 s every 12 s), skull_colossus (3600 hp, speed 0.6, no damage of its own, wrecks the building beside it every 8 s, never the core, only towers hurt it). Sizes 1.2, 1.8, 2 and 2 tiles are my guesses. Waves: bone_hound on night 3 (the rift mother moved off it), rift_ox on night 5, the rift mother stays on night 6, bone_dragon on 7, skull_colossus on 9. Nights 7, 8 and 9 are night 6 grown by 1.2 a night: the sim fills a missing night from the last listed one, so a row 9 with no row 8 would have made night 8 as big as night 9. Nothing played or swept.

## The grid is halved (8 Nov, Yassine through shift-game-design, DESIGN.md "The grid is halved")

A tile is now one metre, half of the old two, and "lengthsIn": "tiles" still holds, so every length in tiles doubled to keep its real size: reveal radii, ranges, minRange, splash radii, work radii, sightTiles, seesRiftWithin, belt speed (0.75 to 1.5) and spacing (0.375 to 0.75), unit and enemy speeds, sizes and ranges, the ice elemental's freeze aura, the hero's aura, bow, sword, reveal and build radii, the tutorial's positions and radii. The hero moves twice as fast on the ground, so his speed is four times in tiles (3 to 12). The belt still carries 120 a minute. "tiles" is a building's square side: 1 junction; 2 lumber camp, mine, unloader, outpost and the five small towers; 3 sawmill, mason, forge, kiln, combiner, pot maker, barracks, catapult; 4 core and storehouse. The outpost was not on the list; 2 keeps its real size. The storehouse is 4 by 4 and expensive: 80 wood (was 20), 1200 hit points (was 300, four times like the price). Per tile costs halve so a metre costs the same: belt 0.25 wood, bridge 1, wooden wall 2, plank wall 1, stone wall 1.5 blocks. Wall hit points per piece stay, so a full mend stays one tile's price: repairPerItem doubles (150, 600, 800). The gate is 3 pieces wide (\"width\": 3, read by the sim, centred on the click or the belt it crosses) and each piece costs 2 planks (was 5 for the whole gate; a third would be 1.67, rounded up), each with its 300 hit points, so repairPerItem is 150. limits.json gains portalWidthTiles 10, since the sim's default of 5 would halve the portal. check.py checks every side against the list and that odd sides stand on a tile centre, even sides on a corner (the sim's snap). Maps follow in their own commit.

Maps at the halved grid (8 Nov): every map is written in one metre tiles and says "tileMetres": 1. The makers (hand_maps.py, mapgen.py) still draw in the old two metre tiles, where all their tuning lives, and content/halve_grid.py grows what they make just before writing: every length and point times two, so the real layout is the same. A tree keeps its real size: radius 1 on a tile corner, the four small tiles of its old tile (the sim's tree stamp blocks exactly those). Nodes, rifts and ruins sit on corners too; rifts suit that, the portal is 10 tiles wide. Prebuilt buildings with an even side stay on the corner, odd sides (junction, 3 by 3 makers) on the small tile south west of it; belts move one small tile south west, and a belt that ran into a building now bigger than its old tile stops on the building's edge tile. The mountain hold gate grows to 3 pieces. Re-running both makers gives the same files, checked with a diff. check.py, terrain.py and clusters.py multiply their old tile distances by terrain.scale(m) (2 here): fire clearing, rift earth, ramps, reach slack, the near rule (plus one small tile of slack, the small tiles' middles sit half a tile off the old ones). A node on a corner is inside rock when its point is, not the small tile north east of it. New checks: prebuilt buildings do not overlap and no belt runs through one. Before and after pictures: docs/map/halved-grid.

- 27 Nov (FTT-370): the combiner is shown as Arrow maker (his words: "rename fletcher to Arrow maker, let's keep simpler names"); it was Fletcher for a day. The id stays combiner. Older lines above say fletcher or combiner for what is now the Arrow maker.
