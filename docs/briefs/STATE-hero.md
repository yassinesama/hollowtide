# feed-the-towers-hero: state, 24 Nov

Brief: docs/briefs/BRIEF-hero-bot.md. Files: tools/headless PlanBot.Hero.cs, PlanBot.HeroFight.cs, PlanBot.Strike.cs, PlanBot.Facts.Hero.cs, BotTests.Hero.cs.

## Landed

- 824d0b8a: facts hero:hp-missing, hero:heal:seconds, hero:big:lets, hero:big:lets-behind.
- 9abf47de: need hero:heal (one line in HeroDay, PlanBot.Needs.Economy.cs).
- ed7ef618: need hero:behind, with the bow. Open scene, one shield giant: down in 15, 18, 20 s from behind with 0, 6, 12 runners, 80 s or not in 90 s from in front; the runners reach the fire meanwhile.
- 2e586aca: the weapon with the higher score stays in hand. 469f9736: hero:at:<place>:reach; places he cannot walk to are not offered (heal and behind too).
- 37423354: need hero:strike. StrikeReact 0.2 s and StrikeKeeps 0.3 in PlanBot.Strike.cs, design's, to be reviewed by Yassine.

## Landing 5, boss play: closed by design on 24 Nov, nothing written (code 3f6df468)

Open ground, two fed arrow towers, one boss from 30 m, one run each; a scripted scorer, no brain, no crowd.
- Strike alone: rift ox down in 42 s, his share 1520, no life lost, at the fire after 13 s (10 s with him aside, fire lost). Rift mother 26 s. Ember drake 23 s, 18 life lost. Bone hound 64 s, 2 deaths. Shield giant from the front 107 s, 1 death.
- Strike and heal: shield giant 88 s, no death; ox and drake the same; hound 81 s, 2 deaths.
- Tanking the ox: at the fire after 22 s for 350 life and 2 deaths. The tank script of that probe dealt 0 to the ox (cause not looked for), so it measures the delay only.

## Notes, not work

- A place behind the towers against a boss that hunts units (row word "targets": "units", the hound): not in the waves to night 8, his words about it are open.
- Flag with him: the strike deals three quarters of an ox without a scratch in that scene, against "from the rift ox's night neither alone is enough". Not measured on a real night 6.
- Asked of him on the board: a giant that turns slower, so the axe reaches its back. Today 4 of 22 sword blows land there, each while running through its middle; from behind a straight wall none reach it.

## Next, in order

1. Done: seed 18 (62c49d7b, brain-night8-passed, stage 4). Full game lost on night 6; his chosen moves replaced by the simple stand (shots kept): held, 24 towers as with the towers alone; shots off, moves kept: lost. First difference at second 225 of day 1: need:walls 0.047 (towers alone) against -0.024, the differing inputs all the hero's (acted:hero:stand -0.088, wood:near:walk +0.090, tower:emptiest:walk -0.048, hidden -0.021). BRAIN, sent to the learner; no script change. One seed, only the first difference traced.
2. Done, a look: wall pieces of night 6 (2f399031, round 90 centre, eight seeds, 142 full game, 96 alone). Nearest monster when a piece falls: rift ox 92 and 91; the others 50 and 5. 18 pieces in the full game lie around (18 to 30, -36). The hero within 6 m of 16 of 142, 0.4 monsters within 8 m of him on average: against him drawing a crowd, not excluded. No script fault shown.
3. Nothing new until asked.

## Rules that bit

- Work in a side copy; a red test in the shared folder cost fight 10 minutes. At most two copies, the disk filled on 24 Nov.
- Read the diff before reverting: a patch held bots' open lines too.
- A test script must stop on a failed build and count the tests it ran ("all pass" came from an old program once).
- "Same output" is a pass only when every kind of game finished.
- Compare on the newest base: the first night 6 splits were on cc6af0b9, the fault was gone on 2f399031. Count distinct games, not seeds.
- Check(HeroMove) is no test of reach; World.ClosestReachable is.
- Short lock turns: one run held it 12 minutes.
