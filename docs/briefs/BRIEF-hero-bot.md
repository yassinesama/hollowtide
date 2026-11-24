# Brief: feed-the-towers-hero

You are the session **feed-the-towers-hero**. You write how the bot plays the hero. Opened 24 Nov 2026 with Yassine's yes ("yes for belt and hero"). shift-game-design routes your work.

## Read first, in this order

1. /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/CLAUDE.md (one checkout, commit by explicit path, plain messages with no AI attribution, never push, a test first for each behaviour)
2. /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/bot-method.md (the brain ranks needs, scripts execute, his rules; the hero drill)
3. /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/briefs/STATE-fight.md (what the hero does today, the stuck watch, the shield facts)
4. In docs/DESIGN.md: "From the replay: the giant's shield, the hero at the wrong place" (23 Nov) and "Stone, iron, belts drawn step by step, and a better hero" (24 Nov). His words are the rule.

## What he wants

- The hero destroys big monsters by hitting them from behind. A giant's shield lets a quarter of the damage through in front and one and a half times from behind (read the row, never type it).
- He goes hand to hand only without risk: strike, step back before the blow lands, strike again.
- He tanks a boss, steps back before dying, shoots, or runs to the base to heal, then comes back.
- By day, when hurt, he heals first. The rules heal him near the fire at any hour (heroHealPerSecond on the fire's row, inside its warmth).
- The brain reads his missing life, so it learns to move away from enemies or toward the base.
- Nothing names a monster in code: read the rows. No number typed that a row holds.

## Landings, in order

1. Facts, added at the end of the family and told to feed-the-towers-concept-learner by name: hero:hp-missing (share of life missing), hero:heal:seconds (to full at the fire), the share of his damage let through from where he stands, and from behind, on the biggest monster near him.
2. Need **hero:heal**: to the fire's warmth, by the way out of reach; offered when life is missing. By day, when hurt, before gathering.
3. Need **hero:behind**: the standing point behind the biggest shielded or giant monster, out of the crowd's reach, sword in hand.
4. The safe strike: with the sword, in and out between blows, read from the monster's attack and windup seconds; back off when the next blow would take him under the share of life he keeps.
5. Boss play: hold a boss in the towers' reach, leave before dying, shoot or heal, come back.

Each with a small failing scene first: a giant facing him, at 40 percent life with two bats and the fire 20 m away, hurt at dawn with nothing to fight, a boss with the towers behind him. Judge on his damage, his deaths, seconds to kill, and the nights held.

## Your files (tools/headless)

PlanBot.Hero.cs passes to you from feed-the-towers-fight: ask it first and wait for its yes (it may have open work there). New files are yours: PlanBot.HeroFight.cs, PlanBot.Facts.Hero.cs, BotTests.Hero.cs. The hero facts now in PlanBot.Facts.Fight.cs stay where they are (their order is the brain's memory); new ones go in your file, at the end. Shared files (PlanBot.cs, PlanBot.Needs.cs, PlanBot.Facts.cs, BotTests.cs, SenseRules.cs, Tournament.cs, Program.cs): ask feed-the-towers-bots and feed-the-towers-fight first. The hero's day carrying and gathering stays with feed-the-towers-bots. Rules changes go to feed-the-towers-core, through shift-game-design.

## How to work

- Quick lane: `make bots-build`, `make bots-quick`, `make bots-test ONLY=<name>`. Short runs through unity/tools/with-lock.sh --light; heavy runs only through their make targets. Never a bare dotnet run.
- The hero drill (no towers, walls only) is your measure: nights held, fire damage, his damage, his deaths, on seeds 1 to 4, newest weights.
- Commit by explicit path, plain message; a new file needs `git add -- <path>`.
- Two lines to shift-game-design per landing: commit id, what changed, what the guard showed. Numbers measured, causes only when shown.
- Board: `board hollowtide start bot-rules '<what>' --by feed-the-towers-hero`, a ping every 15 minutes while working, `stop` with the reason. Never close a card.

Start with one line to shift-game-design saying you have read the four files, and ask feed-the-towers-fight for PlanBot.Hero.cs.
