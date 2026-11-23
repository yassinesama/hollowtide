# feed-the-towers-bots: state, 23 Nov late

The session that writes the bot's body for the concept learner: the needs' scripts, the facts, the arithmetic, the fault tests. Method: docs/bot-method.md. Code: tools/headless (PlanBot.cs and its parts PlanBot.Build, Lines, Needs, Facts, Nights, Economy; SenseRules.cs; BotTests.cs; WhereNeed.cs and where_picture.py).

## How to work

- Every fault from the learner's lost games: a small scene in BotTests.cs first (make bots-test ONLY=<part of name>), see it fail, fix, then all tests (make bots-test, also run by the commit gate on every tools/headless commit).
- Before committing a script change: the guard run, the learner's best chooser on the four test games: make concept-learner-chunk ARGS="eval --nights 2 --record no" (its trail: tools/concept-learner/out/botlog-look-seed1.txt and advice-look.txt). A drop is fixed or reported in the commit message; e744ef05 was backed out for one (25385a70).
- Tell feed-the-towers-concept-learner each commit id and any new need or fact name; tell shift-game-design what changed in how a script places things, a fact family or a test group (docs/bot-method.md must stay true).
- Commit by path only; Tournament.cs holds other sessions' lines: commit its hunks through git hash-object and update-index. No dashes in prose.

## Committed today (newest last, main ones)

Needs and facts (6f8aa1eb, fixed FactNames), supply lines (d8ebb359), walls (22006e6d), stages "allow" and hero "aside" (f8a95b46), per night numbers (cb4c16eb), 4 own trees (e857e273), dusk building (ea70a8e2), needs that say no and act at night (9b97b8ea), camp spots picture (bots-where), faults D to J, camps by purpose (7e0480bb), economy planner one day (f30a1210), need:planks sawmill (e1ee6af2), camps always joined (7e724c27), tower stand times (ff4b847e), lines off the road and real ends (054140c4), hero stand / step back / guard / weapon / facts (c835ab3a, 609e9360, e111554d), every item's facts (cd935f43), the hero's night from the brain with "scripted" kept (284a7775), hero places and per place arithmetic with hero:wall (4cde0370).

## Uncommitted in the tree right now (tests were running at compaction)

- PlanBot.Lines.cs: a maker the game counted at under a quarter of its row's rate over the last minute counts 0 in its line (night 2 fault: lines "giving 420" fed nothing); a line's branch now starts with an overflow junction whose front is the branch (towers first, the rest on to the fire). With both, the abbey's two-day test passes and the guard showed night 2 towers 8 of 8 fired (was 8 of 28); night 2 still falls (fire 500 in a 26 s fight).
- PlanBot.Needs.cs: the camp cap read from the rules (core's rules 109: State.BuildCap("lumber_camp")) in spots:income and spots:supply.
- PlanBot.Facts.cs and PlanBot.cs: Facts() measured once a game tick (cached), measured again after any act (Did clears the cache); FactsFresh() for the test. Test "facts cache-changes-nothing". The learner measured Facts() at 42 to 44 percent of a training round: tell it the seconds per round after.
- BotTests.cs: the cache test; the day 2 test prints a trail on failure.
Next step: when make bots-test passes, one guard run, commit these as two commits (lines and cap; facts cache), tell the learner and design.

## Queue, in order (design's)

1. Night 2 faults: lines counting real delivery (above), sawmills only where wood flows and not one per storage line, towers east of the road fed or not built; the volley tower on a line with what it eats.
2. Facts() cheap with identical values (above; then per family caches if still slow).
3. Coverage arithmetic: towers missing per kind tonight and next night, from the rows and the wave, with the hero's share, and the materials gap (planks for volleys); make bots-counter; tests on a temp content copy.
4. The economy planner over two days (day lengths from the clock, a minimum night length).
5. Belt merging of base belts and overflow; the belts must look right in Replays (one belt, towers both sides, makers merged): send design the make bots-where picture when fit to be watched.
6. Makers as one mechanism from the rows (gatherers by node, refiners on a belt carrying what they eat) up to stone and iron arrows.
7. Per maker state (working, starved, blocked) and delivered against expected; closed wall lines fact; the broken wall piece test for hero "taken"; the learner's night numbers list (losses, deliveries, upgrades).
8. his-layout when he plays one (steps sent to design; make his-bases exists, his-layout to build).
9. Fault K (an idle third tower by the base) with a narrower rule, guarded.
