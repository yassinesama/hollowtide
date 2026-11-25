# Brief: every balance number into its row (feed-the-towers-core, 25 Nov)

His words: "I want every number with one source of truth and also editable dynamically (game restart)". Old saves and replays: "ignore them completely". The list: docs/briefs/RESULT-numbers-audit.md (made by reading; re-check each line before you move it).

1. Move every number of its section 1 to the row it names, with TODAY'S value, so nothing changes in play. The code default goes away: a missing field on a kind that needs it is a load error naming row and field, as the reader already does elsewhere. No kind name in code (fewNodes / "lumber_camp"). Skip the warning event and engine caps, and any line your reading shows is no balance number: list them.
2. Section 2: each pair gets one home (the other reads it) or, for the gates and walls, a check that they agree. Camps checklist: code says 4, words and advice say 3: one row number, set to what the code does today, words follow it. Tell the lead.
3. storeMax below shotsPerItem: a load error (a tower would refuse the item for ever).
4. One check so it cannot come back: a new typed default for a row field in sim/Game/Content.cs fails. Small, in the existing check suite; shift-audit's yes if it is a new shared mechanism.
5. Section 3 sentences: only those already wrong. Leave the rest for another job.

**Trap.** His installed game (25 Nov 18:15) reads content/ from the live folder at every start. Before you save any content file, prove that this build's reader (rules 2f0b6dc5) accepts the new fields (an unknown field may be refused). If it refuses, make the content change in tmp and land it only with the build. Work the sim code in the tree, commit code and rows together by explicit path.
**Heavy runs.** He is playing. Edits and reading now; a test run only through the make targets, which wait for his game to close. Proof: sim tests green, and A1 of tmp/wood-experiments on the new rows and code ends on the same numbers as before (same shots, same fire, same wood) when the rows are b41e48cf plus the moved fields. Frozen content (sim-tests/fixtures/content-freeze) gets the fields too. Not a build: the lead orders it.
Card numbers-in-rows: start, ping, one note, stop. STATE-core.md. One line to feed-the-towers-lead.
