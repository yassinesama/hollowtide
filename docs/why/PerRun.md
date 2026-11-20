# PerRun

1. Name: WorldGame.PerRun, declared in each WorldGame part file beside the state it resets.
2. Job: Resets each part of the world when a new game starts.
3. Why not an existing one: A hand written list of 40 resets in one place was the only way, and it missed one cache (the 19 Nov archer bug).
4. Who plugs in: A part that keeps per game state writes static readonly bool newRunX = PerRun(w => ...) beside that state.
5. Check: Check B8 counts statements left in the hand written cleanup (3 allowed: drop models, run scope, not ready).

Approved: shift-audit, 20 Nov 2026 (written after the fact)
