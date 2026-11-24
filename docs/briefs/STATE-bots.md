# feed-the-towers-bots: state, 24 Nov

The session that writes the economy part of the bot's body for the concept learner: the economy needs' scripts and facts, their arithmetic, their fault tests. Design (shift-game-design) orders, the learner reads facts and needs. Method: docs/bot-method.md. Code: tools/headless.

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

## Waiting

- need:stone: asks belts' LayChain(need, ChainNode root, ChainEnd to, out why) and ChainRoom(root, to), its landing 4 (after the street, the trunk, the inline sawmill). Then: the need in Needs, its spots from ChainRoom (the count follows when fewer fit), StoneKept fed from chainOrdered, the stage and fact names to the learner, guard.
- The red watch's cure belts (patch kept, not landed): tmp/economy-mill/no-cure-belt.patch, until belts' street carries those towers.

## Known

- The sawmill on the base stretch is never paused at night; resting every mill at night did not give the wood back to the empty towers (tmp/economy-mill/rest-mills-at-night-experiment.patch). Handed to belts: towers first at every split.
- Damage waiting for the first sawmill was tried and withdrawn (tmp/economy-mill/both-rules.patch): walls lost, nights dragged.
- Downstream (Needs.Economy.cs) reads the lower belt of a crossed tile, as the count did; not shown to do harm, changing it changes games.
- The first sawmill's price carries a typed 8 wood for its junction and branch (the second reads the rows).
- A cure belt lit 2 of 32 towers. A red tower in the fight is wrecked and rebuilt, up to 43 times a game: fight's rebuild.

## Suspected, not shown

- Wood leaves toward the base at junctions before a line's towers (why the far towers starve).
- 80e819bc (the sawmill fed first) and the night 1 fight of 146 s: never isolated; the first sawmill is later now.

## Old patches

tmp/economy-late-belt (the late belt, dropped: the belts session replaces the ways it patched), tmp/economy-trace, tmp/economy-planks, tmp/economy-mill. Side checkouts under the session scratchpad: wt-g, wt-m (free), wt-f (c6c45eea), wt-c2 (5a0423ac), wt-p, wt-h, wt-b8, wt-head.
