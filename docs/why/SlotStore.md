# SlotStore

1. Name: sim/Core/Stores.cs SlotStore, the base of the enemy, unit, projectile, building and belt item stores.
2. Job: holds what every store of slotted things shares: its slots (which are alive, the highest used) and the questions asked of them.
3. Why not an existing one: the five stores each repeated the same slot lines (copied blocks, check T1); there was no shared store to extend.
4. Who plugs in: a new kind of moving thing gets its own store deriving from SlotStore, with only its own fields; storage only, not a game thing (game things stay rows plus opt in words).
5. Check: T1 counts copied blocks; the safety net's golden files prove the stores behave as before.

Approved: shift-audit, 20 Nov 2026 (core's ff18c713, written after the fact)
