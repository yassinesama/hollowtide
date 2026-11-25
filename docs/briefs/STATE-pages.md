# State: feed-the-towers-pages

## Economy calculator, part 1, 25 Nov (card economy-calculator)

- Landed: content/economy.py (four tables plus --check) and docs/briefs/RESULT-economy.md (tables on run A's rows b41e48cf and on map's scarce ammunition rows 1ac41246, the three checks, the rules read from sim/).
- Rebuild the result: run the calculator into tmp/economy/out (b41e48cf-tables.md, b41e48cf-check.md with --tech green_shoots,sharp_saws,quick_belts,long_sight, 1ac41246-tables.md, 1ac41246-check.md), then python3 -I tmp/economy/assemble.py, which fills tmp/economy/lines.md (the plain words) into the result. tmp/economy/content-1ac41246 is git archive of that commit's content/.
- Checks: shots to wood exact (2,081.2 against 2,081). Camps predicted tick by tick from his save's camps and trees (tmp/economy/campprobe.log, map's probe): 4,597 against 4,580 measured, every phase within 7 percent, nothing fitted. A fired 7 to 8 times the ideal on b41e48cf rows, 1.2 to 1.4 times on 1ac41246 rows.
- Findings: the camp row's 1 wood a second is per camp; his 7 camps lose 2 to 3 percent waiting at bare trees (a camp re-picks a tree once a second, sim/Core/World.Belts.cs line 23 to 26); in winter regrowth (38 trees x 0.25 x 0.25 x 2 tech = 4.75 a second) is the limit, which night 8's 4.68 meets. Camps that share a grove empty it first, so table 3's "made" (each camp with its own trees, no positions) is a best case: 14 percent high on his base.
- Traps: the live content/ was being edited by map while this ran; read rows from an export or a git archive, never the live folder mid edit. The pooled camp model never drains for 6 trees a camp outside winter; lower --trees for crowded camps.
- Not done: docs/flow.d2 does not show content/economy.py yet (outside this job's files; whoever owns the drawing adds it). Part 2 of the brief was void (map did it).
- Open: nothing for design to decide here. The numbers are for the lead.
