# The bot method: how the learning bot is built, trained and used to balance the game

Written 23 Nov 2026 by shift-game-design, for any agent picking this work up. It records the method Yassine and the team settled on that day. His words and the date of each decision are in /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/DESIGN.md (search "2026-11-23"); this file is the summary. When the two disagree, DESIGN.md wins and this file gets fixed. The pictures for him are in /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/bot-training.html and the ideas explained one by one are in /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/how-the-game-runs.html

## Status dashboard

- Purpose of the bot: measure and balance the game night by night. It is a tool, not a feature of the game.
- Map: the abbey only.
- Goal: every test game arrives at night 9 (the last winter night). Losing on night 9 counts.
- Where it stands (24 Nov, about 09:00): NIGHT 8 IS PASSED. The round 91 centre on the newest scripts (62c49d7b and later, stage 4, nothing trained since round 91) holds nights 1 to 8 in 8 of 8 different test games in the full game and in the towers alone; on 40 seeds 36 and 39. Nights 5 to 8 were all passed by script fixes. His bar is not met (22.8 wall pieces lost on night 8). Night 9 (eased to slow growth, 87db48be) is held in 0 of 32 games. The brain file: tools/concept-learner/guard/brain-night8-passed.json.
- His order of 24 Nov: go on to night 8 included, then compare sizes and numbers of hidden layers, each trained to saturation whatever the number of games. The trainer is never idle.
- In flight (24 Nov, morning): the shapes comparison (nights 1 to 5, four shapes, two draws, kept recipe), then the nights 1 to 8 training resumes (small steps, rollback, stage 5 with the catapult, hero facts closed to building choices). His open cards: towers-rock, giant-back. Waiting on their state files: feed-the-towers-hero, -fight, -bots, -belts (docs/briefs/STATE-*.md).
- Who decides: Yassine handed the loop over on 23 Nov. shift-game-design decides in his place inside his logged rules; each such choice is in DESIGN.md marked "Decided for him, to review". He can be pinged on his phone when his word is needed.
- Standard training amount: ??? (saturation rule for the comparison of shapes, 24 Nov: tested every 10 rounds on 8 unseen games, saturated when 3 test points in a row bring no new best beyond the gap between draws, never before round 40).
- Open with him: which monster the hero shoots first (board card hero-target); the catapult against the volley; whether every building is charged its price in the reward like towers.
- Parked by him on 23 Nov: the archer's crossbow going into the ground (what is known is in DESIGN.md).

## Words

- Brain: the small neural network. It ranks needs. It never picks a place.
- Body: the scripts in tools/headless (PlanBot). One script per need knows where and how to build or act.
- Need: one thing the brain can ask for (towers, supply, walls, income, planks, repair, rebuild, grow, upgrade, and the hero's choices). The highest score acts first.
- Fact: one number the brain sees. Raw facts (wood in the pile) and computed answers (towers missing tonight).
- Mask: a need that cannot act right now is hidden before the brain is asked.
- His bar: what "a night properly held" means, see below.
- Round: 48 versions of the brain each play the round's games; the best quarter is kept and mixed. Called generation in the code.
- Try run and proof run: see the training protocol.

## Sessions and who owns what

- shift-game-design: logs his decisions, decides in his place while he is away, routes work, keeps the pages and the board, pushes.
- feed-the-towers-concept-learner (tools/concept-learner): the brain, the reward, training, the benches, the balance rules list, the verdicts. It drives the night loop.
- feed-the-towers-bots (tools/headless): the scripts, the facts, the arithmetic (coverage, economy planner, hero), the small fault tests (make bots-test).
- feed-the-towers-map (content/): the waves and every number of the game. Writes only what shift-game-design sends.
- feed-the-towers-core (sim/): the rules. feed-the-towers-world: the drawing. shift-audit: the checks, the builds, the swap into his game.
- feed-the-towers-learner (tools/learner): the brute force learner, stopped on 23 Nov. Its finding: it reached night 5 with zero towers firing, on the hero alone.

## The architecture

Three loops, his design:

1. Decide (the brain): ranks the needs from the facts.
2. Execute (the scripts): one scripted answer per need, boxed by his rules. Lumber camp: by trees out of archers' reach, at least 4 trees of its own, nearest to its purpose (feed a tower line, or the base's store), within 20 m of a belt it joins. Tower: always fed, on a supply line, on high ground when possible, where it covers the most road. Wall: only where towers shoot at what it holds. Sawmill: on a belt from a storage camp, never on a tower line.
3. Optimise (always on, outside the brain's priorities): belt merging and overflow. They only spend what the needs leave. As of 23 Nov overflow is not built, and merging is only this: a camp or maker with nowhere to send its goods joins the nearest junction of a standing belt within 20 m before it lays a belt of its own to the fire.

More on the scripts as they stand (from the bots session, 23 Nov):

- Towers: never within 3 m of the monsters' road; only beside a line's run, never across its way on. When a line's best spot is within 10 m of the fire, the line is first lengthened outward along the road (never within 5 m of the road, never from a belt's first tile). A spot's score is the road in its reach weighted by its distance out from the fire, half again on high ground. The script says no when a tower would stand within 10 m of the fire or reach less than 8 m of road.
- Camps: not ordered in the last 45 s before night; a storage camp only while the pile holds under 100 wood, one at a time; only where an L-shaped belt to its target passes the rules' check.
- The hero's places are worked out each second from the map: stand (on the road 5 m inside the innermost wall), wall (inside the most piled wall piece), guard (between the fire and the monster nearest it), back (behind the fire).
- Fact families: supply, projected, lands and covers per item; dusk, nightfall; towers and towers:ready, fighting, ask, firstshot; lines and line:balance, full, stuck (worst and mean); plan:* (the economy planner, one day only so far); night:* (last night's numbers, the hero's included); hero:* and hero:at:<place>:* (in sword reach, in bow reach, damage a second with each weapon, damage taken); need:* (how far each need is met), spots:* (spots left), acted:* (acted today).

The network: every fact is one input (one per material, never summed), about 150 inputs after the item rows were added. Each need has one direct weight per input, plus 12 hidden units between the facts and the needs so it can learn combinations. Weights are stored by name ("need|input"), so a new need or fact starts at its default and the old ones keep what they learned.

Principles that shaped it:

- The brain decides what, the scripts decide how. Giving the brain a free choice per building (about 50 choices with placement) taught it nothing useful.
- Compute what can be computed, learn what is judgment. Exact answers (a camp's payback, towers missing tonight, damage the hero would deal at a place) are computed by scripts and given as facts.
- Nothing is typed. Every number in the arithmetic and every list of items or buildings is read from the content rows, so a change of his numbers flows through by itself.
- Behaviour is learned, not scripted, wherever it is a decision. The hero's choices (stand, guard the fire, step back, go to the wall, carry, sword or bow) are needs with no fixed thresholds. The scripted hero is kept behind one switch ("hero": "scripted") only to compare.
- Tactics should emerge. The scripts offer options with their computed worth (for the hero: a few places, each with what he would deal and take there); the reward does the rest.

## His rules (the ones the method serves)

- His bar for a night: no damage to the fire, no wall piece lost (a wall broken by a wall breaker boss counts lightly), the hero not doing most of the killing, towers fed the whole night.
- Night 1: won clean by 2 fed arrow towers behind the wall, lost by 1.
- The hero alone can carry nights 1 to 3 with his best play; the bow alone should not be enough. From night 4 a real defence is needed too. From the night of the rift ox (night 6) neither alone is enough.
- Economy: a perfect balanced player ends night 1 with 200 to 300 wood after about 1,000 earned; a pure economy player reaches stone on day 2, not before. The target grows with what unlocks; stone arrows matter from night 3 or 4, iron arrows from winter.
- The fire cannot be mended and does not heal by day: damage to it is permanent.
- Bots never get content changed so that they win. Waves and numbers are changed to meet his rules, measured by the bot.
- The night cards (lesson, new monsters, the answer tower, what unlocks) are on docs/bot-training.html. Order: 1 feed your towers, 2 a crowd needs a blast, 3 they shoot back, 4 a big one needs a big bolt, 5 wood burns, 6 walls will fall, 7 break the dome, 8 the sky and the mother, 9 the last winter night.

## The night loop

For each night in order:

1. Read the night's card.
2. Draft the wave by arithmetic: the monsters the card's answer tower is made to beat, sized so the wave needs that answer.
3. Tune it on the timed bench (towers behind the wall, the hero not attacking): the answer wins clean, one tower fewer loses. Compare towers by seconds to clear a held crowd and the damage the wall takes meanwhile, never by total damage.
4. Check the economy with the planner: a good player can afford the answer and ends near the target; the pure economy ceiling is respected.
5. Train (protocol below), from kept weights for tries.
6. Test on the four held out games against his bar and every earlier balance rule.
7. Verdict, always one of three: BRAIN (the network chose badly though the scripts could do it; if nothing it sees could have told it, add a computed fact), BODY (a script could not do what was asked: a small failing test, then the fix), WAVE (no play can pass: retune the counts).
8. Proof run, the night's balance rules added and green, best and worst game filmed into his Replays, a report on the page.

Stop and ask shift-game-design (not him) when a night misses its card after 3 tuning rounds, when two of his rules clash, or when a fix needs a new monster or building.

## Training protocol

- Method: the cross-entropy method. A bell curve per weight; each round 48 versions drawn from it play the same games; the curve moves to the best quarter (70 percent new, 30 percent old); the spread never shrinks under a third of its start; a new weight starts with a fresh spread.
- Three kinds of game in every round, each version plays all three and its reward is their weighted mean: A base alone (the hero does not attack), weight 1; B hero drill (the hero's choices plus walls and repair, no tower), weight 1; C everything together, weight 2. Reason: with this method a part of the network that does not move the score drifts, so no part is ever trained alone for whole rounds.
- Wave variants: each training game scales the night's wave between 0.75 and 1.5, and each monster kind on its own in the same range, seeded per round. Tests use the real wave plus held out variants.
- Training games use seeds 10000 and up, never the test seeds 1 to 4.
- A run is counted in rounds, never minutes, and tested at fixed points: rounds 0, 5, 10, 20, 40, 80, 120, 160, 200. Saturation is the first point after which the test score gains less than 2 percent of its range over the next two points. The standard amount is that round plus a quarter; the same amount is used for every night once fixed.
- Budgets, set 23 Nov from measured speed (a round of 432 games on night 1 takes 52 to 60 s alone on the Mac, so 200 rounds are about 3 hours): by day each step (nights 1 to 2, 1 to 3, 1 to 4) is a try run of 20 rounds tested at 0, 5, 10 and 20, saying plainly when the curve still rises at the end; the runs to saturation and the comparison of network shapes (12, 24, 48 units and two layers 24 then 12, three repeats each with their own draws via --draw) run at night from one script.
- Where a round's time goes (measured with --profile, 23 Nov): the network's own arithmetic 0.0 percent, the bots' Facts() call 42 to 44 percent, playing the games 56 to 58 percent. A graphics card would change nothing at this size; the lever is a cheaper Facts().
- Try run: from kept weights, for quick answers while tuning. A result from a shorter run is labelled "first look, N rounds" and is never given to him as a result.
- The hero drill plays on a copy of the content where the map starts with no tower, so the hero is truly alone; the other two kinds keep the map's start tower.
- A proof run plays a copy of the built program and of the content made at its start (PROOF_BIN), so a commit landing during the run cannot change it. Repeatability is checked by tools/concept-learner/same-twice.sh.
- Proof run: from fresh weights with a written recipe (content commit, code commit of tools/headless and tools/concept-learner, stage list, reward version, population, seeds, rounds). A night is done only when a proof run reaches his bar. The same recipe gives the same weights bit for bit (checked 23 Nov); what breaks that is a script or content change between two runs, which is why the recipe pins the commits.
- The network's size and the population are settings of a standard run (HIDDEN=12|24|48 and POP=48|96 on tools/concept-learner/proof.sh) and are written in the recipe with the weight count ("hiddenUnits", "weights", "startedFrom"). With 16 needs and 172 inputs the direct weights are 2,752 and each hidden unit adds 188: 12 units 5,008 weights, 24 units 7,264, 48 units 11,776. Which size is best is being measured (curves proofs/night1-hidden12, 24 and 48), not assumed.
- No fresh start on the learner's own decision. A reward change keeps every weight.
- Every run's curve is kept in tools/concept-learner/proofs/night<N>-<name>.json (the fields are listed in shift-game-design's message of 23 Nov and in the concept learner's README) and drawn on the page.
- Every report is stamped with the content commit and the day's length. On 23 Nov a before and after were compared across a 120 s and a 180 s day; that must not happen again.

### Changed on 24 Nov (what a new agent must know, over the lines above)

- What plays is the **average brain** (the centre of the bell curve), not the best copy: the best copy is 1 of 48 picked on 3 seeds and carries luck. Points, passes, films and guards play the centre (837821bc); `--play best` gives the old way; the best copy wins back only by scoring higher at two points in a row.
- The best copy is compared with the old best on the same seeds; nudges are drawn in mirrored pairs; every point tests both (ac0236f4).
- Racing (RACE): all 48 copies play the first seed, the better half play the other two, the two copies not nudged always play all three. About a third fewer games.
- The loop queues itself (tools/concept-learner/nights.sh): runs of 5 rounds, a new pin only at a point with whatever scripts landed, one curve whose "pins" list says which commit played from which round, one round per turn of the build lock. A night is passed when the full game holds it in 4 of 4 unseen test games; the loop then moves to the next night by itself up to stayOnNight in stages.json. His bar is printed beside and stops nothing.
- Nudges sit on a floor (a third of their start) for more than half the weights; a floor that shrinks with the rounds is written as a trial (floor.json), off. When facts change meaning, the nudges of the weights reading them are widened once (widen.json).
- A choice may read only some inputs (masks.json), so a new choice adds about 10 weights, not 260. First use: hero:heal. Tower focus choices next.
- Stage 3 (ballista) for nights 4 to 8 until the stone parts land, then stage 4 (mine, mason, plank and stone walls).
- The coverage counts time windows of the wave (groups arriving together add up, a tower counts once), a kind that blows itself up is counted over its walk, a tower is counted at the ammo it really holds, from the moment it is ordered.
- A script change is guarded alone, on the newest landed base, with the weights in tools/concept-learner/guard (read the note beside them: it says which brain each file plays), seeds 1 to 4, both hero settings, nights to the one being trained. It lands when total nights held does not drop and no earlier night gets worse; reward is read second. Numbers measured on an older base do not count.
- The commit gate tests HEAD plus the commit in a copy, with a stamp for what already passed (e11d7fe9); work in a side copy, never leave a half done test in the shared folder. Two light runs may play beside the trainer.
- Nothing types a ratio or a number a content row holds (his rule; ammo is stone about 3 times wood, iron about 2 times stone, to be tweaked while playing).
- Sessions added: feed-the-towers-belts (docs/briefs/BRIEF-belts.md) and feed-the-towers-hero (docs/briefs/BRIEF-hero-bot.md).
- Reward versions since night j (reward.json is the one source, the numbers are there): **night k** (2b1671ae) in the hero drill every term that judges a base he does not build is off, by a flag per term (inDrill false). **Night l** (ddc10276) the price of a thing built is charged once, the first night it stands; the map's own buildings stay out. **Night m** (5ba1774f, ede2be63) stone: the road's walls pay by the share of their material when the road is closed, on held nights, in the drill too; on a night of fire and the day before it, the stone share of the road's walls and of the towers that have a stone step, weighed by number, times tonight's coverage, off in the drill; all read from the fight session's facts. **Night n** (837821bc, 9716eb17) the hero's life as the night starts, as a share of full. Each test point prints its score term by term per kind of game.
- **Accepted centre and rollback**: at every point the wide test (8 different games in both settings) accepts a new centre only if the total nights held is not lower by more than 2 and the last passed night is not lower; else the old one is put back and the nudges halved (accept.py). It rejected the five small step rounds of 24 Nov (127 to 124 nights). Training at eight nights has not made the brain better yet: scripts have.
- **What moved night 5 to 8 on 23 and 24 Nov, all scripts**: towers first at every split of a wood line, the unloader, camps built before winter (seasons.json: regrow 1, 0.75, 0.25 for nights 7 to 9), a second and further sawmill and mines, spots that know what shoots the road, domes and bosses in the coverage, wall line when a breaker comes, the outlet on bridges, stone steps as upgrades.
- **Refused, do not try again without new reason**: rebuild bound at night (06ec31da, reverted 86918d84, refused twice), spots that refuse archers' fire, belt mending always, block claim before fire, season's rate per line, saving for the first sawmill, resting the mills at night, the tower street (parked, four guards), stone arrows by belts or by the pile (no room, no gain), second unloader, the line's braced step in the use count.
- **Test seeds repeat games**: seeds 1 to 12 were 5 different games on one brain. The test set is the 8 wide seeds (1, 3, 4, 8, 9, 14, 15, 17), and 40 seeds for a wide number; a guard names its base commit, the newest landed one.
- A change of the film's shape makes older films unreadable (they are greyed in Replays): shift-audit names such a commit before a swap and the learner films again in the same pass.

## The reward

It never names a tower or a building. It pays results. The code is Games.Reward in tools/concept-learner/Program.cs; read it before trusting this list.

In the code on 23 Nov evening (from the concept learner, commit 671db26c):

- A night lost: up to about 110 in steps: 5 when a tower killed at all, a quarter point per tower kill up to 25, up to 30 for the fire's lowest life, up to 20 for damage by towers, up to 10 for damage per item of ammo. Taken away: fire damage a sixth of a point per point up to 80, the hero's life a tenth per point up to 15, 60 per hero death, wall damage up to 15, 5 per wall piece lost up to 15, repair cost up to 10, towers standing empty up to 15. The hero's damage earns up to 10 and a tenth per kill up to 10.
- A night held: plus 300. A night held clean: plus 300 more (no fire damage in the game so far, no wall piece lost that night by any monster).
- Among clean nights: speed up to 30; planks made ready by the dawn after (in the pile or already spent on a plank tower) up to 60, plus 15 for a refiner standing.
- Every tower standing is charged a fifth of its price. Wood that reached the pile that day earns up to 30 and wood in the pile at the end up to 20. This took the bot from 18 towers to 2 on night 1, like for like on the 180 s day.
- Changed the same evening (commits 061357b8, 19edbfba), replacing the speed and wall lines above: every held night, in every kind of game, earns up to 100 for being closed sooner (100 times 1 minus the seconds from the first monster seen to the last one dead over the night's 120 s), nothing when the night is lost; walls cost a point per 50 damage up to 40 at 2,000, and 60 per piece lost up to 180, on top of losing the clean tier. The drill's own speed term is gone (one rule for all); the drill keeps its point per 20 damage the hero deals.
- Changed again by him the same evening: a night is clean when the fire took no damage that night, nothing else. Lost wall pieces no longer take the clean tier away (they cost their own 60 each; with both, the first lost piece cost 360 and the bot would care about nothing but walls), and damage the fire took on an earlier night does not spoil a later clean night. His bar for the balance rules is separate and unchanged.
- Saved wood pays only on held nights (da3eb467, version "evening d"): wood into the pile pays for a night that was held, wood left at the end only when every night played was held. Found when the bot left 617 then 937 wood unspent on a night 2 it lost.
- Coverage is in the reward since version "evening e" (382a891d), in damage, no tower kind named: up to 60 as tonight's gap is closed when the night starts (nothing beyond closed), and once tonight is covered up to 40 for the next night's gap closed by the dawn after. It replaces the planks stand in.
- The reward in plain words lives in tools/concept-learner/reward.json (346c90aa): one entry per term with its points, when it is paid, the inputs that measure it and the choices that move it. It must change with every reward version; the learner's program refuses to run when the file's version is not the code's. His bot page reads it.
- Since eff51650 reward.json is the SOURCE of the reward, not a copy: the code reads every number from it by the term's key and none is typed in the code; the program stops on a number the file lacks or one the code never reads. A reward tweak is one edit there with its version line changed. A proof's pinned program keeps its own copy.
- Reward version "night h" (624e19df), from what he saw in the round 50 film: everything built is charged a fifth of its price each night it stands (what the map starts with is left out); makers standing idle lose a point per 10 seconds, up to 20 a day; lost earnings (his "manque a gagner") replace "wood into the pile": the wood that came in against the best that day can bring (camps only from second 0: 1,095 wood on day 1 of the abbey), a point per 8 wood missing, up to 100 a day. His rule "the lumber camp ranks first in the first seconds" is the BRAIN rule camp-ranked-first in balance-rules.json, written in every curve point.
- A fiftieth of a point per second lasted, to tell equal games apart.
- Reward version "night j" (72698093), his "economy first, lumber camp first": lost earnings count the makers only (not the hero's hands; on his film's day 1 the pile got 180 wood from the hero and 155 from camps), a point per 6 wood missing up to 200 a day; a point a second on day 1 until the first camp is ordered, up to 60; 30 per tower, wall or other building and 1 per metre of belt built before the first camp, up to 100; 15 per tower or wall ordered in the first half of the day while a camp is still worth adding, up to 60 (first to go if a night is lost for it); towers not fed up to 100 a night (was 15). A one time lean on the weights (lean.json, "economy-first-2026-11-23"): need:income up on "always" and on plan:camp:net, need:damage and need:walls down on "to night"; refused if applied twice.
- The trainer is never idle (his rule, restated 23 Nov night): runs follow each other, nights 1 to 3, then 1 to 4, then a night at a time; a fix is picked up at a run boundary by a new pin; a film never waits on training; his game's build passes ahead of bot runs in the lock queue.
- What every brief and film report opens with: seconds to the first camp and the first five things built (camp first, in his words: the first thing built on day 1 is a lumber camp), camps at second 60 and 120, wood from camps against the hero's hands, towers fed (N of M, share of the night), the red report (built and not working, by reason), lost goods (made against delivered per item) and belts blocked on the way to the pile. These exist because he found each of them by watching a film on 23 Nov and said "you could have seen that by analysis".
- State files for a fresh session: docs/briefs/STATE-bots.md, STATE-fight.md, STATE-audit.md, tools/concept-learner/STATE.md. All four were compacted on 23 Nov at about 22:45.
- His bar has no wall damage limit (3c4d9f87): it judges the fire untouched, no wall piece lost, the hero under half the kills, no tower empty more than 5 seconds. A wall damage number had been added by us and had to be raised each time the content moved; wall damage is only printed.
- A guard run names its stage. On 23 Nov a sawmill fix was guarded at stage 1, where no sawmill is allowed, and hid that it lost night 2 on every seed at stage 2.
- The sawmill (bots a7c526a2) is offered only when it would work: its own first camp stands, the camps give more wood than the towers still filling take, and wood flows on the stretch to the base; where no such stretch exists it sits on a shared belt and pauses by night and while a tower on it is short.
- Films for his Replays are named by their shown name (the run and the round in it), one file per film; the installer refuses two rows on one file (three films had overwritten each other on 23 Nov). The learner's "trace" mode prints one test game's needs, facts and hero choices, for a brain or body verdict.
- The gap in damage (bots 210d76ab), his design of 23 Nov: the brain reads damage, never a count of towers. Facts cover:tonight and cover:next: per kind of damage (single, blast, air; read from the rows) the damage a second the hardest group needs (its life over the time it gives, 30 s at least), what the standing fed towers deal, the share covered and the gap; the hero's bow and sword shares; payable. towers:ask (one tower per 8 monsters) is retired. need:towers builds for the largest gap with the best damage per wood among what is unlocked, so a new tower or a changed number needs no retraining. Not built yet: upgrades as a way to close a gap.
- Sessions since the evening of 23 Nov: feed-the-towers-bots (economy and supply scripts), feed-the-towers-fight (fighting scripts, opened once the shared files are split by area), feed-the-towers-pages (his pages, docs/briefs/BRIEF-pages.md). The page of the brain (docs/bot-training.html, section "The brain it trains") lists every input with a plain name, draws the real weights and reads the hidden units; built by docs/tools/botpage/brain.py from the newest saved state.
- Lesson of 23 Nov, a step of the night loop: before training on a new night, prove on the bench that some build the scripts can make holds its wave, and that a real game can pay for that build. The abbey's old night 2 could not be held by 8 fed volley towers; three test points of training were spent learning to save wood on it. Night 2 is now 20, 25, 25 runners at 0, 30, 60 s (2 volley towers hold with the fire untouched, 1 loses, arrow towers alone need 8).
- Scripts changed the same evening (bots 399e60f6, ee5fa0bf): the hero's day is the brain's choice (hero:gather, hero:carry to the emptiest tower) as his night is, with hero:forward (a place on the road past the outermost tower's reach); a sawmill stands one tile off its storage belt, fed through a junction (touching the belt it took all the wood: 2 of 235 reached the pile). Queued: a wall line that closes a road always gets one gate, and facts say whether the hero can walk to each of his places.
- The hero drill only, added 23 Nov (commit e05f2b7b) because the common reward did not see the hero (his drill score sat at 353 whatever he did: with no tower the walls lost pieces every game, so never clean, and his damage was worth 10 points): a point per 20 damage he actually deals (from the hit events, uncapped), up to 100 for a shorter fight, walls in full (a point per 50 damage up to 300, 30 per piece lost up to 150). A hero game at his best lands near 700 to 800, the scale of a clean base game; a lazy one near 0 to 350. The drill's waves are drawn from x1.25 to x1.5. No points for seconds with a weapon in hand.

- Reward version "2026-11-26 p" (card bot-reward, FTT-117, 7feeef78), his R1 to R7 of 26 Nov: goods left idle in the pile at nightfall while tonight is short or a paid step waits cost (replaces wood left); ammo kept in towers and storehouses against the wave's life pays (winter's next night added); damage per ammo up to 60; a tower destroyed costs its price with its steps, and a payable ruin costs again; a boss night pays the share of the boss's life taken off; the wall terms (monsters let in by what they can do, the fire open, walls that close nothing, wall life on the weakest road against the towers' kill time, the hold margin). Retired with their reason in reward.json: wood left, wall pieces lost, wall damage, repair cost, defence before economy, walls on the road, hero hands. Lost earnings stop once tonight and the next night are covered; building price is charged only when tonight is covered; short night counts from the last group. Details: tools/concept-learner/STATE.md section 7.

- Reward version "2026-11-27 q" (card bot-barracks-brain, FTT-340), his "slow down enemies and kill those that raid", three terms from the bot's night record (tools/headless/PlanBot.Nights.Garrison.cs), numbers in reward.json, code in tools/concept-learner/Reward.Garrison.cs. **soldier-slowdown** earns a point per 2 seconds of monster walk lost to soldiers, up to 40 a night: each second, every monster inside a barracks' ring with a soldier on it counts the part of a second's walk it did not make at its row's speed. **raiders-killed-by-soldiers** earns 2 points per raider whose last hit was a soldier's, up to 40; a raider is a monster whose row says it goes for the stocks or gets past walls (targets stocks, ignores towers, climbs a pile or leaps walls: the hoard rat, the raider, the runner). **fish-and-gear** costs a point per 20 items, up to 15: the fish that came into our barracks and the items new soldiers took, since the night before. Checked by make concept-learner-chunk ARGS="reward-test".
- The brain's new inputs and choices for the barracks and fish (FTT-340, tools/headless/PlanBot.Garrison.cs). Inputs: per barracks (by id, as many as the rows allow) its soldiers inside and out per garrison unit (garrison:N:unit:in and :out), garrison:fish-minute, garrison:fed, garrison:wanted, raider:stock and raider:wall (metres of the nearest raider, 99 none). Choices: need:barracks (a barracks beside the stock the road comes nearest to, then a belt of its soldiers' gear from the nearest maker), need:garrison (wanted counts: tonight's raiders times the row's soldiers per monster, in the list's order), need:fish (a fishing machine on a pond, then its belt to the barracks), hero:fish (by day, fish by hand into the barracks). A stage list that leaves the barracks out keeps them all quiet.

Decided by him but NOT in the code yet (each waits for numbers from the bots session):

- Safety among clean nights: closed wall lines still standing between the monsters and the base, a line with one piece gone counting as down; speed made the smaller term.
- Coverage: closing the count of towers missing tonight pays most; once tonight is covered, the next night's towers and their materials pay well, capped at the need. (Built on 23 Nov in damage, see below. The charge per building stayed and was widened: since reward version "night g" everything the bot builds is charged a fifth of its price, because a wall that cost nothing was laid before any camp.)
- Economy: makers gave at least what the towers used; a few points when delivered wood per minute rises and per upgrade that then works; every building charged like towers (asked of him, not answered).
- Losses by cost, repairing and rebuilding earning a good part back; a small minus per maker that delivers nothing.
- A wall broken by a wall breaker boss counting lightly, not spoiling a clean night; a boss night held worth more.
- Walls paid for the work they do, so "no wall" never beats "a wall that held".
- From night 4 the hero drill pays progress (seconds the fire lasted, his damage, his life kept), not the win.

Lesson learned: the bot does exactly what is paid. It once held night 1 by mending the fire non stop (3,030 damage on a life of 500). Each such hole is closed in the game's rules or the reward, and written down.

## The balance rules as tests

- File: tools/concept-learner/balance-rules.json. Each rule has his words, the date, what is measured, the allowed range and the way it is measured: ARITHMETIC (no game played), BENCH (a scripted setup, no learning) or BRAIN (the trained weights).
- Run: make concept-learner-chunk ARGS="rules" (add --brain yes for the brain rules). The bench rules run on every push that changes content, sim or the list. A rule marked "gate": true refuses the push when it is out of range; mark a rule so only when shift-game-design calls it settled.
- Every earlier night's rules must stay green when a later night is tuned.

## Guards against being wrong

- Test only on games the bot never trained on.
- Like for like: the same content commit and day length on both sides of any comparison.
- Two measures must agree: the arithmetic and the bench both say how many towers a wave needs; more than one tower apart is a fault to find.
- Before any script change is kept, the bots session replays the learner's best weights on the four test games (make concept-learner-chunk ARGS="eval --nights N --record no"); a drop is fixed or reported in the commit. The fault tests are make bots-test, about 45 tests grouped by need.
- Each fault found in a lost game becomes a small test first: rebuild the situation with only the essentials, see the test fail on the current bot, fix, check it still fails on the version before. One group of tests per need, a few combined ones.
- Verify, do not assume: recompute one number by hand from the content rows before relaying a table; say "not verified" rather than "probably". Three worker claims were wrong on 23 Nov (a "brain" verdict that was a script fault, a stuck monster called a rules fault that was a test helper's false alarm, a noisy lever table).
- Ask Codex for a second view now and then so the team does not tunnel.
- He judges by looking: each night ends with its replay in his game and one small table.

## Decisions taken for him on 23 Nov, to review

All are in DESIGN.md with their reasons. In short: lumber camps capped by the fire's level (4, 7, 10); the mine and mason open at fire level 2; growing the fire to level 2 costs 500 wood and 300 planks; the hero keeps his bow and each night keeps one wave; the hero's stand was fixed before his strength was judged; no content workaround for the blue archer's crossbow in the ground; three kinds of training game per round.

## Where things are

- The brain and training: tools/concept-learner (Chooser.cs, Learn.cs, Program.cs with the reward, Report.cs, Why.cs, Bench.cs, Rules.cs, Proof.cs, base.json, stages.json, held.json, balance-rules.json, chunks.sh, proof.sh, tune.sh, same-twice.sh; its README lists the folder). Tracked curves of standard runs: tools/concept-learner/proofs.
- Outputs, not tracked: tools/concept-learner/out (advice.txt, advice-look.txt, why.txt, balance-rules.txt, bench.txt, bench-time.txt, bench-hero.txt, bench-eco.txt, tune.txt, botlog-seedN.txt, best-chooser.json, state.json).
- The scripts and facts: tools/headless (PlanBot and its parts, SenseRules.cs, BotTests.cs).
- Pictures of where the scripts build: docs/bots (make bots-where NEED=need:income MAP=abbey).
- His page: docs/bot-training.html, built by docs/tools/botpage/build.py. His notebook: docs/how-the-game-runs.html, built by docs/tools/howruns/build.py (the bot chapter is lesson_bot.py).
- Commands: make concept-learner-chunk ARGS="train|eval|bench|bench-time|bench-hero|bench-eco|rules|proof-point|same|films ..."; make balance-rules; make bots-test; make bots-build; make bots-quick. All heavy runs go through the build lock; one chunk of the learner may share a turn.
- The board: http://127.0.0.1:8796/ cards concept-learner, night-autopilot, hero-target, two-archers, baby-runner.

## Queued, not built yet (23 Nov evening)

- Coverage arithmetic: towers missing per kind for tonight and the next night, with the hero's share taken off, and the materials gap behind it.
- The economy planner over two days, on predictable time only (each day's real length plus a short minimum per night).
- Belt merging and overflow; makers as one mechanism read from the rows, up to stone arrows and iron arrows.
- Per maker state (working, starved, blocked) and delivered against expected.
- The real rules for the camp cap and the opening by fire level (core), then map's numbers.
- The standard training amount and the first curve; the night 1 proof run.
- Known script faults waiting: a line counts its camps at their row's rate even when they stand on bare groves or are blocked, so night 2's towers go on lines that deliver nothing; a broken wall piece should make the hero's "damage taken" at the wall place non-zero, not yet tested.
- The hero drill must not count the map's own start tower (found 23 Nov: the bow plus that tower won night 1 clean, so the hero never needed the wall).
