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

## Calculator reads his game log right, 26 Nov (FTT-104, card calc-log)

- Landed: content/economy_time.py --run reads each tower's step from his UpgradeBuilding orders (refused ones dropped, capped at the row's tiers) and each unloader's item from SetUnloaderItem (Item is the place in items.json; none picked gives nothing). The tower belt carries {item: a second}: wood from the belt camps, each unloader its item (every unloader counted, before only one was). A tower shoots the first of its feedPriority its belt brings and is fed by every item it eats; a tower whose belt brings nothing it eats (tesla, no copper) is left out and named under table A instead of stopping the run. His night length (nightfall to next dawn, perf samples, 20 ticks a second) shown beside the calculator's. flow.d2 economy box updated.
- Rebuild: python3 -I content/economy_time.py --content unity/build/content-export/content-b9fac8e2 --run ~/Library/Logs/hollowtide/runs/2026-11-25-212239-abbey.jsonl --night 8
- Result on his 21:22 log, nights 5 to 8: calculator clears at 91, 90, 112, 114 s; his nights lasted 75, 90, 65, 115 s (nightfall to dawn, about 5 s more than the lead's 70, 85, 60, 110). Deliver 0.68, 0.67, 0.35, 0.54: no longer overrun. The gap left is the clock, not the towers: the calculator clears within about 10 s of its last arrival each night, and on night 7 its last arrival (runner 102 s, husk 104 s) is already later than his whole night. So monsters are met earlier than the road model says (towers ahead of the 19 m line, the hero, soldiers, walls, traps), or the night 7 rows of b9fac8e2 differ from what he met.
- Traps: use the content export of the run's head (content b9fac8e2), not live content/. economy.unloader_rate gives one unloader's rate; multiply by the count.
- Not done: copper/silver on the tower belt from mines is not read (the tesla stays left out); a "met at the line" share per tower placement is the next knob for the night 7 gap.

## Codex batch fixes, 26 Nov (card codex-batch-1, FTT-137)

- Landed 0e081af3: content/check.py check_step_lives counts the plain tower as the step before the first, so a one-step tower whose step halves its life goes red (made-up row: "the stone step has 100 life, not more than the plain step's 200"). Real towers all pass. content/economy_time.py drops SetUnloaderItem orders the rules refused (.refused.jsonl, args.Id), as it already did for UpgradeBuilding. content/balance_page.py: a help text names a game number as {key} and the page fills it from DATA.inputs; the iron batch help reads the recipe's wood (3 today).
- Proof: his 21:22 run (2026-11-25-212239-abbey) has no refused unloader pick, so its result is unchanged; with one of its picks marked refused in a copy, nights 4 to 9 count that unloader as idle. Script: /private/tmp/claude-501/-Users-yassineboujida/2a2ef88a-6152-44d1-9e7d-d5eeecd5463a/scratchpad/ftt137/prove.py (scratch, not kept).
- Traps: `make balance` was already broken at HEAD before this card: balance_page.py asks the combiner for a fire_arrow recipe, gone since 07eda865 ("combiner makes arrows only"). The page cannot be rebuilt until someone decides what the fire pipe shows (drop it, or read fire arrows from wherever they are made now). `make content-check` fails on audit.py findings in the shared tree (waves, looks, keys), none in these three files.
- Not done: the fire arrow fix above (needs a card). flow.d2 untouched (no box changed).

## Balance page reads the recipes, 26 Nov (card balance-page-fire, FTT-138)

- Landed 1327c6de (content/balance_page.py, content/audit.py) and 0498a862 (docs/balance.html). The page now builds one pipe per arrow tower feed that the content can make: maker() walks from the feed to a building recipe whose out holds it, then to each input, down to a node and the extractor whose nodeKinds holds it. Every number is keyed by the row it came from ("combiner>stone_arrow.in.wood", "woods.regrow"), the number fields and their names are built from the same walk, the kill table has one column per pipe and its cost line is the gathered items per kill. Today: wood, stone arrow (level 2), iron arrow (level 3). Fire arrows, planks and the ghost are gone because the content no longer has them.
- Damage now goes through content/check.py multiplier (the vs table by monster class); the page's own old copy read immune/resist/weakTo, which the enemies no longer carry.
- content-check: audit.py step 15 calls balance_page.content_numbers() and fails if it throws or finds no pipe. Proof on a copy of the content with a fire_arrow feed and no forge recipe: pipes wood and stone_arrow only, no crash.
- Still typed in the page: REACH (8 trees, 3 rocks, DESIGN.md), MONSTERS (filtered to the ones that exist), TOWER (arrow_tower), and the wall card reads the wood feed and the palisade and stone walls by name.
- Not done: docs/flow.d2 has no box for the balance page (it never had one); the drawing's owner can add it.

## make live-publish, 27 Nov (card live-rows-publish, FTT-356)

- Landed b9268990 (content/live.json address https://hollowtide-live.pages.dev/rows.json, and map's test_live_rows.py now accepts a filled address), a4b14a05 (game/tools/live_publish.py, make live-publish, its test, flow.d2 with the live numbers path) and 76145a5c (unknown words refused, first two records in docs/live-rows-published.jsonl).
- Cloudflare Pages project hollowtide-live made once (wrangler pages project create --force). The address is one line in content/live.json; the tool reads it from HEAD, empty refuses.
- Order of a run: make rows.json with content/live_rows.py into tmp/live-site, a prepared line, checks (python3 -I content/audit.py, then headless check-maps on a git archive of the commit's content/ with the rows written back in), _headers, wrangler pages deploy, read the address back until the four stamps match, then published. About 70 s, the checks take 50 of them.
- _headers sends Access-Control-Allow-Origin: * so his local web test (127.0.0.1:8769), the phone site and itch.io's frames can all read it; Cache-Control no-cache, must-revalidate; X-Robots-Tag noindex. Proven by curl with each Origin.
- Traps: Cloudflare answers 403 to Python's default user agent (the tool sends its own); right after the very first deploy the address gave 522 for a moment. An unknown flag used to be ignored and once ran a second real publish (committed content only, so harmless); it is refused now.
- Proof: test_live_publish.py red (tool missing, 6 errors) then 7 green; real publish of a9567a1b online, stamps and the whole file equal the made one.
