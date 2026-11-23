# Concept learner: where things stand (written 23 Nov evening, for whoever carries on)

The method is in /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/bot-method.md and the folder's files are listed in README.md here. Orders come from shift-game-design (he decides in the owner's place; unsure choices go to it in two lines with a pick). The board card is concept-learner (start, ping every 15 minutes, stop; one note at a real result). Commit only this folder, by path, plain messages, never push. Heavy runs only through `make concept-learner-chunk ARGS="..."` (the scripts here do that).

## Running now, and how to check (updated 23 Nov, late evening)

- Night 1 is settled: 5 rounds are enough (proofs/night1-first.json, tracked; to his bar on all four test games with towers alone). Its weights after 30 rounds: out/proof-first.json.
- The saturation run on nights 1 to 2 is going (`FROM=out/proof-first.json FILE=nights1-2-saturation STAGE=2 bash proof.sh saturation 2 200`, log out/proof-saturation.log, curve proofs/nights1-2-saturation.json, rounds counted from 30). It plays the OLD night 2 wave on reward version "evening c". Finding: that wave cannot be held by any build (8 volley towers lose on the bench), so the run only learns to save wood. It must be restarted on the tuned night 2 wave and reward version "evening d" once shift-game-design approves a wave: stop it with `pkill -f "proof.sh saturation"; pkill -f "proof-bin/saturation"` (careful: never run that from a shell whose own command line contains those words, it kills itself), then start the same command again (it copies the program and content afresh).
- Night 2's wave: benches in out/night2-bench.log and out/night2-bench-b.log. My pick sent to design: 20, 25, 25 full runners at 0, 30, 60 s (2 volleys win clean, 1 loses, arrow towers alone need 8); the hero alone line and the candidate with babies were still on the bench. Design approves, map writes it.
- Send design one line at each test point of a run (round, minutes, score, the three kinds, each night apart).

## Next, in order

1. Night 2's wave: pick from the bench so that some volley towers win clean, arrow towers alone do not at 5 or fewer, the hero alone holds but not clean (his rule for nights 1 to 3). Palette: baby runners, blue archers, full runners; no flyers. Send the table and the pick; design approves, map writes it. Then night 3 ("they shoot back": red archers, exploders, braced arrow tower) and night 4 ("a big one needs a big bolt": husks, ballista) the same way.
2. The steps by day, 20 rounds each (tested at 0, 5, 10, 20, say when still rising): nights 1 to 2, then 1 to 3, then 1 to 4, each a try run from the previous step's weights (proof.sh with FROM), a table per night (held or not in each kind, towers by kind, the hero's numbers), best and worst of each kind filmed with plain names (`films --name ... --hero ...`).
3. One quick look at bigger networks on the furthest step: HIDDEN=24, HIDDEN=48, HIDDEN=24,12, one run each, marked "one run, not a comparison".
4. The night script (to write): the four shapes, three repeats each (DRAW=0,1,2), same budget and seeds, longer where a curve was still rising, queued one after the other, every curve in proofs/ named for shape and repeat; plus the runs to saturation and the proofs from fresh weights.
5. When bots land them: the hero's places are in (hero:wall and the hero:at:* facts); coverage numbers (missing towers tonight and next night), per building losses and repairs, closed wall lines, deliveries per maker: then the reward terms that wait for them (see bot-method.md, "the reward": several are described there but not in the code yet).

## The reward as the code has it (Program.cs, Games.Reward and Games.DrillReward)

Per night played: 5 when a tower killed; a quarter point per tower kill up to 25; up to 30 for the fire's lowest life; up to 20 for tower damage and up to 10 for damage per ammo; hero damage up to 10 and a tenth per hero kill up to 10; minus fire damage a sixth of a point per point up to 80, hero life a tenth per point up to 15, 60 per hero death, wall damage a point per 50 up to 40, 60 per wall piece lost up to 180, repair cost up to 10, towers empty up to 15; each tower standing charged a fifth of its price; wood into the pile that day up to 30. Night held +300. Every held night: up to 100 for being closed sooner (first monster seen to last one dead). Held clean (the fire took no damage that night; walls are out of it) +300, then planks made ready at the dawn after up to 60 plus 15 for a refiner. Wood in the pile at the end up to 20; a fiftieth of a point per second lasted. The hero drill adds, for that kind of game only: a point per 20 damage he deals. Three kinds of game per round (Games.Kinds): base alone x1 (hero does not attack), hero drill x1 (no tower at all, walls and repair only, waves x1.25 to x1.5), together x2.

## Facts worth keeping

- A round of night 1 (432 games) takes 52 to 60 s alone on the Mac; 42 to 44 percent of it is the bots' Facts() call, the network's arithmetic is nothing (asked of bots: make Facts() cheap). His day budget: 20 rounds a step.
- Training repeats bit for bit when the code and content are fixed (same-twice.sh); a proof plays a copy of the program and content made at its start (PROOF_BIN).
- Night 1 with towers alone holds to his bar with 2 arrow towers and 4 camps. The hero alone (scripted) holds night 1 with 140 fire damage.
- Balance rules: `make balance-rules` (BRAIN=yes for the trained ones). No rule is marked "gate" yet; mark one when design calls it settled.
- Never start from fresh weights on my own decision outside proof runs; a reward change keeps the weights.

## Landed from bots since, to wire or check

hero:gather and hero:carry by day and hero:forward are needs now (they arrive by name; by day the hero does only what is scored, so until hero:gather is learnt night 1 has less wood); five day facts for him. Still to add on my side: a tiny reward per item he delivers by hand (needs a count from bots).

## Open asks to feed-the-towers-bots

Facts() made cheap; the late first wood of towers on a second line (towers empty on night 2); the line that counts wood from camps on emptied groves; the per night numbers for the waiting reward terms (closed wall lines, wall work, losses with cost and attacker, deliveries, upgrades, coverage for tonight and the next night, a wall breaker tonight); fault K (a third tower placed by the fire, out of reach) to come back with a narrower rule.
