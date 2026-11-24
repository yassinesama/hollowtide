# feed-the-towers-bots: state, 23 Nov late

The session that writes the bot's body for the concept learner: the needs' scripts, the facts, the arithmetic, the fault tests. Method: docs/bot-method.md. Code: tools/headless (PlanBot.cs and its parts PlanBot.Build, Lines, Needs, Facts, Nights, Economy; SenseRules.cs; BotTests.cs; WhereNeed.cs and where_picture.py).

## How to work

- Every fault from the learner's lost games: a small scene in BotTests.cs first (make bots-test ONLY=<part of name>), see it fail, fix, then all tests (make bots-test, also run by the commit gate on every tools/headless commit).
- Before committing a script change: the guard run, the learner's best chooser on the four test games: make concept-learner-chunk ARGS="eval --nights 2 --record no" (its trail: tools/concept-learner/out/botlog-look-seed1.txt and advice-look.txt). A drop is fixed or reported in the commit message; e744ef05 was backed out for one (25385a70).
- Tell feed-the-towers-concept-learner each commit id and any new need or fact name; tell shift-game-design what changed in how a script places things, a fact family or a test group (docs/bot-method.md must stay true).
- Commit by path only; Tournament.cs holds other sessions' lines: commit its hunks through git hash-object and update-index. No dashes in prose.

## Committed today (newest last, main ones)

Needs and facts (6f8aa1eb, fixed FactNames), supply lines (d8ebb359), walls (22006e6d), stages "allow" and hero "aside" (f8a95b46), per night numbers (cb4c16eb), 4 own trees (e857e273), dusk building (ea70a8e2), needs that say no and act at night (9b97b8ea), camp spots picture (bots-where), faults D to J, camps by purpose (7e0480bb), economy planner one day (f30a1210), need:planks sawmill (e1ee6af2), camps always joined (7e724c27), tower stand times (ff4b847e), lines off the road and real ends (054140c4), hero stand / step back / guard / weapon / facts (c835ab3a, 609e9360, e111554d), every item's facts (cd935f43), the hero's night from the brain with "scripted" kept (284a7775), hero places and per place arithmetic with hero:wall (4cde0370).

## Committed by this session on 23 Nov evening

- 6fc275b7 the scripts split by area, no behaviour change (facts compared every second, byte for byte).
- 1bfa1762 sawmill offered (stretch after the last tower, else a base camp, else a shared belt, paused by night and while its towers fill), need:planks measured, upgrade says why, first camp always offered. It DROPPED the stage 2 guard (guarded at stage 1 by mistake; its message says no drop, wrong).
- a7c526a2 fixes that drop: a first own camp, and wood left over, before a sawmill.
- 2f74e232 a line grows from a standing junction toward a wanted place (GrowTo), no belt on through a building, belts of the bot's own that no maker feeds for 60 s taken back.
- 80e819bc the sawmill's junction becomes an overflow facing it once a plank is in the pile. Its message guesses why rewards fell; that is not measured.
- b713beb7 the red watch (World.LightOfId, redSeconds 60: cure at 60 s, taken down at 120 s, by day only), facts built:red and mill:dry at the end of the plan family.
- Fight session's: 1c85f3f8, f7f7caf5, 90480211 (tower spots), 157f6677 (wall pieces put back).

## Written, not committed

- The late belt (a maker belted within 3 s, was 11 s and 41 s): tmp/economy-late-belt/late-belt-on-b713beb7.patch, full path /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/tmp/economy-late-belt (the 80e819bc one is older). Touches PlanBot.Needs.Economy.cs, PlanBot.cs (one line in Step), BotTests.Economy.cs. It waits up to 20 s for a join the pile cannot pay (else a camp became a line of its own). Guard, stage 2, to night 3, on b713beb7: 4 of 4 held, no fire damage, rewards 1430, 1430, 1525, 1531 against 1511, 1515, 1498, 1511. Design accepts the later second camp and less day 1 wood as old weights on a new order: say "not shown" in the commit message. Must be guarded again on the newest commit with the night 1 question settled.
- The trace of his film game: tmp/economy-trace (PlanBot.TraceDump.cs.txt goes into tools/headless as .cs, the patch adds its call to Step; iso.sh.txt builds and tests a side checkout). It NEVER printed: it was stopped twice before running. Command, in a side checkout of 5a0423ac: chunk.sh eval --hero extra --state nights1-2-stopped --stage all --camp-cap 0 --hidden 12 --seeds 1 --nights 3 --record no, the state file from tools/concept-learner/out. It prints lines, towers (light, shots, whether the bot built it), items standing still or planks on each tile, a map.

## Known, and only suspected

Known, read in the code or measured:
- A sawmill counts as a line's maker giving 60 a minute: GivesPerMinute uses SecondsPerItem, the sawmill's row has none, the default is 1 (its recipe is 30 planks a minute). So its plank belt reads as a line with room for towers. Tower feeds take wood, stone arrows, arrow bundles, arrows, iron arrows; none takes planks (tesla copper and silver, catapult stone).
- The red watch restarts its clock the moment the light is not red (RedWatch removes the entry), and takes down only by day after 120 s unbroken, counted in the 5 s round.
- The report's "not joined to anything at dusk" counts any building idle for no input, no shots or no way out at that instant (Tournament.cs near line 612). On seeds 1 and 2 it was a 6 s old sawmill with its belt and a 9 s old tower; the learner now words it "idle for lack of belt, input or shots at dusk".

Suspected, not shown:
- That plank lines are what he saw (planks fed to towers, half the planks lost, the right plateau's towers with no shots, "gives 60", items standing still). Check in the trace what lies on the tiles before the first wall tower on day 2 and what those towers hold.
- That the restarting clock is why the red watch was silent in his film (night 2, volleys at (12,-33), (13,-37), (8,-27), (8,-25), empty 212 s).
- That 80e819bc takes wood the tower line needs on night 1 (fight session: night 1 fight 63 s on 79910c75 plus 90480211, 146 s on b713beb7). Between them also: 37d9c4dd (abbey nights 3 and 4), rules 114 (926ee6c7), the red watch. To isolate: b713beb7 with and without the MillFirst() call in MillWatch, towers' shots at nightfall 1 and seconds empty. The run was stopped, no result.

## Guards

Rule: name the stage; stage 2 (the sawmill and volley are barred at stage 1). tools/concept-learner/chunk.sh eval --nights 3 --record no --state proof-saturation --stage 2 (the round 50 weights, seeds 1 to 4), in a side checkout before and after, never in the shared folder with another session's open edits. Judge nights held and fire damage; rewards only inside one reward version. Baseline on b713beb7: 4 of 4, fire damage 0, rewards 1511, 1515, 1498, 1511, night 1 156 s.
Owed: 80e819bc isolated on b713beb7 (above); the late belt on the newest commit; anything since 157f6677 and rules 114 (not in any of my guards).
A build race to know: another session's build of the shared folder can leave your test on an older binary (a 1 s build); check the dll's time, or test in a side checkout. In side checkouts build with -nodeReuse:false, else a pipe never closes. Nothing heavy until shift-audit's side build has had its turn.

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

## Economy queue, in order (design's, from his words)

1. Planks never on a tower line, and no item stalled on the way to the pile: the trace first, then LinesOf must not count a maker whose goods no tower shoots, nor offer tiles its goods run on; a line that feeds towers carries only what they shoot; a belt to the pile is never stalled by a blocked side branch; a wrong item on a tower's branch is cleared and flagged (red watch reason "wrong item on its branch"); the weird belts on the right plateau. Tests from that game. Tell the fight session what the trace shows.
2. The wall towers fed (nights 2 and 3: four volleys empty all night, "the line gives 60"): supply grows with the towers, or the damage need hangs no more than the line feeds. Agree with the fight session who does which. Also its note: wall towers at a line's end empty 104 s while an upstream tower fired 376 shots.
3. The red watch fixed (why silent, then a clock that does not restart on one item).
4. The night 1 question of 80e819bc; his rule: a sawmill never eats the towers' wood.
5. The late belt landed (guard, patch above).
6. The counts for the learner's report, per item and day: made (ItemProduced), into the pile (PileAdded), taken by takers that use it, seconds an item stood still on a belt to the pile with room (item, worst place). Names to the learner with the commit. Tournament.cs holds another session's edits.
7. Lost earnings and the towers' slack: plan:lost:rate, plan:lost:today, plan:towers:slack. Tests: rate above 0 at second 0 of day 1 with no camp, 0 once the planned camps stand; the slack shrinks as the gap grows.
8. The cap facts: camps:room, camps:room:next, plan:lost:cap; need:grow says why and its spots read 0; a test naming that spots:income and spots:supply read 0 at 4 camps on fire level 1 (not confirmed), and the planks need's base camp respects the cap. Is the "under 100 wood" rule still right, or plan:camp:net above 0?
9. The shared clear the way step: the fight session owns PlanBot.Clear.cs and MayFell in SenseRules.cs; agreed limits: only what the bot built, trees no camp needs, never a live belt. I owe bool DeadBelt(int cell) in PlanBot.Lines.cs (split out of TakeBackDeadBelts), then call its step from GrowTo, MillSpots, JoinNearest. Its GrowTo predicate is kept in tmp/fight-item2/v3-PlanBot.Lines.cs.txt; a refused belt leaves its new junction behind.
10. After: base belts merged and fit to be watched; makers as one mechanism up to stone and iron arrows; the planner over two days; his-layout when he plays one.
