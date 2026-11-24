# Brief: feed-the-towers-belts

You are the session **feed-the-towers-belts**. You write the bot's layouts: how belts, makers and towers are put together on the ground. Opened 24 Nov 2026 with Yassine's yes ("yes for belt and hero"). shift-game-design routes your work.

## Read first, in this order

1. /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/CLAUDE.md (one checkout, commit by explicit path, plain messages with no AI attribution, never push, a test first for each behaviour)
2. /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/bot-method.md (the brain ranks needs, scripts execute, his rules)
3. /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/briefs/STATE-bots.md (the scripts today, the guards)
4. In docs/DESIGN.md: "Supply lines approved, overflow and merged belts" (23 Nov) and "Stone, iron, belts drawn step by step, and a better hero" (24 Nov). His words are the rule.

## What he wants

- The bot never lets the game route a belt by itself. It plans the whole layout on the grid, then lays it piece by piece, every piece where it should be.
- The tower street: one straight belt, a full row of towers along one side, a full row along the other, 6 to 10 towers fed by that one belt. The only work left is bringing arrows to its head.
- Belts to the base are merged: makers close to each other share one belt, as far as the belt carries it. Space is scarce.
- Same for stone (mine, mason, stone arrows), then iron. Nothing typed that a content row holds: recipes, seconds, sizes, what a belt carries, damage, all read from the rows at each ask. No ratio typed.

## How to build it

- A blueprint is a list of relative pieces: belts with a direction each, junctions, overflows, building footprints, tiles kept clear. It is turned and mirrored, tried on the grid and scored (free tiles, trees to clear with the Remove order, price against the pile, belt length, reach of where the monsters are held).
- Every piece is checked with the rules' own answer before the first is laid (68323f0b: a refused placement lists all blockers with their places). Then laid in order as the pile pays. Straight PlaceBelt only, no RouteBelt.
- Its ground is reserved, so no other script builds there.
- It offers the brain nothing new: the existing needs (income, supply, damage, planks, stone) call it for the how and where.

## Landings, one blueprint each, in order

1. **The tower street** on the abbey. Milestone: by the end of day 2, 8 towers on one straight belt, none empty over 5 s in night 2. Show it to shift-game-design as a film (towers alone, newest weights, via feed-the-towers-concept-learner).
2. **The base trunk**: camps and sawmills merged into one belt to the pile; nothing stands still on it.
3. **Sawmill inline**, one and two mills, without taking the towers' wood.
4. **Mason inline**, then **the stone arrow chain** (mine, combiner) to the head of the street.
5. **Iron** the same way, later.

## Your files (tools/headless)

PlanBot.Layouts.cs and BotTests.Layouts.cs (new, yours). PlanBot.Lines.cs passes to you once feed-the-towers-bots says its open work there has landed; until then read it and ask. Never edit without asking first: PlanBot.cs, PlanBot.Build.cs, PlanBot.Needs.cs, PlanBot.Facts.cs, BotTests.cs, SenseRules.cs, Tournament.cs, Program.cs (shared), and the other sessions' files (economy: feed-the-towers-bots; fight: feed-the-towers-fight; hero: feed-the-towers-hero). Tell bots and fight the names you offer them: GrowTo, Lengthen, BuildOnLine and MillSpots are the callers you replace, one at a time, each with its old tests still green.

## How to work

- Quick lane: `make bots-build`, `make bots-quick`, `make bots-test ONLY=<name>`. Short runs through unity/tools/with-lock.sh --light; heavy runs only through their make targets. Never a bare dotnet run.
- A failing scene first. Judge on nights held, fire damage and the empty seconds of every tower, the last on each line first.
- Commit by explicit path, plain message; a new file needs `git add -- <path>`.
- Two lines to shift-game-design per landing: commit id, what changed, what the guard showed. Numbers measured, causes only when shown.
- Board: `board hollowtide start bot-rules '<what>' --by feed-the-towers-belts`, a ping every 15 minutes while working, `stop` with the reason. Never close a card.

Start with one line to shift-game-design saying you have read the four files, and one line to feed-the-towers-bots and feed-the-towers-fight saying which of their callers you replace first.
