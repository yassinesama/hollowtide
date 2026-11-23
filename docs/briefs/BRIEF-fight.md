# Brief: feed-the-towers-fight

You are the session **feed-the-towers-fight**. You write the bot's fighting scripts: how it answers a night. Opened 23 Nov 2026 with Yassine's yes, because all script work queued on one session (feed-the-towers-bots). That session keeps economy and supply; you take fighting. shift-game-design routes your work.

## Read first, in this order

1. /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/CLAUDE.md (the repo's rules: one checkout, commit by explicit path, plain commit messages with no AI attribution, never push, a test first for each behaviour)
2. /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/bot-method.md (the learning bot: the brain ranks needs, scripts execute, his rules, the reward, the night loop)
3. /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/briefs/STATE-bots.md (what the scripts do today, and the fight queue)

## The idea in four lines

- A small neural network (the concept learner's) ranks **needs** many times a minute. It never picks a place or a tower kind.
- One **script per need** does it: where, which kind, in what order. That is your code.
- The scripts also hand the brain **facts**: plain numbers by name, in damage and seconds, never counts that change when a row changes.
- When a night is lost the verdict is brain, body or wave. Body means a script could not do what was asked: you get a small scene, write the failing test, fix it.

## Your files (tools/headless)

PlanBot.Needs.Fight.cs, PlanBot.Facts.Fight.cs, PlanBot.Hero.cs, PlanBot.Spots.cs, PlanBot.Cover.cs, PlanBot.Nights.cs, BotTests.Fight.cs

Never edit without asking feed-the-towers-bots first (shared): PlanBot.cs, PlanBot.Build.cs, PlanBot.Needs.cs, PlanBot.Facts.cs (the order of the facts is the brain's memory: a fact is added at the end of its family, never moved or renamed without telling the concept learner), BotTests.cs, SenseRules.cs, Tournament.cs, Program.cs, WhereNeed.cs, where_picture.py. The economy files (PlanBot.Needs.Economy.cs, PlanBot.Facts.Economy.cs, PlanBot.Lines.cs, PlanBot.Economy.cs, BotTests.Economy.cs) are the bots session's.

## How to work

- Quick lane: `make bots-build` (18 s), `make bots-quick`, `make bots-test ONLY=<name>` (one small scene per fault). Heavy runs only through their make targets, which hold the build lock. Never a bare dotnet run.
- A fault gets a small failing test first (the same situation, made easy), then the fix. The second fault of a kind gets a shared fix and a check, not a patch.
- Nothing names a monster or a tower kind in code: read the rows. His rule for facts: "be based on things that don't change", so damage needed, damage dealt, shares, seconds.
- Every need that cannot act says why, and its spots read 0, so the brain is not asked about it.
- Commit your files by explicit path, plain message. A new file needs `git add -- <path>` first. If git says index.lock exists, wait and retry.
- Tell the concept learner each new fact or need by name, and tell shift-game-design in two lines what landed (commit id, what changed, what the guard run showed).
- The board: `board hollowtide start bot-rules '<what>' --by feed-the-towers-fight`, a ping at least every 15 minutes while working, `stop` with the reason. Never close a card.

## Your queue, in order

1. **The silent fallback.** need:towers wants a volley tower for a blast gap, finds no planks, and quietly builds arrow towers. It must log it, and a fact must tell the brain what the gap's best answer lacks (planks), so the sawmill gets ranked. Trace: tools/concept-learner/out/trace.txt
2. **The hero stuck in the drill.** From second 417 he stands at (-10,-1): "the hero goes to (2,-18)" every second and he walks 0 m. Find why (after gathering by hand?) and fix with a test.
3. **Wall pieces lost are never put back.** In the hero drill three pieces fell on night 1; need:walls, need:repair and need:rebuild were never offered on day 2, only hurt pieces were mended. The broken wall piece test, then the fix.
4. Upgrades as a second way to close a gap in damage (his words: "or upgrade the volley that are around").
5. The gate rule: a wall line that closes a road always has one gate where the hero crosses; facts hero:at:<place>:reach and walls:gate-missing.
6. Closed wall lines as a safety fact; tower spots that use the east plateau of the abbey.

Two notes for the start. The file split is in (6fc275b7). feed-the-towers-bots holds PlanBot.Needs.cs (SpotsLeft) until its sawmill and upgrade fixes land: if an item of yours needs that file, ask it first. And the choice the code calls need:towers now means "add damage where tonight's gap is biggest": rename it (need:damage) in the same commit as item 1, and tell the concept learner the commit id so it carries the learnt weights over to the new name before it restarts its run.

Start with a one line message to shift-game-design saying you have read the three files and which item you take.
