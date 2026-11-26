# summons

1. Name: content/summons.py.
2. Job: The one Python reader of an enemy row's "summons" list: each entry's monster and its three coefficients (life, damage, speed), and the plain sentences for a bad entry.
3. Why not an existing one: since 26 Nov an entry may be an object, so the four Python readers that took the list as plain names (check.py, audit.py, cast.py, the bot's reward_draft.py) would each have needed the same unpacking; ring_view.py and terrain.py read other things. The rules keep their own reader (sim/Game/Content.cs, LinkEnemies), as for every other row.
4. Who plugs in: check.py and audit.py call problems() for their content checks; cast.py and tools/concept-learner/reward_draft.py call names(). A new Python tool that reads the list calls names() or entries().
5. Check: check.py and audit.py refuse a bad entry through problems() (unknown monster, a coefficient missing, not a number, not above 0, a word the game does not read); the rules refuse a missing coefficient at load (Need), tested in EnemySkillTests.

Approved: pending shift-audit (asked through feed-the-towers-lead, 26 Nov 2026)
