# Abbey balance handoff to Claude · 25 November 2026

Yassine wants a first game his friends can learn and a fifth or sixth night that gives an experienced player a reason to act. His opening used to end with four lumber camps, a turret and a long wait. The new opening unlocks stone sooner. The open problem is what makes stone, walls or hero intervention worth choosing once a wood economy is running.

**Start with his actual base.** Measure how many of his 15 ballistas could shoot the same heavy enemy, how many actually fired, and how far that enemy got. Do this on the night 6 ox before changing the map, tower prices or waves. We know he had ammo to spare. We do not yet know whether overlapping range, target choice or simply low pressure made his defense so comfortable.

## What he can play

`make play` selects the tested **25 Nov 16:49 quick** build, rules 117, source **ee46d0dd**. The Mac app passed its startup and scene checks. The live rules suite passed 1,266 tests, with 3 skipped. Changes are local. Ask Yassine before pushing. Keep training stopped. A frozen bot can check regressions; human play decides what is fun.

| Shipped | What changed |
|---|---|
| Opening | Fire level 2 costs **200 wood + 50 planks**, previously 500 + 300. The first day still lasts 180 seconds. A sawmill costs 45 wood, a basic arrow tower 40. |
| Tower choices | Volley costs 45 wood + 8 planks, ballista 55 + 8. Both stone upgrades cost fewer materials and give 1.4× base damage. The level 2 combiner costs 60 wood + 10 planks, so a player can make stone arrows before building a mason. |
| Waves | Red archers on night 3, armoured husks on 4, breachers and small flyers together on 5, then the ox with a heavier final rush on 6. All come from the same front. |
| Necromancer | The Abbey night 9 boss has **4,200 HP** on the blood moon, down from 8,400. The necromancer's tower damage taken rose from 10% to 20% everywhere. The hero still deals double damage to it. Wood still gives a ballista **six** bolts. |

The opening and final tutorial prices are in `6e5f191c` and `b41e48cf`. The ammo calculator is in `0b9894cc`, the boss change in `ee46d0dd`. Decisions are in `docs/DESIGN.md`.

## What the player runs showed

**Opening.** Yassine's 24 Nov Abbey recording placed two sawmills within 90 seconds. With the same opening commands and rules, level 2 became affordable at **4:13**, down from **6:37**, with zero commands refused. This measures affordability, not when a beginner will click Grow. A first attempt at a 15-plank ballista made two tutorial seeds wait 76 seconds on its lesson. With the final prices, the lesson took 5, 35 and 39 seconds, and every guided chapter finished on all three seeds. The older arithmetic checks that expect stone no earlier than day 2 now flag the deliberately earlier unlock.

**Wood run.** On 25 Nov, seed 2, Yassine cleared eight nights on wood ammo. His saved base on day 9 had **29 arrow towers, 19 volley towers and 15 ballistas**. He grew the fire and built mines and a mason, but placed no combiner and no walls of his own. The Abbey starts with a palisade and gate. Day and night 7 had zero commands. On day/night 8 he issued three rebuilds, one rebuild-all and one belt order. The fire entered day 9 at **500/500**. This is one experienced player's run; no first-time friend has tested this balance yet.

**Ammo experiment, not shipped.** Resumed his dusk 5 snapshot, applied his recorded orders in both runs and changed only wood yield per ballista. At dawn 9:

| Measure | 6 bolts per wood | 2 bolts per wood |
|---|---:|---:|
| Ballista shots since dusk 5 | 250 | 250 |
| Empty ballistas reporting a target in range | 0 | 0 |
| Towers lost over the run | 6 | 6 |
| Fire HP | 500 | 500 |
| Wood in the shared pile | 1,940 | 1,902 |

A threefold increase in wood cost per shot barely moved this base. Keep six unless a different experiment shows a player benefit. Stone already has a real damage advantage: against the ox a base ballista hits for 105 with wood and 285 with stone. In an ideal ten-second firing window, five wood-fed ballistas or two stone-fed ballistas can kill it. Actual range, time on target and competing enemies are what the next replay should measure.

**Boss experiment, shipped.** From the same day 9 snapshot with six bolts per wood and identical orders, the original boss had **5,377 / 8,400 HP** when the fire fell. The approved boss had **321 / 4,200 HP** left. Both replays lost the fire at the same tick. Omitting just the hero's last two move orders left **145 HP**; still a loss. This demonstrates a much closer fight. A human win on the new build is still unverified.

## Ideas for the next playtest

1. **Make the best firing positions valuable.** First count simultaneous shooters, shots by tower, and which targets took them. If nearly every ballista can hit the ox at the same bend, try one local change to that stretch of road or its firing positions. Compare the same save before touching the rest of the map. Aim for a reason to put stone ammo in those prime towers. A wood-only victory that takes skill is fine.
2. **Let a beginner hand-feed one batch.** Two wood and one stone make three stone arrows, enough for 18 ballista bolts. The hero can deliver ingredients to the combiner, collect ammo from the shared pile via storage, and unload at a tower. Direct pickup from the combiner output or a belt is missing. Try output pickup first: can a friend gather, craft, carry and see the stronger bolt land before learning more belts? Equipping stone arrows in the hero's bow is a separate idea. Prefer a strong advantage against armour before making any enemy immune to wood.
3. **Offer optional pressure for experts.** Yassine is open to 5× or 10× packs. First try scaling one ordinary pack after repeated clean wins, based on how quickly the last packs died and whether towers stayed supplied. Forecast the exact change during the day and lock it so the player's preparation pays off. Keep the opening predictable, ease off after a breach, and test ordinary packs before multiplying bosses or exploders. Adaptive waves, an early-dusk button and a guarded daytime supply cart are proposals only.
4. **Watch a friend play without coaching.** Record when they first don't know what to do, when they want to fast-forward, and whether they understand why a defense failed. For Yassine, record the first night that makes him change his established build or leave the base with the hero.

## Where to resume

- On this Mac, player command logs and snapshots are under `~/Library/Logs/hollowtide/runs/`. The opening run is `2026-11-24-233916-abbey.jsonl`. The wood run is `2026-11-25-161916-abbey.jsonl`, recorded on `b41e48cf`. Its sibling snapshots ending in `.23506.state` (dusk 5) and `.38436.state` (day 9) are the two comparison starts. Use the appropriate snapshot for each comparison; long replays can diverge.
- Local, **git-ignored** replay harness and variant folders: `tmp/abbey-balance/late/`. From the repo root, rerun with `bash unity/tools/with-lock.sh --no-grant bash tmp/abbey-balance/late/run.sh`. Original results: `tmp/abbey-balance/late.log`. The harness uses the original exported content to load the save, then the variant content for the replay. The tracked ammo calculation is `python3 -I content/counters.py --ammo-window 10`. The old `make balance` webpage generator still expects retired fire-arrow recipes.
- Read `CLAUDE.md` for commit and lock rules. `docs/HANDOFF-CODEX.md` section 9 has older bot context. **Yassine cancelled its 48-seed comparison.** The separate wall-script job is open: failing scene first, count pieces actually standing, check if the lane is closed, then finish or extend the line before starting another. One cause per commit.
- The pre-balance checkpoint is local branch `checkpoint/before-abbey-balance-20261125` at `ffa09105`. Other sessions' edits remain in the checkout. Leave `tools/headless/Tournament.cs` alone.
