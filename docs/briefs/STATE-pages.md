# State: feed-the-towers-pages

## Economy calculator, part 1, 25 Nov (card economy-calculator)

- Landed: content/economy.py (four tables plus --check) and docs/briefs/RESULT-economy.md (tables on run A's rows b41e48cf and on map's scarce ammunition rows 1ac41246, the three checks, the rules read from sim/).
- Rebuild the result: run the calculator into tmp/economy/out (b41e48cf-tables.md, b41e48cf-check.md with --tech green_shoots,sharp_saws,quick_belts,long_sight, 1ac41246-tables.md, 1ac41246-check.md), then python3 -I tmp/economy/assemble.py, which fills tmp/economy/lines.md (the plain words) into the result. tmp/economy/content-1ac41246 is git archive of that commit's content/.
- Checks: shots to wood exact (2,081.2 against 2,081). Camps predicted tick by tick from his save's camps and trees (tmp/economy/campprobe.log, map's probe): 4,597 against 4,580 measured, every phase within 7 percent, nothing fitted. A fired 7 to 8 times the ideal on b41e48cf rows, 1.2 to 1.4 times on 1ac41246 rows.
- Findings: the camp row's 1 wood a second is per camp; his 7 camps lose 2 to 3 percent waiting at bare trees (a camp re-picks a tree once a second, sim/Core/World.Belts.cs line 23 to 26); in winter regrowth (38 trees x 0.25 x 0.25 x 2 tech = 4.75 a second) is the limit, which night 8's 4.68 meets. Camps that share a grove empty it first, so table 3's "made" (each camp with its own trees, no positions) is a best case: 14 percent high on his base.
- Traps: the live content/ was being edited by map while this ran; read rows from an export or a git archive, never the live folder mid edit. The pooled camp model never drains for 6 trees a camp outside winter; lower --trees for crowded camps.
- Not done: docs/flow.d2 does not show content/economy.py yet (outside this job's files; whoever owns the drawing adds it). Part 2 of the brief was void (map did it).
- Open: nothing for design to decide here. The numbers are for the lead.

## Economy calculator, stone, 25 Nov (card stone-calculator)

- Landed: content/economy.py --item stone_arrow (tables S2 per kill, S3 per night against camps and --mines, S4 rocks by season, the rock and mine rules read from sim/ with file and line), knobs --mines, --rocks COUNTxSIZE, --rock-regrow, --rock-purity, --armour CLASS=N. Wood tables byte for byte the same on 1ac41246. Result: the Stone section at the end of docs/briefs/RESULT-economy.md.
- Rebuild: the five commands in that section, on tmp/economy/content-1ac41246, outputs in tmp/economy/out/stone-*.md; the section was assembled from them (tmp/economy/out/stone-section.md).
- Findings: rocks never run out today (limits.json depositsUnlimited true), so rock sizes need that flag off too, and it is one flag for every deposit. Rocks grow back with the trees' multiplier (winter x0.25, green shoots x2). Volley on wood does zero to armour 3 (5 x 0.5 = 2.5 under 3). 2 rocks of 150 are dug out by dawn 5, then give 6 to 39 a night; night 7 short by 125 on arrow tower stone.
- Traps: the cheapest feed is always the ballista on stone; read the worst column (arrow towers).
- Not done: flow.d2 untouched (no box changed). Rock numbers wait for his yes.

## Economy with a clock, 25 Nov (card calculator-time)

- Landed: content/economy_time.py (imports economy.py): arrivals per wave row (count, groups, delaySeconds, secondsApart, follows with/after), the road per rift read through the content folder's check.py like road_time.py, three shares a night (pay, kill in the hardest 20 s, deliver second by second with first dry second and seconds dry), a 10 s clock of one night, a choices table at today's prices. Knobs: --tempo, --count (x or per night), --cut-from/--cut-for, --set, --road, --base with kind@tier keys, --tier, --item, --run (his base at each nightfall from his orders). Result: "How to read it" at the top and the Clock section at the end of docs/briefs/RESULT-economy.md. flow.d2 economy box updated.
- Rebuild: python3 -I content/economy_time.py --content unity/build/content-export/content-1ac41246 --run ~/Library/Logs/hollowtide/runs/2026-11-25-182344-abbey.jsonl (tmp/economy/out/time-his-run.md); the what-if table came from the same line plus --nights 5-9 and each knob.
- Proof: night 8 dry (arrow towers from second 90 for 85 s), met. "Not before night 7" NOT met: night 6 dry 15 s, night 7 at 1.01. Not tuned. Likely cause: every tower fires at every monster (21 arrow towers eat 10.5 wood a second at full fire, belts bring 4). Road 60 or 120 and one more belt camp do not clear night 6.
- His run: ids are the map's prebuilt list after the storehouse (first id 1310720), then each placement the rules took (sim refusals in .refused.jsonl dropped); a RetryNight goes back to the last .state save before the next order. Nightfall ticks from .perf.jsonl samples (phase 2). Towers lost and not rebuilt cannot be read from orders.
- Findings: a tier never changes the stock (sim/Game/Content.cs line 686 to 691), so a Braced arrow tower runs dry sooner (night 8 deliver 5.25 to 7.65). The best buy on his night 8 is one more camp on the tower belt (5.25 to 3.75).
- Not done: a "towers in reach" share per kind (placement) would be the next knob if the lead wants night 6 explained; not added without a yes.

## Calculator reads every number from the rows, 25 Nov (card calculator-rows, BRIEF-next-build C0)

- Landed: content/economy.py and content/economy_time.py read every game number from the rows: need() for what the game Needs (stops and names the field), RULE_DEFAULTS for what the game reads with a default (same default, sim/ line). Camp and mine split by fewNodes. New modes: --drift (JSON for the rules test), --self-check (defaults scan, and a row changed in a copy moves the stone tables). sim-tests/Game/EconomyDriftTests.cs (5 cases, all pass). flow.d2 economy box and an arrow to the safety net. Result: last section of docs/briefs/RESULT-economy.md.
- Proof: tmp/economy/c0/before and after, 11 runs, every number the same, only word lines changed (listed in the result). Rebuild: bash tmp/economy/c0/run_all.sh <out>, OLD="$(cat tmp/economy/c0/old-rows.txt)" for the 1ac41246 and b41e48cf exports (they lack rows the game now needs). tmp/economy/c0/content-head is git archive of HEAD content at the start of this job.
- Traps: the drift test hits as a standing tower (sets World.hitSource by reflection) because "onlyTowersHurt" monsters shrug off any other source. Run it with make sim-test ARGS='--filter "FullyQualifiedName~EconomyDriftTests"'. It needs python3. The live content changes under you (map's section B: the mine got maxByLevel mid job).
- Not done: --armour, --rocks, --rock-regrow, --rock-purity, --tempo, --count still try numbers outside --set (kept: map uses them). Road to 19 m copied from content/check.py (map's). Catapult rock fullUpToHp not in hit_on. The plans of section C get their data file in C.
- Open: nothing for design.
