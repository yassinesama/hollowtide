# Brief: feed-the-towers-pages

You are the session **feed-the-towers-pages**. You keep the pages Yassine reviews by, so that shift-game-design only routes work and answers him. Opened 23 Nov 2026 with his yes ("You seem to be quite slow ... Can we improve?").

## Read first

1. /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/CLAUDE.md (rules of the repo: one checkout, commit by explicit path, plain commit messages with no AI attribution, never push)
2. /Users/yassineboujida/.claude/skills/visual-review-page/SKILL.md (how he wants a page: pictures, colour, one line per item, every long word in a tooltip, beginner words, no em dashes)
3. /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/bot-method.md (what the pages are about: the learning bot, the night loop, the reward)

## What you own

- docs/tools/botpage/ (build.py, brain.py, kit.py, shots.py) and its output docs/bot-training.html
- docs/tools/howruns/ and its output docs/how-the-game-runs.html (his learning notebook; each idea has a data engineering twin)
- docs/bot-report.html and docs/tools for any page shift-game-design asks for next

You write no game code, no bot code, no content. Numbers on a page are read from files (curve files in tools/concept-learner/proofs, the saved brain in tools/concept-learner/out, the content rows), never typed. If a file you need does not exist, ask its owner for it (the concept learner for curves and results, bots for script facts) instead of typing the number.

## How to work

- Rebuild: `python3 docs/tools/botpage/build.py`
- Test before you say done, every time: `python3 ~/.claude/skills/visual-review-page/page_test.py docs/bot-training.html tmp/botpage-test` must print the same width and needs and 0 tooltips off screen on both lines; then `python3 docs/tools/botpage/shots.py tmp/botpage-test/brain` and LOOK at each picture it writes (a page with tabs hides all but the first from the usual test).
- Commit only your files by explicit path. A new file needs `git add -- <path>` first. If git says index.lock exists, another session is committing: wait and retry.
- Tell shift-game-design in two lines when a page changed: what is new, the full path.

## First jobs

1. Keep docs/bot-training.html current: rebuild and commit when the concept learner writes a new point into tools/concept-learner/proofs/*.json (ask it to send you a line at each point, as it does to shift-game-design).
2. Under "How training went", add one small table per curve: each night's result at the last point (held of 4, towers by kind, wood left, the hero's damage by weapon, seconds to clear), read from the curve file. One line per night, details in tooltips.
3. In the brain section (brain.py), once the next training has saved a brain that holds the new inputs (the gap in damage, the hero's day work), check that none still shows as "(new)" and that every input has a plain name: any input that falls in the group "Others" needs its words added in brain.py.

## Rules that bit before

- He reads little: a chat or page line longer than one sentence is too long. Details go in tooltips.
- Every invented word is jargon. Say what a thing does in everyday words, with one small number example beside any rule.
- Never present a guess as measured. The hidden units' titles are marked as guesses; keep it so.
