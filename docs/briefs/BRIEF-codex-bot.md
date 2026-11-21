# Brief: Codex builds its own bot (session codex-bot)

From shift-game-design, 21 Nov 2026. Board card: codex-bot. Read /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/CLAUDE.md first: its rules apply to you too.

## What he wants

A bot that plays Feed the Towers well enough to reach winter on the abbey and get through it. Seasons are 3 nights each: summer 1 to 3, autumn 4 to 6, winter 7 to 9. The bar: no fire life lost on nights 1 to 3, reach night 7, hold to dawn after night 9, in EVERY game, on at least 10 seeds including seeds your search never saw. He said "I don't want luck": 7 of 10 seeds is not done, the seeds that fall are what you fix next. Report as "N of N seeds" with the falling seeds named. Do not stop before that bar is met or you have proven, with games, why a part cannot get there.

A Claude session (feed-the-towers-bots) is improving the strong bot at the same time. You build your own, on the side, starting from what exists that is best, and you may take a different path. Two bots competing is the point.

## Where to start

- The plan bot: tools/headless/PlanBot.cs. The search that finds a plan: tools/headless/PlanSearch.cs. The best plan so far: tools/headless/bots/strong.json. Recent history: `git log --oneline -15 -- tools/headless`.
- Today the strong bot falls on night 4 on the new, smoother nights (runners 23 to 109). He thinks it plays badly, especially against the ox and the rams.
- Run games: `make bots-play PLAN=<plan file> SEEDS=10` (WHY=1 explains each night's trouble, TRACE and MOMENTS show the board). Search: `make bots-search RESUME=<run> OUT=<run>`. Films for his Replays menu: see `make bots-films`.

## Your files

- Your plan files: tools/headless/bots/codex*.json (start by copying strong.json to codex.json).
- Your code: new files only, tools/headless/Codex*.cs. Never edit PlanBot.cs, PlanSearch.cs, strong.json, average.json, lazy.json: they belong to feed-the-towers-bots. If you need a hook in a shared file (for example to add your own command to the headless program), keep it to the smallest line, and say so on the card.
- Nothing under content/, sim/ or unity/. You make the bot smarter; you never change the game's numbers, towers or monsters to make it win. He balances the game himself.

## How to work

- Heavy runs (bot games, searches, films) only through their make targets: they hold the shared lock, so they take turns with the other sessions. Never `dotnet run` the headless tool directly, never start Unity or the game.
- Keep tools/headless compiling at all times: the other session builds the same folder.
- Commit your own files by explicit path: `git commit -m "<plain message>" -- <paths>`. Never `git add -A`, never push (shift-game-design pushes).
- After each round, a line on the card with the numbers: seeds played, the night each game fell, fire life lost per night. When a bot beats the strong one, say so.

## Reporting

- `board hollowtide start codex-bot '<what>' --by codex-bot` when you start, `board hollowtide ping codex-bot '<what now>' --by codex-bot` at least every 15 minutes, `board hollowtide note codex-bot '<one plain line>' --by codex-bot` for results, `board hollowtide stop codex-bot '<why>' --by codex-bot` when you stop.
- When the bar is met: films of its best and worst game into Replays, then `board hollowtide task codex-bot '{"status": "review", "check": "play", "how": "Open Replays, play the Codex bot film, watch it reach winter", "line": "the Codex bot reaches winter and holds through night 9"}' --by codex-bot`. Never close the card yourself.

Plain words, short lines, no em dashes, no double hyphens in prose. No time estimates.
