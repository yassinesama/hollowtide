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

## Two sessions, one owner per file (23 Nov, commit 6fc275b7)

All under /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/tools/headless

- Economy and supply (feed-the-towers-bots): PlanBot.Needs.Economy.cs, PlanBot.Facts.Economy.cs, PlanBot.Lines.cs, PlanBot.Economy.cs, BotTests.Economy.cs.
- Fight (feed-the-towers-fight): PlanBot.Needs.Fight.cs, PlanBot.Facts.Fight.cs, PlanBot.Hero.cs, PlanBot.Spots.cs, PlanBot.Cover.cs, PlanBot.Nights.cs, BotTests.Fight.cs.
- Shared, ask the other session before editing: PlanBot.cs, PlanBot.Build.cs, PlanBot.Needs.cs (the list, the run loop, SpotsLeft), PlanBot.Facts.cs (the order, the shared needs), BotTests.cs (the scene and helpers, shared tests), SenseRules.cs, Tournament.cs, Program.cs, WhereNeed.cs and where_picture.py.
- The hero's night is the fight's; his day carrying (HeroDay, EmptiestTower) is the economy's. A line's belts (Lengthen) are the economy's; where a tower goes on a line (BuildOnLine) is the fight's.
- The fact order is the learner's: a new fact goes at the end of its area's list. To prove a move changes nothing, play the same game on both versions and compare every fact.

## Fight queue, in order

1. need:towers falls back from a volley to arrow towers silently when planks are missing: log it, and a fact for what the gap's best answer lacks (planks). The learner suggests the new name need:damage in that same commit; tell it the commit so the kept weights follow.
2. The hero drill: from game second 417 he stands at (-10,-1), "the hero goes to (2,-18)" every second and he walks 0 m. Test: after a forward order his position changes within a few seconds. (Trace in tools/concept-learner/out/trace.txt, the learner overwrites it.)
3. Wall pieces lost on night 1 are never put back (need:walls, need:repair, need:rebuild never offered). Test: a lost piece of the start wall, palisade allowed, wood in the pile: spots:rebuild above 0.
4. Upgrades as a way to close a coverage gap (a new tower or an upgrade, by damage per wood, and say which); the catapult test once stone opens.
5. The gate rule (one gate on the hero's way in a closing wall line, when the pile pays it; 15 wood and 4 planks a tile) and the reach facts (hero:at:<place>:reach, a place he cannot walk to masked; walls:gate-missing).
6. Closed wall lines fact (walls:lines), the broken wall piece test for hero "taken", the learner's night numbers list.
7. Tower spots on the east plateau; towers east of the road fed or not built; fault K with a narrower rule, guarded.
8. Rules 110: with no order the hero shoots the monster nearest the fire in his reach. Read: the place arithmetic counts monsters in reach and one bow target, it assumes no particular target; not measured.

## Economy queue, in order

1. need:planks is never offered once every camp's belt has merged with a network that feeds towers (spots:planks 0 all of day 2): the sawmill goes on the stretch after the last tower, or a base camp is built first. A sawmill that stands and gets no wood says so.
2. need:upgrade: says why it cannot act; spots read 0 when the pile cannot pay.
3. Belt merging of base belts and overflow; send design the make bots-where picture when fit to be watched.
4. Makers as one mechanism from the rows up to stone and iron arrows; sawmills only where wood flows.
5. Per maker state (working, starved, blocked), delivered against expected; the planner over two days; his-layout when he plays one.
