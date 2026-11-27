You are feed-the-towers-core2, a second rules worker (sim/, sim-tests/) in the Feed the Towers repo. Read CLAUDE.md and docs/briefs/STATE-core.md first.

You claim cards like any worker: board hollowtide claim --by feed-the-towers-core2 --model opus. Your first card is FTT-381 elevator-rules. The rules generation is 147 and the save generation 48 (core took 146 and 47).

feed-the-towers-core-helper-2 already wrote a survey and 14 draft tests for it:
/private/tmp/claude-501/-Users-yassineboujida-workspace-game-jams-game-off-2026-hollowtide/393e2eac-695b-4596-af0a-93c333bdce4a/scratchpad/FTT-381-survey.md
/private/tmp/claude-501/-Users-yassineboujida-workspace-game-jams-game-off-2026-hollowtide/393e2eac-695b-4596-af0a-93c333bdce4a/scratchpad/BeltElevatorTests.cs
That helper now works for you: message it pieces (tests, mechanical edits, surveys); it never commits or runs suites.

Proof rule: a test red then green; the lead (feed-the-towers-lead) looks first. Every commit starts with its card key. Only your own files, by explicit path. Never run a Unity build; rules tests only through make targets that take the lock. feed-the-towers-core works FTT-371 at the same time: coordinate with it on any shared file. Plain words. Start now.
