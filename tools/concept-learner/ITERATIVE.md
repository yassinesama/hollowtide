# Iterative 12 (91 rounds): how this brain was trained

Written by tools/concept-learner/iterative.py from the files: the curves in tools/concept-learner/proofs, the weights file tools/concept-learner/guard/brain-night8-passed.json and the night loop's log. Nothing here is from memory. This brain is the reference and the guards' brain; no run starts from it any more (his word of 24 Nov: train from blank on all nights).

In all: 91 rounds, 37188 games, 3.9 hours of play. 12 hidden units beside the direct weights. Every round: 48 copies of the brain, each with its weights nudged at random, play 3 training seeds (10000 and up) in three kinds of game (towers alone, hero drill, full game), with the wave's size and each monster kind scaled 0.75 to 1.5; the centre then moves toward the best quarter.

## The stages

One row per curve file kept. A stage went on from the weights of the stage before (never from blank after round 0).

| Curve file | Nights trained | Rounds | Games at its end | Stage (kinds allowed) | Recipe of the nudges | Reward version | Script commits it played (code, content) |
|---|---|---|---|---|---|---|---|
| night1-first | 1 to 1 | 0 to 20 | 8640 | 1 (3 kinds) | fresh weights | 2026-11-23 tiers, no overbuilding, hero, three kinds (the d… | from round 0: 671db26c, a8c072b3 |
| nights1-2-oldwave | 1 to 2 | 30 to 40 | 17280 | 2 (5 kinds) | the first recipe: no mirrored pairs, no racing, the best copy of all rounds is what plays | 2026-11-23 evening c: clean is the fire untouched that nigh… | from round 30: 10204ca2, efbab16c |
| nights1-2-saturation | 1 to 2 | 30 to 50 | 21600 | 2 (5 kinds) | the first recipe: no mirrored pairs, no racing, the best copy of all rounds is what plays | 2026-11-23 evening e: as d, with coverage from the bots' ar… | from round 30: 382a891d, 57b59a4c |
| nights1-2-sawmill | 1 to 2 | 50 to 60 | 25920 | 2 (5 kinds) | the first recipe: no mirrored pairs, no racing, the best copy of all rounds is what plays | 2026-11-23 night h: as g, with lost earnings counting for m… | from round 50: a01c3ce1, dc4a9382 |
| nights1-2-spots | 1 to 2 | 60 to 65 | 28080 | 2 (5 kinds) | the first recipe: no mirrored pairs, no racing, the best copy of all rounds is what plays | 2026-11-23 night h: as g, with lost earnings counting for m… | from round 60: b713beb7, 37d9c4dd |
| nights1-3 | 1 to 3 | 65 to 65 | 28080 | 2 (5 kinds) | the first recipe: no mirrored pairs, no racing, the best copy of all rounds is what plays | 2026-11-23 night h: as g, with lost earnings counting for m… | from round 65: 5a0423ac, 37d9c4dd |
| nights1-3-economy | 1 to 3 | 69 to 72 | 31104 | 2 (5 kinds) | the first recipe: no mirrored pairs, no racing, the best copy of all rounds is what plays | 2026-11-23 night j: as i; economy first: lost earnings weig… | from round 69: c6c45eea, 37d9c4dd |
| nights1-3-economy-b | 1 to 3 | 72 to 74 | 31968 | 2 (5 kinds) | drawn in mirrored pairs; the best copy is the round's top on the same seeds; floor: a third of the start, constant | 2026-11-23 night j: as i; economy first: lost earnings weig… | from round 72: f179fa3f, 37d9c4dd |
| nights1-4 | 1 to 4 | 76 to 76 | 32832 | 3 (6 kinds) | drawn in mirrored pairs; the best copy is the round's top on the same seeds; floor: a third of the start, constant; racing: every copy plays the round's first seed, the better half pl… | 2026-11-23 night k: as j; in the hero drill every term that… | from round 76: 15f63b10, b9e29fbe |
| nights1-4-b | 1 to 4 | 81 to 81 | 34284 | 3 (6 kinds) | drawn in mirrored pairs; the best copy is the round's top on the same seeds; floor: a third of the start, constant; racing: every copy plays the round's first seed, the better half pl… | 2026-11-24 night l: as k; the price of a building is charge… | from round 81: 05634cfe, 04062310 |
| nights1-5 | 1 to 5 | 82 to 82 | 34572 | 3 (6 kinds) | drawn in mirrored pairs; the best copy is the round's top on the same seeds; floor: a third of the start, constant; racing: every copy plays the round's first seed, the better half pl… | 2026-11-24 night l: as k; the price of a building is charge… | from round 82: bffbd24a, 04062310 |
| nights1-6 | 1 to 6 | 83 to 90 | 36900 | 3 (6 kinds) | drawn in mirrored pairs; the best copy is the round's top on the same seeds; floor: a third of the start, constant; racing: every copy plays the round's first seed, the better half pl… | 2026-11-24 night m: as l; stone: the walls on the road pay … | from round 83: c18ce450, 04062310; from round 85: 74b098ff, 04062310; from round 90: cc6af0b9, 04062310; from round 95: 482f3600, 04062310; from round 90: 40e7926a, 04062310 |
| nights1-7 | 1 to 7 | 90 to 90 | 36900 | 4 (10 kinds) | drawn in mirrored pairs; the best copy is the round's top on the same seeds; floor: a third of the start, constant; racing: every copy plays the round's first seed, the better half pl…; plays: the centre of the bell curve (since 24 Nov) | 2026-11-24 night o: as n; a tower that stood the whole nigh… | from round 90: 4499baab, 04062310; from round 90: ae2943d3, 04062310 |
| nights1-8 | 1 to 8 | 91 to 96 | 38652 | 4 (10 kinds) | drawn in mirrored pairs; the best copy is the round's top on the same seeds; floor: a third of the start, constant; racing: every copy plays the round's first seed, the better half pl…; plays: the centre of the bell curve (since 24 Nov) | 2026-11-24 night o: as n; a tower that stood the whole nigh… | from round 91: 6b02f1e9, 04062310; from round 91: 2e88f30b, 04062310 |
| nights1-8-pass-test | 1 to 8 | 91 to 91 | 37188 | 4 (11 kinds) | drawn in mirrored pairs; the best copy is the round's top on the same seeds; floor: a third of the start, constant; move: 0.7 of the way to the top quarter each round; racing: no: every copy plays every seed; plays: the centre of the bell curve (since 24 Nov) | 2026-11-24 night o: as n; a tower that stood the whole nigh… | from round 91: working tree, 04062310 (pinned at commit 62c49d7b) |

Rounds with no curve file kept: 20 to 30 (between night1-first and nights1-2-oldwave) and 76 to 81 (between nights1-4 and nights1-4-b); their rounds are in the weights file's history below.

## Training by round, from the weights file's own history

The best copy of the round and the mean copy (points on the training seeds), and the nights held where the file has them.

| Round | Best copy | Mean copy | Nights held, best | Nights held, mean | Raced |
|---|---|---|---|---|---|
| 1 | 555.9 | 314.2 | 1.0 | 0.96 | no |
| 5 | 609.5 | 537.7 | 1.0 | 0.99 | no |
| 10 | 584.2 | 527.7 | 1.0 | 0.88 | no |
| 20 | 573.1 | 568.8 | 1.0 | 1.0 | no |
| 30 | 557.7 | 491.3 | 1.0 | 0.79 | no |
| 40 | 821.3 | 582.2 | 2.0 | 1.22 | no |
| 50 | 908.1 | 653.8 | 2.0 | 1.26 | no |
| 60 | 899.9 | 725.9 | 2.0 | 1.97 | no |
| 65 | 855.7 | 761.3 | 2.0 | 2.0 | no |
| 69 | 1117.4 | 872.4 | 3.0 | 2.72 | no |
| 72 | 1005.9 | 776.3 | 3.0 | 2.82 | no |
| 76 | 1120.4 | 1011.6 | 3.0 | 2.98 | no |
| 81 | 1364.4 | 1135.6 | 3.67 | 3.69 | yes |
| 82 | 1560.1 | 1306.4 | 3.67 | 3.54 | yes |
| 83 | 2037.2 | 1661.1 | 5.0 | 4.32 | yes |
| 85 | 2386.3 | 1523.0 | 6.0 | 4.33 | yes |
| 90 | 1858.6 | 1487.8 | 4.33 | 4.04 | yes |
| 91 | 2798.6 | 2296.8 | 5.67 | 5.11 | yes |

## Every lean, widening and return written into the weights file

A lean adds a number to the centre of named weights once, by hand, with a reason. A widening puts the nudge size of named weights back to its start, once, because a script changed what an input means; the weights themselves are not touched.

| At round | What | Kind | Weights | The script commit or reason |
|---|---|---|---|---|
| 69 | economy-first-2026-11-23 | lean on the centre | 4: need:income reading always +1.5, need:income reading plan:camp:net +1.5, need:damage reading to night -1.5, need:walls reading to night -1.5 | his word of 23 Nov, night: "tweak the reinforcement learning so the brain learns to ... prioritise lumber jack early game. And economy first before the defense". Design, for him to review: a one time… |
| 82 | cover-facts-new-meaning-2026-11-24 | widening: nudge sizes back to their start, weights untouched | 1470 | cc9a5354 (fight, 24 Nov: a night's need is the largest window of its wave, and a tower's time is spent once in it) |
| 90 | repair-offered-for-walls-2026-11-24 | widening: nudge sizes back to their start, weights untouched | 286 | e8acfbd9 (fight, 24 Nov: spots:repair counts hurt wall pieces too) |
| 90 | upgrade-spots-new-meaning-2026-11-24 | widening: nudge sizes back to their start, weights untouched | 286 | ffa7d22c (fight, 24 Nov: need:upgrade, spots:upgrade and the new fact upgrade:adds) |
| 90 | reinforce-lean-corrected-2026-11-24 | widening: nudge sizes back to their start, weights untouched | 18 | 72d0cfec (the need) and bffbd24a (the fire facts) |
| 91 | income-looks-ahead-2026-11-24 | widening: nudge sizes back to their start, weights untouched | 288 | a7b5807e (bots, 24 Nov) |
| 91 | stone-more-mines-2026-11-24 | widening: nudge sizes back to their start, weights untouched | 27 | b678d811 (bots, 24 Nov) |

Nudge scale in the file: 1.0 (1.0 = the recipe's size; a rollback halves it). The starting leans every blank brain also gets are in tools/concept-learner/base.json ("leanings"), the masks (which choice reads which inputs) in tools/concept-learner/masks.json.

## The night loop's own lines: passes, restarts, rollbacks, widenings

Copied from the loop's log, in order (the log itself is not in git).

- nights: restart on the commit that plays the centre, from round 85
- nights: loop restarted with the widening hook
- widening "repair-offered-for-walls-2026-11-24": the nudge size of 276 weights back to its start at round 90 (it stood at 0.49 of the start on average)
- widening "upgrade-spots-new-meaning-2026-11-24": the nudge size of 276 weights back to its start at round 90 (it stood at 0.48 of the start on average)
- nights: loop restarted, held on
- nights: restart from the round 90 centre on the newest commit (design, 24 Nov)
- widening "repair-offered-for-walls-2026-11-24": the nudge size of 282 weights back to its start at round 90 (it stood at 0.50 of the start on average)
- widening "upgrade-spots-new-meaning-2026-11-24": the nudge size of 282 weights back to its start at round 90 (it stood at 0.49 of the start on average)
- 03:53:51 nights: NIGHT 6 PASSED (the full game holds it in every test game of the wide test, seeds 1,3,4,8,9,14,15,17)
- widening "repair-offered-for-walls-2026-11-24": the nudge size of 286 weights back to its start at round 90 (it stood at 0.51 of the start on average)
- widening "upgrade-spots-new-meaning-2026-11-24": the nudge size of 286 weights back to its start at round 90 (it stood at 0.49 of the start on average)
- nights: restarted on night 7 with the widening fix (the widened copy is the one played)
- 04:13:53 nights: NIGHT 7 PASSED (the full game holds it in every test game of the wide test, seeds 1,3,4,8,9,14,15,17)
- widening "reinforce-lean-corrected-2026-11-24": the nudge size of 18 weights back to its start at round 90 (it stood at 1.00 of the start on average)
- nights: restarted on night 8 after the scripts' crash fix
- widening "stone-more-mines-2026-11-24": the nudge size of 27 weights back to its start at round 96 (it stood at 0.68 of the start on average)
- nights: started from the round 91 centre with the small steps recipe and the rollback rule (design, 24 Nov)
- widening "income-looks-ahead-2026-11-24": the nudge size of 288 weights back to its start at round 91 (it stood at 0.46 of the start on average)
- widening "stone-more-mines-2026-11-24": the nudge size of 27 weights back to its start at round 91 (it stood at 0.94 of the start on average)
- accept: first accepted centre, round 91: total nights held 127, night 7 held full game 8 and towers alone 8 of 8
- REJECT round 96 against the accepted round 91: total nights held 124 against 127 (more than 2 lower)
- 07:17:53 nights: ROLLBACK 1: the accepted centre is put back and every nudge is halved
- halve: every nudge size halved at round 91; the nudges now stand at 0.5 of the recipe's size

## What to keep in mind from it (read off the rows above)

- The recipe changed along the way: mirrored pairs and a floor of a third from round 72, racing from somewhere between round 76 and round 81 (the round 76 curve names it, the weights file's history shows it from round 81), the centre is what plays from the night 7 stage on; the small steps (a sixth then a twelfth, the centre moving 30 percent) were tried once at round 91 and their point was rolled back.
- From round 82 on almost no round was kept: nights 5 to 8 were passed by the same weights as the scripts were fixed under them (the pins list of each stage shows the script commits changing while the round number stays).
- Each later stage trained on a different reward version and on different script commits than the stage before; that is the main reason this brain cannot be compared round for round with a brain trained from blank on one commit.
