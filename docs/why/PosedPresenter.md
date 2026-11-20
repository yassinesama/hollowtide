# PosedPresenter

1. Name: unity/Assets/Hollowtide/World/Game/PosedPresenter.cs.
2. Job: Shows every posed monster (giant, ram, catapult, clogger, drakeling) from the present block of its pose table.
3. Why not an existing one: There were six per monster drawing files with the same loop copied; the presenter is the one loop they became.
4. Who plugs in: A new posed monster is a pose table with a present block (docs/art/enemies/poses), no code.
5. Check: Check B6b compares the two copies of each pose table; enemykinds and the posed scenes picture every posed kind.

Approved: shift-audit, 20 Nov 2026 (written after the fact)
