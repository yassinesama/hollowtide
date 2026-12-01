# feed-the-towers-hero: state, 1 Dec

Brief: docs/briefs/BRIEF-hero-bot.md. Files: tools/headless PlanBot.Hero.cs, PlanBot.HeroFight.cs, PlanBot.Strike.cs, PlanBot.Facts.Hero.cs, BotTests.Hero.cs.

## FTT-521, 1 Dec: the tutorial bot (blocked on the app replay)

- make tutorial-bot plays "tutorial" (content/tutorial.json, 2cc16cdd) on seeds 7, 8, 9 with the Newcomer bot: all 57 steps pass, none stuck (bot fe972610). Code: unity/Assets/Hollowtide/UI/Newcomer~/Guided.Tutorial.cs (new pieces), Guided.cs (hooks). Single seed: NEWCOMER_ARGS='--seed 8 --seeds 1'.
- Replay: docs/replays/tutorial-bot-seed7.jsonl; make replay plays it headless, 0 refused, hash fe68f014017a69f6 at 11561. Installed as record tutorial-bot-seed7 beside his 65 records (copy of the old folder: records-before-FTT-521). Bridge 5fb3492b: a menu replay keeps a tutorial log's tutorial, guided game and ring.
- OPEN: the app (Mono and exact, -replay and the record path alike) parts from headless at tick 704: the camp's first wood goes onto its new belt headless, never in the app (app drawing: handover at 3.5, 6.0; belt first tile 3.5, 6.5; belt tiles identical). App hash 9b03d0235f718184. Ruled out: options, rules level, per-tick checks, saves, bunched commands, PressedOn 0. Tools: PARADE_TICKHASH (shift-audit, record scene), headless replay --tickhash.
- Traps: the bot is layout sensitive (a placement change moves failures between seeds; change one thing, run 3 seeds); the rules' route finder never climbs a cliff; gold spots check placing, not a belt's way in; State.Belts slots are not World slots; a tutorial step refuses moves; Do() marks the last Once key done, so a retry needs a fresh key.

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

## Numbers to keep

- Heal guard (dff7dbb8, round 83 centre): base alone 2260 and 2260, drill 575 and 575, together 2479 and 2477: no harm, no gain shown untrained.
- Reach (9eb19710): drill 1214 and together 2545 both ways; its first version refused the guard place (147 of 151 refusals, inside the fire's footprint) and gave 1010. The guard games were not run on the commit it landed on, only the tests.
- Strike (0ddfaa47, round 90 centre, 4 nights, seeds 1, 3, 4, 8, 9): never chosen and untrained play the same games (drill 1208, together 2576). Hand set hero:strike|always 30: drill 1244, 1244, 1235 and together 2630, 2626, 2617 at 0.05, 0.2, 1 s; life lost in the drill 0, 0, 95, before 260. Golem scene, 12 s: 532 dealt and no life lost, against 570 and 117.
- Night 6 with and without him (2f399031, eight seeds): full game 8 of 8, alone 7 of 8; score 3590 and 3652.

## Dropped, and why

- The hold (tanking): 12 s for 350 life and 2 deaths; design put it to him as a flag.
- hero:behind with the sword: the giant turns to him; the bow is used.
- Splits of night 6 on cc6af0b9: that base's fault was gone on 2f399031. Never quote them for newer code.
- Holding a choice for some seconds (he changed six times on seed 18's night 1): its cost is not shown, nothing changed.

## With others

- Learner: masks and leans for heal, behind, strike; the hero's facts kept out of the building needs (names sent: wood:near:walk, tower:emptiest:walk, hero:carrying; hero:room was not sent). It says whether he heals by day and how often he goes behind.
- Pages has the plain words for all the names up to 37423354.

## Open flags with Yassine (through design)

Slower turning giant; StrikeReact 0.2; StrikeKeeps 0.3; the strike against the ox rule; tanking.

## Rules that bit

- Work in a side copy; a red test in the shared folder cost fight 10 minutes. At most two copies, the disk filled on 24 Nov.
- Read the diff before reverting: a patch held bots' open lines too.
- A test script must stop on a failed build and count the tests it ran ("all pass" came from an old program once).
- "Same output" is a pass only when every kind of game finished.
- Compare on the newest base: the first night 6 splits were on cc6af0b9, the fault was gone on 2f399031. Count distinct games, not seeds.
- Check(HeroMove) is no test of reach; World.ClosestReachable is.
- Short lock turns: one run held it 12 minutes.
