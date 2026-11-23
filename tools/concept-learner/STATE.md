## Latest (23 Nov, evening, after round 50)

- The nights 1 to 2 saturation run is PAUSED at round 50 on shift-game-design's word (flat for a body reason; it held the lock bots' tests wait behind). Weights kept: out/nights1-2-paused-round50.json. Points 30, 35, 40, 50 in proofs/nights1-2-saturation.json (with a "paused" note). Restart from those weights only when bots and the fight session say the four faults are fixed (sawmill never offered, silent fallback to arrow towers, hero stuck, lost wall pieces not rebuilt): `FROM=out/nights1-2-paused-round50.json FILE=<new name> STAGE=2 bash proof.sh <name> 2 200`, and count the saturation from that restart. Keep the Mac free for bots' tests until then.
- Reward version "night f": a cost for seconds camps and sawmills stand idle (a point per 10 maker-seconds a day, up to 20; reward.json term makers-idle), in before the restart. Walls and camps are not charged their price (only towers are); shift-game-design decides whether every building is.
- Prepared, not landed: out/rename-need-damage.py (need:towers to need:damage, with the weights' carry-over); run it when feed-the-towers-fight sends its commit id.
- reward.json is the one source of the reward (numbers, caps, version); RewardNumbers.cs reads it; a reward tweak is one edit there with the version line changed; `--reward <file>` plays with a copy. feed-the-towers-pages reads the same file.
- Trace mode: `trace --seed 1 --nights 2 --day 2 [--kind together]` writes out/trace.txt (needs' scores on a day, coverage facts, bot log, hero second by second).
- Films: each film has its own file (its shown name as the file name); `films-install --src <dir>` installs films written by a pinned program (run it with HOME set to a scratch folder). In his Replays: "Brain round 50: full game, days 1 and 2" and "Brain round 50: towers alone, days 1 and 2".
- Owed: to feed-the-towers-pages in Proof.cs, wood per night (nightfall and dawn after) in each xxxNights row and means over the 4 test games (seconds over held games only); hero bench again after core's rules 110; night 3 bench (no flyers on nights 1 to 3, content 77ed476e).

# Concept learner: where things stand (written 23 Nov evening, for whoever carries on)

The method is in /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/bot-method.md and the folder's files are listed in README.md here. Orders come from shift-game-design (he decides in the owner's place; unsure choices go to it in two lines with a pick). The board card is concept-learner (start, ping every 15 minutes, stop; one note at a real result). Commit only this folder, by path, plain messages, never push. Heavy runs only through `make concept-learner-chunk ARGS="..."` (the scripts here do that).

## Running now, and how to check (updated 23 Nov, about 18:30)

- Night 1 is settled: 5 rounds are enough (proofs/night1-first.json, tracked). Its weights after 30 rounds: out/proof-first.json.
- Night 2's wave is decided and in the content (map a35ef703, 57b59a4c): 20, 25, 25 full runners at 0, 30, 60 s, no boss, only 6 baby runners by day. He accepts that 8 arrow towers also hold it; what he wants to SEE is a sawmill and 2 fed volley towers by the second nightfall. The old night 2 wave could not be held by any build; its three points are kept in proofs/nights1-2-oldwave.json.
- The saturation run on nights 1 to 2 is going on that wave, reward version "evening e" (coverage wired), bots' coverage facts in (210d76ab): `FROM=out/proof-first.json FILE=nights1-2-saturation STAGE=2 bash proof.sh saturation 2 200`, log out/proof-saturation.log (lines "proof point: round N" and "nights: ..."), curve proofs/nights1-2-saturation.json, rounds counted from 30, tested at 30, 35, 40, 50, 70, 110, 150, 190, 230, stopped by the saturation rule. Send shift-game-design one line at each test point (round, minutes, score, the three kinds, each night apart: held of 4, towers by kind, planks, the hero's numbers). When it ends: commit the curve file, say the round where it flattens and the minutes; he decides the standard amount from this curve and the nights 1 to 3 one, do not fix it myself.
- To stop a run: `pkill -f "proof.sh saturation"; pkill -f "proof-bin/saturation"` (never from a shell whose own command line contains those words: it kills itself; a waiter that greps for the name dies too).
- Films in his Replays (13): "Concept learner, days 1 and 2, hero and base together, round 40, old night 2 wave" and "..., together, night 1 weights only, old night 2 wave" (both lose night 2 on the old wave), plus the earlier ones.

## Next, in order

1. (Night 2's wave is done.) Optional, asked by design before the restart and not done: bench swarm versions of night 2 with many baby runners and blue archers (40, 50, 60 babies with 6 then 8 blue archers; a mix) against the chosen wave, same table; tell map only if one beats it. Then night 3 ("they shoot back": red archers, exploders, braced arrow tower) and night 4 ("a big one needs a big bolt": husks, ballista) the same way. His rule for every night after 2: the night a threat arrives is forgiving; each later night brings the earlier threats back a little bigger beside its own new one; each night's table has the line "the previous night's best build, unchanged", which must fall short by a growing margin. Hero bench modes for the pair of rules: `bench-hero --stands bow+sword-wall+scripted --waves <wave>`.
2. The steps by day, 20 rounds each (tested at 0, 5, 10, 20, say when still rising): nights 1 to 2, then 1 to 3, then 1 to 4, each a try run from the previous step's weights (proof.sh with FROM), a table per night (held or not in each kind, towers by kind, the hero's numbers), best and worst of each kind filmed with plain names (`films --name ... --hero ...`).
3. One quick look at bigger networks on the furthest step: HIDDEN=24, HIDDEN=48, HIDDEN=24,12, one run each, marked "one run, not a comparison".
4. The night script (to write): the four shapes, three repeats each (DRAW=0,1,2), same budget and seeds, longer where a curve was still rising, queued one after the other, every curve in proofs/ named for shape and repeat; plus the runs to saturation and the proofs from fresh weights.
5. When bots land them: the hero's places are in (hero:wall and the hero:at:* facts); coverage numbers (missing towers tonight and next night), per building losses and repairs, closed wall lines, deliveries per maker: then the reward terms that wait for them (see bot-method.md, "the reward": several are described there but not in the code yet).

## The reward as the code has it (Program.cs, Games.Reward and Games.DrillReward)

Per night played: 5 when a tower killed; a quarter point per tower kill up to 25; up to 30 for the fire's lowest life; up to 20 for tower damage and up to 10 for damage per ammo; hero damage up to 10 and a tenth per hero kill up to 10; minus fire damage a sixth of a point per point up to 80, hero life a tenth per point up to 15, 60 per hero death, wall damage a point per 50 up to 40, 60 per wall piece lost up to 180, repair cost up to 10, towers empty up to 15; each tower standing charged a fifth of its price; wood into the pile that day up to 30. Coverage (bots' cover:tonight have over need, in damage): up to 60 as tonight's gap is closed when the night starts. Night held +300. Every held night: up to 100 for being closed sooner (first monster seen to last one dead); and, once tonight was covered, up to 40 for the next night's gap closed by the dawn after. Held clean (the fire took no damage that night; walls are out of it) +300. Wood terms pay only on nights held. Wood in the pile at the end up to 20; a fiftieth of a point per second lasted. The hero drill adds, for that kind of game only: a point per 20 damage he deals. Three kinds of game per round (Games.Kinds): base alone x1 (hero does not attack), hero drill x1 (no tower at all, walls and repair only, waves x1.25 to x1.5), together x2.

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
