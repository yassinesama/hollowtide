# Brief: the card queue (board-builder, Opus, 25 Nov 2026)

His words: "do all of that and create a skill also about how to queue tasks in general and have also claude.md in this project to use that and point towards our card system. And make as much systematic as possible, you can also start a session for the card builder (which will practically recode Jira lol). I suppose the workers could even pull from the db of cards by doing a query to see what they can work on next. Or you do that and dispatch. But they have to be refined I suppose and by a more complex model." And: "we have the tasks as cards, so you can point to the convo and if some knowledge is needed, we have them." And: "Careful to not compact or clear session in the middle of work."

You build it in /Users/yassineboujida/workspace/shared/board (read README.md and board.py first; live DB ~/Library/Application Support/board/board.db, used by several projects, running server and `board wait` processes). You edit no game file except the two named in part 4. No subagents. Commit locally, plain messages, no AI attribution, push nothing. Report to feed-the-towers-lead, one short message per part, two lines. Project on the board: card `card-queue`, project hollowtide.

## Safety first
Copy the live DB before the first change; schema changes only add (old cards and every existing command work unchanged; old board.py processes may still be open). Develop and test against a temp DB (an env var for the DB path), automated tests in the repo. Two sessions claiming at once: exactly one wins (BEGIN IMMEDIATE, a test with parallel processes).

## Part 1: the card as a work packet
New optional fields: goal (his words), area, needs [card ids], touches [file globs], resources (named exclusive locks, e.g. mac-heavy), worker (name or role), model, files (to read), done_when (the test or proof), priority, refined_by. When finished: commits [], learned (what the next person must know, or the word none), convo (session id; filled automatically from CLAUDE_CODE_SESSION_ID if it exists in the shell, check; else passed), landed (time). `board <p> show <id>` prints the packet compactly (cap the thread to the last few lines, pictures as paths), so a worker's whole brief is one command.

Life of a card: idea, refined, running, landed (code saved, tests green, not yet his look), review, done. Keep his existing words on his page; map onto today's statuses (question, review, warning, progress, blocked, done) instead of replacing them. Separate three things that are mixed today: work state, waiting for him, blocked by which cards.

## Part 2: the queue
- `board <p> refine <id> '<json>' --by`: writes the packet; refuses one that lacks goal, area, touches (or an explicit empty list), done_when, worker or model, and says what is missing. Needs must exist; a cycle is refused.
- `board <p> next [--worker w] [--model m]`: the ready cards in order, then the rest with why not (waits for card X, shares files with running Y, worker busy, waits for him, not refined).
- `board <p> claim [<id>] --by <session>`: one atomic step that takes the best ready card for this worker (or the named one) and prints its packet. Refuses: not ready, the worker already holds one, overlapping touches with a running card, a held resource.
- `board <p> land <id> --commits a,b --learned '<text or none>' --by`: refuses without commits (or an explicit no-code), learned, and checks the commits exist in the project's repo (repo path set at register). Says which cards just became ready.
- `board <p> release <id> '<why>'`: gives it back, with the reason. A running card silent for over an hour is reported as stale, never stolen automatically.
- needs is satisfied at landed by default; "needs": ["x!"] (or similar) means his Verified.
- `board <p> lint`: running with no claim, landed with no lesson, needs pointing nowhere, touches with no file match, two running cards that overlap. Exit code for use in a check.
- `board <p> archive-context <worker>`: says whether a session is safe to clear (no claim held, nothing landed without a lesson). compact_sessions.py --clear must refuse when not, with --force (edit /Users/yassineboujida/.claude/scripts/compact_sessions.py, also make it refuse a busy session for both clear and compact; keep its other use as is).

## Part 3: his page
Small: on each card the needs, what it blocks, worker, model, done_when, commits, learned and convo in a fold; a "Queue" view with columns ready, running, waiting on a card (names it), waiting on you. Existing views stay as they are. One line per item, colours, tooltips. Dark, readable, no pastel. Look at it yourself in a real browser before saying done.

## Part 4: the skill and the rules
- A general skill ~/.claude/skills/task-queue/SKILL.md (symlink into ~/.codex/skills, see the shared-skill-management skill): how to queue work with many agents in any project. Card shape, how to refine (a strong model, Opus or Fable: one job, goal in his words, files, test, size of one conversation, split when it touches two areas), the ready rule, one running job per worker, pull against dispatch, locks, landing, lessons, when to clear (only after land), when to ask him, never queue a message ahead into a busy session. Short: a beginner can follow it, under 150 lines, with one worked example.
- Update the board section of ~/.claude/CLAUDE.md to point at it (a few lines, no copy), and the skills trigger table (one row).
- Hollowtide: CLAUDE.md of /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide gets a short "Work goes through cards" section (claim, show, land, where knowledge lives); docs/briefs/BRIEF-lead.md token rules point to it. Other sessions edit this repo: commit these two by explicit path, retry on index.lock, never delete the lock.

Pull model: the lead (Opus) refines and orders; a worker that is idle and empty pulls its next card with `claim`. A worker may only claim refined cards that fit its area and model. The lead still starts the worker (clears it when its card has landed, then "claim your next card"), because nothing wakes an idle session by itself.

## Part 5 (only after the lead says the playable build is out): the knowledge pages
Not now. Will be a separate card: one short "what is true now" page per area, the decision diary becomes history, plus a checker.

Done when: tests green, parallel claim test, the live DB has every old card unchanged, the real `board` command works, the skill is there, his page was looked at, and a pilot of three real cards went refine, claim, show, land on a temp copy of the live DB.
