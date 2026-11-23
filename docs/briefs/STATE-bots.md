# feed-the-towers-bots: state, 23 Nov late

The session that writes the bot's body for the concept learner: the needs' scripts, the facts, the arithmetic, the fault tests. Method: docs/bot-method.md. Code: tools/headless (PlanBot.cs and its parts PlanBot.Build, Lines, Needs, Facts, Nights, Economy; SenseRules.cs; BotTests.cs; WhereNeed.cs and where_picture.py).

## How to work

- Every fault from the learner's lost games: a small scene in BotTests.cs first (make bots-test ONLY=<part of name>), see it fail, fix, then all tests (make bots-test, also run by the commit gate on every tools/headless commit).
- Before committing a script change: the guard run, the learner's best chooser on the four test games: make concept-learner-chunk ARGS="eval --nights 2 --record no" (its trail: tools/concept-learner/out/botlog-look-seed1.txt and advice-look.txt). A drop is fixed or reported in the commit message; e744ef05 was backed out for one (25385a70).
- Tell feed-the-towers-concept-learner each commit id and any new need or fact name; tell shift-game-design what changed in how a script places things, a fact family or a test group (docs/bot-method.md must stay true).
- Commit by path only; Tournament.cs holds other sessions' lines: commit its hunks through git hash-object and update-index. No dashes in prose.

## Committed today (newest last, main ones)

Needs and facts (6f8aa1eb, fixed FactNames), supply lines (d8ebb359), walls (22006e6d), stages "allow" and hero "aside" (f8a95b46), per night numbers (cb4c16eb), 4 own trees (e857e273), dusk building (ea70a8e2), needs that say no and act at night (9b97b8ea), camp spots picture (bots-where), faults D to J, camps by purpose (7e0480bb), economy planner one day (f30a1210), need:planks sawmill (e1ee6af2), camps always joined (7e724c27), tower stand times (ff4b847e), lines off the road and real ends (054140c4), hero stand / step back / guard / weapon / facts (c835ab3a, 609e9360, e111554d), every item's facts (cd935f43), the hero's night from the brain with "scripted" kept (284a7775), hero places and per place arithmetic with hero:wall (4cde0370).

## Since the compact note

Committed: night 2 lines count real delivery and branches start with an overflow junction, camp cap from rules 109 (f8d59ec7); Facts() once a tick (cdf360f3); hero:forward, hero:wall carried out (ee5fa0bf); the hero's day work from the brain (hero:gather, hero:carry, their facts) and the sawmill one tile off its storage belt, fed by one piece (399e60f6: touching the belt it drank all its wood); the coverage arithmetic in damage per kind single/blast/air with cover:<tonight|next>:* facts, towers:ask retired, need:towers builds for the largest gap with the best damage per wood (210d76ab). Nothing of mine uncommitted. Commit messages carry no AI attribution line (the repo's rule; a gate refuses it).

Reminders: the gate's shared build breaks when another session leaves half an edit (core's Content.cs once): tell its owner. Hero needs are in PlanBot.HeroNeedList (not NeedsOf); "hero": "scripted" keeps the fixed hero for benches. Guard run: make concept-learner-chunk ARGS="eval --nights 2 --record no".

## Queue, in order (design's, 23 Nov late)

1. Upgrades as a way to close a coverage gap (the script picks a new tower or upgrading standing ones of that kind, by damage gained per wood, and says which); the catapult test once stone opens.
2. The gate rule (always on: a wall line closing a road gets one gate on the hero's way to his forward place, when the pile pays it; the map's walls included) and the reach facts (hero:at:<place>:reach 0/1, a place he cannot walk to masked; walls:gate-missing). A gate costs 15 wood and 4 planks a tile.
3. Belt merging of base belts and overflow; the belts must look right in Replays (one belt, towers both sides through junctions, makers merged): send design the make bots-where picture when fit to be watched.
4. Makers as one mechanism from the rows (gatherers by node, refiners on a belt carrying what they eat) up to stone and iron arrows; sawmills only where wood flows, not one per storage line.
5. Closed wall lines fact (walls:lines); per maker state (working, starved, blocked) and delivered against expected; the broken wall piece test for hero "taken"; the learner's night numbers list (losses, deliveries, upgrades).
6. Tower spots on the east plateau (today no line crosses the road, so the plateau is never offered); towers east of the road fed or not built.
7. A base fit to be watched: the economy planner over two days; his-layout when he plays one; fault K (an idle third tower by the base) with a narrower rule, guarded.
