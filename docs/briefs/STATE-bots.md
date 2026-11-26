# feed-the-towers-bots: state, 26 Nov

The session that writes the economy part of the bot's body for the concept learner: the economy needs' scripts and facts, their arithmetic, their fault tests. Design (shift-game-design) orders, the learner reads facts and needs. Method: docs/bot-method.md. Code: tools/headless.

## Baseline, 26 Nov (FTT-113): the number every script change is guarded against

The reference brain (Iterative 12, tools/concept-learner/guard/brain-night8-passed.json, stage 4, --camp-cap 0 --hidden 12) on commit 3aa2a41c (content b11f0262), seeds 1,3,4,8,9,14,15,17 and 101 to 140, to night 12, `seed-classes` through tools/concept-learner/pinned.sh (pin baseline-3aa2a41c, log out/baseline-3aa2a41c.log):

- Full game: falls on night 6 in 39 seeds, on night 5 in 9 (seeds 102,103,104,107,112,126,132,133,136). Nights held 231 of 576; 9 different games.
- Towers alone: falls on night 3 in 44 seeds, on night 4 in 4 (seeds 8,105,110,134). Nights held 100 of 576; 16 different games.
- Both settings: 331 nights held of 1152.
- On 24 Nov (rules 115 and older) the same brain held nights 1 to 8 in 48 of 48 full games and 47 of 48 towers alone. Everything since (walls by day only, the wall target rule, scarce ammo, the plank, stone and iron ladder, the mine limit, the new waves) took it to night 5 or 6 and night 3. Old guard numbers in this file and in STATE-fight.md do not compare with this one.
- Guard from now: the same command on the newest landed base, a change lands only if neither setting's nights held drops; numbers in the commit message.

## 26 Nov: bot-storage (FTT-115), A1 landed, A2 and A3 handed to a new card

- Landed: 57879c80 (the arrow workshop at a quarry: mine, combiner, its own storehouse, an unloader on the storehouse feeding the pile's wood back into the combiner, one belt out to a tower line; PlanBot.Arrows.cs rewritten; Lines.cs dead-belt cleanup asks World.GivesOutput; test economy arrows-through-the-storehouse; the three stone tests exclude the combiner; fight's stack-point test set aside for card bot-feed-before-tower), b35a17a4 (stage 6 in stages.json, base.json no longer excludes the storehouse), 9e7f99a4 (changelog, flow).
- Guard on 98bbdc06, stage 4 against stage 6, reference brain baseline-ref, 48 seeds to night 12: towers alone 104 to 122 of 576, full game 180 to 180 (every full game the same: the workshop is planned but every plain belt route from the storehouse to a line is boxed in, even with a 70 tile cap).
- Next for A1: a bridges fallback for the storehouse's belt out (like BridgedOutlet: the rules' RouteBeltPoints cut into legs, each checked with sim.Check), then guard the full game.
- A2 done, not guarded: tmp/bot-storage/a2-outlet-into-a-storehouse.patch applies on 9e7f99a4 (StoreOutlet in PlanBot.Outlet.cs, test economy outlet-into-a-storehouse, outlet-rides-over-a-belt excludes the storehouse). All 176 bot tests passed with it. Guard it after fight's guard-rebuilds lands.
- A3 not started: a storehouse at a line's end, filled before night 7, feeds the line back in winter, paused while its towers are full, its towers added to the unloader's served set. LineJoins and WayOutOf in PlanBot.Arrows.cs are the shared helpers.
- Guard method now (replaces guard9.sh below): tmp/bot-storage/session-scripts/guard.sh <base> <tag> <stage before> <stage after> <files>; it pins the base, copies it, deletes bin and obj of tools/headless AND tools/concept-learner in the after copy (else the after copy measures stale code), copies the changed files from a side copy, runs seed-classes --seeds 1,3,4,8,9,14,15,17,101-140 --nights 12 --state baseline-ref --stage N --camp-cap 0 --hidden 12, then held.py prints nights held per setting. Edit its WT line to the side copy.
- Gotchas: a guard with equal numbers may be a void guard (base.json barred the storehouse); prove the thing gets built with one Log line under a known tag such as [need:stone], the eval drops unknown tags. The commit hook refuses tools/headless and tools/concept-learner in one commit.

## How to work

- Every fault: a small scene in BotTests.Economy.cs first, seen red, then the fix, then all tests. Work in a side checkout of HEAD, never in the shared folder: other sessions have open edits there (Tournament.cs, the Codex files).
- Test a side checkout: build with -nodeReuse:false, then dotnet run bot-tests --content <its content> --only <part>, under unity/tools/with-lock.sh --no-grant --light.
- Guard: chunk.sh eval --nights 6 --record no --state <copy of tools/concept-learner/guard/brain-round-90-centre.json> --hidden 12 --camp-cap 0 --hero extra (and fight) --stage 3, seeds 1 to 4, before and after on the same commit. Weights from before 837821bc play the centre unless --play best. Seeds 1 to 4 often play nearly the same game: read them so. Judge nights held, fire, kills; rewards only inside one reward version. A drop is fixed or reported, never hidden.
- The commit gate tests HEAD plus the commit in a copy; "commit again" keeps the place. Commit by explicit path, no AI line, no dashes in prose. A shared file with another session's edits: apply only my lines to the index.
- A run is not a proof until the setup shows the fault: hero three hid the first ask fault, seed 1 alone hid a false count, a pin with the centre played another brain. Say so when it happens.

## Files

Mine: PlanBot.Needs.Economy.cs, PlanBot.Facts.Economy.cs, PlanBot.Economy.cs, PlanBot.Goods.cs, PlanBot.Chain.cs, BotTests.Economy.cs. Belts (feed-the-towers-belts): PlanBot.Lines.cs, PlanBot.Layouts.cs, MillSpots stays mine. Fight: Needs.Fight, Cover, Spots, Nights, Upgrade, Reinforce, Flow, the rebuild. Hero: PlanBot.Hero.cs, Facts.Hero. Shared, ask first: PlanBot.cs, Build, Needs, Facts, BotTests.cs, SenseRules, Tournament.cs, Program.cs.

## Landed tonight (newest last)

- 44fb8b59, c98a98a4, 9da86170: planks never on a tower's belt; wrong goods counted in the game record (wrong_goods_entered, _seconds, _first). His film game, recounted: 254 before, 0 after.
- d168ad5c: the camp at the first ask (a kept answer ended when the roads were known and when the bot orders).
- 079d0ba6: Facts() cheaper, same games (a small training round 87 to 41 s).
- d00ce959: second sawmill. 10368f05: need:grow waits for tonight's towers, need:planks reads 0.5 while a second is wanted. d5986d9f: a mill's dry seconds do not count while a tower of its line is short.
- 1f271385: PlanChain, the makers an item needs from the rows and the ground. 4ca54f43: stone:blocks:rate, stone:blocks:seconds, stone:mines:spots, StoneKept (fight's LeftOver subtracts it, 0 today).
- 876b1fa4: the wrong goods count follows the belt the goods ride (round 90's 189 were false). 0ce20b0e: a wreck no longer restarts the red watch's clock.

- 374079f0 (belts), 8b13729b, 9ebc1598, ecb06a35 and 159a02df: need:stone (first stone chain to the pile; the brain asks it, out and back on design's sum rule). ced7930e: a mine's stone belt is no tower line. 6b02f1e9: a supply line with no tile left crashed long games. b678d811: more mines until the mason is fed.
- d5515d59: the unloader, the pile's wood to a short line at dusk and by night (stage 4 must allow unloader). 4fe7956d: it gives the best ammunition the pile holds.
- a7b5807e: need:income looks ahead at the season (winter regrows a quarter), facts wood:rate:now and wood:rate:next. The largest gain of the day.
- 797058cc, 8062918f: the outlet at a line's end (PlanOutlet, bridges by the rules' route cut into legs). 860f983a: arrow chain planner beside a line, no caller. b9805408: StoneSources for fight's catapults, no caller.

## Refused, with the numbers (patches in tmp/economy-mill)

- Mills at rest at night (held 8 full game 11 to 4 of 16). The camp that joins the fire first (towers alone 12 to 8). Outlet with every junction facing its tower (its scene never went red). Arrow chain beside a line (room in 1 and 2 of 9 games), to the pile (0 of 32 laid, and the bend check that rode along cost games), and kept ground by the fire from day 1 (held 8 32 to 1 of 32): stone arrows stop until after the deadline.
- A sawmill's overflow turned to towers on its other side (held 8 full game 16 to 15, planks by the dawn after night 8 430 to 322; it was turned in 7 full games and 2 towers alone games). tmp/economy-mill/mill-yields.patch.
- 06ec31da (fight) cost 5 of 29 games beside a7b5807e and was reverted: a guard's base decides.

## How to guard now

guard9.sh in the session scratchpad: tests, then nights to 9, seeds 1 to 16, both settings, brain-night8-passed, stage 4, change against base on one commit. Held 8 may not go lower. A run counts only when the base is the newest commit; say landed or out to fight, and hold when asked.

- A line's Given by the season's regrowth (season-given.patch): held 8 full game 16 to 14, towers alone 15 to 14; empty seconds on night 8 882 to 341 and 476 to 300, but fewer towers stand on night 6. Design: waits until after night 8 is settled, maybe never.
- A second unloader on a short line while its unloaders give less than its towers use (second-unloader-probe.patch, e6109700 in the base 4fbf85f0): every figure the same in 32 games and no game got more unloaders. Not traced why no plan came.

## Open

- Winter: the pile holds wood, planks and blocks at nightfall 8 (about 1,000 to 1,300, 400 to 600 and 450 to 530), the lines count 274 to 308 wood a minute given (the summer row; about 135 by the season) against 411 to 520 used. The unloader gives 60 a minute by its row, a belt carries about 200 by its rows (2.5 m a second, 0.75 m apart); while running it waits on a full belt in 18 to 25 percent of samples and reaches about 13 to 14 towers that use about 220.
- Night 9 holds 0 of 32 (fight reads it; numbers sent). Towers alone seed 16 fell on 8 in the season probe's base (6d32756c), 16 of 16 on 4fbf85f0.
- belts' 38d25eeb refuses a bent leg in the core: TurnedRound and Beside in PlanBot.Chain.cs may go, each guarded (Beside may keep out more than a reversed leg).
- fight's catapult call on StoneSources and belts' PlanTowerLane: nothing of mine to do unless they ask.
- The fire-side leak at (-3.5,2.5) is the first sawmill's overflow (read, refused, not fixed).

## How to guard (scripts kept in tmp/economy-mill/session-scripts, they need the side copies wt-m (change) and wt-p (base) in the scratchpad)

isom.sh <part> builds and tests wt-m; guard9.sh <name> does tests then nights to 9, 16 seeds, both settings, brain-night8-passed, stage 4; land2.py <patch> <message file> <files> lands when green. A run counts only on the newest commit. Newest base at writing: 4fbf85f0.

## Known

- Towers alone and full game hold 8 nights 32 of 32 (guard of 8062918f on c7b1aed4); night 9 0 of 32.
- The rules lay a belt from what gives to what takes and bend a leg's end into a taker beside it, both with Ok true: Reversed and Points tell.
- No script but the layout core asks Reserved: kept ground is not respected by towers, camps, mills or routed belts.
- The eval's log file drops lines of tags it does not know (unloader, outlet): count from the code.

- The sawmill on the base stretch is never paused at night; resting every mill at night did not give the wood back to the empty towers (tmp/economy-mill/rest-mills-at-night-experiment.patch). Handed to belts: towers first at every split.
- Damage waiting for the first sawmill was tried and withdrawn (tmp/economy-mill/both-rules.patch): walls lost, nights dragged.
- Downstream (Needs.Economy.cs) reads the lower belt of a crossed tile, as the count did; not shown to do harm, changing it changes games.
- The first sawmill's price carries a typed 8 wood for its junction and branch (the second reads the rows).
- A cure belt lit 2 of 32 towers. A red tower in the fight is wrecked and rebuilt, up to 43 times a game: fight's rebuild.

## Suspected, not shown

- Wood leaves toward the base at junctions before a line's towers (why the far towers starve).
- 80e819bc (the sawmill fed first) and the night 1 fight of 146 s: never isolated; the first sawmill is later now.

## Old patches

See tmp/economy-mill, tmp/economy-late-belt, tmp/economy-trace, tmp/economy-planks. Side checkouts in the session scratchpad: wt-m and wt-p only (two at most).
